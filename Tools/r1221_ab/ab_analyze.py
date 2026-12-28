# -*- coding: utf-8 -*-
"""Analyze R12.2.1 A/B runs: verify control, write raw/CSV/summary/tests/anomalies/hashes/tables."""
import csv
import hashlib
import json
import math
import os
import statistics
import sys
import warnings
import zlib
from collections import Counter, defaultdict

import numpy as np
from scipy.stats import wilcoxon

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
for _p in (HERE, os.path.join(TOOLS, "r1221"), os.path.join(TOOLS, "r120"),
           os.path.join(TOOLS, "r1201"), os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import ab_run as R  # noqa: E402

OUT = R.OUT
RAW = R.RAW
SMOKE = R.SMOKE
BASE_RAW = os.path.join(ROOT, "docs", "r1221", "raw", "baseline_runs.json")
CATS = ["residence", "commerce", "production", "public", "scenery"]
PUBLIC_TYPES = ["well", "clinic", "market", "clock_tower", "lookout"]
DECOR_KNOWN = ["big_tree", "flowerbed", "bench", "lamp"]
PRIMARY = ["coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings",
           "road_share_occupied", "empty_components", "largest_empty_component",
           "dead_corner_cells", "actions"]
CORE_METRICS = [
    "coverage_total", "coverage_functional", "final_funds", "min_daily_funds", "total_income",
    "total_spend", "final_pop", "final_nonroad", "final_buildings", "actions", "strategy_actions",
    "failed_actions", "policy_fails", "zero_action_days", "min_daily_actions", "max_daily_actions",
    "mean_daily_actions", "richness", "road_cells", "road_blocks", "road_share_legal",
    "road_share_occupied", "road_cells_per_nonroad", "road_no_adjacent_blocks", "occupied", "empty",
    "empty_components", "largest_empty_component", "dead_corner_cells", "isolated_dead_corners",
    "residence_buildings", "commerce_buildings", "production_buildings", "public_buildings",
    "scenery_buildings", "residence_bldg_share", "commerce_bldg_share", "production_bldg_share",
    "public_bldg_share", "scenery_bldg_share", "residence_cell_share_legal", "commerce_cell_share_legal",
    "production_cell_share_legal", "public_cell_share_legal", "scenery_cell_share_legal",
    "residence_cell_share_occupied", "commerce_cell_share_occupied", "production_cell_share_occupied",
    "public_cell_share_occupied", "scenery_cell_share_occupied", "public_facilities", "decor_total",
    "rotated_placements", "cap_violations",
] + ["coverage_d%d" % d for d in range(1, 10)] + ["actions_d%d" % d for d in range(1, 10)]
SEED_CMP_METRICS = [
    "coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings", "road_cells",
    "road_share_legal", "road_share_occupied", "empty_components", "largest_empty_component",
    "dead_corner_cells", "actions", "policy_fails", "failed_actions", "zero_action_days",
    "residence_bldg_share", "commerce_bldg_share", "production_bldg_share",
]
TEST_METRICS = [m for m in CORE_METRICS if m not in ("cap_violations",) and not m.startswith("coverage_d")
                and not m.startswith("actions_d")]


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def mean(vals):
    return sum(vals) / float(len(vals)) if vals else 0.0


def stdev(vals):
    return statistics.stdev(vals) if len(vals) > 1 else 0.0


def stats_obj(vals):
    vals = [float(v) for v in vals if isinstance(v, (int, float))]
    if not vals:
        return {"n": 0, "mean": 0.0, "std": 0.0, "min": 0.0, "median": 0.0, "max": 0.0, "cv": 0.0}
    mu = mean(vals)
    sd = stdev(vals)
    return {"n": len(vals), "mean": round(mu, 5), "std": round(sd, 5),
            "min": round(min(vals), 5), "median": round(statistics.median(vals), 5),
            "max": round(max(vals), 5), "cv": round(sd / mu, 5) if mu else 0.0}


def write_csv(path, rows, cols=None):
    if not rows:
        with open(path, "w", encoding="utf-8-sig") as f:
            f.write("")
        return
    if cols is None:
        cols = []
        for r in rows:
            for k in r:
                if k not in cols and not isinstance(r[k], (dict, list)):
                    cols.append(k)
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: (json.dumps(r[k], ensure_ascii=False, separators=(",", ":"))
                            if isinstance(r.get(k), (dict, list)) else r.get(k, "")) for k in cols})


def close(a, b, tol=1e-6):
    if isinstance(a, bool) or isinstance(b, bool):
        return a == b
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        if math.isnan(float(a)) and math.isnan(float(b)):
            return True
        return abs(float(a) - float(b)) <= tol * max(1.0, abs(float(a)), abs(float(b)))
    return a == b


def diff_recursive(a, b, path="", out=None, max_items=20):
    if out is None:
        out = []
    if len(out) >= max_items:
        return out
    if isinstance(a, dict) and isinstance(b, dict):
        for k in sorted(set(a) | set(b)):
            if k in ("runtime_s",):
                continue
            if k not in a:
                out.append(path + "." + str(k) + " <missing ours>")
            elif k not in b:
                out.append(path + "." + str(k) + " <missing ref>")
            else:
                diff_recursive(a[k], b[k], path + "." + str(k), out, max_items)
            if len(out) >= max_items:
                break
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            out.append("%s.len %d!=%d" % (path, len(a), len(b)))
            return out
        for i, (x, y) in enumerate(zip(a, b)):
            diff_recursive(x, y, "%s[%d]" % (path, i), out, max_items)
            if len(out) >= max_items:
                break
    elif not close(a, b):
        out.append("%s %r!=%r" % (path, a, b))
    return out


