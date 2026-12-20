# -*- coding: utf-8 -*-
"""R8: before (R7 baseline, ecdd4a55) vs after (R8) comparison -> docs/r8/compare.json + compare.md."""
import glob
import json
import os
import subprocess
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import audit_final as AF  # noqa: E402

BASE_G = r"G:/我的云端硬盘/11days-review/R7_三座真实经营城镇_20261218_1352/原始数据"
NEW_DIR = os.path.join(ROOT, "_r8verify")
BASE_NAMES = {"A": "普通玩家", "B": "海边风景", "C": "规划者"}
NEW = {"balanced": "均衡型", "commercial": "紧凑商业型", "garden": "住宅花园型"}
BASE_SHA = "ecdd4a55"
SAVE_T = 1079


def jload(p):
    with open(p, encoding="utf-8-sig") as f:
        return json.load(f)


def show(rev, path):
    return subprocess.check_output(["git", "-C", ROOT, "show", "%s:%s" % (rev, path)]).decode("utf-8-sig")


def params():
    cur = jload(AF.CFG_PATH)
    old = json.loads(show(BASE_SHA, "Assets/Resources/EconomyR3/r2_rec_config.json"))
    r61_cur = jload(AF.R61_PATH)
    r61_old = json.loads(show(BASE_SHA, "Assets/Resources/R61/r61_decoration_economy.json"))
    out = {"rules": {}, "buildings": {}, "r61": {}}
    for k in sorted(set(cur["rules"]) | set(old["rules"])):
        a, b = old["rules"].get(k), cur["rules"].get(k)
        if a != b:
            out["rules"][k] = {"old": a, "new": b}
    cb = {b["id"]: b for b in cur["buildings"]}
    ob = {b["id"]: b for b in old["buildings"]}
    for bid in sorted(cb):
        d, o = {}, ob.get(bid, {})
        for key in ("cost", "price", "cost_ng"):
            if d is not None and cb[bid].get(key) != o.get(key) and key in o:
                d[key] = {"old": o.get(key), "new": cb[bid].get(key)}
        for k in ("day", "ng_mult", "gift"):
            if cb[bid].get(k) != o.get(k) and k in o:
                d[k] = {"old": o.get(k), "new": cb[bid].get(k)}
        if d:
            out["buildings"][bid] = d
    oe = {e["id"]: e for e in r61_old["entries"]}
    for e in r61_cur["entries"]:
        o = oe.get(e["id"], {})
        if o.get("price") != e.get("price") or o.get("unlock_days") != e.get("unlock_days"):
            out["r61"][e["id"]] = {"old": o.get("price"), "new": e.get("price"), "unlock_day": e.get("unlock_day")}
    return out


def coverage_from_buildings(buildings, defs, w, h, grid):
    seen = {}
    cats = Counter()
    counts = Counter()
    for b in buildings:
        bid = b["bid"]
        if bid == "fountain":
            continue
        d = defs.get(bid, {})
        cat = d.get("cat", "?")
        if cat == "road" or bid == "road":
            cat = "road"
        elif bid == "fishery":
            cat = "production_water"
        elif cat == "production":
            cat = "farmland"
        counts[bid] += 1
        ww, hh = int(d.get("w", 1)), int(d.get("h", 1))
        for yy in range(int(b["y"]), int(b["y"]) + hh):
            for xx in range(int(b["x"]), int(b["x"]) + ww):
                if not (0 <= xx < w and 0 <= yy < h):
                    continue
                if grid[yy][xx] != 0 or (xx, yy) in AF.INTERIOR or (xx, yy) in seen:
                    continue
                seen[(xx, yy)] = cat
                cats[cat] += 1
    plaza_empty = sum(1 for c in AF.PLAZA if c not in AF.INTERIOR and c not in seen)
    covered = len(seen)
    return {"covered_land": covered, "effective_buildable": 5052, "coverage_pct": round(100.0 * covered / 5052, 1),
            "by_cat": dict(cats), "remaining_empty": 5052 - covered, "plaza_8x8_empty_cells": plaza_empty,
            "other_whitespace": 5052 - covered - plaza_empty, "counts_bid": dict(sorted(counts.items()))}


