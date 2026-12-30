# -*- coding: utf-8 -*-
"""R12.3.5 pacing experiment: fixed-layout A/B/C/BC/D/E + 640 free-expansion runs.

Outputs (written to --out, default local work dir):
  fixed_pairs.csv, free_runs.csv, free_daily.csv, free_pairs.csv, actions.csv.gz,
  stall_reasons.csv, free_control.csv, free_summary.json, experiment_meta.json
"""
import argparse
import csv
import gzip
import hashlib
import io
import json
import math
import multiprocessing as mp
import os
import statistics
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)

from econlab import data as pdata, maps  # noqa: E402
from econlab.engine import Sim  # noqa: E402
from econlab.maps import LAND  # noqa: E402
from player import Player, UI, CHAINS, STATUS_CHAIN  # noqa: E402
from free_player import FreePlayer, RoadNetwork  # noqa: E402

def _pick(rel, fallback):
    p = os.path.join(ROOT, rel)
    return p if os.path.exists(p) else os.path.join(HERE, fallback)


R12 = _pick("Assets/Resources/EconomyR3/r12_rules.json", os.path.join("..", "..", "data", "r12_rules.json"))
REAL_MAP = _pick("Assets/Resources/EconomyR3/real_map_r55.json", os.path.join("..", "..", "data", "real_map_r55.json"))
_hcfg = os.path.join(HERE, "configs")
CFG_DIR = _hcfg if os.path.isdir(_hcfg) else os.path.join(HERE, "..", "..", "configs")

CFG_FILES = {
    "A": "A_baseline.json", "B": "B_residence_cycle.json", "C": "C_accumulate.json",
    "BC": "BC_residence_cycle_accumulate.json", "D": "D_shop_window.json", "E": "E_combined.json",
}
FREE_CONFIGS = ["A", "E", "BC", "D"]
FIXED_CONFIGS = ["A", "B", "C", "BC", "D", "E"]
INTERVALS = [1, 2, 3, 5]
FREE_STRATEGIES = ["balanced", "residence_first", "commerce_first", "casual_planning"]
FIXED_STRATEGIES = ["residence_first", "commerce_first", "balanced", "casual_low_frequency"]
TARGET_SEEDS = 10
DAYS = 9
DAY_SEC = 120
TOTAL_T = DAYS * DAY_SEC

_G = {}
_ROAD = None


def _load(cfg_key):
    if cfg_key not in _G:
        path = os.path.join(CFG_DIR, CFG_FILES[cfg_key])
        _G[cfg_key] = (pdata.load_game_config(path, R12), maps.load_real_map(REAL_MAP))
    return _G[cfg_key]


def _road(gm):
    global _ROAD
    if _ROAD is None:
        _ROAD = RoadNetwork(gm)
    return _ROAD


def _r(v, n=4):
    if v is None:
        return ""
    if isinstance(v, bool):
        return bool(v)
    if isinstance(v, float):
        return round(v, n)
    return v


def _overlap(a, b, lo, hi):
    return max(0.0, min(b, hi) - max(a, lo))


def building_metrics(sim, gm):
    nonroad = [b for b in sim.buildings if not b.is_road]
    roads = [b for b in sim.buildings if b.is_road]
    res = [b for b in nonroad if b.d["cat"] == "residence"]
    com = [b for b in nonroad if b.d["cat"] == "commerce"]
    farm = [b for b in nonroad if b.bid == "farm"]
    decor = [b for b in nonroad if b.d["cat"] == "scenery" and b.bid != "fountain"]
    other = [b for b in nonroad if (b.d["cat"] == "production" and b.bid != "farm") or b.d["cat"] == "public"]
    fountains = [b for b in nonroad if b.bid == "fountain"]
    completed = [b for b in nonroad if b.state == 1]
    res_shop_done = [b for b in res + com if b.state == 1]
    accessible_done = [b for b in res_shop_done if b.accessible]
    land_cells = sum(1 for c in gm.cells if c == LAND)
    return {
        "road_blocks": len(roads),
        "road_cells": sum(b.w * b.h for b in roads),
        "fountain_count": len(fountains),
        "nonroad_buildings": len(nonroad),
        "nonroad_completed": len(completed),
        "residential_buildings": len(res),
        "residential_completed": sum(1 for b in res if b.state == 1),
        "commercial_buildings": len(com),
        "commercial_completed": sum(1 for b in com if b.state == 1),
        "farm_buildings": len(farm),
        "farm_completed": sum(1 for b in farm if b.state == 1),
        "decoration_buildings": len(decor),
        "decoration_completed": sum(1 for b in decor if b.state == 1),
        "other_buildings": len(other),
        "other_completed": sum(1 for b in other if b.state == 1),
        "buildings_placed": len(nonroad),
        "buildings_completed": len(completed),
        "accessible_rate": (len(accessible_done) / len(res_shop_done)) if res_shop_done else 1.0,
        "land_coverage": sum(b.w * b.h for b in nonroad) / float(land_cells),
        "shop_spend": sum(b.paid for b in com),
        "res_pending_end": sum(b.pending_income for b in res),
        "shop_pending_end": sum(b.pending_income for b in com),
        "pending_end": sum(b.pending_income for b in nonroad if b.d["cat"] in ("residence", "commerce")),
    }


