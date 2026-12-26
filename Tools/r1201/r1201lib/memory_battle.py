# -*- coding: utf-8 -*-
"""Phase 7: city memory effects composed with Phase 6 attack scaling (F0-F10)."""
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
from r1201lib import memory as MEM  # noqa: E402
from r1201lib import districts as D  # noqa: E402
from r1201lib.sim_ext import sim_from_config  # noqa: E402

PHASE7_DIR = os.path.join(C.WORK, "phase7")
STATE_DIR = os.path.join(PHASE7_DIR, "states")

STRATS = ["balanced", "commercial", "residence", "agriculture", "combo", "district"]
SEEDS = [1101, 1102]
MAIN_SEEDS = [20261217, 20261218, 20261219]
MAIN_RULES = ["T1", "T4", "T7"]
F_IDS = ["F0", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10"]
PUBLIC_IDS = {"clinic", "market", "clock_tower", "lookout", "well", "pottery_shop"}


def run_memory_state(strategy, seed, k="K8"):
    sid = "mem_%s_%d" % (strategy, seed)
    sp = os.path.join(STATE_DIR, sid + ".json")
    if os.path.exists(sp):
        return C.jload(sp)
    sim = sim_from_config("B1")
    need = D.NeedSystem(partition="D2", generation="B", cap=2, duration=2, reward="none")
    strat = D.NeedSolverStrategy(strategy, system=need, seed=seed, skill="optimizer", quota=2)
    strat.bind(sim)
    mem = MEM.MemorySystem(k=k)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    day_seconds = int(sim.rules["day_seconds"])
    hist = []
    last_day = 1
    while sim.t < total:
        if sim.t % day_seconds == 0:
            if sim.day > 1:
                mem.on_day(sim, sim.day - 1)
                hist.append({"day": sim.day - 1, "pop": int(sim.total_pop())})
            need.on_day_start(sim)
        strat.last_need_id = None
        before_a = sim.actions
        before_n = len(sim.buildings)
        sim._tick(strat)
        if strat.last_need_id is not None and sim.actions > before_a:
            need.mark_solver_action(sim, strat.last_need_id, sim.buildings[before_n:])
    mem.on_day(sim, 9)
    need.finalize(sim)
    mem.add_need_events(sim, need.needs)
    hist.append({"day": 9, "pop": int(sim.total_pop())})
    pops = [h["pop"] for h in hist]
    snaps = B.make_snapshot(sim, sid, title=sid)
    meta = {"peak_pop": max(pops) if pops else int(sim.total_pop()), "day9_pop": int(sim.total_pop()),
            "cum_pop_avg": round(sum(pops) / max(1, len(pops)), 2), "n_days": len(pops)}
    uid_to_idx = {}
    for i, b in enumerate(snaps["buildings"]):
        if b.get("kind") in ("residence", "shop", "decoration", "other"):
            uid_to_idx[int(b["uid"])] = i
    weights = defaultdict(lambda: defaultdict(float))
    for e in mem.events:
        typ = e.get("type", "")
        if e.get("uid") is not None and int(e["uid"]) in uid_to_idx:
            weights[int(e["uid"])][typ] += 1.0
        for m in (e.get("members") or []):
            try:
                mu = int(m)
            except Exception:
                continue
            if mu in uid_to_idx:
                weights[mu][typ] += 0.5
    dmap = MEM._district_map(sim)
    for e in mem.events:
        if e.get("type") != "district":
            continue
        lab = e.get("district")
        for uid, l2 in dmap.items():
            if l2 == lab and uid in uid_to_idx:
                weights[uid]["district"] += 0.25
    anchors = []
    for uid, by_type in weights.items():
        idx = uid_to_idx[uid]
        total_w = sum(by_type.values())
        anchors.append({"uid": uid, "idx": idx, "w": round(total_w, 2),
                        "mem_w": round(min(1.0, total_w / 4.0), 3),
                        "types": {k2: round(v, 2) for k2, v in by_type.items()}})
    snaps["_memory"] = {"k": k, "events": len(mem.events), "anchors": anchors}
    C.jdump(sp, {"strategy": strategy, "seed": seed, "snap": snaps, "meta": meta,
                 "memory_events": len(mem.events), "anchors": len(anchors)})
    print("[phase7] state", sid, "events", len(mem.events), "anchors", len(anchors), "pop", snaps["populationTotal"], flush=True)
    return {"strategy": strategy, "seed": seed, "snap": snaps, "meta": meta,
            "memory_events": len(mem.events), "anchors": len(anchors)}


def _center(b):
    return b["x"] + b["w"] * 0.5, b["y"] + b["h"] * 0.5


def _rect_dist(b, x, y):
    dx = max(b["x"] - x, 0, x - (b["x"] + b["w"]))
    dy = max(b["y"] - y, 0, y - (b["y"] + b["h"]))
    return math.hypot(dx, dy)


def _all_buildings(snap):
    return [b for b in snap["buildings"] if b.get("kind") in ("residence", "shop", "decoration", "other")]


def build_exp(fid, strength, state):
    """Returns (exp_dict, pop_reduction_by_uid dict)."""
    snap = state["snap"]
    anchors = snap.get("_memory", {}).get("anchors", [])
    if fid == "F0" or not anchors:
        return {}, {}
    s = float(strength)
    blds = _all_buildings(snap)
    by_idx = {i: b for i, b in enumerate(snap["buildings"])}
    mem_idx = {a["idx"]: a for a in anchors if a["idx"] in by_idx}
    mean_mem = sum(a["mem_w"] for a in mem_idx.values()) / max(1, len(by_idx))
    exp = {}
    pop_red = {}

    def aura_for(anchor_list, radius, pause_sec=0.0, pause_every=4.0, diss=0.0, slow=1.0):
        out = []
        for a in anchor_list:
            b = by_idx.get(a["idx"])
            if b is None:
                continue
            cx, cy = _center(b)
            out.append({"cx": cx, "cy": cy, "radius": radius, "pauseSec": round(pause_sec, 3),
                        "pauseEvery": pause_every, "dissipateDps": round(diss, 4), "slowMult": slow})
        return out

    if fid == "F1":
        for a in mem_idx.values():
            b = by_idx[a["idx"]]
            if b.get("kind") == "residence" and int(b.get("pop", 0)) > 0:
                frac = min(0.5, 0.25 * s * a["mem_w"])
                pop_red[b["uid"]] = frac
        return exp, pop_red
    if fid == "F2":
        m = max(0.5, 1.0 - 0.15 * s * mean_mem)
        exp = {"bldDmgMult": round(m, 4), "fountainDmgMult": round(m, 4)}
    elif fid == "F3":
        sel = [a for a in mem_idx.values() if a["mem_w"] >= 0.25]
        exp = {"auras": aura_for(sel, 4.0, pause_sec=min(1.5, 1.0 * s), pause_every=4.0)}
    elif fid == "F4":
        sel = [a for a in mem_idx.values() if a["mem_w"] >= 0.25]
        exp = {"auras": aura_for(sel, 4.0, diss=0.12 * s)}
    elif fid == "F5":
        exp = {"bldMult": {str(a["idx"]): round(1.0 / (1.0 + 0.25 * s * a["mem_w"]), 4) for a in mem_idx.values()}}
    elif fid == "F6":
        combo_sc = [a for a in anchors if a["types"].get("combo", 0) > 0 and a["idx"] in by_idx]
        mult = {}
        for i, b in by_idx.items():
            if b.get("kind") == "road" or b.get("kind") == "ocean_heart":
                continue
            cx, cy = _center(b)
            if any(math.hypot(cx - _center(by_idx[a["idx"]])[0], cy - _center(by_idx[a["idx"]])[1]) <= 5.0 for a in combo_sc):
                mult[str(i)] = round(1.0 / (1.0 + 0.15 * s), 4)
        exp = {"bldMult": mult}
    elif fid == "F7":
        pub = [by_idx[a["idx"]] for a in mem_idx.values() if by_idx[a["idx"]].get("defId") in PUBLIC_IDS]
        mult = {}
        for i, b in by_idx.items():
            if b.get("kind") == "road":
                continue
            if any(_rect_dist(p, *_center(b)) <= 6.0 or True for p in pub):
                cx, cy = _center(b)
                if any(math.hypot(cx - _center(p)[0], cy - _center(p)[1]) <= 6.0 for p in pub):
                    mult[str(i)] = round(1.0 / (1.0 + 0.12 * s), 4)
        exp = {"bldMult": mult}
    elif fid == "F8":
        pub = [by_idx[a["idx"]] for a in mem_idx.values() if by_idx[a["idx"]].get("defId") in PUBLIC_IDS]
        base = len(pub) if pub else len(mem_idx)
        exp = {"fountainBudget": round(min(120.0, 30.0 * s * base), 2)}
    elif fid == "F9":
        mult = {}
        auras = []
        for a in mem_idx.values():
            b = by_idx[a["idx"]]
            t = a["types"]
            if t.get("build", 0) > 0:
                mult[str(a["idx"])] = round(1.0 / (1.0 + 0.2 * s * a["mem_w"]), 4)
            if t.get("operation", 0) > 0 or t.get("service", 0) > 0:
                auras.extend(aura_for([a], 4.0, diss=0.08 * s))
            if t.get("combo", 0) > 0 or t.get("need", 0) > 0:
                auras.extend(aura_for([a], 4.0, pause_sec=min(1.5, 0.7 * s), pause_every=4.0))
        exp = {"bldMult": mult, "auras": auras}
        if any(a["types"].get("district", 0) > 0 for a in anchors):
            exp["bldDmgMult"] = round(max(0.5, 1.0 - 0.06 * s), 4)
    elif fid == "F10":
        mult = {str(a["idx"]): round(1.0 / (1.0 + 0.15 * s * a["mem_w"]), 4) for a in mem_idx.values()}
        sel = [a for a in mem_idx.values() if a["mem_w"] >= 0.25]
        exp = {"bldDmgMult": round(max(0.5, 1.0 - 0.08 * s), 4), "bldMult": mult,
               "auras": aura_for(sel, 3.5, pause_sec=min(1.5, 0.6 * s), pause_every=5.0),
               "fountainBudget": round(min(120.0, 40.0 * s * max(1, len(sel))), 2)}
    return exp, pop_red


def apply_pop_reduction(snap, pop_red):
    if not pop_red:
        return snap
    snap = copy.deepcopy(snap)
    tot = 0
    for b in snap["buildings"]:
        if b.get("kind") == "residence":
            if b.get("uid") in pop_red:
                b["pop"] = int(round(int(b.get("pop", 0)) * (1.0 - pop_red[b["uid"]])))
            tot += int(b.get("pop", 0))
    snap["populationTotal"] = tot
    return snap


def stacked_exp(strength, state, fids):
    exp = {}
    pop_red = {}
    mult = {}
    auras = []
    for fid in fids:
        e, pr = build_exp(fid, strength, state)
        if "bldDmgMult" in e:
            exp["bldDmgMult"] = exp.get("bldDmgMult", 1.0) * e["bldDmgMult"]
        if "fountainDmgMult" in e:
            exp["fountainDmgMult"] = exp.get("fountainDmgMult", 1.0) * e["fountainDmgMult"]
        if "fountainBudget" in e:
            exp["fountainBudget"] = exp.get("fountainBudget", 0.0) + e["fountainBudget"]
        for k, v in (e.get("bldMult") or {}).items():
            mult[k] = mult.get(k, 1.0) * v
        auras.extend(e.get("auras") or [])
        pop_red.update(pr)
    if mult:
        exp["bldMult"] = mult
    if auras:
        exp["auras"] = auras
    return exp, pop_red


def local_global_exp(kind, strength, state):
    """Local memory effects vs normalized global equivalents."""
    snap = state["snap"]
    anchors = snap.get("_memory", {}).get("anchors", [])
    by_idx = {i: b for i, b in enumerate(snap["buildings"])}
    mem_idx = [a for a in anchors if a["idx"] in by_idx]
    if not mem_idx:
        return {}, {}, {}
    blds = [b for b in by_idx.values() if b.get("kind") in ("residence", "shop", "decoration", "other")]
    if kind == "F2_local":
        e, _ = build_exp("F2", strength, state)
        # scale to average over memory buildings only
        mean_mem = sum(a["mem_w"] for a in mem_idx) / max(1, len(blds))
        return {"bldDmgMult": round(max(0.5, 1 - 0.15 * strength * 3 * mean_mem), 4),
                "fountainDmgMult": round(max(0.5, 1 - 0.15 * strength * 3 * mean_mem), 4)}, {}, {"mode": "global_equiv"}
    if kind == "F2_global":
        return {}, {}, {"note": "placeholder"}
    if kind == "F3_local":
        sel = [a for a in mem_idx if a["mem_w"] >= 0.25]
        auras = []
        for a in sel:
            cx, cy = _center(by_idx[a["idx"]])
            auras.append({"cx": cx, "cy": cy, "radius": 4.0, "pauseSec": min(1.5, 1.0 * strength),
                          "pauseEvery": 4.0, "dissipateDps": 0, "slowMult": 1.0})
        return {"auras": auras}, {}, {}
    if kind == "F3_global":
        sel = [a for a in mem_idx if a["mem_w"] >= 0.25]
        cover = min(1.0, 0.15 * len(sel))
        return {"auras": [{"cx": 50.0, "cy": 65.0, "radius": 260.0, "pauseSec": round(min(1.5, 1.0 * strength * cover), 3),
                           "pauseEvery": 4.0, "dissipateDps": 0, "slowMult": 1.0}]}, {}, {"cover": round(cover, 3)}
    return {}, {}, {}


def build_jobs():
    C.ensure_dir(STATE_DIR)
    states = [run_memory_state(s, seed) for s in STRATS for seed in SEEDS]
    jobs = []
    for st in states:
        sid = "mem_%s_%d" % (st["strategy"], st["seed"])
        for rule in MAIN_RULES:
            for seed in MAIN_SEEDS:
                for fid in F_IDS:
                    s, target, info, err = B.set_rule_snapshot(st["snap"], rule, st["meta"])
                    exp, pr = build_exp(fid, 1.0, {"snap": st["snap"]})
                    if fid == "F1":
                        s = apply_pop_reduction(s, pr)
                    jid = "main__%s__%s__%s__s%d" % (sid, fid, rule, seed)
                    jobs.append({"id": jid, "snap": s, "seed": seed, "exp": exp,
                                 "meta": {"group": "main", "state_id": sid, "fid": fid, "rule": rule,
                                          "strength": 1.0, "seed": seed, "attackers": target, "fallback": bool(info.get("fallback")),
                                          "anchors": st["anchors"], "memory_events": st["memory_events"],
                                          "prep_error": err}})
        # strength scan
        for fid in ["F2", "F3", "F4", "F5", "F8"]:
            for strength in [0.5, 1.0, 1.5]:
                for seed in MAIN_SEEDS[:2]:
                    s, target, info, err = B.set_rule_snapshot(st["snap"], "T1", st["meta"])
                    exp, pr = build_exp(fid, strength, {"snap": st["snap"]})
                    jid = "str__%s__%s__x%.1f__s%d" % (sid, fid, strength, seed)
                    jobs.append({"id": jid, "snap": s, "seed": seed, "exp": exp,
                                 "meta": {"group": "strength", "state_id": sid, "fid": fid, "rule": "T1",
                                          "strength": strength, "seed": seed, "attackers": target,
                                          "fallback": bool(info.get("fallback")), "anchors": st["anchors"],
                                          "prep_error": err}})
        # stacking
        stacks = {"F2+F3": ["F2", "F3"], "F3+F4": ["F3", "F4"], "F2+F3+F4+F5+F8": ["F2", "F3", "F4", "F5", "F8"],
                  "F9+F8": ["F9", "F8"], "F10": ["F10"]}
        for sname, fids in stacks.items():
            for rule in MAIN_RULES:
                for seed in MAIN_SEEDS[:2]:
                    s, target, info, err = B.set_rule_snapshot(st["snap"], rule, st["meta"])
                    exp, pr = stacked_exp(1.0, {"snap": st["snap"]}, fids)
                    jid = "stk__%s__%s__%s__s%d" % (sid, sname.replace("+", "_"), rule, seed)
                    jobs.append({"id": jid, "snap": s, "seed": seed, "exp": exp,
                                 "meta": {"group": "stacking", "state_id": sid, "fid": sname, "rule": rule,
                                          "strength": 1.0, "seed": seed, "attackers": target,
                                          "fallback": bool(info.get("fallback")), "anchors": st["anchors"],
                                          "prep_error": err}})
        # local vs global
        for kind in ["F3_local", "F3_global"]:
            for seed in MAIN_SEEDS:
                s, target, info, err = B.set_rule_snapshot(st["snap"], "T1", st["meta"])
                exp, pr, extra = local_global_exp(kind, 1.0, {"snap": st["snap"]})
                jid = "lg__%s__%s__s%d" % (sid, kind, seed)
                jobs.append({"id": jid, "snap": s, "seed": seed, "exp": exp,
                             "meta": {"group": "local_global", "state_id": sid, "fid": kind, "rule": "T1",
                                      "strength": 1.0, "seed": seed, "attackers": target,
                                      "fallback": bool(info.get("fallback")), "anchors": st["anchors"],
                                      "prep_error": err}})
    C.jdump(os.path.join(PHASE7_DIR, "jobs_meta.json"), {"n_jobs": len(jobs)})
    return jobs


def _win(r):
    return 1 if r.get("outcome") in ("normal", "survived") else 0


def agg(rows, keys):
    g = defaultdict(list)
    for r in rows:
        g[tuple(r.get(k) for k in keys)].append(r)
    out = []
    for k, rs in sorted(g.items(), key=lambda kv: str(kv[0])):
        d = dict(zip(keys, k))
        n = len(rs)
        wins = sum(r["win"] for r in rs)
        wc = C.wilson_ci(wins, n)
        d.update({"n": n, "wins": wins, "win_rate": round(wins / n, 4) if n else 0,
                  "win_ci_low": wc.get("lo"), "win_ci_high": wc.get("hi"),
                  "invalid_rate": round(sum(1 for r in rs if r["outcome"] == "invalid") / n, 4) if n else 0,
                  "stalled_rate": round(sum(1 for r in rs if r["outcome"] == "stalled") / n, 4) if n else 0,
                  "fountain_hp_mean": C.mean([r["fountain_hp"] for r in rs if r["fountain_hp"] is not None]),
                  "buildings_alive_mean": C.mean([r["buildings_alive"] for r in rs if r["buildings_alive"] is not None]),
                  "attackers_mean": C.mean([r["attackers"] for r in rs if r["attackers"] is not None]),
                  "monsters_mean": C.mean([r["monsters"] for r in rs if r["monsters"] is not None])})
        out.append(d)
    return out


def run_phase7(workers=10):
    C.ensure_dir(PHASE7_DIR)
    jobs = build_jobs()
    print("[phase7] jobs", len(jobs), flush=True)
    res = B.run_battle_jobs(jobs, "phase7", workers=workers)
    rmap = {r["id"]: r for r in res}
    rows = []
    for j in jobs:
        r = rmap.get(j["id"], {})
        row = dict(j["meta"])
        row.update({"outcome": r.get("outcome"), "reason": r.get("outcomeReason"),
                    "duration": r.get("duration"), "fountain_hp": r.get("fountainHp"),
                    "buildings_alive": r.get("buildingsAlive"), "buildings_total": r.get("buildingsTotal"),
                    "buildings_destroyed": r.get("buildingsDestroyed"),
                    "monsters": r.get("monstersTotal"), "rescued": r.get("rescued"),
                    "dissipated": r.get("dissipated"), "stranded": r.get("strandedResidents"),
                    "validate_errors": len(r.get("validateErrors") or []), "error": r.get("error"), "win": _win(r)})
        rows.append(row)
    with open(os.path.join(PHASE7_DIR, "rows.jsonl"), "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False, default=str) + "\n")
    write_outputs(rows)
    return {"n_jobs": len(jobs), "n_results": len(res), "outcomes": B.summarize_outcomes(res)}


def write_outputs(rows):
    main = [r for r in rows if r["group"] == "main"]
    base = {}
    for r in main:
        if r["fid"] == "F0":
            base[(r["state_id"], r["rule"], r["seed"])] = r["win"]
    for r in main:
        r["win_delta_vs_F0"] = r["win"] - base.get((r["state_id"], r["rule"], r["seed"]), r["win"])
    agg_main = agg(main, ["fid", "rule"])
    for a in agg_main:
        ds = [r["win_delta_vs_F0"] for r in main if r["fid"] == a["fid"] and r["rule"] == a["rule"]]
        a["paired_win_delta"] = C.mean(ds)
    C.write_csv(os.path.join(C.RESULTS, "R1201_memory_battle.csv"), agg_main)
    C.write_csv(os.path.join(C.RESULTS, "R1201_memory_battle_strength.csv"),
                agg([r for r in rows if r["group"] == "strength"], ["fid", "strength"]))
    C.write_csv(os.path.join(C.RESULTS, "R1201_memory_battle_stacking.csv"),
                agg([r for r in rows if r["group"] == "stacking"], ["fid", "rule"]))
    C.write_csv(os.path.join(C.RESULTS, "R1201_memory_battle_localglobal.csv"),
                agg([r for r in rows if r["group"] == "local_global"], ["fid"]))
    lines = ["# R12.0.1 Phase 7：记忆对第十日攻防的影响（摘要）", ""]
    lines.append("12 个 B1+K8 记忆状态（6 策略×2 种子）× F0–F10，与第六阶段 T1/T4/T7 组合，每组 3 个战斗种子。"
                 "F1 削减记忆住宅攻击者；F2 全局攻击力降低；F3 记忆建筑 4 格内周期暂停；F4 4 格内持续消散；"
                 "F5 记忆建筑耐久（受伤倍率降低）；F6 组合成员 5 格内减伤；F7 记忆公共设施 6 格内减伤；"
                 "F8 喷泉有限减伤预算；F9 按记忆类型分化；F10 混合（耐久+全局减伤+暂停+喷泉预算）。")
    lines.append("")
    lines.append("| F | 规则 | 场次 | 胜率 | 95%CI | 相对F0 Δ胜率 | 喷泉HP | 存活建筑 | 攻击者 |")
    lines.append("|---|---|---:|---:|---|---:|---:|---:|---:|")
    for a in agg_main:
        ci = "%.2f–%.2f" % (a["win_ci_low"] or 0, a["win_ci_high"] or 0)
        lines.append("| %s | %s | %d | %.1f%% | %s | %+.3f | %.1f | %.1f | %.1f |" % (
            a["fid"], a["rule"], a["n"], 100 * a["win_rate"], ci, a["paired_win_delta"] or 0,
            a["fountain_hp_mean"] or 0, a["buildings_alive_mean"] or 0, a["monsters_mean"] or 0))
    lines.append("")
    lines.append("## 强度扫描（T1）")
    lines.append("")
    lines.append("| F | 强度 | 场次 | 胜率 | 喷泉HP | 存活建筑 |")
    lines.append("|---|---:|---:|---:|---:|---:|")
    for a in agg([r for r in rows if r["group"] == "strength"], ["fid", "strength"]):
        lines.append("| %s | %.1f | %d | %.1f%% | %.1f | %.1f |" % (
            a["fid"], a["strength"], a["n"], 100 * a["win_rate"], a["fountain_hp_mean"] or 0,
            a["buildings_alive_mean"] or 0))
    lines.append("")
    lines.append("## 叠加（T1/T4/T7）")
    lines.append("")
    lines.append("| 叠加 | 规则 | 场次 | 胜率 | 喷泉HP | 存活建筑 |")
    lines.append("|---|---|---:|---:|---:|---:|")
    for a in agg([r for r in rows if r["group"] == "stacking"], ["fid", "rule"]):
        lines.append("| %s | %s | %d | %.1f%% | %.1f | %.1f |" % (
            a["fid"], a["rule"], a["n"], 100 * a["win_rate"], a["fountain_hp_mean"] or 0,
            a["buildings_alive_mean"] or 0))
    lines.append("")
    lines.append("## 局部记忆 vs 等效全局保护（T1）")
    lines.append("")
    lines.append("| 变体 | 场次 | 胜率 | 喷泉HP | 存活建筑 |")
    lines.append("|---|---:|---:|---:|---:|")
    for a in agg([r for r in rows if r["group"] == "local_global"], ["fid"]):
        lines.append("| %s | %d | %.1f%% | %.1f | %.1f |" % (
            a["fid"], a["n"], 100 * a["win_rate"], a["fountain_hp_mean"] or 0, a["buildings_alive_mean"] or 0))
    lines.append("")
    io.open(os.path.join(C.RESULTS, "R1201_memory_battle_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(lines))