def non_finite_fields(r):
    bad = []
    for k in ("coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings",
              "actions", "failed_actions", "road_cells", "empty_components",
              "largest_empty_component", "dead_corner_cells"):
        v = r.get(k)
        if not isinstance(v, (int, float)) or isinstance(v, bool) or not math.isfinite(float(v)):
            bad.append(k)
    return bad


def layout_issues(r):
    layout = r.get("layout") or []
    W, H = R.MAP.w, R.MAP.h
    issues = []
    uids = set()
    cells = {}
    overlaps = 0
    for row in layout:
        if not isinstance(row, list) or len(row) != 7:
            issues.append("bad_layout_row")
            continue
        uid, bid, x, y, w, h, state = row
        if uid in uids:
            issues.append("duplicate_uid=%s" % uid)
        uids.add(uid)
        if x < 0 or y < 0 or x + w > W or y + h > H:
            issues.append("out_of_bounds=%s" % uid)
            continue
        for yy in range(y, y + h):
            base = yy * W
            for xx in range(x, x + w):
                k = base + xx
                if k in cells:
                    overlaps += 1
                else:
                    cells[k] = uid
    if overlaps:
        issues.append("overlap_cells=%d" % overlaps)
    if len(layout) != r.get("final_buildings"):
        issues.append("layout_len=%s!=final_buildings=%s" % (len(layout), r.get("final_buildings")))
    if any(str(row[1]).endswith("__r90") for row in layout if isinstance(row, list) and len(row) == 7):
        issues.append("raw_r90_bid_in_layout")
    road_blocks = sum(1 for row in layout if isinstance(row, list) and len(row) == 7 and row[1] == "road")
    road_cells = sum(int(row[4]) * int(row[5]) for row in layout
                     if isinstance(row, list) and len(row) == 7 and row[1] == "road")
    if road_cells != r.get("road_cells"):
        issues.append("layout_road_cells=%s!=road_cells=%s" % (road_cells, r.get("road_cells")))
    active_nonroad = sum(1 for row in layout if isinstance(row, list) and len(row) == 7
                         and row[1] not in ("road", "fountain") and int(row[6]) == 1)
    if active_nonroad != r.get("final_nonroad"):
        issues.append("layout_nonroad=%s!=final_nonroad=%s" % (active_nonroad, r.get("final_nonroad")))
    h = hashlib.sha256(json.dumps(layout, ensure_ascii=False, separators=(",", ":")).encode("utf-8")).hexdigest()
    if h != r.get("layout_sha256"):
        issues.append("layout_sha256_mismatch")
    lc = r.get("layout_check")
    if lc and not lc.get("valid"):
        issues.append("runner_layout_check:" + ";".join(lc.get("errors") or []))
    return issues


def flatten_run(r, catmap):
    cov = r["coverage_detail"]
    am = r["arm_metrics"]
    counts = r.get("counts") or {}
    cat_counts = defaultdict(int)
    for bid, n in counts.items():
        cat_counts[catmap.get(bid, "unknown")] += int(n)
    nonroad = int(sum(counts.values()))
    occupied = int(cov["occupied"])
    legal = int(cov["legal_buildable"])
    road_cells = int(r.get("road_cells", cov["counts"].get("road", 0)))
    daily = r.get("daily") or []
    daily_actions = r.get("daily_actions") or [d.get("actions", 0) for d in daily]
    tut = int(r.get("tutorial_actions", 3))
    strat_daily = [int(a) - (tut if i == 0 else 0) for i, a in enumerate(daily_actions)]
    limit = int(r.get("daily_action_limit", 24))
    cap_days = [i + 1 for i, a in enumerate(strat_daily) if a > limit]
    zero_days = int(sum(1 for a in daily_actions if int(a) == 0))
    issues = layout_issues(r)
    layout_valid = not issues
    coverage_total = float(r["coverage_total"])
    saturation = bool(zero_days > 0 and int(r.get("policy_fails", 0)) > 0
                      and int(r.get("failed_actions", 0)) == 0 and layout_valid
                      and coverage_total >= 0.80 and int(cov["empty"]) <= 800)
    out = {
        "kind": r.get("kind"), "group": r.get("group"), "arm_id": r.get("arm_id"),
        "strategy": r.get("strategy"), "seed": int(r["seed"]), "split": r.get("split"),
        "overrides_json": json.dumps(r.get("overrides") or {}, ensure_ascii=False, sort_keys=True),
        "skeleton_blocks": int(r.get("skeleton_blocks", 0)),
        "error": r.get("error", ""),
        "final_funds": round(float(r["final_funds"]), 4),
        "min_daily_funds": round(min((float(d["funds"]) for d in daily), default=0.0), 4),
        "total_income": round(float(r.get("total_income", 0.0)), 4),
        "total_spend": round(float(r.get("total_spend", 0.0)), 4),
        "final_pop": int(r["final_pop"]),
        "final_buildings": int(r["final_buildings"]),
        "final_nonroad": int(r["final_nonroad"]),
        "final_area": int(r.get("final_area", 0)),
        "actions": int(r["actions"]),
        "strategy_actions": int(r["actions"]) - tut,
        "tutorial_actions": tut,
        "failed_actions": int(r.get("failed_actions", 0)),
        "policy_fails": int(r.get("policy_fails", 0)),
        "zero_action_days": zero_days,
        "saturation_zero_action": saturation,
        "min_daily_actions": int(min(daily_actions)) if daily_actions else 0,
        "max_daily_actions": int(max(daily_actions)) if daily_actions else 0,
        "mean_daily_actions": round(mean([float(a) for a in daily_actions]), 4),
        "daily_action_limit": limit,
        "cap_violations": len(cap_days),
        "cap_violation_days": ";".join(str(x) for x in cap_days),
        "richness": int(r.get("richness", 0)),
        "served_rate": float(r.get("served_rate", 0.0)),
        "moves": int(r.get("moves", 0)),
        "coverage_total": round(coverage_total, 5),
        "coverage_functional": round(float(cov.get("coverage_functional", 0.0)), 5),
        "coverage_occ": float(r.get("coverage_occ", 0.0)),
        "occupied": occupied, "empty": int(cov["empty"]), "functional": int(cov.get("functional", 0)),
        "legal_buildable": legal,
        "empty_components": int(cov["empty_components"]),
        "largest_empty_component": int(cov["largest_empty_component"]),
        "dead_corner_cells": int(cov["dead_corner_cells"]),
        "isolated_dead_corners": int(cov.get("isolated_dead_corners", 0)),
        "road_cells": road_cells,
        "road_blocks": road_cells // 4,
        "road_share_legal": round(float(cov["coverage_by_cat"].get("road", 0.0)), 5),
        "road_share_occupied": round(road_cells / float(occupied or 1), 5),
        "road_cells_per_nonroad": float(am["road"]["road_cells_per_nonroad_building"]),
        "road_no_adjacent_blocks": int(am["road"]["road_blocks_no_adjacent_building"]),
        "layout_sha256": r.get("layout_sha256"),
        "layout_valid": layout_valid,
        "layout_issues": ";".join(issues),
        "rotated_placements": int(r.get("rotated_placements", 0)),
        "skeleton_ok": int(r.get("skeleton_blocks", -1)) == (450 if r.get("arm_id") == "B1_skeleton_450" else 300),
        "public_facilities": int(sum(am["public"].get(k, {}).get("facilities", 0) for k in PUBLIC_TYPES)),
        "decor_total": int(am["decor"].get("total", 0)),
    }
    for c in CATS:
        out[c + "_buildings"] = int(cat_counts.get(c, 0))
        out[c + "_bldg_share"] = round(cat_counts.get(c, 0) / float(nonroad or 1), 5)
        out[c + "_cells"] = int(cov["counts"].get(c, 0))
        out[c + "_cell_share_legal"] = round(float(cov["coverage_by_cat"].get(c, 0.0)), 5)
        out[c + "_cell_share_occupied"] = round(int(cov["counts"].get(c, 0)) / float(occupied or 1), 5)
    for k in PUBLIC_TYPES:
        out["pub_" + k] = int(am["public"].get(k, {}).get("facilities", 0))
    for k in DECOR_KNOWN:
        out["decor_" + k] = int(counts.get(k, 0))
    out["bldg_nonroad_from_counts"] = nonroad
    if nonroad != int(r["final_nonroad"]):
        out["layout_issues"] = (out["layout_issues"] + ";counts_nonroad=%s!=final_nonroad=%s" % (
            nonroad, r["final_nonroad"])).strip(";")
        out["layout_valid"] = False
    for i in range(9):
        d = daily[i] if i < len(daily) else {}
        out["coverage_d%d" % (i + 1)] = round(float(d.get("coverage_total", 0.0)), 5) if d else None
        out["actions_d%d" % (i + 1)] = int(d.get("actions", 0)) if d else None
    return out


