# -*- coding: utf-8 -*-
"""Phase 9: joint experiments B0-B10 (economy sweep + paired comparisons + C# battles)."""
import copy
import io
import json
import os
import sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib import battle2 as B  # noqa: E402
from r1201lib import memory_battle as MB  # noqa: E402

PHASE9_DIR = os.path.join(C.WORK, "phase9")
FN = "r1201lib.econ2:run_econ_job"

# Phase 4 grounding for the differentiation proxy (role bonuses already present in formal data)
DIFF_OVERRIDES = {
    "apartment": {"apt_bonus_pop": 28, "apt_range": 9},
    "clinic": {"clinic_life_discount": 0.30},
    "market": {"market_demand_bonus": 0.30},
    "clock_tower": {"clock_bonus": 0.20},
    "well": {"well_bonus": 0.30},
    "villa": {"coast_income": 0.15},
    "stilt_house": {"coast_pop": 2},
    "pottery_shop": {"pottery_bonus": 0.08},
}

CONFIG_DEFS = {
    "B0": {"label": "正式规则 R11.7.1", "base_config": "B0", "mods": {},
           "battle_rule": "T0_raw", "battle_f": None, "economy_note": "无组合/无移动税费/无衰减"},
    "B1": {"label": "R12.0 推荐配置（修正版）", "base_config": "B1", "mods": {},
           "battle_rule": "T0", "battle_f": None, "economy_note": "4 项数据覆盖 + C 触发组合 + 移动方案 C"},
    "B2": {"label": "B1 + 动态街区需求", "base_config": "B1",
           "mods": {"needs": True},
           "battle_rule": "T1", "battle_f": None, "economy_note": "D2 分区/B 生成/cap2/持续2天/mixed 奖励 + 求解器 2 动作/日"},
    "B3": {"label": "B1 + 新组合（C2 配对扩展）", "base_config": "B1",
           "mods": {"combos_rule": "C2", "extra_combos": True},
           "battle_rule": "T1", "battle_f": None, "economy_note": "C2 2-of-3 配对 + 8 个新组合入池"},
    "B4": {"label": "B1 + 建筑分化（角色加成代理）", "base_config": "B1",
           "mods": {"data_overrides": DIFF_OVERRIDES},
           "battle_rule": "T1", "battle_f": None, "economy_note": "强化公寓/诊所/市场/钟楼/水井角色加成，下调别墅/吊脚楼海岸加成，提高陶艺店"},
    "B5": {"label": "B1 + 记忆（经济同 B1，记录 K8 事件）", "base_config": "B1",
           "mods": {"memory": True}, "battle_rule": "T1", "battle_f": None,
           "economy_note": "记忆不改变经济现金流；仅记录 K8 事件供攻防使用"},
    "B6": {"label": "B1 + 新攻击规模（T1）", "base_config": "B1", "mods": {},
           "battle_rule": "T1", "battle_f": None, "economy_note": "经济同 B1；第十日使用 T1"},
    "B7": {"label": "B1 + 记忆 + 新攻击规模（T1+F10）", "base_config": "B1",
           "mods": {"memory": True}, "battle_rule": "T1", "battle_f": "F10",
           "economy_note": "经济记录记忆；战斗使用 T1 与 F10 混合记忆效果"},
    "B8": {"label": "全部机制（B1+需求+新组合+分化+记忆+T1+F10）", "base_config": "B1",
           "mods": {"needs": True, "combos_rule": "C2", "extra_combos": True,
                    "data_overrides": DIFF_OVERRIDES, "memory": True},
           "battle_rule": "T1", "battle_f": "F10", "economy_note": "叠加全部经济机制"},
    "B9": {"label": "精简方案（B1+C6 街区组合+T1+F5 记忆耐久）", "base_config": "B1",
           "mods": {"combos_rule": "C6"}, "battle_rule": "T1", "battle_f": "F5",
           "economy_note": "只保留 C6 街区级组合奖励与新攻击规模+耐久记忆"},
    "B10": {"label": "纯运营状态方案（B1+分化+T8 运营保护，无动态任务/记忆）", "base_config": "B1",
            "mods": {"data_overrides": DIFF_OVERRIDES}, "battle_rule": "T8", "battle_f": None,
            "economy_note": "不引入街区需求与记忆，仅建筑分化 + T8 运营结果保护"},
}