def daily_rows(daily, day_stats, eng, n_planned=None):
    rows = []
    for d in daily:
        rows.append({"day": d.get("day"), "funds": d.get("funds"), "gross": d.get("gross_income"),
                     "gross_res": d.get("gross_res"), "gross_shop": d.get("gross_shop"), "spend": d.get("spend"),
                     "pop": d.get("pop"), "stock": d.get("stock"), "buildings": d.get("building_count"),
                     "actions": d.get("actions"), "partial": False})
    rows.append({"day": eng.get("day"), "funds": eng.get("funds"), "gross": (day_stats.get("gross_res", 0) + day_stats.get("gross_shop", 0)),
                 "gross_res": day_stats.get("gross_res"), "gross_shop": day_stats.get("gross_shop"),
                 "spend": day_stats.get("spend"), "pop": eng.get("pop", eng.get("population")),
                 "stock": eng.get("stock"), "buildings": eng.get("buildings"), "actions": day_stats.get("actions"),
                 "partial": True})
    return rows


def base_town(t):
    d = os.path.join(BASE_G, t)
    segs = sorted(glob.glob(os.path.join(d, "report_seg*.json")),
                  key=lambda p: int("".join(c for c in os.path.basename(p) if c.isdigit())))
    el = 0.0
    log_n = log_ok = plan_n = 0
    for sp in segs:
        rep = jload(sp)
        el += rep.get("elapsed_s", 0)
        for a in rep.get("action_log", []):
            log_n += 1
            log_ok += 1 if a.get("ok") else 0
        pp = sp.replace("report_seg", "plan_seg")
        if os.path.exists(pp):
            for dy in jload(pp).get("days", []):
                plan_n += len(dy.get("actions", []))
    last = jload(segs[-1])
    e = last["engine"]
    aud = AF.audit(segs[-1], *AF.load_map(), AF.load_cfg()[1])
    bp = os.path.join(d, "battle_report_r7.json")
    bat = jload(bp) if os.path.exists(bp) else {}
    return {"label": BASE_NAMES[t], "source": "real_player_segmented_run", "segments": len(segs),
            "elapsed_s": round(el, 1), "funds": e["funds"], "stock": e["stock"], "pop": e["pop"],
            "buildings": e["buildings"], "counts_category": last.get("counts_category"),
            "counts_bid": last.get("counts_bid"),
            "daily": daily_rows(last.get("daily") or [], last.get("day_stats") or {}, e),
            "actions_plan": plan_n, "actions_log": log_n, "actions_ok": log_ok,
            "coverage": {k: aud[k] for k in ("covered_land", "effective_buildable", "coverage_pct", "by_cat",
                                             "remaining_empty", "plaza_8x8_empty_cells", "other_whitespace", "counts_bid")},
            "battle_real": pick_battle(bat)}


def pick_battle(b):
    if not b:
        return None
    keys = ("outcome", "ending", "outcomeReason", "durationSeconds", "populationRequested", "populationAllocated",
            "populationBasis", "residentsTotal", "reachableResidents", "strandedResidents", "strandedDuringBattle",
            "rescued", "dissipated", "attacksLanded", "buildingsTotal", "buildingsDestroyed", "buildingsSurvived",
            "residencesTotal", "residencesDestroyed", "shopsTotal", "shopsDestroyed", "heartBuilt", "heartAlive",
            "kiraCasts", "kiraRescued", "waveCount", "seed", "snapshot_id", "realSeconds", "max_resident_views",
            "max_fx", "warnings", "blockedHouses", "invalidReasons", "anomalies")
    out = {k: b.get(k) for k in keys if k in b}
    perf = b.get("perf") or {}
    out["perf"] = {k: perf.get(k) for k in ("frames", "avg_ms", "p95_ms", "p99_ms", "max_ms", "over_33ms", "gc0",
                                            "ws_mb", "draw_calls_avg", "draw_calls_max", "triangles_avg") if k in perf}
    return out


