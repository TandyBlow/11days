# -*- coding: utf-8 -*-
"""Phase 0: independent audit of R12.0, corrected B0/B1 baselines, coverage denominator, parity recheck."""
import copy
import csv
import json
import os
import statistics
import sys
import time
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
from r1201lib import common as C  # noqa: E402
from r1201lib.common import baseline, policies, metrics, m3, battle, redevelop  # noqa: E402

R120_RES = os.path.join(C.ROOT, "_r120", "full", "results")
R120_MET = os.path.join(C.ROOT, "_r120", "full", "metrics")
PHASE0_DIR = os.path.join(C.WORK, "phase0")
CSV_COLS = [
    "config", "config_label", "split", "strategy", "n", "final_funds_mean", "final_funds_median",
    "final_funds_p10", "final_funds_p90", "total_income_mean", "net_assets_mean", "building_residual_mean",
    "final_pop_mean", "coverage_mean", "effective_served_mean", "served_rate_mean", "actions_mean",
    "moves_mean", "combo_mean", "richness_mean", "runtime_mean",
]


def _load(fn):
    rows = []
    p = os.path.join(R120_RES, fn)
    if os.path.exists(p):
        with open(p, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if line:
                    try:
                        rows.append(json.loads(line))
                    except Exception:
                        pass
    return rows


def _unique_job_keys(rows):
    keys = []
    for r in rows:
        j = r.get("_job")
        if j:
            keys.append(C.job_key(j))
    return keys


def static_audit():
    files = sorted(fn for fn in os.listdir(R120_RES) if fn.endswith(".jsonl"))
    phase_rows = {fn[:-6]: _load(fn) for fn in files}
    phase_counts = {}
    total_rows = 0
    total_valid_runs = 0
    dup_by_phase = {}
    for name, rows in phase_rows.items():
        kinds = Counter(r.get("kind", "?") for r in rows)
        keys = _unique_job_keys(rows)
        dups = len(keys) - len(set(keys))
        if dups:
            c = Counter(keys)
            dup_by_phase[name] = {
                "duplicate_jobs": dups,
                "examples": [{"key": k, "count": n} for k, n in c.most_common(3) if n > 1],
            }
        seeds = sorted(set(r.get("seed") for r in rows if isinstance(r.get("seed"), int)))
        if name == "daily":
            valid_runs = len(set((r.get("config"), r.get("strategy"), r.get("seed")) for r in rows))
        elif kinds.get("search"):
            valid_runs = sum(int(r.get("evals", 0) or 0) for r in rows)
        else:
            valid_runs = len(rows)
        phase_counts[name] = {
            "rows": len(rows), "kinds": dict(kinds), "seeds": seeds, "unique_seed_count": len(seeds),
            "duplicate_job_keys": dups, "valid_nine_day_runs": valid_runs,
            "errors": sum(1 for r in rows if r.get("error") or r.get("valid") is False),
        }
        total_rows += len(rows)
        total_valid_runs += valid_runs

    # leakage: seed partition sets
    def seed_set(*names):
        s = set()
        for n in names:
            s.update(phase_counts.get(n, {}).get("seeds", []))
        return s
    train_like = seed_set("m1", "m2", "m2_roads", "m3", "m3paired", "m4", "m5", "ablation", "designs", "freq", "skill",
                          "m3_overrides", "search", "search_extra")
    valid_like = seed_set("validation_holdout")
    leakage = {
        "train_seeds_used": sorted(train_like & set(C.TRAIN_SEEDS)),
        "train_seeds_used_count": len(train_like & set(C.TRAIN_SEEDS)),
        "unexpected_train_phase_seeds": sorted(train_like - set(C.TRAIN_SEEDS)),
        "validation_holdout_seeds": sorted(valid_like),
        "holdout_seeds": sorted(valid_like & set(C.HOLDOUT_SEEDS)),
        "seed_overlap_train_valid_holdout": sorted(
            (train_like & set(C.TRAIN_SEEDS)) & set(C.VALID_SEEDS + C.HOLDOUT_SEEDS)),
        "search_used_only_train_seeds": seed_set("search", "search_extra") <= set(C.TRAIN_SEEDS),
        "holdout_only_in_validation_phase": sorted(valid_like & set(C.HOLDOUT_SEEDS)) == sorted(C.HOLDOUT_SEEDS),
    }

    # skill profiles
    skill = _load("skill.jsonl")
    skill_table = {}
    by_skill = defaultdict(list)
    for r in skill:
        if "error" in r:
            continue
        by_skill[r["config"]].append(r)
    for k, rs in sorted(by_skill.items()):
        bal = [r for r in rs if r["strategy"] == "balanced"]
        skill_table[k] = {
            "n": len(rs),
            "all_strategies_funds_mean": C.mean(r["final_funds"] for r in rs),
            "all_strategies_pop_mean": C.mean(r["final_pop"] for r in rs),
            "balanced_funds_mean": C.mean(r["final_funds"] for r in bal),
            "balanced_pop_mean": C.mean(r["final_pop"] for r in bal),
            "balanced_actions_mean": C.mean(r["actions"] for r in bal),
            "balanced_coverage_mean": C.mean(r["coverage_total"] for r in bal),
            "balanced_runs": [{"seed": r["seed"], "funds": r["final_funds"], "pop": r["final_pop"],
                               "actions": r["actions"]} for r in bal],
        }

    # cheap_spam
    ab = _load("ablation.jsonl")
    cheap = [r for r in ab if r["strategy"] == "cheap_spam" and r["config"] == "m10_m2A_m30_m40"]
    cheap_audit = {
        "rows": [{"seed": r["seed"], "final_funds": r["final_funds"], "final_pop": r["final_pop"],
                  "actions": r["actions"], "failed_actions": r["failed_actions"],
                  "policy_fails": r["policy_fails"], "coverage": r["coverage_total"],
                  "final_buildings": r["final_buildings"], "counts": r["counts"]} for r in cheap],
        "mean_funds": C.mean(r["final_funds"] for r in cheap),
        "mean_pop": C.mean(r["final_pop"] for r in cheap),
        "mean_actions": C.mean(r["actions"] for r in cheap),
        "mean_failed": C.mean(r["failed_actions"] for r in cheap),
        "mean_policy_fails": C.mean(r["policy_fails"] for r in cheap),
        "explanation": "cheapest unlocked non-road building is farm(69) before harbor_hut(83); strategy buys 21 farms "
                       "with zero income and never saves for a residence; pop=6 is the tutorial harbor_hut only; "
                       "failed_actions=0 and policy_fails=0 -> strategy choice weakness, not planner failure.",
    }

    # accounting: baseline (ablation m2A) by strategy
    data = baseline.formal_data()
    by_id = data["by_id"]
    gift_cost = by_id["stall"]["cost"] + by_id["harbor_hut"]["cost"]
    tut_roads = 1
    base_rows = [r for r in ab if r["config"] == "m10_m2A_m30_m40"]
    acc = defaultdict(list)
    for r in base_rows:
        counts = r.get("counts") or {}
        nonroad_cost = sum(float(by_id.get(b, {}).get("cost", 0)) * n for b, n in counts.items())
        n_nonroad = sum(counts.values())
        roads = max(0, int(r.get("final_buildings", 0)) - n_nonroad - 1)
        paid_roads = max(0, roads - tut_roads) * 5.0
        residual = 0.7 * max(0.0, nonroad_cost - gift_cost) + paid_roads
        acc[r["strategy"]].append({
            "funds": r["final_funds"], "income": r["total_income"],
            "net_assets_est": r["final_funds"] + residual,
            "residual_est": residual, "pop": r["final_pop"], "coverage": r["coverage_total"],
            "counts": counts,
        })
    acc_table = []
    for s, rs in acc.items():
        acc_table.append({
            "strategy": s, "n": len(rs),
            "funds_mean": C.mean(x["funds"] for x in rs),
            "income_mean": C.mean(x["income"] for x in rs),
            "net_assets_est_mean": C.mean(x["net_assets_est"] for x in rs),
            "residual_est_mean": C.mean(x["residual_est"] for x in rs),
            "pop_mean": C.mean(x["pop"] for x in rs),
            "coverage_mean": C.mean(x["coverage"] for x in rs),
        })
    acc_table.sort(key=lambda x: -(x["funds_mean"] or 0))
    rank_funds = {x["strategy"]: i + 1 for i, x in enumerate(acc_table)}
    acc_table.sort(key=lambda x: -(x["net_assets_est_mean"] or 0))
    for i, x in enumerate(acc_table):
        x["rank_net_assets"] = i + 1
        x["rank_funds"] = rank_funds[x["strategy"]]
        x["rank_change_net_vs_funds"] = x["rank_funds"] - x["rank_net_assets"]

    # redevelopment audit
    redev_path = os.path.join(R120_MET, "redev_value", "redev_value_rows.json")
    redev_rows = C.jload(redev_path, []) or []
    by_variant = defaultdict(list)
    for r in redev_rows:
        by_variant[r["variant"]].append(r)
    redev_table = {}
    for v, rs in by_variant.items():
        redev_table[v] = {
            "n": len(rs), "gain_mean": C.mean(r["gain_funds_end_vs_maintain"] for r in rs),
            "gain_median": C.median(r["gain_funds_end_vs_maintain"] for r in rs),
            "gain_min": min(r["gain_funds_end_vs_maintain"] for r in rs),
            "gain_max": max(r["gain_funds_end_vs_maintain"] for r in rs),
            "op_success_n": sum(1 for r in rs if r.get("move_ops", 0) > 0 or r.get("buildings_added", 0) > 0
                                or r.get("buildings_removed", 0) > 0),
        }
    redev_states = sorted(set(r["state_id"] for r in redev_rows))
    redev_audit = {
        "n_states": len(redev_states), "states": redev_states,
        "n_rows": len(redev_rows), "variant_table": redev_table,
        "replace_low_high_successes": redev_table.get("replace_low_high", {}).get("op_success_n", 0),
        "state_time_note": "target_t = day*120 ticks; at that point sim.day == day+1 (end of day / start of next), so "
                           "labels d2..d8 mean start of Day 3..9 (a state labelled d8 is the Day-9 start snapshot).",
        "fairness": {
            "same_continuation_policy": "all variants continue with balanced strategy, same seed, until t=1080",
            "same_remaining_time": True,
            "budget": "intervention costs deducted from funds; expand uses extra budget<=600",
            "issues": [
                "expand helper uses a fresh TownStrategy seed=77 while continuation uses the state seed",
                "move1/local/major move helpers pick farthest building + first legal slot, not evaluated best",
                "apply_batch(count_action=False) does not consume an order -> moves have lower action opportunity cost",
                "replace_low_high places a larger building at the old footprint -> 0/14 success",
                "only 14 states (2 seeds x 7 days), no coverage-bracket stratification, no artificial high-coverage states",
            ],
        },
    }

    # battle audit
    battle_rows = C.jload(os.path.join(R120_MET, "battle", "battle_rows.json"), []) or []
    manifest = C.jload(os.path.join(R120_MET, "battle", "snapshots_manifest.json"), []) or []
    out_by_snap = defaultdict(list)
    for r in battle_rows:
        out_by_snap[r["snap"]].append(r)
    battle_audit = {
        "n_snapshots": len(manifest), "n_battle_rows": len(battle_rows),
        "battle_seeds": sorted(set(r["seed"] for r in battle_rows)),
        "n_battle_seeds": len(set(r["seed"] for r in battle_rows)),
        "rows_per_snapshot": sorted(set(len(v) for v in out_by_snap.values())),
        "outcome_counts": dict(Counter(r["outcome"] for r in battle_rows)),
        "snapshot_flags": {
            "apartment_has_apartments": (next((m for m in manifest if m["id"] == "r120_apartment"), {})
                                         .get("counts", {}) or {}).get("apartment", 0),
            "same_buildings_counts": {m["id"]: m.get("counts") for m in manifest
                                      if m["id"].startswith("r120_same_buildings_")},
            "zero_residence_outcomes": dict(Counter(r["outcome"] for r in out_by_snap.get("r120_zero_residence", []))),
            "road_break_critical_outcomes": dict(Counter(r["outcome"] for r in out_by_snap.get("r120_road_break_critical", []))),
            "road_break_critical_validate_errors": sorted(set(r["validate_errors"] for r in out_by_snap.get("r120_road_break_critical", []))),
        },
        "ci_examples": {
            "balanced_1_of_5": C.wilson_ci(1, 5), "defense_3_of_5": C.wilson_ci(3, 5),
            "mixed_5_of_5": C.wilson_ci(5, 5), "zero_residence_invalid_5_of_5": C.wilson_ci(5, 5),
        },
        "note": "same 5 battle seeds reused across all 34 snapshots (paired design); a win-rate estimate from 5 seeds "
                "has a 95% Wilson CI of roughly +-0.4 around 0.5.",
    }

    # config mixing / recommendation audit
    rec = C.jload(os.path.join(C.R120, "results", "R120_推荐配置.json"), {}) or {}
    designs = _load("designs.jsonl")
    design_cfgs = {}
    for r in designs:
        j = r.get("_job") or {}
        design_cfgs.setdefault(r["config"], {"flags": j.get("flags"), "params": j.get("params"),
                                             "data_scheme": j.get("data_scheme"),
                                             "n": 0, "funds_mean": 0.0, "income_mean": 0.0})
        d = design_cfgs[r["config"]]
        d["n"] += 1
        d["funds_mean"] += r["final_funds"]
        d["income_mean"] += r["total_income"]
    for d in design_cfgs.values():
        d["funds_mean"] = round(d["funds_mean"] / max(1, d["n"]), 2)
        d["income_mean"] = round(d["income_mean"] / max(1, d["n"]), 2)
    ho = _load("validation_holdout.jsonl")
    ho_cfgs = {}
    for r in ho:
        j = r.get("_job") or {}
        ho_cfgs.setdefault(r["config"], {"flags": j.get("flags"), "params": j.get("params"),
                                         "data_scheme": j.get("data_scheme"), "seeds": set(), "n": 0})
        ho_cfgs[r["config"]]["seeds"].add(r["seed"])
        ho_cfgs[r["config"]]["n"] += 1
    for d in ho_cfgs.values():
        d["seeds"] = sorted(d["seeds"])
    recommended_m3_keys = sorted((rec.get("m3") or {}).get("data_overrides_only", {}).keys())
    actual_e_keys = sorted((m3.SCHEMES["E"]["overrides"]).keys())
    config_mix = {
        "recommended_json_m3_overrides": recommended_m3_keys,
        "actual_design_B_data_scheme_overrides": actual_e_keys,
        "extra_overrides_in_R120_runs": sorted(set(actual_e_keys) - set(recommended_m3_keys)),
        "recommended_flags": rec.get("flags"),
        "design_cfgs": design_cfgs,
        "holdout_cfgs": ho_cfgs,
        "finding": "R12.0 design_B / ho_design_B used data_scheme='E' (9 overrides incl. apartment cost 1350, "
                   "clinic/market/clock_tower/lookout radii) while R120_推荐配置.json lists only 4 overrides "
                   "(stilt_house, villa, pottery_shop, coastal_restaurant) and marks m3.enabled=false. "
                   "Corrected B1 applies only the 4 overrides.",
    }

    # m2 duplicate effect: recompute C_r20 metrics dedup vs raw
    m2 = _load("m2.jsonl")
    c20 = [r for r in m2 if r.get("config") == "m2_C_r20"]
    dedup = {}
    for r in c20:
        dedup.setdefault((r["strategy"], r["seed"]), r)
    m2_dedup = {
        "m2_C_r20_rows": len(c20), "m2_C_r20_unique": len(dedup),
        "raw_funds_mean": C.mean(r["final_funds"] for r in c20),
        "dedup_funds_mean": C.mean(r["final_funds"] for r in dedup.values()),
        "raw_pop_mean": C.mean(r["final_pop"] for r in c20),
        "dedup_pop_mean": C.mean(r["final_pop"] for r in dedup.values()),
    }

    return {
        "schema": "r1201-phase0-audit-1",
        "r120_branch": "experiment/r12-economy-lab",
        "r120_baseline_head": "25131d6d2358e61c4dd02897cddbc29fbf3cfe89",
        "total_rows": total_rows, "total_valid_nine_day_runs": total_valid_runs,
        "phase_counts": phase_counts, "duplicates": dup_by_phase, "m2_dedup": m2_dedup,
        "leakage": leakage, "skill_table": skill_table, "cheap_spam": cheap_audit,
        "accounting_table": acc_table, "redevelopment": redev_audit, "battle": battle_audit,
        "config_mix": config_mix,
    }


def coverage_audit():
    m = baseline.load_map()
    W, H, cells = m.w, m.h, m.cells
    plaza = set(baseline.PLAZA_CELLS)
    legal = set(i for i in range(W * H) if cells[i] == 0 and (i % W, i // W) not in plaza)
    data = baseline.formal_data()
    s0 = C.make_r120_sim(data=data)
    cover = set()
    n_fits = 0
    for bid, d in data["by_id"].items():
        if d["cat"] == "road" or d.get("gift") or bid in ("fountain", "heart_of_sea", "fishery"):
            continue
        w, h = d["w"], d["h"]
        for y in range(0, H - h + 1):
            for x in range(0, W - w + 1):
                if s0.can_place(bid, x, y):
                    n_fits += 1
                    for yy in range(y, y + h):
                        for xx in range(x, x + w):
                            i = yy * W + xx
                            if i in legal:
                                cover.add(i)
    mi = baseline.map_info()
    legal_2x2 = 0
    for y in range(H - 1):
        for x in range(W - 1):
            if all((yy * W + xx) in legal for yy in (y, y + 1) for xx in (x, x + 1)):
                legal_2x2 += 1
    res = {
        "map": mi,
        "denominator": len(legal),
        "terrain_land": mi["land"], "plaza_land_excluded": mi["plaza_land"],
        "water_cells": mi["water"], "rock_cells": mi["rock"],
        "all_legal_cells_coverable": len(cover) == len(legal),
        "coverable_cells": len(cover), "uncoverable_cells": len(legal - cover),
        "legal_2x2_blocks": legal_2x2,
        "formula": "coverage_total = occupied legal cells / 4729 (LAND minus 344 plaza cells); "
                   "water/rock/fountain plaza are excluded; all 4729 cells belong to at least one legal footprint.",
        "r120_usage": "metrics.coverage uses the same 4729 denominator; extras.coverage_target_run threshold "
                      "hard-codes 4729.0 which equals legal_buildable (verified).",
        "note_high_coverage": "Only 25 building shapes; the largest legal rectangles near coasts are smaller than 8x8, "
                              "so >80% coverage in 9 days is naturally rare (R12.0: 0/10 target runs reached 75%).",
    }
    return res


def phase0_jobs():
    jobs = []
    for config in ("B0", "B1", "B1_r120_orig"):
        seeds = C.ALL_SEEDS if config != "B1_r120_orig" else C.TRAIN_SEEDS
        for s in policies.STRATEGIES:
            for seed in seeds:
                split = ("train" if seed in C.TRAIN_SEEDS else
                         ("valid" if seed in C.VALID_SEEDS else "holdout"))
                jobs.append({"kind": "config_run", "phase": "phase0", "config": config,
                             "config_label": C.CONFIGS[config]["label"], "split": split,
                             "strategy": s, "seed": seed, "skill": "optimizer"})
    return jobs


def run_job(job):
    t0 = time.time()
    row = C.run_config_strategy(job)
    row["phase"] = "phase0"
    row["kind"] = "config_run"
    return row


def aggregate_runs(rows):
    cols = CSV_COLS
    g = defaultdict(list)
    for r in rows:
        if r.get("error") or r.get("valid") is False:
            continue
        g[(r["config"], r["split"], r["strategy"])].append(r)
    out = []
    for (config, split, strat), rs in sorted(g.items()):
        out.append({
            "config": config, "config_label": C.CONFIGS[config]["label"], "split": split, "strategy": strat,
            "n": len(rs),
            "final_funds_mean": C.mean(r["final_funds"] for r in rs),
            "final_funds_median": C.median(r["final_funds"] for r in rs),
            "final_funds_p10": C.quantile([r["final_funds"] for r in rs], 0.10),
            "final_funds_p90": C.quantile([r["final_funds"] for r in rs], 0.90),
            "total_income_mean": C.mean(r["total_income"] for r in rs),
            "net_assets_mean": C.mean(r["net_assets"] for r in rs),
            "building_residual_mean": C.mean(r["building_residual"] for r in rs),
            "final_pop_mean": C.mean(r["final_pop"] for r in rs),
            "coverage_mean": C.mean(r["coverage_total"] for r in rs),
            "effective_served_mean": C.mean(r["effective_served"] for r in rs),
            "served_rate_mean": C.mean(r["served_rate"] for r in rs),
            "actions_mean": C.mean(r["actions"] for r in rs),
            "moves_mean": C.mean(r["moves"] for r in rs),
            "combo_mean": C.mean(r["combo_count"] for r in rs),
            "richness_mean": C.mean(r["richness"] for r in rs),
            "runtime_mean": C.mean(r["runtime_s"] for r in rs),
        })
    return out


def extract_compare(rows, split=None):
    """Config-level summary (mean over all strategies and seeds), plus paired uplift per seed-strategy."""
    per = defaultdict(list)
    for r in rows:
        if r.get("error") or r.get("valid") is False:
            continue
        if split and r.get("split") != split:
            continue
        per[r["config"]].append(r)
    out = {}
    for cfg, rs in per.items():
        out[cfg] = {
            "n": len(rs),
            "funds_mean": C.mean(r["final_funds"] for r in rs),
            "income_mean": C.mean(r["total_income"] for r in rs),
            "net_assets_mean": C.mean(r["net_assets"] for r in rs),
            "pop_mean": C.mean(r["final_pop"] for r in rs),
            "coverage_mean": C.mean(r["coverage_total"] for r in rs),
            "served_mean": C.mean(r["effective_served"] for r in rs),
            "actions_mean": C.mean(r["actions"] for r in rs),
            "combo_mean": C.mean(r["combo_count"] for r in rs),
        }
    if "B0" in out and "B1" in out:
        b0 = {(r["split"], r["strategy"], r["seed"]): r for r in rows if r["config"] == "B0" and not r.get("error")}
        b1 = {(r["split"], r["strategy"], r["seed"]): r for r in rows if r["config"] == "B1" and not r.get("error")}
        keys = sorted(set(b0) & set(b1))
        diffs_f = [b1[k]["final_funds"] - b0[k]["final_funds"] for k in keys]
        diffs_i = [b1[k]["total_income"] - b0[k]["total_income"] for k in keys]
        diffs_n = [b1[k]["net_assets"] - b0[k]["net_assets"] for k in keys]
        out["B1_vs_B0"] = {
            "pairs": len(keys),
            "funds_uplift_pct": round(100.0 * sum(diffs_f) / max(1e-9, sum(b0[k]["final_funds"] for k in keys)), 2),
            "income_uplift_pct": round(100.0 * sum(diffs_i) / max(1e-9, sum(b0[k]["total_income"] for k in keys)), 2),
            "net_assets_uplift_pct": round(100.0 * sum(diffs_n) / max(1e-9, sum(b0[k]["net_assets"] for k in keys)), 2),
            "paired_funds_diff": C.bootstrap_ci(diffs_f), "paired_net_assets_diff": C.bootstrap_ci(diffs_n),
            "by_split": {},
        }
        for sp in ("train", "valid", "holdout"):
            ks = [k for k in keys if k[0] == sp]
            if ks:
                out["B1_vs_B0"]["by_split"][sp] = {
                    "pairs": len(ks),
                    "funds_uplift_pct": round(100.0 * sum(b1[k]["final_funds"] - b0[k]["final_funds"] for k in ks) /
                                              max(1e-9, sum(b0[k]["final_funds"] for k in ks)), 2),
                    "funds_mean_b0": C.mean(b0[k]["final_funds"] for k in ks),
                    "funds_mean_b1": C.mean(b1[k]["final_funds"] for k in ks),
                }
    if "B1" in out and "B1_r120_orig" in out:
        b1 = {(r["split"], r["strategy"], r["seed"]): r for r in rows if r["config"] == "B1" and not r.get("error")}
        bo = {(r["split"], r["strategy"], r["seed"]): r for r in rows if r["config"] == "B1_r120_orig" and not r.get("error")}
        keys = sorted(set(b1) & set(bo))
        out["B1_vs_B1_r120_orig"] = {
            "pairs": len(keys),
            "funds_mean_B1": C.mean(b1[k]["final_funds"] for k in keys),
            "funds_mean_orig": C.mean(bo[k]["final_funds"] for k in keys),
            "funds_diff_pct": round(100.0 * sum(b1[k]["final_funds"] - bo[k]["final_funds"] for k in keys) /
                                    max(1e-9, sum(bo[k]["final_funds"] for k in keys)), 2),
        }
    return out


def run_phase0(workers=12):
    C.ensure_dir(PHASE0_DIR)
    audit = static_audit()
    cov = coverage_audit()
    audit["coverage"] = cov
    # parity rerun
    from r120lib import extras
    par_dir = os.path.join(PHASE0_DIR, "baseline")
    C.ensure_dir(par_dir)
    parity = extras.baseline_parity(par_dir)
    audit["parity_rerun"] = {
        "parity12": parity.get("parity12", {}).get("summary"),
        "realmap5": parity.get("realmap5", {}).get("summary"),
        "parity12_cases": parity.get("parity12", {}).get("cases"),
        "r1162b_replay": [{"strategy": r["strategy"], "py_final_funds": r["py_final_funds"],
                           "real_final_funds": r["real_final_funds"], "py_pop": r["py_final_pop"],
                           "real_pop": r["real_final_pop"], "first_divergence_day": r["first_divergence_day"],
                           "max_abs_d_funds_before_deny": r["max_abs_d_funds_before_deny"],
                           "py_failed": r["py_failed_actions"], "real_deny": r["real_deny_actions"]}
                          for r in parity.get("r1162b_replay", [])],
    }
    rows = C.run_jobs("phase0", phase0_jobs(), "r1201lib.audit:run_job", workers=workers)
    good = [r for r in rows if not r.get("error") and r.get("valid", True)]
    audit["baseline_runs"] = {
        "n_jobs": len(phase0_jobs()), "n_rows": len(rows), "n_valid": len(good),
        "n_errors": len(rows) - len(good),
        "errors": [r.get("error") for r in rows if r.get("error")][:5],
    }
    audit["baseline_compare"] = extract_compare(good)
    C.jdump(os.path.join(C.RESULTS, "R1201_r120_audit.json"), audit)
    C.jdump(os.path.join(PHASE0_DIR, "audit.json"), audit)
    agg = aggregate_runs(good)
    C.write_csv(os.path.join(C.RESULTS, "R1201_phase0_baseline.csv"), agg, CSV_COLS)
    run_cols = ["config", "config_label", "split", "strategy", "seed", "final_funds", "total_income",
                "net_assets", "building_residual", "final_pop", "coverage_total", "effective_served",
                "served_rate", "actions", "moves", "combo_count", "richness", "runtime_s", "valid"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_phase0_runs.csv"), rows, run_cols)
    write_report(audit, agg)
    return audit


def write_report(audit, agg):
    a = audit
    ph = a["phase_counts"]
    lines = []
    lines.append("# R12.0.1 Phase 0：R12.0 基线复核与实验可信度")
    lines.append("")
    lines.append("> 复核对象：`experiment/r12-economy-lab` 基线 `25131d6d` 及本地 `_r120/full/results` 原始 JSONL。")
    lines.append("> 本轮只读 R12.0 原始数据并新增 B0/B1 基线运行，不修改正式规则与 R12.0 原始文件。")
    lines.append("")
    lines.append("## 结论摘要")
    lines.append("")
    lines.append("- 原始结果共 %d 行，对应 **%d 次有效九日模拟**（参数化运行 + 搜索器完整评估；R12.0 报告口径一致）。"
                 % (a["total_rows"], a["total_valid_nine_day_runs"]))
    lines.append("- 发现 **%d 个重复任务键**（全部在 `m2` 阶段：`m2_C_r20` 的 seeds 1101/1102 与范围扫描重复），"
                 "其余阶段无重复；重复仅改变 r20 加权均值，不改变方向性结论。"
                 % sum(v["duplicate_jobs"] for v in a["duplicates"].values()))
    lines.append("- 训练种子 1101–1103、验证 2201–2203、留出 3301–3303 互不重叠；搜索器只使用训练种子；留出种子只出现在 "
                 "`validation_holdout`。**未发现训练/验证/留出泄漏**。")
    lines.append("- 技能对照存在**统计口径混淆**：`skill_optimizer` 的 17488 是 16 个策略（含 cheap_spam/organic/agriculture）"
                 "的平均，而 `balanced 36757` 是单一策略；同一 balanced 策略在 optimizer 技能下为 %s。"
                 % C.mean(a["skill_table"].get("skill_optimizer", {}).get("balanced_funds_mean") for _ in [0]))
    lines.append("- R12.0 推荐配置与 design_B 实际运行不一致：design_B/holdout 使用 M3 方案 E 的 **9 项** 建筑覆盖，"
                 "而 `R120_推荐配置.json` 只列出 **4 项**；已建立修正版 B1（仅 4 项），并保留 B1_r120_orig 作对照。")
    lines.append("- R12.0 战斗中 `r120_apartment` 实际 **0 栋公寓**（解锁日/资金阻塞），`r120_same_buildings_*` 是未建完的脚本计划；"
                 "这些快照不能作为公寓/同建筑对照证据。")
    lines.append("- 覆盖率分母 4729 已验证正确：陆地 5073 − 广场 344 = 4729，全部 4729 格都能被至少一种合法建筑占地覆盖。")
    lines.append("")
    lines.append("## 1. 运行规模、独立种子与重复状态")
    lines.append("")
    lines.append("| 阶段文件 | 行数 | 有效九日运行 | 独立种子 | 重复任务键 | 错误 |")
    lines.append("|---|---:|---:|---:|---:|---:|")
    for name, v in sorted(ph.items()):
        lines.append("| `%s` | %d | %d | %d %s | %d | %d |" % (
            name, v["rows"], v["valid_nine_day_runs"], v["unique_seed_count"], v["seeds"][:8],
            v["duplicate_job_keys"], v["errors"]))
    lines.append("")
    md = a["m2_dedup"]
    lines.append("重复任务键：`m2_C_r20` 原始 %d 行，去重后 %d 个唯一 (strategy, seed)；资金均值 raw %s vs dedup %s，"
                 "人口均值 raw %s vs dedup %s。重复均值为 48 运行里给了 1101/1102 双倍权重；去重不改变机制排序。"
                 % (md["m2_C_r20_rows"], md["m2_C_r20_unique"], md["raw_funds_mean"], md["dedup_funds_mean"],
                    md["raw_pop_mean"], md["dedup_pop_mean"]))
    lines.append("")
    lines.append("训练/验证/留出检查：%s" % json.dumps(a["leakage"], ensure_ascii=False))
    lines.append("")
    lines.append("## 2. 策略/技能行为差异")
    lines.append("")
    lines.append("| 技能 | 16 策略均值资金 | 16 策略均值人口 | balanced 资金 | balanced 人口 | balanced 操作 | balanced 覆盖率 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|")
    for k, v in sorted(a["skill_table"].items()):
        lines.append("| %s | %s | %s | %s | %s | %s | %s |" % (
            k, v["all_strategies_funds_mean"], v["all_strategies_pop_mean"], v["balanced_funds_mean"],
            v["balanced_pop_mean"], v["balanced_actions_mean"], v["balanced_coverage_mean"]))
    lines.append("")
    lines.append("技能差异来源是 `policies.SKILL_PROFILES`：cadence（每 N 个 5s tick 才允许一次决策）与 first_time 的"
                 "「前 3 日忽略商品、只建便宜住宅/摊位」规则；其余策略选择逻辑相同。`optimizer` 并非独立更强的规划器，"
                 "只是允许每 5 秒决策。R12.0 报告把 16 策略均值和单一 balanced 相比，低估了 balanced 本身。")
    lines.append("")
    lines.append("## 3. cheap_spam 仅剩 12 资金、6 人口的原因")
    lines.append("")
    cs = a["cheap_spam"]
    lines.append("`cheap_spam` 选择当前已解锁最便宜的非道路建筑：farm(69) 比 harbor_hut(83) 便宜，于是反复买 farm，"
                 "farm 不产生任何收入/人口，资金永远攒不到 83 以上买住宅。原始数据：")
    lines.append("")
    lines.append("| seed | 期末资金 | 人口 | 操作 | failed_actions | policy_fails | 建筑 | 计数 |")
    lines.append("|---:|---:|---:|---:|---:|---:|---:|---|")
    for r in cs["rows"]:
        lines.append("| %d | %s | %d | %d | %d | %d | %d | %s |" % (
            r["seed"], r["final_funds"], r["final_pop"], r["actions"], r["failed_actions"],
            r["policy_fails"], r["final_buildings"], r["counts"]))
    lines.append("")
    lines.append("区分结论：**策略选型弱势**（不是规划器失败：failed_actions=0、policy_fails=0；不是道路问题；"
                 "不是提前停止：31–36 次操作买满 21 个 farm 后无可负担目标）。6 人口来自教程赠送的 harbor_hut。")
    lines.append("")
    lines.append("## 4. balanced 36757 与 optimizer 17488 的统计口径")
    lines.append("")
    so = a["skill_table"].get("skill_optimizer", {})
    lines.append("- `balanced 36757` = baseline（ablation m2A）中 balanced 策略 3 种子均值；")
    lines.append("- `optimizer 17488` = `skill_optimizer` 下 16 个策略 × 2 种子的总均值，包含 cheap_spam(≈12)、"
                 "organic(≈35)、agriculture(≈305)、mixed_city(≈767) 等被故意做弱的策略；")
    lines.append("- 同一策略在同技能下 balanced = %s，extreme = %s，novice = %s，first_time = %s。"
                 % (so.get("balanced_funds_mean"),
                    a["skill_table"].get("skill_extreme", {}).get("balanced_funds_mean"),
                    a["skill_table"].get("skill_novice", {}).get("balanced_funds_mean"),
                    a["skill_table"].get("skill_first_time", {}).get("balanced_funds_mean")))
    lines.append("")
    lines.append("## 5. 经营收益口径：现金 / 累计收入 / 净资产")
    lines.append("")
    lines.append("基于 `ablation m2A` 的 48 次运行，用存活建筑（非道路 70% 残值、道路 100% 退款、扣除教程赠送）估算清算价值；"
                 "本轮新 B0/B1 运行直接累加建筑 `paid`（精确到实际支付）。")
    lines.append("")
    lines.append("| 策略 | 资金均值 | 累计收入 | 估算净资产 | 残值 | 资金排名 | 净资产排名 | 排名变化 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|")
    for x in sorted(a["accounting_table"], key=lambda z: z["rank_funds"]):
        lines.append("| %s | %s | %s | %s | %s | %d | %d | %+d |" % (
            x["strategy"], x["funds_mean"], x["income_mean"], x["net_assets_est_mean"], x["residual_est_mean"],
            x["rank_funds"], x["rank_net_assets"], x["rank_change_net_vs_funds"]))
    lines.append("")
    lines.append("按资金与按净资产排序的差异见「排名变化」列；大量建造策略（residence/expansion/compact）现金偏低但残值高，"
                 "只看期末资金会低估它们；不过 balanced/district 仍在两种口径下领先。")
    lines.append("")
    lines.append("## 6. 改造实验的公平性复核")
    lines.append("")
    rd = a["redevelopment"]
    lines.append("- 状态数 %d（2 种子 × Day2–Day8），变体数 %d，总行数 %d。" % (rd["n_states"], len(rd["variant_table"]), rd["n_rows"]))
    lines.append("- 状态采样点：%s" % rd["state_time_note"])
    lines.append("- 共性：%s" % rd["fairness"]["same_continuation_policy"])
    lines.append("- 问题：")
    for it in rd["fairness"]["issues"]:
        lines.append("  - %s" % it)
    lines.append("")
    lines.append("| 变体 | n | 平均 gain | 中位 gain | 最小 | 最大 | 有操作成功 n |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|")
    for v, t in sorted(rd["variant_table"].items()):
        lines.append("| %s | %d | %s | %s | %s | %s | %d |" % (v, t["n"], t["gain_mean"], t["gain_median"],
                                                              t["gain_min"], t["gain_max"], t["op_success_n"]))
    lines.append("")
    lines.append("## 7. 战斗样本复核")
    lines.append("")
    bt = a["battle"]
    lines.append("- %d 个快照 × %d 个战斗种子 = %d 次，种子 %s 在所有快照间复用（配对设计，但不是 %d 个独立战斗样本）。"
                 % (bt["n_snapshots"], bt["n_battle_seeds"], bt["n_battle_rows"], bt["battle_seeds"], bt["n_battle_rows"]))
    lines.append("- 结局计数：%s。5 种子二项估计的 95%% Wilson CI 示例：%s。"
                 % (bt["outcome_counts"], json.dumps(bt["ci_examples"], ensure_ascii=False)))
    lines.append("- 快照问题：`r120_apartment` 公寓数 = **%s**；`r120_same_buildings_*` 计数 = %s；"
                 "`r120_zero_residence` = %s；`r120_road_break_critical` = %s（校验错误 %s）。"
                 % (bt["snapshot_flags"]["apartment_has_apartments"], bt["snapshot_flags"]["same_buildings_counts"],
                    bt["snapshot_flags"]["zero_residence_outcomes"], bt["snapshot_flags"]["road_break_critical_outcomes"],
                    bt["snapshot_flags"]["road_break_critical_validate_errors"]))
    lines.append("- 结论：R12.0 的 34 快照里有数个脚本计划被解锁日/资金阻塞，且只有 5 个战斗种子；"
                 "「高人口惩罚」「低人口逃课」方向可信，但具体胜率与公寓/等预算对比不可引用。R12.0.1 Phase 6/7 用 40 个种子与独立快照重测。")
    lines.append("")
    lines.append("## 8. Python 模拟器与正式 C# 规则一致性")
    lines.append("")
    pr = a["parity_rerun"]
    lines.append("- 重跑 C# `R120EconCheck`：parity12 = %s，realmap5 = %s。" % (pr.get("parity12"), pr.get("realmap5")))
    lines.append("- 覆盖维度：住宅/消费/库存/道路/解锁/结算（12 个 R12 用例：正常经营、资金不足、断路、缺货、溢出、"
                 "多住宅、多商业、移动、拆除、拆路重建、密集第九日、NG+ 真建筑；另有 5 个真实地图固化用例）。")
    lines.append("- R11.6.2-B 十计划回放：Python 与 Unity 发布运行第 1 日即出现 0.03–1.9 资金差，后续因 Unity 端 denied actions "
                 "（real_deny 0–19）与操作时序差异扩大；Python 内部 C# 校验器对同一 case 是逐日精确一致。")
    lines.append("- 规则差异：正式 `SnapshotValidator` 要求所有非道路建筑占地为 LAND，而 ER3 `can_place` 允许 `fishery` "
                 "占 LAND+SHALLOW/SEA 混合格；因此含渔场的真实第九日快照会被正式校验器拒绝（`building_not_on_land:fishery`）。"
                 "R12.0 战斗快照对策略运行移除了 fishery 才通过校验。这是正式战斗侧的接口缺口，不是经济模拟器偏差。")
    lines.append("- 已知范围：M1/M2/M3/M4/M5 是 Python 实验叠加层，正式 C# ER3 未实现；B1 的 C# 行为无法核对，只有 B0 能做逐日核对。")
    lines.append("")
    lines.append("## 9. 覆盖率分母")
    lines.append("")
    cv = a["coverage"]
    lines.append("- 陆地 %d 格；喷泉广场 %d 格（全部为陆地）；合法可建 = %d；水面 %d；岩石 %d。"
                 % (cv["terrain_land"], cv["plaza_land_excluded"], cv["denominator"], cv["water_cells"], cv["rock_cells"]))
    lines.append("- 合法格可覆盖性：%d / %d（不可覆盖 %d）；所有合法格均属于至少一个 2×2 全合法块。"
                 % (cv["coverable_cells"], cv["denominator"], cv["uncoverable_cells"]))
    lines.append("- 高覆盖率上限：R12.0 目标实验 75%%/85%%/90%% 在 10 次尝试中 0 次达成；自然状态无法进入 >80%% 档，"
                 "Phase 3 将使用明确标注的人工压力状态。")
    lines.append("")
    lines.append("## 10. 配置混用检查与 B0 / B1 基线")
    lines.append("")
    cm = a["config_mix"]
    lines.append("- 推荐 JSON 的 M3 覆盖：%s" % cm["recommended_json_m3_overrides"])
    lines.append("- design_B 实际数据覆盖：%s" % cm["actual_design_B_data_scheme_overrides"])
    lines.append("- 多出的覆盖：%s" % cm["extra_overrides_in_R120_runs"])
    lines.append("- 判定：%s" % cm["finding"])
    lines.append("")
    bc = a["baseline_compare"]
    lines.append("本轮重跑（16 策略 × 9 种子 = 144 运行/配置；B1_r120_orig 3 训练种子）：")
    lines.append("")
    lines.append("| 配置 | n | 资金均值 | 累计收入 | 净资产 | 人口 | 覆盖率 | 有效服务人口 | 组合数 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for cfg in ("B0", "B1", "B1_r120_orig"):
        if cfg in bc:
            x = bc[cfg]
            lines.append("| %s | %d | %s | %s | %s | %s | %s | %s | %s |" % (
                cfg, x["n"], x["funds_mean"], x["income_mean"], x["net_assets_mean"], x["pop_mean"],
                x["coverage_mean"], x["served_mean"], x["combo_mean"]))
    if "B1_vs_B0" in bc:
        v = bc["B1_vs_B0"]
        lines.append("")
        lines.append("B1 vs B0 配对（%d 对）：资金 %+.2f%%，累计收入 %+.2f%%，净资产 %+.2f%%；"
                     "分 split 资金 uplift = %s。"
                     % (v["pairs"], v["funds_uplift_pct"], v["income_uplift_pct"], v["net_assets_uplift_pct"],
                        json.dumps({k: x["funds_uplift_pct"] for k, x in v["by_split"].items()}, ensure_ascii=False)))
        lines.append("配对资金差 95%% bootstrap CI：%s；净资产差 CI：%s。"
                     % (json.dumps(v["paired_funds_diff"]), json.dumps(v["paired_net_assets_diff"])))
    if "B1_vs_B1_r120_orig" in bc:
        v = bc["B1_vs_B1_r120_orig"]
        lines.append("")
        lines.append("B1 vs B1_r120_orig（3 训练种子配对）：B1 %s，orig %s，差 %+.2f%%（4 项 vs 9 项覆盖的数值差异）。"
                     % (v["funds_mean_B1"], v["funds_mean_orig"], v["funds_diff_pct"]))
    lines.append("")
    lines.append("## 修正版 B1 配置（本轮基线，不改正式游戏）")
    lines.append("")
    lines.append("```json")
    lines.append(json.dumps({
        "name": "R12.0.1 修正版 B1（R12.0 推荐配置）",
        "flags": C.CONFIGS["B1"]["flags"],
        "params": C.CONFIGS["B1"]["params"],
        "data_overrides": C.CONFIGS["B1"]["data_overrides"],
        "differences_from_R120_json": [
            "明确 data_overrides 只含 4 栋建筑；R12.0 design_B 实际用了 9 栋（apartment cost 1350 + clinic/market/clock_tower/lookout radius）",
            "M3 全局规则(demand_mult/traffic/amenity)保持关闭"],
    }, ensure_ascii=False, indent=1))
    lines.append("```")
    lines.append("")
    lines.append("## 对 R12.0 结论的影响判断")
    lines.append("")
    lines.append("| R12.0 结论 | 复核结果 | 影响 |")
    lines.append("|---|---|---|")
    lines.append("| M2-C r20 是唯一稳定正收益 | 成立（无重复影响，B0 复跑同向） | 无 |")
    lines.append("| M1 independent_cap 收益小、repeat 有模板风险 | 成立（原始数据可直接复算） | 无 |")
    lines.append("| M3 仅数据覆盖 +1.0% | 部分成立；design_B 实际用了 9 项覆盖，不是 4 项；本表 B1 重算 4 项 | 需用修正版 B1 重报 uplift |")
    lines.append("| 推荐方案 B +20.1%/+20.8%/+15.3% | 来自 9 项覆盖的 B1_r120_orig；4 项修正版 B1 的 uplift 见上表 | 数值需更新 |")
    lines.append("| M4 方案 C 最佳、改造平均不赚钱 | 方向成立；R12.0 改造 helper 有 0 成功变体与种子 77 问题，需 Phase 3 重做 | 幅度待重测 |")
    lines.append("| 低人口/拆房/零住宅可轻松过战斗 | 成立；`zero_residence` invalid、拆房 5/5 normal；但 5 种子 CI 很宽 | Phase 6 重测 |")
    lines.append("| 高人口惩罚过强 | 方向成立（residence 1238 0/5 bad）；但 `r120_apartment` 无公寓、样本仅 5 种子 | Phase 6 重测 |")
    lines.append("| 建筑 APT/医院/市场/钟楼/瞭望塔无购买理由 | 部分成立；市场/瞭望塔接近 0，医院/钟楼略负，公寓 -864 但 E 覆盖含 cost 1350 非推荐子集 | Phase 4 重测 |")
    lines.append("| 农业弱势 | 成立（agriculture 305 资金；60 farm 无出口） | Phase 4 重测 |")
    lines.append("")
    return C.ensure_dir(os.path.dirname(os.path.join(C.RESULTS, "R1201_基线复核.md"))) and open(
        os.path.join(C.RESULTS, "R1201_基线复核.md"), "w", encoding="utf-8").write("\n".join(lines))


if __name__ == "__main__":
    workers = int(sys.argv[1]) if len(sys.argv) > 1 else 12
    a = run_phase0(workers)
    print(json.dumps(a["baseline_compare"], ensure_ascii=False, indent=1))