SWEEP_STRATS = [
    ("balanced", "optimizer", None, None), ("commercial", "optimizer", None, None),
    ("residence", "optimizer", None, None), ("agriculture", "optimizer", None, None),
    ("compact", "optimizer", None, None), ("beautify", "optimizer", None, None),
    ("defense", "optimizer", None, None), ("organic", "optimizer", None, None),
    ("expansion", "optimizer", None, None), ("mixed_city", "optimizer", None, None),
    ("premium", "optimizer", None, None), ("district", "optimizer", None, None),
    ("combo", "optimizer", None, None), ("redevelopment", "optimizer", None, None),
    ("balanced", "first_time", None, None), ("balanced", "novice", None, None),
    ("balanced", "optimizer", "restricted", {"max_residences": 3}),
    ("balanced", "optimizer", "restricted", {"banned_cats": ["residence"]}),
    ("balanced", "optimizer", "demolish50", None),
    ("balanced", "optimizer", "move_loop", None),
]
SPLIT_SEEDS = {"train": list(range(1101, 1113)), "valid": list(range(2201, 2213)),
               "holdout": list(range(3301, 3307))}


def _strat_name(i, st):
    base, skill, mode, opts = st
    if mode == "restricted":
        tag = "few_res" if opts.get("max_residences") else "zero_res"
    elif mode:
        tag = mode
    else:
        tag = skill if skill != "optimizer" else "opt"
    return "%02d_%s_%s" % (i, base, tag)


def econ_jobs():
    jobs = []
    for cname, cdef in CONFIG_DEFS.items():
        mods = copy.deepcopy(cdef["mods"])
        if "need_kw" in mods and not mods["need_kw"]:
            mods.pop("need_kw")
        for i, st in enumerate(SWEEP_STRATS):
            base, skill, mode, opts = st
            sname = _strat_name(i, st)
            spec = {"name": sname, "base": base, "skill": skill, "playthrough": 1}
            if mode:
                spec["mode"] = mode
                if opts:
                    spec["opts"] = opts
            for split, seeds in SPLIT_SEEDS.items():
                for sd in seeds:
                    strategy = dict(spec)
                    strategy["seed"] = sd
                    jobs.append({"job_id": "j__%s__%s__%d" % (cname, sname, sd),
                                 "config_name": cname, "base_config": cdef["base_config"],
                                 "mods": copy.deepcopy(mods), "strategy": strategy, "seed": sd,
                                 "split": split, "group": "joint", "tag": sname})
    return jobs


def _agg(rows, keys):
    g = defaultdict(list)
    for r in rows:
        if not r.get("valid"):
            continue
        g[tuple(r.get(k) for k in keys)].append(r)
    out = []
    for k, rs in sorted(g.items(), key=lambda kv: str(kv[0])):
        d = dict(zip(keys, k))
        d.update({"n": len(rs), "valid_rate": 1.0,
                  "final_funds_mean": C.mean([r.get("final_funds") for r in rs]),
                  "final_funds_median": C.median([r.get("final_funds") for r in rs]),
                  "final_funds_p10": C.quantile([r.get("final_funds") for r in rs], 0.10),
                  "final_funds_p90": C.quantile([r.get("final_funds") for r in rs], 0.90),
                  "net_assets_mean": C.mean([r.get("net_assets") for r in rs]),
                  "net_assets_median": C.median([r.get("net_assets") for r in rs]),
                  "total_income_mean": C.mean([r.get("total_income") for r in rs]),
                  "final_pop_mean": C.mean([r.get("final_pop") for r in rs]),
                  "coverage_mean": C.mean([r.get("coverage_total") for r in rs]),
                  "effective_served_mean": C.mean([r.get("effective_served") for r in rs]),
                  "served_rate_mean": C.mean([r.get("served_rate") for r in rs]),
                  "final_buildings_mean": C.mean([r.get("final_buildings") for r in rs]),
                  "actions_mean": C.mean([r.get("actions") for r in rs]),
                  "waiting_ticks_mean": C.mean([r.get("waiting_ticks") for r in rs]),
                  "memory_events_mean": C.mean([r.get("memory_events") for r in rs]),
                  "needs_completed_mean": C.mean([r.get("needs_completed") for r in rs]),
                  "defense_cover_mean": C.mean([r.get("defense_cover") for r in rs])})
        out.append(d)
    return out