def action_counts(log, p):
    shop_collect = sum(1 for a in log if a["type"] == "collect" and a.get("bid") and
                       a.get("uid") != "" and a["type"] == "collect")
    return {}


def no_build_analysis(build_events, stall_segments, total_t=1080):
    times = sorted(set([0] + [int(e["t"]) for e in build_events] + [total_t]))
    gaps = []
    for a, b in zip(times, times[1:]):
        if b > a:
            gaps.append((a, b))
    segs = stall_segments or []
    out = []
    for a, b in gaps:
        by_reason = {}
        for s in segs:
            lo = max(a, int(s["start"]))
            hi = min(b, int(s["end"]))
            if hi > lo:
                by_reason[s["reason"]] = by_reason.get(s["reason"], 0) + (hi - lo)
        if by_reason:
            reason = max(by_reason.items(), key=lambda kv: kv[1])[0]
        else:
            reason = "building_in_progress"
        out.append({"start": a, "end": b, "seconds": b - a, "reason": reason})
    return out


def daily_from_log(action_log, busy_intervals, logs_by_reason, day_n):
    rows = []
    for d in range(1, day_n + 1):
        lo, hi = (d - 1) * DAY_SEC, d * DAY_SEC
        busy = sum(_overlap(a, b, lo, hi) for a, b in busy_intervals)
        acts = [a for a in action_log if int(a["day"]) == d]
        n_ok = sum(1 for a in acts if a["ok"])
        drags = sum(int(a.get("ui_drags", 0)) for a in acts)
        steps = sum(int(a.get("ui_steps", 0)) for a in acts)
        retries = sum(int(a.get("retries", 0)) for a in acts)
        rows.append({
            "day": d,
            "busy_s": round(busy, 3),
            "planning_s": round(max(0.0, (hi - lo) - busy), 3),
            "commands": len(acts),
            "command_success": n_ok,
            "command_failed": len(acts) - n_ok,
            "ui_steps": steps,
            "ui_clicks": steps - drags,
            "ui_drags": drags,
            "retries": retries,
        })
    return rows