def flatten_daily(r, catmap):
    cov = r["coverage_detail"]
    daily = r.get("daily") or []
    tut = int(r.get("tutorial_actions", 3))
    limit = int(r.get("daily_action_limit", 24))
    out = []
    for i, d in enumerate(daily):
        counts = d.get("counts") or {}
        cat_counts = defaultdict(int)
        for bid, n in counts.items():
            cat_counts[catmap.get(bid, "unknown")] += int(n)
        nonroad = int(sum(counts.values()))
        actions = int(d.get("actions", 0))
        strat = actions - (tut if i == 0 else 0)
        occupied = int(d.get("occupied", 0) or 0)
        cat_cells = d.get("category_cells") or {}
        row = {
            "group": r.get("group"), "arm_id": r.get("arm_id"), "strategy": r.get("strategy"),
            "seed": int(r["seed"]), "split": r.get("split"), "day": int(d.get("day", i + 1)),
            "funds": round(float(d.get("funds", 0.0)), 4),
            "gross_income": round(float(d.get("gross_income", 0.0)), 4),
            "spend": round(float(d.get("spend", 0.0)), 4),
            "net_cash": round(float(d.get("net_cash", 0.0)), 4),
            "pop": int(d.get("pop", 0)), "actions": actions,
            "strategy_actions": strat, "action_limit": limit,
            "cap_exceeded": int(strat > limit), "zero_action": int(actions == 0),
            "building_count": int(d.get("building_count", 0)), "nonroad": nonroad,
            "coverage_total": round(float(d.get("coverage_total", 0.0)), 5),
            "occupied": occupied, "empty": int(d.get("empty", 0)),
            "empty_components": int(d.get("empty_components", 0)),
            "largest_empty_component": int(d.get("largest_empty_component", 0)),
            "dead_corner_cells": int(d.get("dead_corner_cells", 0)),
            "road_cells": int(cat_cells.get("road", 0)),
            "road_share_legal": round(int(cat_cells.get("road", 0)) / float(
                cov.get("legal_buildable", 4729) or 4729), 5),
            "road_share_occupied": round(int(cat_cells.get("road", 0)) / float(occupied or 1), 5),
            "run_failed_actions": int(r.get("failed_actions", 0)),
            "run_policy_fails": int(r.get("policy_fails", 0)),
        }
        for c in CATS:
            row[c + "_cells"] = int(cat_cells.get(c, 0))
            row[c + "_bldg"] = int(cat_counts.get(c, 0))
            row[c + "_bldg_share"] = round(cat_counts.get(c, 0) / float(nonroad or 1), 5)
            row[c + "_cell_share_occupied"] = round(int(cat_cells.get(c, 0)) / float(occupied or 1), 5)
        for k in PUBLIC_TYPES:
            row["pub_" + k] = int(counts.get(k, 0))
        for k in DECOR_KNOWN:
            row["decor_" + k] = int(counts.get(k, 0))
        out.append(row)
    return out