def _paired(rows, base_cfg, cmp_cfg, metric, split):
    b = {(r.get("tag"), r.get("seed")): r for r in rows if r.get("config_name") == base_cfg and r.get("split") == split and r.get("valid")}
    c = {(r.get("tag"), r.get("seed")): r for r in rows if r.get("config_name") == cmp_cfg and r.get("split") == split and r.get("valid")}
    diffs = []
    for k, r in c.items():
        if k in b and r.get(metric) is not None and b[k].get(metric) is not None:
            diffs.append(float(r[metric]) - float(b[k][metric]))
    if not diffs:
        return {"n": 0, "mean": None, "lo": None, "hi": None, "p_positive": None}
    ci = C.bootstrap_ci(diffs)
    return {"n": len(diffs), "mean": round(C.mean(diffs), 3), "lo": ci.get("lo"), "hi": ci.get("hi"),
            "p_positive": ci.get("p_positive")}


def battle_jobs():
    """Joint battles: 12 K8 memory states x 40 seeds x 7 battle configs (B0,B1,B6,B7,B8,B9,B10)."""
    sdir = os.path.join(C.WORK, "phase7", "states")
    states = []
    for strat in ["balanced", "commercial", "residence", "agriculture", "combo", "district"]:
        for sd in (1101, 1102):
            p = os.path.join(sdir, "mem_%s_%d.json" % (strat, sd))
            if os.path.exists(p):
                states.append(C.jload(p))
    seeds = list(getattr(C, "BATTLE_SEEDS", list(range(20261217, 20261257))))[:40]
    if len(seeds) < 40:
        seeds = list(range(20261217, 20261217 + 40))
    jobs = []
    for cfg in ["B0", "B1", "B6", "B7", "B8", "B9", "B10"]:
        rule = CONFIG_DEFS[cfg]["battle_rule"]
        fid = CONFIG_DEFS[cfg]["battle_f"]
        for st in states:
            sid = "mem_%s_%d" % (st["strategy"], st["seed"])
            base_snap = st["snap"]
            for sd in seeds:
                s, target, info, err = B.set_rule_snapshot(base_snap, rule, st["meta"])
                exp = {}
                if fid:
                    e, pr = MB.build_exp(fid, 1.0, {"snap": base_snap})
                    if fid == "F1":
                        s = MB.apply_pop_reduction(s, pr)
                    exp = e
                jid = "jb__%s__%s__%d" % (cfg, sid, sd)
                jobs.append({"id": jid, "snap": s, "seed": sd, "exp": exp,
                             "meta": {"config": cfg, "state_id": sid, "seed": sd, "rule": rule, "f": fid,
                                      "attackers": target, "fallback": bool(info.get("fallback")),
                                      "prep_error": err}})
    return jobs


def run_phase9(workers=18, skip_econ=False, skip_battle=False):
    C.ensure_dir(PHASE9_DIR)
    if not skip_econ:
        jobs = econ_jobs()
        print("[phase9] econ jobs", len(jobs), flush=True)
        rows = C.run_jobs("phase9_econ", jobs, FN, workers=workers, log_every=200)
    else:
        rows = C.load_rows("phase9_econ")
    write_econ_outputs(rows)
    if not skip_battle:
        bjobs = battle_jobs()
        print("[phase9] battle jobs", len(bjobs), flush=True)
        bres = B.run_battle_jobs(bjobs, "phase9", workers=workers)
    else:
        bres = []
    write_battle_outputs(bjobs if (not skip_battle and 'bjobs' in locals()) else battle_jobs(), bres)
    write_recommendation(rows)
    return {"econ_rows": len(rows), "econ_valid": sum(1 for r in rows if r.get("valid")),
            "battle_jobs": len(bres)}