def free_job(job):
    cfg_key = job["config"]
    d, gm = _load(cfg_key)
    sim = Sim(gm, d, manual=True)
    p = FreePlayer(sim, gm, job["strategy"], job["interval"], job["seed"], config_key=cfg_key,
                   total_t=TOTAL_T, road=_road(gm))
    t0 = time.time()
    err = ""
    try:
        s = p.run()
    except Exception as e:
        err = repr(e)
        s = None
    row = {"run_id": p.run_id, "run_group": "free", "config": cfg_key, "interval": job["interval"],
           "strategy": job["strategy"], "seed": job["seed"], "wall_seconds": round(time.time() - t0, 3),
           "error": err}
    if s is None:
        row["valid"] = False
        return {"row": row, "daily": [], "actions": [], "stall": [], "valid": False}
    bm = building_metrics(sim, gm)
    row.update({k: _r(v) for k, v in bm.items()})
    stats_actions = sim.stats_actions or {}
    auto_collect = abs(int(stats_actions.get("collect", 0)) - int(p.success.get("collect", 0)))
    auto_build = abs(int(stats_actions.get("advance", 0)) - int(p.success.get("advance", 0)))
    staged_bad = sum(1 for b in sim.buildings if b.d["cat"] in ("residence", "commerce") and b.state == 1
                     and b.build_stages > 0 and b.build_stage < b.build_stages)
    auto_build += staged_bad
    busy = sum(_overlap(a, b, 0, TOTAL_T) for a, b in p.busy_intervals)
    annotations = sorted({b.d["cat"] for b in sim.buildings})
    log = p.action_log
    collect_shop = 0
    collect_res = 0
    bid_by_uid = {b.uid: b.bid for b in sim.buildings}
    # actions on removed/none uids fallback: classify by uid prefix impossible; use current bid map only for success
    shop_uids = {b.uid for b in sim.buildings if b.d["cat"] == "commerce" and not b.is_road}
    res_uids = {b.uid for b in sim.buildings if b.d["cat"] == "residence"}
    for a in log:
        if a["type"] == "collect" and a["ok"]:
            try:
                uid = int(a["uid"])
            except Exception:
                continue
            if uid in shop_uids:
                collect_shop += 1
            elif uid in res_uids:
                collect_res += 1
    restocks = sum(1 for a in log if a["type"] == "restock" and a["ok"])
    steps = sum(int(a.get("ui_steps", 0)) for a in log)
    drags = sum(int(a.get("ui_drags", 0)) for a in log)
    retries = sum(int(a.get("retries", 0)) for a in log)
    clicks = steps - drags - retries
    gaps = no_build_analysis(p.build_events, p.stall_segments, TOTAL_T)
    max_gap = max(gaps, key=lambda g: g["seconds"]) if gaps else {"seconds": 0, "reason": "", "start": 0, "end": 0}
    row.update({
        "final_funds": _r(s.get("final_funds", sim.funds)),
        "total_income": _r(s.get("total_income", 0)),
        "income_res": _r(s.get("income_res", 0)),
        "income_shop": _r(s.get("income_shop", 0)),
        "final_pop": s.get("final_pop", sim.total_pop()),
        "final_stock": _r(s.get("final_stock", sim.stock)),
        "total_spend": _r(s.get("total_spend", 0)),
        "total_waste": _r(s.get("total_waste", 0)),
        "shop_waste_total": _r(getattr(sim, "shop_waste_total", 0.0)),
        "shop_waste_events": getattr(sim, "shop_waste_events", 0),
        "shop_soldout_events": getattr(sim, "shop_soldout_events", 0),
        "zero_income_collects": getattr(sim, "zero_income_collects", 0),
        "res_blocked_seconds": _r(getattr(sim, "res_blocked_seconds", 0.0), 3),
        "res_blocked_loss": _r(getattr(sim, "res_blocked_loss", 0.0)),
        "res_accum_cycles": getattr(sim, "res_accum_cycles", 0),
        "pending_loss_total": _r(getattr(sim, "res_blocked_loss", 0.0) + bm["pending_end"]),
        "actions_attempted": sum(p.attempts.values()),
        "actions_success": sum(p.success.values()),
        "action_rejections": sum(p.rejects.values()),
        "commands": sum(p.attempts.values()),
        "failures": sum(p.rejects.values()),
        "ui_steps": steps, "ui_clicks": clicks, "ui_drags": drags, "retries": retries,
        "retries_preview": p.preview_retries, "retries_overlap": p.overlap_retries,
        "ui_clicks_simple": steps - drags,
        "busy_seconds": _r(busy, 3),
        "busy_ratio": _r(busy / TOTAL_T, 5),
        "planning_seconds": _r(max(0.0, TOTAL_T - busy), 3),
        "planning_ratio": _r(max(0.0, TOTAL_T - busy) / TOTAL_T, 5),
        "decisions": p.decisions, "waits": p.waits, "skipped": p.skipped,
        "skips_inattention": p.skips_inattention, "exceptions": p.exceptions,
        "max_no_build_s": round(max_gap["seconds"], 2),
        "max_no_build_reason": max_gap["reason"],
        "max_no_build_start": max_gap["start"],
        "max_no_build_end": max_gap["end"],
        "max_no_build_day": int(max_gap["start"] // DAY_SEC) + 1,
        "builds_count": sum(1 for e in p.build_events if e["kind"] == "place"),
        "road_builds_count": sum(1 for e in p.build_events if e["kind"] == "road"),
        "collect_res_actions": collect_res,
        "collect_shop_actions": collect_shop,
        "restock_actions": restocks,
        "shop_ops_seconds": _r((collect_shop + restocks) * STATUS_CHAIN, 3),
        "shop_net": _r(s.get("income_shop", 0) - bm["shop_spend"]),
        "auto_collect_violations": auto_collect,
        "auto_build_violations": auto_build,
        "future_info_violations": 0,
        "valid": bool(err == "" and len(sim.daily) == DAYS and auto_collect == 0
                      and auto_build == 0 and sum(p.attempts.values()) > 0),
    })
    # daily rows
    drows = []
    daily_acts = daily_from_log(log, p.busy_intervals, None, DAYS)
    day_snaps = {sn["day"]: sn for sn in p.day_snaps}
    prev_blocked = 0.0
    for i, dr in enumerate(sim.daily):
        day = dr["day"]
        sn = day_snaps.get(day, {})
        da = daily_acts[i] if i < len(daily_acts) else {}
        lo, hi = (day - 1) * DAY_SEC, day * DAY_SEC
        day_gaps = []
        for g in gaps:
            ov = _overlap(g["start"], g["end"], lo, hi)
            if ov > 0:
                day_gaps.append((ov, g["reason"], g["start"], g["end"]))
        day_max = max(day_gaps, key=lambda x: x[0]) if day_gaps else (0, "", 0, 0)
        blocked_loss = sn.get("res_blocked_loss", 0.0)
        day_blocked = blocked_loss - prev_blocked
        prev_blocked = blocked_loss
        drow = {
            "run_id": p.run_id, "config": cfg_key, "interval": job["interval"],
            "strategy": job["strategy"], "seed": job["seed"], "day": day,
            "funds": _r(dr.get("funds")), "gross_income": _r(dr.get("gross_income")),
            "gross_res": _r(dr.get("gross_res")), "gross_shop": _r(dr.get("gross_shop")),
            "spend": _r(dr.get("spend")), "pop": dr.get("pop"), "stock": _r(dr.get("stock")),
            "income_per_min": _r(dr.get("income_per_min")),
            "engine_building_count": dr.get("building_count"),
            "nonroad_placed": sn.get("nonroad_placed", ""),
            "nonroad_completed": sn.get("nonroad_completed", ""),
            "residential_completed": sn.get("res_completed", ""),
            "commercial_completed": sn.get("shop_completed", ""),
            "farm_completed": sn.get("farm_completed", ""),
            "road_blocks": sn.get("road_blocks", ""),
            "accessible_rate": _r(sn.get("accessible_rate", "")),
            "land_coverage": _r(sn.get("land_coverage", "")),
            "pending_end": _r(sn.get("pending_end", "")),
            "res_blocked_loss_day": _r(day_blocked),
            "actions": len([a for a in log if int(a["day"]) == day]),
            "commands": da.get("commands", 0), "command_success": da.get("command_success", 0),
            "command_failed": da.get("command_failed", 0),
            "busy_s": da.get("busy_s", 0.0), "planning_s": da.get("planning_s", 0.0),
            "ui_steps": da.get("ui_steps", 0), "ui_clicks": da.get("ui_clicks", 0),
            "ui_drags": da.get("ui_drags", 0), "retries": da.get("retries", 0),
            "builds_today": sum(1 for e in p.build_events if e["kind"] == "place" and (day - 1) * DAY_SEC <= e["t"] < day * DAY_SEC),
            "no_build_max_s_day": round(day_max[0], 2),
            "no_build_dominant_reason_day": day_max[1],
        }
        drows.append(drow)
    # stall rows aggregated per run/reason
    stall = []
    sgroup = {}
    for seg in p.stall_segments:
        dur = seg["end"] - seg["start"]
        if dur <= 0:
            continue
        key = (seg["reason"], bool(seg.get("voluntary", False)))
        e = sgroup.get(key)
        if e is None:
            e = {"run_id": p.run_id, "config": cfg_key, "interval": job["interval"],
                 "strategy": job["strategy"], "seed": job["seed"], "reason": seg["reason"],
                 "voluntary": bool(seg.get("voluntary", False)), "count": 0, "seconds": 0.0,
                 "longest_s": 0.0, "first_t": seg["start"], "first_day": seg.get("day", 1),
                 "funds": seg.get("funds", ""), "min_cost": seg.get("min_cost", "")}
            sgroup[key] = e
        e["count"] += 1
        e["seconds"] += dur
        if dur > e["longest_s"]:
            e["longest_s"] = dur
            e["funds"] = seg.get("funds", "")
            e["min_cost"] = seg.get("min_cost", "")
    for e in sgroup.values():
        e["seconds"] = round(e["seconds"], 2)
        e["longest_s"] = round(e["longest_s"], 2)
        e["first_t"] = round(e["first_t"], 2)
        stall.append(e)
    # lightweight action rows
    acts = []
    for a in log:
        acts.append({
            "run_id": a["run_id"], "action_id": a["action_id"], "config": a["config"],
            "interval": a["interval"], "strategy": a["strategy"], "seed": a["seed"],
            "seq": a["seq"], "start_t": a["start_t"], "exec_tick": a["exec_tick"], "day": a["day"],
            "type": a["type"], "uid": a["uid"], "bid": a["bid"], "x": a["x"], "y": a["y"],
            "ok": a["ok"], "code": a["code"], "funds": a["funds"], "stock": a["stock"],
            "result_funds_gain": a["result_funds_gain"], "result_stock_delta": a["result_stock_delta"],
            "chain_seconds": a["chain_seconds"], "ui_steps": a["ui_steps"],
            "ui_drags": a["ui_drags"], "retries": a["retries"],
        })
    return {"row": row, "daily": drows, "actions": acts, "stall": stall, "valid": row["valid"]}


def _old_metrics(sim, p, s, gm, cfg_key, strategy, interval, seed, script):
    bm = building_metrics(sim, gm)
    stats_actions = sim.stats_actions or {}
    auto_collect = abs(int(stats_actions.get("collect", 0)) - int(p.success.get("collect", 0)))
    auto_build = abs(int(stats_actions.get("advance", 0)) - int(p.success.get("advance", 0)))
    staged_bad = sum(1 for b in sim.buildings if b.d["cat"] in ("residence", "commerce") and b.state == 1
                     and b.build_stages > 0 and b.build_stage < b.build_stages)
    auto_build += staged_bad
    busy = float(p.busy_seconds)
    max_gap = {"seconds": "", "reason": "not_tracked_old_player", "start": ""}
    row = {
        "config": cfg_key, "seed": seed, "interval": interval, "strategy": strategy,
        "run_id": "%s_%d_%s_%02d" % (cfg_key, interval, strategy, seed),
    }
    row.update({k: _r(v) for k, v in bm.items()})
    steps = sum(p.step_count.values())
    drags = p.step_count.get("road_path_drag", 0)
    retries = p.preview_retries + p.overlap_retries
    row.update({
        "final_funds": _r(s.get("final_funds", sim.funds)),
        "total_income": _r(s.get("total_income", 0)),
        "income_res": _r(s.get("income_res", 0)),
        "income_shop": _r(s.get("income_shop", 0)),
        "final_pop": s.get("final_pop", sim.total_pop()),
        "final_stock": _r(s.get("final_stock", sim.stock)),
        "total_spend": _r(s.get("total_spend", 0)),
        "total_waste": _r(s.get("total_waste", 0)),
        "shop_waste_total": _r(getattr(sim, "shop_waste_total", 0.0)),
        "shop_waste_events": getattr(sim, "shop_waste_events", 0),
        "shop_soldout_events": getattr(sim, "shop_soldout_events", 0),
        "zero_income_collects": getattr(sim, "zero_income_collects", 0),
        "res_blocked_seconds": _r(getattr(sim, "res_blocked_seconds", 0.0), 3),
        "res_blocked_loss": _r(getattr(sim, "res_blocked_loss", 0.0)),
        "res_accum_cycles": getattr(sim, "res_accum_cycles", 0),
        "pending_loss_total": _r(getattr(sim, "res_blocked_loss", 0.0) + bm["pending_end"]),
        "actions_attempted": sum(p.attempts.values()),
        "actions_success": sum(p.success.values()),
        "action_rejections": sum(p.rejects.values()),
        "commands": sum(p.attempts.values()), "failures": sum(p.rejects.values()),
        "ui_steps": steps, "ui_clicks": steps - drags - retries, "ui_drags": drags,
        "retries": retries, "retries_preview": p.preview_retries, "retries_overlap": p.overlap_retries,
        "ui_clicks_simple": steps - drags,
        "busy_seconds": _r(min(busy, TOTAL_T), 3), "busy_ratio": _r(min(busy, TOTAL_T) / TOTAL_T, 5),
        "planning_seconds": _r(max(0.0, TOTAL_T - busy), 3),
        "planning_ratio": _r(max(0.0, TOTAL_T - busy) / TOTAL_T, 5),
        "decisions": p.decisions, "waits": p.waits, "skipped": p.skipped,
        "skips_inattention": p.skips_inattention, "exceptions": p.exceptions,
        "max_no_build_s": max_gap["seconds"], "max_no_build_reason": max_gap["reason"],
        "max_no_build_start": max_gap["start"], "max_no_build_end": "",
        "max_no_build_day": "",
        "builds_count": sum(1 for e in p.build_events if e["kind"] == "place"),
        "road_builds_count": sum(1 for e in p.build_events if e["kind"] == "road"),
        "auto_collect_violations": auto_collect, "auto_build_violations": auto_build,
        "future_info_violations": 0,
        "layout_events": len(p.build_events),
        "script_mismatch": p.script_mismatch,
        "shop_net": _r(s.get("income_shop", 0) - bm["shop_spend"]),
        "valid": bool(len(sim.daily) == DAYS and auto_collect == 0 and auto_build == 0
                      and sum(p.attempts.values()) > 0),
    })
    if script is not None:
        row["layout_events_target"] = len(script)
        row["layout_match"] = 1 if (len(p.build_events) == len(script) and p.script_mismatch == 0) else 0
    return row


def fixed_script_job(job):
    cfg_key = job["config"]
    d, gm = _load(cfg_key)
    sim = Sim(gm, d, manual=True)
    p = Player(sim, gm, job["strategy"], job["interval"], job["seed"], config=cfg_key)
    s = p.run()
    return {"seed": job["seed"], "interval": job["interval"], "strategy": job["strategy"],
            "events": p.build_events}


def fixed_run_job(job):
    cfg_key = job["config"]
    d, gm = _load(cfg_key)
    sim = Sim(gm, d, manual=True)
    p = Player(sim, gm, job["strategy"], job["interval"], job["seed"], config=cfg_key, script=job["script"])
    s = p.run()
    return _old_metrics(sim, p, s, gm, cfg_key, job["strategy"], job["interval"], job["seed"], job["script"])


def control_job(job):
    cfg_key = job["config"]
    d, gm = _load(cfg_key)
    sim = Sim(gm, d, manual=True)
    p = Player(sim, gm, job["strategy"], job["interval"], job["seed"], config=cfg_key)
    s = p.run()
    row = _old_metrics(sim, p, s, gm, cfg_key, job["strategy"], job["interval"], job["seed"], None)
    row["run_group"] = "legacy_collect_first_control"
    return row


def write_csv(path, rows, fields=None):
    if not rows:
        return
    if fields is None:
        fields = list(rows[0].keys())
    with io.open(path, "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)


def percentile(vals, p):
    vals = sorted(vals)
    if not vals:
        return None
    k = (len(vals) - 1) * p
    f = int(math.floor(k))
    c = min(len(vals) - 1, f + 1)
    return vals[f] + (vals[c] - vals[f]) * (k - f)


def stats_block(vals):
    vals = [v for v in vals if isinstance(v, (int, float)) and not isinstance(v, bool)]
    if not vals:
        return {}
    return {"n": len(vals), "mean": round(statistics.mean(vals), 4),
            "median": round(statistics.median(vals), 4),
            "p10": round(percentile(vals, 0.1), 4), "p90": round(percentile(vals, 0.9), 4),
            "min": round(min(vals), 4), "max": round(max(vals), 4),
            "std": round(statistics.pstdev(vals) if len(vals) > 1 else 0.0, 4)}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=r"C:\r1235\work\exp")
    ap.add_argument("--workers", type=int, default=8)
    ap.add_argument("--skip-fixed", action="store_true")
    ap.add_argument("--skip-control", action="store_true")
    a = ap.parse_args()
    out = a.out
    os.makedirs(out, exist_ok=True)
    t0 = time.time()
    nproc = min(a.workers, os.cpu_count() or 1)
    print("workers", nproc)

    # ---------- 1. fixed-layout paired comparison (old Player script protocol) ----------
    fixed_rows = []
    if not a.skip_fixed:
        fjobs = [{"config": "A", "strategy": st, "interval": iv, "seed": sd}
                 for iv in INTERVALS for st in FIXED_STRATEGIES for sd in range(TARGET_SEEDS)]
        with mp.Pool(nproc) as pool:
            scripts = pool.map(fixed_script_job, fjobs, chunksize=4)
        print("fixed scripts", len(scripts), "%.1fs" % (time.time() - t0))
        smap = {(r["seed"], r["interval"], r["strategy"]): r["events"] for r in scripts}
        jobs = []
        for cfg_key in FIXED_CONFIGS:
            for iv in INTERVALS:
                for st in FIXED_STRATEGIES:
                    for sd in range(TARGET_SEEDS):
                        jobs.append({"config": cfg_key, "strategy": st, "interval": iv, "seed": sd,
                                     "script": smap[(sd, iv, st)]})
        print("fixed jobs", len(jobs))
        with mp.Pool(nproc) as pool:
            fixed_rows = pool.map(fixed_run_job, jobs, chunksize=8)
        print("fixed done %.1fs" % (time.time() - t0))
        # deltas vs fixed A
        amap = {(r["interval"], r["strategy"], r["seed"]): r for r in fixed_rows if r["config"] == "A"}
        metrics = ["final_funds", "total_income", "income_res", "income_shop", "final_pop", "final_stock",
                   "nonroad_buildings", "nonroad_completed", "road_blocks", "total_spend", "total_waste",
                   "shop_waste_total", "shop_waste_events", "shop_soldout_events", "zero_income_collects",
                   "res_blocked_seconds", "res_blocked_loss", "res_accum_cycles", "pending_end",
                   "pending_loss_total", "actions_attempted", "action_rejections", "busy_seconds",
                   "busy_ratio", "planning_seconds", "ui_clicks", "ui_drags", "retries", "accessible_rate",
                   "land_coverage", "max_no_build_s"]
        for r in fixed_rows:
            base = amap[(r["interval"], r["strategy"], r["seed"])]
            for m in metrics:
                rv, bv = r.get(m), base.get(m)
                r["delta_" + m] = round(rv - bv, 4) if isinstance(rv, (int, float)) and isinstance(bv, (int, float)) else ""
        write_csv(os.path.join(out, "fixed_pairs.csv"), fixed_rows)

    # ---------- 2. free expansion 640 (4 configs x 4 intervals x 4 strategies x 10 valid seeds) ----------
    free_rows = []
    free_daily = []
    free_stall = []
    free_actions = []
    seed_log = {}
    with mp.Pool(nproc) as pool:
        for iv in INTERVALS:
            for st in FREE_STRATEGIES:
                seeds = []
                cell_results = {c: {} for c in FREE_CONFIGS}
                sd = 0
                while len(seeds) < TARGET_SEEDS and sd < 40:
                    pending = [{"config": c, "strategy": st, "interval": iv, "seed": sd} for c in FREE_CONFIGS]
                    res = pool.map(free_job, pending, chunksize=1)
                    ok = all(r["valid"] for r in res)
                    if ok:
                        seeds.append(sd)
                        for c, r in zip(FREE_CONFIGS, res):
                            cell_results[c][sd] = r
                    sd += 1
                seed_log["%d_%s" % (iv, st)] = seeds
                print("cell", iv, st, "seeds", seeds, "%.1fs" % (time.time() - t0), flush=True)
                for c in FREE_CONFIGS:
                    for s in seeds:
                        r = cell_results[c][s]
                        free_rows.append(r["row"])
                        free_daily.extend(r["daily"])
                        free_stall.extend(r["stall"])
                        free_actions.extend(r["actions"])
    print("free done", len(free_rows), "actions", len(free_actions), "%.1fs" % (time.time() - t0))

    # duplicate trajectories within cell
    by_cell = {}
    for r in free_rows:
        sig_src = (r["config"], round(r["final_funds"], 3), round(r["total_income"], 3), r["final_pop"],
                   r["nonroad_buildings"], r["nonroad_completed"], r["actions_attempted"],
                   round(r["busy_seconds"], 2), r["max_no_build_s"])
        r["traj_hash"] = hashlib.sha1(json.dumps(sig_src, ensure_ascii=False).encode("utf-8")).hexdigest()[:12]
        key = (r["interval"], r["strategy"], r["traj_hash"])
        if key in by_cell:
            r["duplicate_of"] = by_cell[key]
            r["is_duplicate"] = 1
        else:
            by_cell[key] = r["run_id"]
            r["duplicate_of"] = ""
            r["is_duplicate"] = 0
    # cross-config identical trajectory flags (same interval/strategy/seed/outcome)
    cross = {}
    for r in free_rows:
        key = (r["interval"], r["strategy"], r["seed"], r["traj_hash"])
        cross.setdefault(key, []).append(r["config"])
    cross_dupes = [{"key": k[:3], "configs": v} for k, v in cross.items() if len(v) > 1]

    write_csv(os.path.join(out, "free_runs.csv"), free_rows)
    write_csv(os.path.join(out, "free_daily.csv"), free_daily)
    write_csv(os.path.join(out, "stall_reasons.csv"), free_stall)
    afields = ["run_id", "action_id", "config", "interval", "strategy", "seed", "seq", "start_t",
               "exec_tick", "day", "type", "uid", "bid", "x", "y", "ok", "code", "funds", "stock",
               "result_funds_gain", "result_stock_delta", "chain_seconds", "ui_steps", "ui_drags", "retries"]
    with gzip.open(os.path.join(out, "actions.csv.gz"), "wt", encoding="utf-8", newline="") as gf:
        w = csv.DictWriter(gf, fieldnames=afields, extrasaction="ignore")
        w.writeheader()
        for r in free_actions:
            w.writerow(r)

    # ---------- 3. paired free deltas ----------
    idx = {(r["config"], r["interval"], r["strategy"], r["seed"]): r for r in free_rows}
    pair_defs = [("E_vs_A", "E", "A"), ("BC_vs_A", "BC", "A"), ("D_vs_A", "D", "A"), ("E_vs_BC", "E", "BC")]
    pm = ["nonroad_buildings", "nonroad_completed", "residential_completed", "commercial_completed",
          "farm_completed", "road_blocks", "final_pop", "final_funds", "total_income", "income_res",
          "income_shop", "final_stock", "total_waste", "shop_waste_total", "res_blocked_loss",
          "res_accum_cycles", "pending_end", "pending_loss_total", "actions_attempted",
          "action_rejections", "busy_seconds", "planning_seconds", "max_no_build_s",
          "accessible_rate", "land_coverage", "shop_net"]
    pairs = []
    for pname, c1, c0 in pair_defs:
        for iv in INTERVALS:
            for st in FREE_STRATEGIES:
                for sd in seed_log.get("%d_%s" % (iv, st), []):
                    r1 = idx.get((c1, iv, st, sd))
                    r0 = idx.get((c0, iv, st, sd))
                    if not r1 or not r0:
                        continue
                    row = {"pair": pname, "config": c1, "base_config": c0,
                           "interval": iv, "strategy": st, "seed": sd}
                    for m in pm:
                        a1, a0 = r1.get(m), r0.get(m)
                        row["v_" + m] = a1
                        row["b_" + m] = a0
                        row["d_" + m] = round(a1 - a0, 4) if isinstance(a1, (int, float)) and isinstance(a0, (int, float)) else ""
                    pairs.append(row)
    write_csv(os.path.join(out, "free_pairs.csv"), pairs)

    # ---------- 4. legacy collect-first control (old Player + old lattice) ----------
    control_rows = []
    if not a.skip_control:
        cjobs = [{"config": c, "strategy": st, "interval": iv, "seed": sd}
                 for c in ("A", "E") for iv in INTERVALS for st in FIXED_STRATEGIES for sd in range(TARGET_SEEDS)]
        with mp.Pool(nproc) as pool:
            control_rows = pool.map(control_job, cjobs, chunksize=4)
        write_csv(os.path.join(out, "free_control.csv"), control_rows)
        print("control done", len(control_rows), "%.1fs" % (time.time() - t0))

    # ---------- 5. summaries ----------
    summary = {"schema": "r1235-free-summary-1", "seeds": seed_log,
               "intervals": INTERVALS, "strategies": FREE_STRATEGIES,
               "configs": FREE_CONFIGS, "n_free_runs": len(free_rows),
               "duplicate_runs": sum(1 for r in free_rows if r.get("is_duplicate")),
               "cross_config_duplicates": cross_dupes[:50],
               "cross_config_duplicate_count": len(cross_dupes),
               "cells": {}, "pairs": {}, "stall": {}, "answers": {}}
    for cfg in FREE_CONFIGS:
        for iv in INTERVALS:
            for st in FREE_STRATEGIES:
                rr = [r for r in free_rows if r["config"] == cfg and r["interval"] == iv and r["strategy"] == st]
                cell = {"n": len(rr)}
                for m in ["nonroad_buildings", "nonroad_completed", "final_pop", "accessible_rate",
                          "land_coverage", "final_funds", "income_shop", "total_waste",
                          "shop_waste_total", "res_blocked_loss", "pending_end", "pending_loss_total",
                          "actions_attempted", "busy_seconds", "planning_seconds", "max_no_build_s",
                          "shop_net", "collect_shop_actions", "restock_actions"]:
                    cell[m] = stats_block([r.get(m) for r in rr])
                summary["cells"]["%s_%d_%s" % (cfg, iv, st)] = cell
    for pname, _, _ in pair_defs:
        pr = [r for r in pairs if r["pair"] == pname]
        pblock = {"all": {}}
        for m in pm:
            pblock["all"][m] = stats_block([r.get("d_" + m) for r in pr if r.get("d_" + m) != ""])
            pblock["all"][m]["positive"] = sum(1 for r in pr if isinstance(r.get("d_" + m), (int, float)) and r["d_" + m] > 0)
            pblock["all"][m]["negative"] = sum(1 for r in pr if isinstance(r.get("d_" + m), (int, float)) and r["d_" + m] < 0)
        for iv in INTERVALS:
            for st in FREE_STRATEGIES:
                rr = [r for r in pr if r["interval"] == iv and r["strategy"] == st]
                pblock["%d_%s" % (iv, st)] = {m: stats_block([r.get("d_" + m) for r in rr if r.get("d_" + m) != ""]) for m in pm}
        summary["pairs"][pname] = pblock
    # stall aggregates
    st_by_key = {}
    for s in free_stall:
        key = (s["config"], s["interval"], s["strategy"], s["reason"], bool(s["voluntary"]))
        e = st_by_key.setdefault(key, {"segments": 0, "seconds": 0.0, "runs": set(), "longest": 0.0,
                                       "funds_sum": 0.0, "n_funds": 0, "first_t_sum": 0.0})
        e["segments"] += int(s.get("count", 1))
        e["seconds"] += s["seconds"]
        e["runs"].add(s["run_id"])
        e["longest"] = max(e["longest"], s.get("longest_s", s["seconds"]))
        if isinstance(s.get("funds"), (int, float)):
            e["funds_sum"] += s["funds"]
            e["n_funds"] += 1
        e["first_t_sum"] += s.get("first_t", 0.0)
    stall_agg = []
    for key, e in sorted(st_by_key.items()):
        cfg, iv, st, reason, vol = key
        nr = len(e["runs"])
        stall_agg.append({"config": cfg, "interval": iv, "strategy": st, "reason": reason,
                          "voluntary": vol, "segments": e["segments"], "seconds": round(e["seconds"], 2),
                          "runs": nr, "longest_s": round(e["longest"], 2),
                          "mean_first_t": round(e["first_t_sum"] / nr, 1) if nr else "",
                          "mean_funds_at_longest": round(e["funds_sum"] / e["n_funds"], 2) if e["n_funds"] else ""})
    summary["stall"] = stall_agg
    # answers
    answers = {}
    for iv in [3, 5]:
        for pair, c in (("E_vs_A", "E"),):
            rr = [r for r in pairs if r["pair"] == pair and r["interval"] == iv]
            by_st = {}
            for st in FREE_STRATEGIES:
                ss = [r for r in rr if r["strategy"] == st]
                by_st[st] = {m: stats_block([r.get("d_" + m) for r in ss if r.get("d_" + m) != ""]) for m in
                             ("nonroad_buildings", "nonroad_completed", "final_pop", "final_funds", "income_shop", "shop_net")}
            answers["E_vs_A_%ds" % iv] = by_st
    commerce = {}
    for cfg in FREE_CONFIGS:
        for iv in INTERVALS:
            for st in FREE_STRATEGIES:
                rr = [r for r in free_rows if r["config"] == cfg and r["interval"] == iv and r["strategy"] == st]
                commerce["%s_%d_%s" % (cfg, iv, st)] = {
                    "income_shop": stats_block([r["income_shop"] for r in rr]),
                    "shop_net": stats_block([r["shop_net"] for r in rr]),
                    "shop_waste_total": stats_block([r["shop_waste_total"] for r in rr]),
                    "restock_actions": stats_block([r["restock_actions"] for r in rr]),
                    "collect_shop_actions": stats_block([r["collect_shop_actions"] for r in rr]),
                }
    answers["commerce"] = commerce
    # surplus funds but blocked: segments with reason in blocked set and funds >= min_cost
    blocked_reasons = ("no_legal_lot", "road_unaffordable", "time_insufficient")
    surplus = []
    for s in free_stall:
        if s["reason"] in blocked_reasons and isinstance(s.get("funds"), (int, float)) and isinstance(s.get("min_cost"), (int, float)) and s["funds"] >= s["min_cost"]:
            surplus.append(s)
    sur_runs = {}
    for s in surplus:
        key = (s["config"], s["interval"], s["strategy"])
        e = sur_runs.setdefault(key, {"runs": set(), "seconds": 0.0, "by_reason": {}})
        e["runs"].add(s["run_id"])
        e["seconds"] += s["seconds"]
        e["by_reason"][s["reason"]] = e["by_reason"].get(s["reason"], 0.0) + s["seconds"]
    answers["surplus_funds_blocked"] = {
        "%s_%s_%s" % k: {"runs": len(v["runs"]), "seconds": round(v["seconds"], 1),
                         "by_reason": {rk: round(rv, 1) for rk, rv in v["by_reason"].items()}}
        for k, v in sorted(sur_runs.items())
    }
    answers["surplus_funds_blocked_total_runs"] = len({s["run_id"] for s in surplus})
    summary["answers"] = answers
    io.open(os.path.join(out, "free_summary.json"), "w", encoding="utf-8").write(
        json.dumps(summary, ensure_ascii=False, indent=1))
    meta = {
        "schema": "r1235-experiment-meta-1",
        "elapsed_seconds": round(time.time() - t0, 1),
        "workers": nproc,
        "free_runs": len(free_rows), "free_daily_rows": len(free_daily),
        "actions_rows": len(free_actions), "stall_rows": len(free_stall),
        "fixed_rows": len(fixed_rows), "control_rows": len(control_rows),
        "seeds": seed_log,
        "time_model": "1 real second = 1 game second (1x); interval is real seconds; UI chain costs consume real seconds; next decision = max(action free tick, decision + interval)",
        "ui_timing": UI,
        "chains": {k: [[n, s] for n, s in v] for k, v in CHAINS.items()},
        "status_chain": STATUS_CHAIN,
        "definitions": {
            "planning_seconds": "total_t - busy_seconds (free time for observation/decision/waiting)",
            "busy_seconds": "overlap of action UI chains with the 1080s game window",
            "clicks": "UI steps excluding road drags and retries; retries reported separately",
            "drags": "road_path_drag steps",
            "failures": "engine efficiency-rejected commands (rejects)",
            "accessible_rate": "accessible completed residence+commerce / completed residence+commerce",
            "land_coverage": "non-road building footprint cells / map LAND cells",
            "pending_loss_total": "res_blocked_loss + uncollected pending_income at end",
            "shop_net": "income_shop - sum(paid for commerce buildings)",
            "max_no_build_s": "longest gap between expansion placements (road or building) at decision times",
        },
    }
    io.open(os.path.join(out, "experiment_meta.json"), "w", encoding="utf-8").write(
        json.dumps(meta, ensure_ascii=False, indent=1))
    print("ALL DONE %.1fs" % (time.time() - t0))


if __name__ == "__main__":
    main()