def paired_test(arm_vals, comp_vals, key, key_base=20261228):
    a = np.asarray(arm_vals, dtype=float)
    c = np.asarray(comp_vals, dtype=float)
    d = a - c
    n = len(d)
    if n == 0:
        return None
    mu = float(d.mean())
    sd = float(d.std(ddof=1)) if n > 1 else 0.0
    med = float(np.median(d))
    comp_mu = float(c.mean()) if n else 0.0
    arm_mu = float(a.mean()) if n else 0.0
    identical = bool(np.allclose(d, 0.0))
    dz = 0.0 if identical else (round(mu / sd, 5) if sd > 1e-12 else None)
    if identical:
        lo = hi = 0.0
        p = 1.0
        stat = 0.0
    else:
        rng = np.random.default_rng(key_base ^ zlib.crc32(key.encode("utf-8")))
        idx = rng.integers(0, n, size=(10000, n))
        means = d[idx].mean(axis=1)
        lo, hi = np.percentile(means, [2.5, 97.5])
        lo, hi = float(lo), float(hi)
        try:
            with warnings.catch_warnings():
                warnings.simplefilter("ignore")
                res = wilcoxon(d, zero_method="wilcox", alternative="two-sided")
            stat, p = float(res.statistic), float(res.pvalue)
        except Exception:
            stat, p = None, 1.0
    return {
        "n": n, "arm_mean": round(arm_mu, 5), "comparator_mean": round(comp_mu, 5),
        "delta_mean": round(mu, 5), "delta_median": round(med, 5),
        "delta_pct": round(mu / comp_mu * 100.0, 3) if abs(comp_mu) > 1e-12 else "",
        "delta_std": round(sd, 5), "cohens_dz": dz,
        "bootstrap_ci_lo": round(lo, 5), "bootstrap_ci_hi": round(hi, 5),
        "ci_excludes_zero": bool(lo > 0 or hi < 0),
        "wilcoxon_stat": round(stat, 4) if stat is not None else "",
        "p_value": round(p, 12) if p == p else 1.0,
        "identical_all": identical,
    }


def bh_adjust(pvals):
    m = len(pvals)
    if m == 0:
        return []
    order = sorted(range(m), key=lambda i: pvals[i])
    q = [1.0] * m
    prev = 1.0
    for rank in range(m - 1, -1, -1):
        idx = order[rank]
        val = min(prev, pvals[idx] * m / float(rank + 1))
        q[idx] = val
        prev = val
    return q