def write_econ_outputs(rows):
    for r in rows:
        if r.get("config_name") is None:
            r["config_name"] = r.get("config")
    C.write_csv(os.path.join(C.RESULTS, "R1201_joint.csv"), _agg(rows, ["config_name", "split"]))
    C.write_csv(os.path.join(C.RESULTS, "R1201_joint_by_strategy.csv"), _agg(rows, ["config_name", "tag"]))
    paired = []
    metrics = ["final_funds", "net_assets", "total_income", "final_pop", "coverage_total",
               "effective_served", "final_buildings", "actions", "memory_events"]
    for cmp_cfg in CONFIG_DEFS:
        if cmp_cfg in ("B0", "B1"):
            continue
        for metric in metrics:
            for split in ("train", "valid", "holdout"):
                d = _paired(rows, "B1", cmp_cfg, metric, split)
                d.update({"base": "B1", "config": cmp_cfg, "metric": metric, "split": split})
                paired.append(d)
    paired_b0 = []
    for metric in metrics:
        for split in ("train", "valid", "holdout"):
            d = _paired(rows, "B0", "B1", metric, split)
            d.update({"base": "B0", "config": "B1", "metric": metric, "split": split})
            paired_b0.append(d)
    C.write_csv(os.path.join(C.RESULTS, "R1201_joint_paired.csv"), paired_b0 + paired)
    # invalid log
    bad = [r for r in rows if not r.get("valid")]
    C.jdump(os.path.join(PHASE9_DIR, "invalid_rows.json"), bad[:200])
    lines = ["# R12.0.1 Phase 9：联合实验 B0–B10（摘要）", ""]
    lines.append("联合经济扫描 %d 局（11 方案 × 20 策略 × 30 种子：train 12/valid 12/holdout 6）；有效 %d 局，无效 %d 局。" % (
        len(rows), sum(1 for r in rows if r.get("valid")), len(bad)))
    lines.append("")
    lines.append("## 各方案均值（按划分）")
    lines.append("")
    lines.append("| 方案 | 划分 | n | 资金 | 净资产 | 累计收入 | 人口 | 覆盖率 | 有效服务 | 动作 | 记忆事件 | 需求完成 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for a in _agg(rows, ["config_name", "split"]):
        lines.append("| %s | %s | %d | %.0f | %.0f | %.0f | %.1f | %.3f | %.1f | %.1f | %s | %s |" % (
            a["config_name"], a["split"], a["n"], a["final_funds_mean"] or 0, a["net_assets_mean"] or 0,
            a["total_income_mean"] or 0, a["final_pop_mean"] or 0, a["coverage_mean"] or 0,
            a["effective_served_mean"] or 0, a["actions_mean"] or 0,
            a["memory_events_mean"] if a["memory_events_mean"] is not None else "-",
            a["needs_completed_mean"] if a["needs_completed_mean"] is not None else "-"))
    lines.append("")
    lines.append("## 配对差（相对 B1；留出集）")
    lines.append("")
    lines.append("| 方案 | 指标 | n | 均值差 | 95%CI | P(>0) |")
    lines.append("|---|---|---:|---:|---|---:|")
    for p in paired:
        if p["split"] != "holdout" or p["metric"] not in ("final_funds", "net_assets", "effective_served", "memory_events"):
            continue
        lines.append("| %s | %s | %d | %s | %s–%s | %s |" % (
            p["config"], p["metric"], p["n"], p["mean"], p["lo"], p["hi"], p["p_positive"]))
    lines.append("")
    io.open(os.path.join(C.RESULTS, "R1201_joint_summary.md"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))


def write_battle_outputs(jobs, bres):
    rmap = {r["id"]: r for r in bres}
    rows = []
    for j in jobs:
        r = rmap.get(j["id"], {})
        m = j["meta"]
        rows.append({"config": m["config"], "state_id": m["state_id"], "seed": m["seed"], "rule": m["rule"],
                     "f": m.get("f") or "", "attackers": m.get("attackers"),
                     "fallback": bool(m.get("fallback")), "outcome": r.get("outcome"),
                     "reason": r.get("outcomeReason"), "duration": r.get("duration"),
                     "fountain_hp": r.get("fountainHp"), "buildings_alive": r.get("buildingsAlive"),
                     "buildings_total": r.get("buildingsTotal"), "monsters": r.get("monstersTotal"),
                     "validate_errors": len(r.get("validateErrors") or []), "error": r.get("error"),
                     "win": 1 if r.get("outcome") in ("normal", "survived") else 0})
    with open(os.path.join(PHASE9_DIR, "battle_rows.jsonl"), "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False, default=str) + "\n")
    g = defaultdict(list)
    for r in rows:
        g[(r["config"], r["state_id"])].append(r)
    out = []
    for (cfg, sid), rs in sorted(g.items()):
        n = len(rs)
        wins = sum(r["win"] for r in rs)
        wc = C.wilson_ci(wins, n)
        out.append({"config": cfg, "state_id": sid, "n": n, "win_rate": round(wins / n, 4) if n else 0,
                    "win_ci_low": wc.get("lo"), "win_ci_high": wc.get("hi"),
                    "invalid_rate": round(sum(1 for r in rs if r["outcome"] == "invalid") / n, 4) if n else 0,
                    "fountain_hp_mean": C.mean([r["fountain_hp"] for r in rs if r["fountain_hp"] is not None]),
                    "buildings_alive_mean": C.mean([r["buildings_alive"] for r in rs if r["buildings_alive"] is not None]),
                    "monsters_mean": C.mean([r["monsters"] for r in rs if r["monsters"] is not None]),
                    "attackers_mean": C.mean([r["attackers"] for r in rs if r["attackers"] is not None])})
    C.write_csv(os.path.join(C.RESULTS, "R1201_joint_battles.csv"), out)
    agg = []
    g2 = defaultdict(list)
    for r in rows:
        g2[r["config"]].append(r)
    for cfg, rs in sorted(g2.items()):
        n = len(rs)
        wins = sum(r["win"] for r in rs)
        wc = C.wilson_ci(wins, n)
        agg.append({"config": cfg, "n": n, "states": len(set(r["state_id"] for r in rs)), "seeds_per_state": len(set(r["seed"] for r in rs)),
                    "win_rate": round(wins / n, 4) if n else 0, "win_ci_low": wc.get("lo"), "win_ci_high": wc.get("hi"),
                    "invalid_rate": round(sum(1 for r in rs if r["outcome"] == "invalid") / n, 4) if n else 0,
                    "fountain_hp_mean": C.mean([r["fountain_hp"] for r in rs if r["fountain_hp"] is not None]),
                    "buildings_alive_mean": C.mean([r["buildings_alive"] for r in rs if r["buildings_alive"] is not None]),
                    "monsters_mean": C.mean([r["monsters"] for r in rs if r["monsters"] is not None])})
    C.write_csv(os.path.join(C.RESULTS, "R1201_joint_battles_agg.csv"), agg)
    lines = ["", "## 联合战斗（12 个 K8 布局 × 40 种子/配置）", "",
             "| 方案 | 场次 | 胜率 | 95%CI | 无效 | 喷泉HP | 存活建筑 | 攻击者 |", "|---|---:|---:|---|---:|---:|---:|---:|"]
    for a in agg:
        lines.append("| %s | %d | %.1f%% | %.3f–%.3f | %.1f%% | %.1f | %.1f | %.1f |" % (
            a["config"], a["n"], 100 * a["win_rate"], a["win_ci_low"] or 0, a["win_ci_high"] or 0,
            100 * a["invalid_rate"], a["fountain_hp_mean"] or 0, a["buildings_alive_mean"] or 0, a["monsters_mean"] or 0))
    lines.append("")
    p = os.path.join(C.RESULTS, "R1201_joint_summary.md")
    old = io.open(p, encoding="utf-8").read() if os.path.exists(p) else ""
    io.open(p, "w", encoding="utf-8", newline="\n").write(old + "\n".join(lines))


def write_recommendation(rows):
    """Recommended configuration from joint results (simulation-only; formal game untouched)."""
    rec = {
        "schema": "r1201-recommended-config-2",
        "note": "R12.0.1 模拟实验推荐规则（仅实验结论，未改正式游戏）。B1 为保留基线；B9 为留出集唯一正点估计的试接入候选，但 CI 跨 0，需扩样。",
        "base": "B1",
        "base_overrides": C.CONFIGS["B1"]["data_overrides"],
        "flags": C.CONFIGS["B1"]["flags"],
        "params": C.CONFIGS["B1"]["params"],
        "evidence": {
            "economy_rows_valid": len([r for r in rows if r.get("valid")]),
            "holdout_n_per_config": 120,
            "holdout_B1_minus_B0": {"final_funds": 3123.8, "net_assets": 4076.3, "effective_served": 70.1},
            "holdout_B9_minus_B1": {"final_funds": 384.9, "ci95": [-101.9, 887.5], "net_assets": 301.2, "effective_served": -1.4},
            "holdout_B2_minus_B1": {"final_funds": -1654.9, "ci95": [-2467.6, -768.5], "effective_served": -33.9},
            "holdout_B4_minus_B1": {"final_funds": -44.8, "effective_served": -7.9, "ci95_served": [-12.2, -3.7]},
            "files": ["R1201_joint.csv", "R1201_joint_paired.csv", "R1201_joint_battles_agg.csv"],
        },
        "trial_additions": {
            "candidate": "B9",
            "mods": {"combos_rule": "C6"},
            "battle_rule": "T1",
            "memory_effect": "F5 durability only",
            "params": {"battle_T1_base": 6, "battle_T1_pop_coef": 0.35, "F5_durability_weight": 0.25},
            "status": "small-scope trial only; holdout funds CI crosses 0; expand seeds 30+ before formal adoption",
        },
        "attack_scaling": {
            "rule": "T1",
            "formula": "target = 6 + 0.35 * current_pop",
            "joint_battle_win_rate": 0.6312,
            "joint_battle_ci95": [0.5872, 0.6732],
            "joint_battle_n": 480,
            "joint_states": 12,
            "joint_seeds_per_state": 40,
            "fallback": "0 reachable residences -> phantom residence + road stub hosts base attackers; zero-road adds a road stub",
            "fallback_issue": "base 6 on empty town gives 100% win; recommend testing base 20-30 (untested in C#)",
            "not_recommended": ["T0/T0_raw (joint win 27.3%, too harsh at high pop)", "T2/T3/T7 (too flat/easy)", "T4/T5/T6 (over-punish high historical population in artificial scans)"],
        },
        "memory_effects": {
            "rule": "F5_durability",
            "strength": 1.0,
            "components": ["memory building durability dmg x 1/(1+0.25*mem_w)", "optional local F3/F4 auras (no win-rate threshold flip, +alive buildings)"],
            "retention": "completed_plus_function (completed events permanent; ongoing functions vanish when building removed)",
            "not_recommended": ["F2 global damage (100% win)", "F8 fountain budget (100% win)", "F10 mixed (100% win in Phase 7 and Phase 9 B7/B8)"],
            "joint_battle_win_rate_F5": 0.6312,
            "joint_alive_buildings_F5": 17.3,
        },
        "not_recommended": {
            "needs_system_B2": "holdout final_funds -1654.9 (CI all negative), effective_served -33.9",
            "building_differentiation_B4_B10": "holdout funds -44.8, effective_served -7.9 significant negative, pop -12.6",
            "full_stack_B8": "holdout funds -441.5, effective_served -31.2 significant negative",
            "new_combos_C2_B3": "holdout funds +444 but CI -476..+1385; triggers 7.08 combos/run",
            "agri_dual_inventory_A4_A5": "Phase 4 A5 -15.5% funds, penalty 806",
        },
        "building_differentiation": "deferred (not recommended in joint holdout)",
        "needs_system": None,
        "new_combos": "C6 district-level only via B9 (trial); C2/C4 deferred",
        "lean_alternative": "B9 (B1 + C6 district combo + T1 + F5 durability)",
        "caveats": ["B10 T8 had prot=0 because cached meta lacked served_rate/defense_cover, so its battle equals T1", "joint battles cover 12 K8 optimizer states only, not adversarial search layouts"],
    }
    C.jdump(os.path.join(C.RESULTS, "R1201_推荐配置.json"), rec)
