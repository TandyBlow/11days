# -*- coding: utf-8 -*-
"""Phase 6: Day-10 attack scaling T0-T8 with the existing render-free C# battle."""
import copy
import io
import json
import math
import os
import sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib import battle2 as B  # noqa: E402

PHASE6_DIR = os.path.join(C.WORK, "phase6")
STATE_DIR = os.path.join(PHASE6_DIR, "states")
RULES = ["T0", "T1", "T2", "T3", "T4", "T5", "T6", "T7", "T8"]
RULES_ALL = ["T0_raw"] + RULES
POP_LEVELS = [0, 6, 12, 30, 60, 100, 200, 400, 600, 800, 1000, 1200]
NATURAL = [("balanced", 1101), ("balanced", 1102), ("commercial", 1101), ("residence", 1101),
           ("agriculture", 1101), ("district", 1102), ("combo", 1101), ("beautify", 1101)]
SCAN_SEEDS = [20261217, 20261218, 20261219]


def prep_states():
    """Run source strategies once, save base snapshots and history meta."""
    C.ensure_dir(STATE_DIR)
    out = {}
    for strat, seed in NATURAL:
        sid = "nat_%s_%d" % (strat, seed)
        sp = os.path.join(STATE_DIR, sid + ".json")
        mp = os.path.join(STATE_DIR, sid + "_meta.json")
        if os.path.exists(sp) and os.path.exists(mp):
            out[sid] = {"snap": C.jload(sp), "meta": C.jload(mp), "strategy": strat, "seed": seed}
            continue
        sim, hist, meta = B.run_sim_history(config="B1", strategy=strat, seed=seed)
        snap = B.make_snapshot(sim, sid, title=sid)
        C.jdump(sp, snap)
        C.jdump(mp, meta)
        out[sid] = {"snap": snap, "meta": meta, "strategy": strat, "seed": seed}
        print("[phase6] state", sid, "pop", snap["populationTotal"], "meta", meta, flush=True)
    return out


def _res_list(snap):
    return [b for b in snap["buildings"] if b.get("kind") == "residence"]


def _dist_to_center(snap, b):
    cx, cy = B._plaza_center(snap)
    return math.hypot(b["x"] + b["w"] * 0.5 - cx, b["y"] + b["h"] * 0.5 - cy)


def _remove_fraction_residences(snap, frac):
    s = copy.deepcopy(snap)
    res = sorted(_res_list(s), key=lambda b: _dist_to_center(s, b), reverse=True)
    k = int(round(len(res) * frac))
    drop = set(b["uid"] for b in res[:k])
    s["buildings"] = [b for b in s["buildings"] if b.get("uid") not in drop]
    keep_pop = sum(int(b.get("pop", 0)) for b in _res_list(s))
    s["populationTotal"] = keep_pop
    return s