def headless_destroy(s):
    p = os.path.join(NEW_DIR, "day10_sim", "destroy_out", "r8_%s_offline_seed20261217.json" % s)
    if not os.path.exists(p):
        return None
    sm = jload(p)["summary"]
    keys = ("outcome", "ending", "outcomeReason", "durationSeconds", "seed", "residentsTotal", "reachableResidents",
            "strandedResidents", "populationAllocated", "rescued", "dissipated", "rescueRatio", "attacksLanded",
            "buildingsTotal", "buildingsDestroyed", "buildingsSurvived", "residencesTotal", "residencesDestroyed",
            "shopsTotal", "shopsDestroyed", "heartBuilt", "heartAlive", "kiraCasts", "kiraRescued", "waveCount",
            "anomalies", "blockedHouses", "invalidReasons", "conservationOk")
    out = {k: sm.get(k) for k in keys if k in sm}
    out["perCategory"] = sm.get("perCategory")
    out["source"] = "renderless DestroySimulation (Tools/r8/destroy_runner)"
    return out


def new_balanced():
    mp = os.path.join(NEW_DIR, "balanced", "manage", "town_report_management.json")
    rep = jload(mp)
    run = jload(os.path.join(NEW_DIR, "balanced", "manage", "_run.json"))
    plan = jload(os.path.join(ROOT, "docs", "r8", "plans", "plan_balanced.json"))
    e = rep["engine"]
    aud = AF.audit(mp, *AF.load_map(), AF.load_cfg()[1])
    bp = os.path.join(NEW_DIR, "balanced", "battle", "town_report_battle.json")
    brun = jload(os.path.join(NEW_DIR, "balanced", "battle", "_run.json")) if os.path.exists(bp) else None
    return {"label": NEW["balanced"], "source": "real_player_full_run(9days)", "elapsed_s": rep.get("elapsed_s"),
            "run_seconds": run.get("seconds"), "run_fails": run.get("fails"), "real_unchanged": run.get("real_unchanged"),
            "funds": e["funds"], "stock": e["stock"], "pop": e["pop"], "buildings": e["buildings"],
            "counts_category": rep.get("counts_category"), "counts_bid": rep.get("counts_bid"),
            "daily": daily_rows(rep.get("daily") or [], rep.get("day_stats") or {}, e),
            "actions_plan": sum(len(dy.get("actions", [])) for dy in plan["days"]),
            "actions_log": len(rep.get("action_log", [])),
            "actions_ok": sum(1 for a in rep.get("action_log", []) if a.get("ok")),
            "coverage": {k: aud[k] for k in ("covered_land", "effective_buildable", "coverage_pct", "by_cat",
                                             "remaining_empty", "plaza_8x8_empty_cells", "other_whitespace", "counts_bid")},
            "battle_real": pick_battle(jload(bp)["battle"]) if os.path.exists(bp) else None,
            "battle_real_run_seconds": brun.get("seconds") if brun else None,
            "battle_real_fails": brun.get("fails") if brun else None,
            "battle_headless": headless_destroy("balanced")}