def main():
    R.verify_frozen()
    control = load(os.path.join(RAW, "control_runs.json"))
    a_rows = load(os.path.join(RAW, "a_runs.json")) if os.path.exists(os.path.join(RAW, "a_runs.json")) else []
    b_rows = load(os.path.join(RAW, "b_runs.json")) if os.path.exists(os.path.join(RAW, "b_runs.json")) else []
    cfg, groups = R.load_arms()
    arm_order = ["baseline_balanced"]
    arm_group = {"baseline_balanced": "baseline"}
    arm_ov = {"baseline_balanced": {}}
    for gid in ("A", "B"):
        for arm in groups[gid]["arms"]:
            arm_order.append(arm["id"])
            arm_group[arm["id"]] = gid
            arm_ov[arm["id"]] = arm["overrides"]
    expected = [("baseline_balanced", sd) for sd, _sp in R.load_primary_seeds()]
    for gid in ("A", "B"):
        for arm in groups[gid]["arms"]:
            for sd, _sp in R.load_primary_seeds():
                expected.append((arm["id"], sd))
    all_rows = control + a_rows + b_rows
    raw_errors = [r for r in all_rows if r.get("error")]
    valid_rows = [r for r in all_rows if not r.get("error")]
    # sort deterministically
    split_order = {"train": 0, "valid": 1, "holdout": 2, "smoke": 3}
    valid_rows.sort(key=lambda r: (arm_order.index(r["arm_id"]) if r.get("arm_id") in arm_order else 999,
                                   split_order.get(r.get("split"), 9), int(r["seed"])))

    # control verification against frozen R12.2.1 baseline
    base_rows = {int(r["seed"]): r for r in load(BASE_RAW)
                 if r.get("strategy") == "balanced" and not r.get("error")}
    ctrl_diffs = []
    for r in control:
        if r.get("error"):
            ctrl_diffs.append("seed=%s error=%s" % (r.get("seed"), r.get("error")))
            continue
        ref = base_rows.get(int(r["seed"]))
        if ref is None:
            ctrl_diffs.append("seed=%s missing_ref" % r.get("seed"))
            continue
        for k in ("coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings",
                  "actions", "failed_actions", "policy_fails", "road_cells", "counts", "richness",
                  "total_income", "total_spend", "moves", "first_build_day", "layout",
                  "layout_sha256", "daily", "coverage_detail", "arm_metrics"):
            d = diff_recursive(r.get(k), ref.get(k), k, max_items=5)
            if d:
                ctrl_diffs.append("seed=%s %s" % (r["seed"], "; ".join(d[:3])))
                break
    control_verification = {
        "schema": "r1221-ab-control-verification-1",
        "control_runs": len(control), "baseline_ref_runs": len(base_rows),
        "mismatch_count": len(ctrl_diffs), "mismatches": ctrl_diffs[:20],
        "fields_checked": ["coverage_total", "final_funds", "final_pop", "final_nonroad",
                           "final_buildings", "actions", "failed_actions", "policy_fails",
                           "road_cells", "counts", "richness", "total_income", "total_spend",
                           "moves", "first_build_day", "layout", "layout_sha256", "daily",
                           "coverage_detail", "arm_metrics"],
        "note": "Full recursive compare with 1e-6 tolerance; runtime_s excluded.",
    }
    with open(os.path.join(OUT, "control_verification.json"), "w", encoding="utf-8") as f:
        json.dump(control_verification, f, ensure_ascii=False, indent=1)

    # smoke check summary
    smoke_chk_path = os.path.join(SMOKE, "smoke_check.csv")
    smoke_rows = []
    if os.path.exists(smoke_chk_path):
        with open(smoke_chk_path, encoding="utf-8-sig") as f:
            smoke_rows = list(csv.DictReader(f))
    smoke_hard = [r for r in smoke_rows if str(r.get("hard_fail")).lower() == "true"]

    # combined raw
    with open(os.path.join(OUT, "AB_raw_runs.json"), "w", encoding="utf-8") as f:
        json.dump(all_rows, f, ensure_ascii=False, separators=(",", ":"), default=str)

    catmap = {bid: d.get("cat") for bid, d in R.FORMAL_BY_ID.items()}
    flat = [flatten_run(r, catmap) for r in valid_rows]
    by_key = {(f["arm_id"], f["seed"]): f for f in flat}
    daily_rows = []
    for r in valid_rows:
        daily_rows.extend(flatten_daily(r, catmap))

    # layout identity maps
    base_hash = {int(r["seed"]): r.get("layout_sha256") for r in control if not r.get("error")}
    a1_hash = {int(r["seed"]): r.get("layout_sha256") for r in a_rows
               if r.get("arm_id") == "A1_interval_1.0" and not r.get("error")}
    hash_counts = Counter((f["arm_id"], f["layout_sha256"]) for f in flat)
    dup_in_arm = {k: v for k, v in hash_counts.items() if v > 1}
    for f in flat:
        f["duplicate_in_arm"] = (f["arm_id"], f["layout_sha256"]) in dup_in_arm
        f["same_as_baseline_same_seed"] = (f["arm_id"] != "baseline_balanced"
                                           and f["layout_sha256"] == base_hash.get(f["seed"]))
        f["same_as_a1_interval_1_0_same_seed"] = (f["arm_id"] in ("A2_cap_24", "A2_cap_48", "A2_cap_96")
                                                  and f["layout_sha256"] == a1_hash.get(f["seed"]))

    # flat runs csv
    write_csv(os.path.join(OUT, "AB_runs.csv"), flat)

    # daily csv
    write_csv(os.path.join(OUT, "AB_daily.csv"), daily_rows)

    # layout hashes csv
    lh_rows = []
    for f in flat:
        lh_rows.append({
            "group": f["group"], "arm_id": f["arm_id"], "seed": f["seed"], "split": f["split"],
            "strategy": f["strategy"], "overrides": f["overrides_json"],
            "skeleton_blocks": f["skeleton_blocks"], "layout_sha256": f["layout_sha256"],
            "layout_valid": f["layout_valid"], "layout_issues": f["layout_issues"],
            "buildings_total": f["final_buildings"], "nonroad_active": f["final_nonroad"],
            "road_blocks": f["road_blocks"], "road_cells": f["road_cells"],
            "coverage_total": f["coverage_total"], "final_funds": f["final_funds"],
            "final_pop": f["final_pop"], "actions": f["actions"],
            "rotated_placements": f["rotated_placements"],
            "duplicate_in_arm": f["duplicate_in_arm"],
            "same_as_baseline_same_seed": f["same_as_baseline_same_seed"],
            "same_as_a1_interval_1_0_same_seed": f["same_as_a1_interval_1_0_same_seed"],
        })
    write_csv(os.path.join(OUT, "AB_layout_hashes.csv"), lh_rows)

    # summary csv
    sum_rows = []
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        for sp in ("all", "train", "valid", "holdout"):
            sub = sr if sp == "all" else [f for f in sr if f["split"] == sp]
            for m in CORE_METRICS:
                st = stats_obj([f[m] for f in sub if isinstance(f.get(m), (int, float))])
                sum_rows.append({"arm_id": aid, "group": arm_group[aid], "split": sp, "n": len(sub),
                                 "metric": m, **st})
    write_csv(os.path.join(OUT, "AB_summary.csv"), sum_rows)

    # seed comparison csv (wide)
    cmp_rows = []
    for aid in arm_order:
        if aid == "baseline_balanced":
            continue
        comps = ["baseline_balanced"]
        if aid.startswith("A2_"):
            comps.append("A1_interval_1.0")
        for comp in comps:
            role = "primary"
            if aid.startswith("A2_") and comp == "baseline_balanced":
                role = "secondary_reference"
            for sd, sp in R.load_primary_seeds():
                a = by_key.get((aid, int(sd)))
                c = by_key.get((comp, int(sd)))
                if not a or not c:
                    continue
                row = {"group": arm_group[aid], "arm_id": aid, "seed": sd, "split": sp,
                       "comparator": comp, "comparison_role": role,
                       "overrides": json.dumps(arm_ov[aid], ensure_ascii=False, sort_keys=True)}
                for m in SEED_CMP_METRICS:
                    av = a.get(m)
                    cv = c.get(m)
                    row["arm_" + m] = av
                    row["comp_" + m] = cv
                    row["delta_" + m] = (round(av - cv, 5)
                                         if isinstance(av, (int, float)) and isinstance(cv, (int, float))
                                         and not isinstance(av, bool) and not isinstance(cv, bool) else "")
                cmp_rows.append(row)
    write_csv(os.path.join(OUT, "AB_seed_comparison.csv"), cmp_rows)

    # statistical tests
    test_rows = []
    comparisons = [("baseline_balanced", [a for a in arm_order if a != "baseline_balanced"])]
    comparisons.append(("A1_interval_1.0", ["A2_cap_24", "A2_cap_48", "A2_cap_96"]))
    for comp, arms in comparisons:
        for aid in arms:
            for sd_split in ("all", "train", "valid", "holdout"):
                seeds = [(sd, sp) for sd, sp in R.load_primary_seeds()
                         if sd_split == "all" or sp == sd_split]
                role = "primary"
                if comp == "baseline_balanced" and aid.startswith("A2_"):
                    role = "secondary_reference"
                for m in TEST_METRICS:
                    av = [by_key[(aid, int(sd))].get(m) for sd, _ in seeds if (aid, int(sd)) in by_key]
                    cv = [by_key[(comp, int(sd))].get(m) for sd, _ in seeds if (comp, int(sd)) in by_key]
                    av = [v for v in av if isinstance(v, (int, float)) and not isinstance(v, bool)]
                    cv = [v for v in cv if isinstance(v, (int, float)) and not isinstance(v, bool)]
                    if len(av) != len(cv) or not av:
                        continue
                    res = paired_test(av, cv, "|".join((aid, comp, m, sd_split)))
                    if res is None:
                        continue
                    is_primary_metric = m in PRIMARY
                    test_rows.append({
                        "arm_id": aid, "group": arm_group[aid], "comparator": comp,
                        "comparison_role": role, "split": sd_split, "metric": m,
                        "metric_tier": "primary" if is_primary_metric else "exploratory",
                        **res,
                    })
    # BH per (comparator, split) across primary-tier tests
    fam = defaultdict(list)
    for i, row in enumerate(test_rows):
        if row["metric_tier"] == "primary":
            fam[(row["comparator"], row["split"])].append(i)
    qmap = {}
    for k, idxs in fam.items():
        qs = bh_adjust([test_rows[i]["p_value"] for i in idxs])
        for i, q in zip(idxs, qs):
            qmap[i] = q
    for i, row in enumerate(test_rows):
        q = qmap.get(i)
        row["q_bh"] = round(q, 12) if q is not None else ""
        row["fdr_q_lt_0.05"] = bool(q is not None and q < 0.05)
        row["wilcox_p_lt_0.05"] = bool(row["p_value"] < 0.05)
    write_csv(os.path.join(OUT, "AB_statistical_tests.csv"), test_rows)

    # anomalies
    anomalies = []
    expected_keys = set(expected)
    got_keys = set((f["arm_id"], f["seed"]) for f in flat)
    for aid, sd in sorted(expected_keys - got_keys):
        anomalies.append({"group": arm_group.get(aid, ""), "arm_id": aid, "seed": sd, "split": "",
                          "category": "hard", "reason": "missing_expected_run", "metric": "", "value": "",
                          "threshold": "", "details": ""})
    for r in raw_errors:
        anomalies.append({"group": r.get("group", ""), "arm_id": r.get("arm_id", ""), "seed": r.get("seed", ""),
                          "split": r.get("split", ""), "category": "hard", "reason": "run_error",
                          "metric": "", "value": "", "threshold": "", "details": str(r.get("error"))[:300]})
    for f in flat:
        aid, sd, sp = f["arm_id"], f["seed"], f["split"]
        hard = []
        if f["error"]:
            hard.append(("run_error", "", "", f["error"][:200]))
        if f.get("actions_d1") is not None and any(f.get("actions_d%d" % d) is None for d in range(1, 10)):
            hard.append(("missing_daily_rows", "", "9", ""))
        if f["failed_actions"] > 0:
            hard.append(("failed_actions", f["failed_actions"], "0", ""))
        if f["zero_action_days"] > 0 and not f["saturation_zero_action"]:
            hard.append(("zero_action_day", f["zero_action_days"], "0", "policy_fails=%s failed_actions=%s cov=%s empty=%s" % (
                f["policy_fails"], f["failed_actions"], f["coverage_total"], f["empty"])))
        if f["final_funds"] < 1000:
            hard.append(("funds_exhausted_final", f["final_funds"], 1000, ""))
        if f["min_daily_funds"] < 0:
            hard.append(("negative_funds", f["min_daily_funds"], 0, ""))
        if f["cap_violations"] > 0:
            hard.append(("cap_violation", f["cap_violations"], 0, "days=" + f["cap_violation_days"]))
        if not f["skeleton_ok"]:
            hard.append(("skeleton_mismatch", f["skeleton_blocks"], "expected 450/300", ""))
        if not f["layout_valid"]:
            hard.append(("layout_invalid", f["layout_issues"], "valid", ""))
        nf = non_finite_fields(f)
        if nf:
            hard.append(("non_finite", ";".join(nf), "finite", ""))
        if f["duplicate_in_arm"]:
            hard.append(("duplicate_layout_in_arm", f["layout_sha256"][:16], "unique", ""))
        if aid == "baseline_balanced" and ctrl_diffs:
            hard.append(("control_mismatch", len(ctrl_diffs), 0, "; ".join(ctrl_diffs[:2])))
        for reason, val, thr, det in hard:
            anomalies.append({"group": f["group"], "arm_id": aid, "seed": sd, "split": sp,
                              "category": "hard", "reason": reason, "metric": "", "value": val,
                              "threshold": thr, "details": det})
        if f["zero_action_days"] > 0 and f["saturation_zero_action"]:
            anomalies.append({"group": f["group"], "arm_id": aid, "seed": sd, "split": sp,
                              "category": "observation", "reason": "zero_action_day_saturation",
                              "metric": "zero_action_days", "value": f["zero_action_days"],
                              "threshold": "", "details": "cov=%.4f empty=%s policy_fails=%s" % (
                                  f["coverage_total"], f["empty"], f["policy_fails"])})
        if f["policy_fails"] > 0:
            anomalies.append({"group": f["group"], "arm_id": aid, "seed": sd, "split": sp,
                              "category": "observation", "reason": "policy_fails_gt_0",
                              "metric": "policy_fails", "value": f["policy_fails"], "threshold": 0,
                              "details": "failed_actions=%s" % f["failed_actions"]})
        if f["same_as_baseline_same_seed"]:
            anomalies.append({"group": f["group"], "arm_id": aid, "seed": sd, "split": sp,
                              "category": "observation", "reason": "identical_layout_to_baseline",
                              "metric": "layout_sha256", "value": f["layout_sha256"][:16], "threshold": "",
                              "details": ""})
        if f["same_as_a1_interval_1_0_same_seed"]:
            anomalies.append({"group": f["group"], "arm_id": aid, "seed": sd, "split": sp,
                              "category": "observation", "reason": "identical_layout_to_A1_interval_1.0",
                              "metric": "layout_sha256", "value": f["layout_sha256"][:16], "threshold": "",
                              "details": ""})
    # IQR outliers per arm
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        if len(sr) < 4:
            continue
        for m in PRIMARY:
            vals = np.asarray([f[m] for f in sr if isinstance(f.get(m), (int, float))], dtype=float)
            if len(vals) < 4:
                continue
            q1, q3 = np.percentile(vals, [25, 75])
            iqr = q3 - q1
            lo, hi = q1 - 1.5 * iqr, q3 + 1.5 * iqr
            for f in sr:
                v = f.get(m)
                if isinstance(v, (int, float)) and (v < lo or v > hi):
                    anomalies.append({"group": f["group"], "arm_id": aid, "seed": f["seed"],
                                      "split": f["split"], "category": "statistical_outlier",
                                      "reason": "%s=%.4g" % (m, v), "metric": m, "value": v,
                                      "threshold": "%.4g..%.4g" % (lo, hi), "details": "IQR %.4g..%.4g" % (q1, q3)})
    write_csv(os.path.join(OUT, "AB_anomalies.csv"), anomalies)

    # copy smoke check to delivery root
    if os.path.exists(smoke_chk_path):
        with open(smoke_chk_path, encoding="utf-8-sig") as f:
            srows = list(csv.DictReader(f))
        write_csv(os.path.join(OUT, "AB_smoke_check.csv"), srows)

    # tables + values for report
    build_tables(flat, daily_rows, test_rows, anomalies, control_verification, smoke_rows, smoke_hard,
                 arm_order, arm_group, arm_ov, dup_in_arm)
    print("analyze done: valid_rows=%d errors=%d flat=%d daily=%d tests=%d anomalies=%d control_mismatch=%d" % (
        len(valid_rows), len(raw_errors), len(flat), len(daily_rows), len(test_rows), len(anomalies),
        len(ctrl_diffs)))
    if raw_errors or ctrl_diffs:
        print("WARNING: raw_errors=%d control_mismatch=%d" % (len(raw_errors), len(ctrl_diffs)))
    return 0 if not raw_errors and not ctrl_diffs else 2