def special_states(base_snap, base_meta):
    """Demolition / layout-pressure states built from the Day-9 balanced snapshot."""
    out = {}
    for frac, name in [(0.10, "10"), (0.25, "25"), (0.50, "50"), (0.75, "75"), (0.90, "90"), (1.0, "100")]:
        s = _remove_fraction_residences(base_snap, frac)
        out["sp_remove_res_%s" % name] = {"snap": s, "meta": dict(base_meta), "note": "remove farthest %s%% residences" % name}

    s = copy.deepcopy(base_snap)
    s["buildings"] = [b for b in s["buildings"] if b.get("kind") != "shop"]
    s["populationTotal"] = sum(int(b.get("pop", 0)) for b in _res_list(s))
    out["sp_remove_commerce"] = {"snap": s, "meta": dict(base_meta), "note": "remove all shops"}

    s = copy.deepcopy(base_snap)
    defense_fams = {"lamp", "tree", "flowerbed", "angel", "shelter", "barrier"}
    s["buildings"] = [b for b in s["buildings"] if not (b.get("kind") == "decoration" and b.get("family") in defense_fams)]
    out["sp_remove_defense"] = {"snap": s, "meta": dict(base_meta), "note": "remove defense decorations"}

    s = copy.deepcopy(base_snap)
    cx, cy = B._plaza_center(s)
    drop = []
    for b in s["buildings"]:
        if b.get("kind") == "road" and (b["x"] + b["w"] * 0.5) > cx and (b["y"] + b["h"] * 0.5) < cy:
            drop.append(b["uid"])
    s["buildings"] = [b for b in s["buildings"] if b.get("uid") not in set(drop)]
    out["sp_remove_roads_quadrant"] = {"snap": s, "meta": dict(base_meta),
                                       "note": "remove roads in NE quadrant (%d roads)" % len(drop)}

    s = copy.deepcopy(base_snap)
    walk = B._plaza_walk_cells(s)
    drop = []
    for b in s["buildings"]:
        if b.get("kind") == "road":
            cells = [(x, y) for y in range(b["y"], b["y"] + b["h"]) for x in range(b["x"], b["x"] + b["w"])]
            if any(c in walk for c in cells):
                drop.append(b["uid"])
    s["buildings"] = [b for b in s["buildings"] if b.get("uid") not in set(drop)]
    out["sp_cut_fountain_access"] = {"snap": s, "meta": dict(base_meta),
                                     "note": "remove root roads touching plaza (%d roads)" % len(drop)}

    s = copy.deepcopy(base_snap)
    n_conv = 0
    for b in s["buildings"]:
        if b.get("kind") == "shop":
            b["kind"] = "other"
            n_conv += 1
    m = dict(base_meta)
    m["served_rate"] = 0.0
    m["defense_cover"] = 0.0
    out["sp_disable_services"] = {"snap": s, "meta": m, "note": "convert %d shops to non-service buildings" % n_conv}

    # relocate farthest half of residences onto near-plaza shop footprints
    s = copy.deepcopy(base_snap)
    res = sorted(_res_list(s), key=lambda b: _dist_to_center(s, b), reverse=True)
    shops = sorted([b for b in s["buildings"] if b.get("kind") == "shop"], key=lambda b: _dist_to_center(s, b))
    k = min(len(res) // 2, len(shops))
    moved = 0
    if k > 0 and res:
        tmpl = {k2: res[0].get(k2) for k2 in ("defId", "baseId", "styleId", "name", "w", "h", "capacity")}
        remove_ids = set(b["uid"] for b in res[:k])
        shops_sel = shops[:k]
        shop_ids = set(b["uid"] for b in shops_sel)
        max_uid = max(b.get("uid", 0) for b in s["buildings"])
        for old, sh in zip(res[:k], shops_sel):
            max_uid += 1
            s["buildings"].append({"id": "relocated_%d" % max_uid, "uid": max_uid, "kind": "residence",
                                   "defId": tmpl.get("defId"), "baseId": tmpl.get("baseId"),
                                   "styleId": tmpl.get("styleId"), "name": tmpl.get("name"),
                                   "x": sh["x"], "y": sh["y"], "w": sh["w"], "h": sh["h"], "rot": 0,
                                   "isTrue": False, "capacity": old.get("capacity", 4), "pop": old.get("pop", 0)})
            moved += 1
        s["buildings"] = [b for b in s["buildings"] if b.get("uid") not in remove_ids and b.get("uid") not in shop_ids]
    s["populationTotal"] = sum(int(b.get("pop", 0)) for b in _res_list(s))
    out["sp_relocate_residences"] = {"snap": s, "meta": dict(base_meta),
                                     "note": "relocate %d farthest residences onto near-plaza shop footprints" % moved}
    return out


def build_jobs():
    states = prep_states()
    base_key = "nat_balanced_1101"
    base = states[base_key]
    jobs = []
    meta_rows = []

    # natural states, T0_raw + T0..T8
    for sid, st in states.items():
        for rule in RULES_ALL:
            for seed in SCAN_SEEDS:
                s, target, info, err = B.set_rule_snapshot(st["snap"], rule, st["meta"])
                jid = "nat__%s__%s__s%d" % (sid, rule, seed)
                jobs.append({"id": jid, "snap": s, "seed": seed,
                             "meta": {"group": "natural", "state_id": sid, "rule": rule, "seed": seed,
                                      "pop_cur": st["snap"].get("populationTotal", 0), "attackers": target,
                                      "fallback": bool(info.get("fallback")), "prep_error": err,
                                      "peak_pop": st["meta"].get("peak_pop"),
                                      "day9_pop": st["meta"].get("day9_pop")}})

    # artificial pop levels on balanced 1101 Day 9 base, rules T0..T8
    for lvl in POP_LEVELS:
        for rule in RULES:
            for seed in SCAN_SEEDS[:2]:
                s, target, info, err = B.set_rule_snapshot(base["snap"], rule, base["meta"], pop_override=lvl)
                jid = "pop__%d__%s__s%d" % (lvl, rule, seed)
                jobs.append({"id": jid, "snap": s, "seed": seed,
                             "meta": {"group": "pop_level", "state_id": "pop_%d" % lvl, "rule": rule, "seed": seed,
                                      "pop_cur": lvl, "attackers": target, "fallback": bool(info.get("fallback")),
                                      "prep_error": err, "peak_pop": base["meta"].get("peak_pop"),
                                      "day9_pop": base["meta"].get("day9_pop")}})

    # special demolition states, T0_raw + T0..T8
    specs = special_states(base["snap"], base["meta"])
    for sid, st in specs.items():
        for rule in RULES_ALL:
            for seed in SCAN_SEEDS:
                s, target, info, err = B.set_rule_snapshot(st["snap"], rule, st["meta"])
                jid = "sp__%s__%s__s%d" % (sid, rule, seed)
                jobs.append({"id": jid, "snap": s, "seed": seed,
                             "meta": {"group": "special", "state_id": sid, "rule": rule, "seed": seed,
                                      "pop_cur": st["snap"].get("populationTotal", 0), "attackers": target,
                                      "fallback": bool(info.get("fallback")), "prep_error": err,
                                      "note": st.get("note", ""),
                                      "peak_pop": st["meta"].get("peak_pop"),
                                      "day9_pop": st["meta"].get("day9_pop")}})
    C.jdump(os.path.join(PHASE6_DIR, "jobs_meta.json"), {"n_jobs": len(jobs)})
    return jobs


def _win(r):
    out = r.get("outcome")
    return 1 if out in ("normal", "survived") else 0


def run_phase6(workers=10):
    C.ensure_dir(PHASE6_DIR)
    jobs = build_jobs()
    print("[phase6] jobs", len(jobs), flush=True)
    res = B.run_battle_jobs(jobs, "phase6", workers=workers)
    rmap = {r["id"]: r for r in res}
    jmap = {j["id"]: j["meta"] for j in jobs}
    rows = []
    for jid, m in jmap.items():
        r = rmap.get(jid, {})
        row = dict(m)
        row.update({"outcome": r.get("outcome"), "reason": r.get("outcomeReason"),
                    "duration": r.get("duration"), "fountain_hp": r.get("fountainHp"),
                    "buildings_alive": r.get("buildingsAlive"), "buildings_total": r.get("buildingsTotal"),
                    "buildings_destroyed": r.get("buildingsDestroyed"),
                    "residences_destroyed": r.get("residencesDestroyed"),
                    "monsters": r.get("monstersTotal"), "rescued": r.get("rescued"),
                    "dissipated": r.get("dissipated"), "stranded": r.get("strandedResidents"),
                    "validate_errors": len(r.get("validateErrors") or []),
                    "error": r.get("error"), "run_ms": r.get("runMs"), "win": _win(r)})
        rows.append(row)
    with open(os.path.join(PHASE6_DIR, "rows.jsonl"), "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False, default=str) + "\n")
    write_outputs(rows)
    return {"n_jobs": len(jobs), "n_results": len(res), "outcomes": B.summarize_outcomes(res)}


def _agg(rows, keys):
    g = defaultdict(list)
    for r in rows:
        g[tuple(r.get(k) for k in keys)].append(r)
    out = []
    for k, rs in sorted(g.items(), key=lambda kv: str(kv[0])):
        d = dict(zip(keys, k))
        wins = sum(r["win"] for r in rs)
        n = len(rs)
        wc = C.wilson_ci(wins, n)
        d.update({"n": n, "wins": wins, "win_rate": round(wins / n, 4) if n else 0,
                  "win_ci_low": wc.get("lo"), "win_ci_high": wc.get("hi"),
                  "invalid_rate": round(sum(1 for r in rs if r["outcome"] == "invalid") / n, 4) if n else 0,
                  "stalled_rate": round(sum(1 for r in rs if r["outcome"] == "stalled") / n, 4) if n else 0,
                  "bad_rate": round(sum(1 for r in rs if r["outcome"] == "bad") / n, 4) if n else 0,
                  "auto_win_rate": round(sum(1 for r in rs if r["win"] and not r.get("monsters")) / n, 4) if n else 0,
                  "fountain_hp_mean": round(C.mean([r["fountain_hp"] for r in rs if r["fountain_hp"] is not None]), 2),
                  "buildings_alive_mean": round(C.mean([r["buildings_alive"] for r in rs if r["buildings_alive"] is not None]), 1),
                  "attackers_mean": round(C.mean([r["attackers"] for r in rs if r["attackers"] is not None]), 1),
                  "monsters_mean": round(C.mean([r["monsters"] for r in rs if r["monsters"] is not None]), 1),
                  "fallback_rate": round(C.mean([1 if r.get("fallback") else 0 for r in rs]), 3),
                  "reason_top": _top_reason(rs)})
        out.append(d)
    return out


def _top_reason(rs):
    from collections import Counter
    c = Counter(str(r.get("outcome")) + "/" + str(r.get("reason")) for r in rs)
    return c.most_common(1)[0][0] if c else ""


def write_outputs(rows):
    nat = [r for r in rows if r["group"] == "natural"]
    pop = [r for r in rows if r["group"] == "pop_level"]
    sp = [r for r in rows if r["group"] == "special"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_attack_scaling.csv"), _agg(nat, ["state_id", "rule"]))
    C.write_csv(os.path.join(C.RESULTS, "R1201_attack_scaling_pop.csv"), _agg(pop, ["pop_cur", "rule"]))
    C.write_csv(os.path.join(C.RESULTS, "R1201_attack_scaling_demolition.csv"), _agg(sp, ["state_id", "rule"]))
    # rule totals across natural + special
    C.write_csv(os.path.join(C.RESULTS, "R1201_attack_scaling_rules.csv"), _agg(rows, ["rule"]))
    lines = ["# R12.0.1 Phase 6：第十日攻击规模重做（摘要）", ""]
    lines.append("战斗统一使用现有 C# 无渲染战斗（Core 副本 + 轻量挂钩，未改正式工程代码）；规则参数：base=6 攻击者，"
                 "T1=6+0.35·pop，T2=6+3.2·√pop，T3=6+9·ln(1+pop)，T4=6+0.35·峰值人口，T5=6+0.35·累计有效人口均值，"
                 "T6=6+0.20·峰值+0.15·Day9人口，T7=固定60 名按住宅分布，T8=6+0.35·pop·(1−0.5·prot)，"
                 "prot=0.5·服务率+0.5·防御覆盖率。")
    lines.append("")
    lines.append("| 规则 | 场次 | 胜率 | 失败 | 无效 | 卡死 | 自动胜利 | 喷泉剩余HP | 存活建筑 | 攻击者均值 | 兜底率 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for a in _agg(rows, ["rule"]):
        lines.append("| %s | %d | %.1f%% | %.1f%% | %.1f%% | %.1f%% | %.1f%% | %.1f | %.1f | %.1f | %.2f |" % (
            a["rule"], a["n"], 100 * a["win_rate"], 100 * a["bad_rate"], 100 * a["invalid_rate"],
            100 * a["stalled_rate"], 100 * a["auto_win_rate"], a["fountain_hp_mean"], a["buildings_alive_mean"],
            a["attackers_mean"], a["fallback_rate"]))
    lines.append("")
    lines.append("## 自然状态（8 个 B1 九日存档，每规则 3 种子）")
    lines.append("")
    lines.append("| 状态 | 规则 | 场次 | 攻击者 | 胜率 | 喷泉HP | 存活建筑 | 主结果 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---|")
    for a in _agg(nat, ["state_id", "rule"]):
        lines.append("| %s | %s | %d | %.0f | %.1f%% | %.1f | %.1f | %s |" % (
            a["state_id"], a["rule"], a["n"], a["attackers_mean"], 100 * a["win_rate"],
            a["fountain_hp_mean"], a["buildings_alive_mean"], a["reason_top"]))
    lines.append("")
    lines.append("## 人口档位扫描（平衡存档 Day9 布局，人工改人口，2 种子）")
    lines.append("")
    lines.append("| pop | T0 | T1 | T2 | T3 | T4 | T5 | T6 | T7 | T8 |")
    lines.append("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    by = defaultdict(dict)
    for a in _agg(pop, ["pop_cur", "rule"]):
        by[a["pop_cur"]][a["rule"]] = a
    for lvl in POP_LEVELS:
        row = [str(lvl)]
        for rule in RULES:
            a = by[lvl].get(rule)
            row.append("%.0f%%/%.0fh" % (100 * a["win_rate"], a["fountain_hp_mean"]) if a else "-")
        lines.append("| " + " | ".join(row) + " |")
    lines.append("")
    lines.append("## 第九日拆改/极端状态（T0_raw 为不兜底对照，T0–T8 含备用住宅+道路兜底）")
    lines.append("")
    lines.append("| 状态 | 规则 | 场次 | 攻击者 | 兜底率 | 胜率 | 无效 | 卡死 | 喷泉HP | 主结果 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---:|---:|---|")
    for a in _agg(sp, ["state_id", "rule"]):
        lines.append("| %s | %s | %d | %.0f | %.0f%% | %.1f%% | %.1f%% | %.1f%% | %.1f | %s |" % (
            a["state_id"], a["rule"], a["n"], a["attackers_mean"], 100 * a["fallback_rate"],
            100 * a["win_rate"], 100 * a["invalid_rate"], 100 * a["stalled_rate"], a["fountain_hp_mean"], a["reason_top"]))
    lines.append("")
    io.open(os.path.join(C.RESULTS, "R1201_attack_scaling_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(lines))