def new_offline(s):
    meta = jload(os.path.join(NEW_DIR, s, "offline_save", "savegame_meta.json"))
    save = jload(os.path.join(NEW_DIR, s, "offline_save", "savegame.json"))
    state = json.loads(save["economyR3State"])["engine"]
    plan = jload(os.path.join(ROOT, "docs", "r8", "plans", "plan_%s.json" % s))
    w, h, grid = AF.load_map()
    defs = AF.load_cfg()[1]
    cov = coverage_from_buildings(state["buildings"], defs, w, h, grid)
    eng = {"day": state["day"], "t": state["t"], "funds": state["funds"], "stock": state["stock"],
           "pop": meta["pop"], "buildings": meta["buildings"], "actions": state["actions"],
           "failed_actions": state["failed_actions"]}
    counts_category = {}
    for b in state["buildings"]:
        cat = defs.get(b["bid"], {}).get("cat", "?")
        counts_category[cat] = counts_category.get(cat, 0) + 1
    out = {"label": NEW[s], "source": "offline_econlab_sim_save(t=1079) + real_player_continue_validation",
           "funds": meta["funds"], "stock": meta["stock"], "pop": meta["pop"], "buildings": meta["buildings"],
           "counts_category": counts_category, "counts_bid": cov["counts_bid"],
           "daily": daily_rows(state.get("daily") or [], state.get("day_stats") or {}, eng),
           "actions_plan": sum(len(dy.get("actions", [])) for dy in plan["days"]),
           "actions_ok_sim": sum(len(dy.get("actions", [])) for dy in plan["days"]),
           "engine_failed_actions": state.get("failed_actions"),
           "coverage": {k: cov[k] for k in ("covered_land", "effective_buildable", "coverage_pct", "by_cat",
                                            "remaining_empty", "plaza_8x8_empty_cells", "other_whitespace", "counts_bid")},
           "elapsed_s": None, "save_meta": {k: meta[k] for k in ("kind", "is_real_player_save", "coverage_cells",
                                                                 "coverage_pct", "day_timer", "stop_t")}}
    sp = os.path.join(NEW_DIR, s, "shots", "town_report_management.json")
    if os.path.exists(sp):
        sr = jload(sp)
        e2 = sr["engine"]
        out["player_continue"] = {"shots": sr.get("shots"), "day": sr.get("day"), "t": e2["t"], "funds": e2["funds"],
                                  "stock": e2["stock"], "pop": e2["pop"], "buildings": e2["buildings"],
                                  "matches_offline": abs(e2["funds"] - meta["funds"]) < 0.01 and e2["pop"] == meta["pop"]
                                  and e2["buildings"] == meta["buildings"] and e2["t"] == SAVE_T,
                                  "elapsed_s": sr.get("elapsed_s"),
                                  "run_seconds": jload(os.path.join(NEW_DIR, s, "shots", "_run.json")).get("seconds")}
    bp = os.path.join(NEW_DIR, s, "battle", "town_report_battle.json")
    out["battle_real"] = pick_battle(jload(bp)["battle"]) if os.path.exists(bp) else None
    if os.path.exists(bp):
        brun = jload(os.path.join(NEW_DIR, s, "battle", "_run.json"))
        out["battle_real_run_seconds"] = brun.get("seconds")
        out["battle_real_fails"] = brun.get("fails")
    out["battle_headless"] = headless_destroy(s)
    return out


def main():
    out = {"baseline_sha": BASE_SHA, "params": params(),
           "baseline": {t: base_town(t) for t in "ABC"},
           "new": {"balanced": new_balanced()}}
    for s in ("commercial", "garden"):
        if os.path.exists(os.path.join(NEW_DIR, s, "offline_save", "savegame_meta.json")):
            out["new"][s] = new_offline(s)
    outp = os.path.join(ROOT, "docs", "r8", "compare.json")
    with open(outp, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    for k in ("baseline", "new"):
        for name, r in out[k].items():
            c = r["coverage"]
            rows = r.get("counts_category") or {}
            b = r.get("battle_real") or {}
            h = r.get("battle_headless") or {}
            print("%-5s %-10s %-10s funds=%-9s pop=%-4s bld=%-4s road=%-3s cov=%5.1f%% act=%s/%s t=%-6s real=%s/%s/%s headless=%s/%s/%s" % (
                k[:5], name, r["label"], r["funds"], r["pop"], r["buildings"], rows.get("road", rows.get("road_tiles")),
                c["coverage_pct"], r.get("actions_ok", r.get("actions_ok_sim", "-")), r.get("actions_plan"),
                r.get("elapsed_s"), b.get("outcome"), b.get("ending"), b.get("durationSeconds"),
                h.get("outcome"), h.get("ending"), h.get("durationSeconds")))
    print("written", outp)


if __name__ == "__main__":
    main()