def build_tables(flat, daily_rows, test_rows, anomalies, control_verification, smoke_rows,
                 smoke_hard, arm_order, arm_group, arm_ov, dup_in_arm):
    lines = []
    lines.append("# R12.2.1 A/B 自动生成数据表\n")
    lines.append("- 有效局数：%d；控制组校验不一致：%d；Smoke 硬异常：%d\n" % (
        len(flat), control_verification["mismatch_count"], len(smoke_hard)))
    lines.append("\n## 1. Day9 汇总（30 种子均值 ± 标准差）\n")
    lines.append("| 组 | 臂 | 覆盖率 | 资金 | 人口 | 非道路 | 总建筑 | 动作 | 道路占已占 | 空块 | 最大空地 | 死角落 | 零动作日合计 | policy_fails合计 | 旋转放置合计 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        def ms(m, fmt="%.4f"):
            vals = [f[m] for f in sr]
            return (fmt % mean(vals)) + "±" + (fmt % stdev(vals))
        lines.append("| %s | `%s` | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %d | %d | %d |" % (
            arm_group[aid], aid,
            ms("coverage_total"), ms("final_funds", "%.0f"), ms("final_pop", "%.0f"),
            ms("final_nonroad", "%.1f"), ms("final_buildings", "%.1f"), ms("actions", "%.1f"),
            ms("road_share_occupied", "%.3f"), ms("empty_components", "%.1f"),
            ms("largest_empty_component", "%.1f"), ms("dead_corner_cells", "%.1f"),
            sum(f["zero_action_days"] for f in sr), sum(f["policy_fails"] for f in sr),
            sum(f["rotated_placements"] for f in sr)))
    lines.append("\n## 2. 类别比例（Day9 均值：建筑数占非道路 / 占地格占已占用地）\n")
    lines.append("| 臂 | 住宅 | 商业 | 生产 | 公共 | 场景 |")
    lines.append("|---|---:|---:|---:|---:|---:|")
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        cells = []
        for c in CATS:
            b = mean([f[c + "_bldg_share"] for f in sr])
            cl = mean([f[c + "_cell_share_occupied"] for f in sr])
            cells.append("%.3f / %.3f" % (b, cl))
        lines.append("| `%s` | %s |" % (aid, " | ".join(cells)))
    lines.append("\n## 3. 逐日覆盖率均值（Day1–Day9）\n")
    lines.append("| 臂 | D1 | D2 | D3 | D4 | D5 | D6 | D7 | D8 | D9 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        vals = [mean([f["coverage_d%d" % d] for f in sr]) for d in range(1, 10)]
        lines.append("| `%s` | %s |" % (aid, " | ".join("%.3f" % v for v in vals)))
    lines.append("\n## 4. 逐日动作均值（含第 1 日教程 3 次）\n")
    lines.append("| 臂 | D1 | D2 | D3 | D4 | D5 | D6 | D7 | D8 | D9 | 日均 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        vals = [mean([f["actions_d%d" % d] for f in sr]) for d in range(1, 10)]
        lines.append("| `%s` | %s | %.1f |" % (aid, " | ".join("%.1f" % v for v in vals),
                                               mean([f["actions"] for f in sr]) / 9.0))
    lines.append("\n## 5. 分组结果（覆盖率 / 资金 / 人口 / 非道路）\n")
    lines.append("| 臂 | train 覆盖/资金/人口/非道路 | valid | holdout |")
    lines.append("|---|---|---|---|")
    for aid in arm_order:
        cells = []
        for sp in ("train", "valid", "holdout"):
            sr = [f for f in flat if f["arm_id"] == aid and f["split"] == sp]
            cells.append("%.4f / %.0f / %.0f / %.1f" % (
                mean([f["coverage_total"] for f in sr]), mean([f["final_funds"] for f in sr]),
                mean([f["final_pop"] for f in sr]), mean([f["final_nonroad"] for f in sr])))
        lines.append("| `%s` | %s |" % (aid, " | ".join(cells)))
    lines.append("\n## 6. 主要统计结果（split=all，primary 指标；展示 CI 排除 0、q_BH<0.05 或 p<0.05 的项）\n")
    sig = [r for r in test_rows if r["split"] == "all" and r["metric_tier"] == "primary"
           and (r["ci_excludes_zero"] or r["fdr_q_lt_0.05"] or r["wilcox_p_lt_0.05"])]
    lines.append("| 臂 | 对照 | 指标 | 臂均值 | 对照均值 | Δ均值 | 95%CI | d_z | p | q_BH |")
    lines.append("|---|---|---|---:|---:|---:|---|---:|---:|---:|")
    sig_sorted = sorted(sig, key=lambda r: (r["arm_id"], r["metric"]))
    for r in sig_sorted:
        lines.append("| `%s` | `%s` | %s | %.4g | %.4g | %.4g | [%.4g, %.4g] | %s | %.4g | %s |" % (
            r["arm_id"], r["comparator"], r["metric"], r["arm_mean"], r["comparator_mean"],
            r["delta_mean"], r["bootstrap_ci_lo"], r["bootstrap_ci_hi"],
            r["cohens_dz"] if r["cohens_dz"] is not None else "", r["p_value"], r["q_bh"]))
    lines.append("\n显著项数量：%d（其中 primary 指标 split=all 总检验数 %d）\n" % (
        len(sig), len([r for r in test_rows if r["split"] == "all" and r["metric_tier"] == "primary"])))
    lines.append("\n## 7. 与对照完全相同/近似相同的布局\n")
    for aid in arm_order:
        if aid == "baseline_balanced":
            continue
        sr = [f for f in flat if f["arm_id"] == aid]
        same_b = sum(1 for f in sr if f["same_as_baseline_same_seed"])
        same_a1 = sum(1 for f in sr if f["same_as_a1_interval_1_0_same_seed"])
        if same_b or same_a1:
            lines.append("- `%s`：与 baseline 同种子布局相同 %d/30；与 A1_interval_1.0 同种子布局相同 %d/30" % (
                aid, same_b, same_a1))
    lines.append("\n## 8. 布局哈希与完整性\n")
    lines.append("| 臂 | 局数 | 唯一哈希 | 臂内重复 | 布局完整 |")
    lines.append("|---|---:|---:|---:|---:|")
    for aid in arm_order:
        sr = [f for f in flat if f["arm_id"] == aid]
        lines.append("| `%s` | %d | %d | %d | %d |" % (
            aid, len(sr), len(set(f["layout_sha256"] for f in sr)),
            sum(1 for f in sr if f["duplicate_in_arm"]), sum(1 for f in sr if f["layout_valid"])))
    lines.append("\n## 9. 异常统计\n")
    hard = [a for a in anomalies if a["category"] == "hard"]
    obs = [a for a in anomalies if a["category"] == "observation"]
    outl = [a for a in anomalies if a["category"] == "statistical_outlier"]
    lines.append("- 硬异常：%d 条；观察项：%d 条；统计离群标签：%d 条\n" % (len(hard), len(obs), len(outl)))
    rc = Counter(a["reason"] for a in hard)
    oc = Counter(a["reason"] for a in obs)
    lines.append("\n硬异常原因：" + (", ".join("%s=%d" % (k, v) for k, v in rc.items()) or "无") + "\n")
    lines.append("\n观察项原因：" + (", ".join("%s=%d" % (k, v) for k, v in oc.items()) or "无") + "\n")
    lines.append("\n观察项按臂：" + (", ".join("%s=%d" % (k, v) for k, v in Counter(a["arm_id"] for a in obs).items()) or "无") + "\n")
    lines.append("\n统计离群按臂：" + (", ".join("%s=%d" % (k, v) for k, v in Counter(a["arm_id"] for a in outl).items()) or "无") + "\n")
    lines.append("\n## 10. 控制组校验与 Smoke\n")
    lines.append("- 控制组 30 局与冻结 R12.2.1 baseline 逐字段不一致数：%d\n" % control_verification["mismatch_count"])
    lines.append("- Smoke（seed 1101）行数：%d，硬异常：%d，控制校准匹配差异：%s\n" % (
        len(smoke_rows), len(smoke_hard),
        next((r.get("control_match", "") for r in smoke_rows if r.get("arm_id") == "baseline_balanced"), "")))
    with open(os.path.join(OUT, "AB_tables.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    # compact values json
    vals = {
        "valid_runs": len(flat), "control_mismatch": control_verification["mismatch_count"],
        "smoke_rows": len(smoke_rows), "smoke_hard": len(smoke_hard),
        "anomalies": dict(Counter(a["category"] for a in anomalies)),
        "hard_reasons": dict(Counter(a["reason"] for a in anomalies if a["category"] == "hard")),
        "observation_reasons": dict(Counter(a["reason"] for a in anomalies if a["category"] == "observation")),
        "outlier_by_arm": dict(Counter(a["arm_id"] for a in anomalies if a["category"] == "statistical_outlier")),
    }
    with open(os.path.join(OUT, "analysis_values.json"), "w", encoding="utf-8") as f:
        json.dump(vals, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    sys.exit(main())
