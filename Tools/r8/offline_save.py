# -*- coding: utf-8 -*-
"""R8: offline day-9 savegame + day10 snapshot from the econlab reference engine (no Player run).

The engine state uses schema econlab-state-2, the same serialization the Unity game writes
(EconomyR3Runtime.FillSaveData -> ER3Engine.ExportState) and restores (ER3Engine.FromState).
"""
import hashlib
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Tools", "r7"))
import econ_r8 as E  # noqa: E402
import audit_final as AF  # noqa: E402
from sim_core import load_data, load_map, FX, FY  # noqa: E402
from make_plans import MIN_CASH  # noqa: E402

STOP_T = 1079  # engine.t at real day-9 save (day timer ~0.2s left)
OUT_ROOT = os.path.join(ROOT, "_r8verify")
UNLOCK_SRC = os.path.join(ROOT, "docs", "r8", "unlock_names_day9.json")
UNLOCK_REAL = os.path.join(ROOT, "_r8verify", "balanced", "save_day9", "savegame.json")


def sha256_file(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def norm(o):
    if isinstance(o, bool) or o is None or isinstance(o, str):
        return o
    if isinstance(o, (int, float)):
        return float(o)
    if isinstance(o, list):
        return [norm(x) for x in o]
    if isinstance(o, dict):
        return {k: norm(v) for k, v in o.items()}
    return o


def unlock_names():
    if os.path.exists(UNLOCK_SRC):
        return json.load(open(UNLOCK_SRC, encoding="utf-8"))
    names = json.load(open(UNLOCK_REAL, encoding="utf-8-sig"))["unlockedBuildingNames"]
    os.makedirs(os.path.dirname(UNLOCK_SRC), exist_ok=True)
    json.dump(names, open(UNLOCK_SRC, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    return names


def register_real_map():
    import econlab.maps as ML
    gm = load_map()
    ML._GEN["unity_sample_scene"] = lambda seed: (gm.w, gm.h, list(gm.cells))
    ML.FOUNTAIN_POS["unity_sample_scene"] = (FX, FY)


def coverage_of(state, defs, w, h, grid):
    seen = set()
    for b in state["buildings"]:
        if b["bid"] == "fountain":
            continue
        d = defs.get(b["bid"], {})
        for yy in range(b["y"], b["y"] + int(d.get("h", 1))):
            for xx in range(b["x"], b["x"] + int(d.get("w", 1))):
                if grid[yy][xx] != 0 or (xx, yy) in AF.INTERIOR:
                    continue
                seen.add((xx, yy))
    return len(seen)


def build_sim(strategy, data, stop_t=STOP_T):
    res = E.run_sim(strategy, policy="order", data=data, min_cash=MIN_CASH[strategy], stop_t=stop_t)
    sim = res["sim"]
    if sim.t != stop_t or sim.day != 9:
        raise RuntimeError("unexpected stop state t=%s day=%s" % (sim.t, sim.day))
    if res["left_primary"] or res["left_decor"]:
        raise RuntimeError("incomplete plan: %s/%s" % (len(res["left_primary"]), len(res["left_decor"])))
    return res, sim


def write_save(strategy, sim, unlock, sub="offline_save", kind="offline_simulation_save", day_timer=None):
    state = sim.export_state()
    register_real_map()
    from econlab.engine import Sim
    sim2 = Sim.from_state(json.loads(json.dumps(state)), load_data())
    same = norm(sim2.export_state()) == norm(state)
    if not same:
        raise RuntimeError("python state round-trip mismatch")
    w, h, grid = AF.load_map()
    defs = AF.load_cfg()[1]
    cov = coverage_of(state, defs, w, h, grid)
    now = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
    day = sim.day
    if day_timer is None:
        day_timer = round(120.0 - ((sim.t - (day - 1) * 120) + 0.8), 3)
    root = {
        "r3_version": 1,
        "config_version": "r2_rec",
        "config_schema": "economy-r3-config-1",
        "map_kind": "unity_sample_scene",
        "map_hash": state["map"]["terrain_hash"],
        "engine": state,
        "day_timer": day_timer,
        "day_duration": 120,
        "saved_at_utc": now,
    }
    placed = [{
        "buildingName": b["bid"], "gridX": b["x"], "gridY": b["y"], "currentState": 3,
        "timer": 0.0, "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": 0,
    } for b in state["buildings"]]
    save = {
        "version": 4, "day": day, "money": int(math.floor(sim.funds)), "goods": int(math.floor(sim.stock)),
        "population": sim.total_pop(), "placedBuildings": placed, "unlockedBuildingNames": unlock,
        "isNewGamePlus": False, "suggestionCount": 0, "misleadingSuggestionCount": 0,
        "misleadingSuggestionTexts": [], "economyR3State": json.dumps(root, ensure_ascii=False, separators=(",", ":")),
    }
    out = os.path.join(OUT_ROOT, strategy, sub)
    os.makedirs(out, exist_ok=True)
    sp = os.path.join(out, "savegame.json")
    with open(sp, "w", encoding="utf-8") as f:
        json.dump(save, f, ensure_ascii=False)
    meta = {
        "strategy": strategy, "kind": kind, "is_real_player_save": False,
        "generated_by": "Tools/r8/offline_save.py",
        "engine": "econlab reference engine (schema econlab-state-2, same as ER3Engine.ExportState)",
        "actions": "r2_rec config, formal place/road rules, no direct funds/pop edits",
        "stop_t": sim.t, "day": day, "day_timer": root["day_timer"],
        "funds": round(sim.funds, 2), "stock": round(sim.stock, 2), "pop": sim.total_pop(),
        "buildings": len(state["buildings"]), "coverage_cells": cov, "effective_buildable": 5052,
        "coverage_pct": round(100.0 * cov / 5052, 1),
        "config_sha256": sha256_file(os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")),
        "r61_sha256": sha256_file(os.path.join(ROOT, "Assets", "Resources", "R61", "r61_decoration_economy.json")),
        "save_sha256": sha256_file(sp), "python_roundtrip": same, "created_utc": now,
        "day_timer_overridden": kind == "offline_simulation_view_save" and abs(day_timer - round(120.0 - ((sim.t - (day - 1) * 120) + 0.8), 3)) > 0.01,
        "note": "离线模拟存档：由 econlab 参考引擎逐 tick 模拟生成，格式与正式存档一致；不是实机 Player 写入。",
    }
    json.dump(meta, open(os.path.join(out, "savegame_meta.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    return state, sim, meta


def write_snapshot(strategy, state, sim):
    import export_day9_town as ET
    import convert_day9_to_day10 as CV
    out = os.path.join(OUT_ROOT, strategy, "offline_save")
    raw = {
        "strategy": strategy, "source_kind": "formal_engine_simulation",
        "engine": state, "flow": state["flow"], "daily": state["daily"],
        "summary": {"population": sim.total_pop()},
        "meta": {"method": "econlab reference engine tick-by-tick (R8 offline_save.py), stop_t=1079",
                 "no_direct_edits": True, "map_hash": state["map"]["terrain_hash"],
                 "config_version": "r2_rec", "decoration_config": "temp-20261217"},
    }
    rawp = os.path.join(out, "day9_raw_%s.json" % strategy)
    json.dump(raw, open(rawp, "w", encoding="utf-8"), ensure_ascii=False)
    townp = os.path.join(out, "day9_town_%s.json" % strategy)
    ET.export_raw(rawp, townp, ET.defs())
    src = json.load(open(townp, encoding="utf-8"))
    src["_file"] = "formal_%s.json" % strategy
    map_data = json.load(open(CV.MAP_PATH, encoding="utf-8-sig"))
    snap, check = CV.formal_snapshot(src, map_data)
    tag = {"balanced": "均衡型", "commercial": "紧凑商业型", "garden": "住宅花园型"}.get(strategy, strategy)
    snap["id"] = "r8_%s_offline" % strategy
    snap["title"] = "R8 第九日 · %s（离线参考引擎模拟，非实机）" % tag
    snap["note"] = "R8 offline day-9 state from econlab reference engine (schema econlab-state-2, 与正式存档同格式)；未改写建筑/人口/资金。"
    snap["source"] = "r8_offline_save:" + strategy
    # mirror live_day10 snapshot per-residence pop from computed engine state
    pop_by_uid = {b.uid: int(round(b.b.get("pop", 0) or 0)) for b in sim.buildings}
    for b in snap["buildings"]:
        if b.get("kind") == "residence":
            b["pop"] = pop_by_uid.get(b.get("uid"), b.get("capacity", 0))
            b["popBasis"] = "explicit"
        else:
            b.setdefault("capacity", 0)
            b["pop"] = 0
            b["popBasis"] = ""
    sdir = os.path.join(OUT_ROOT, "day10_sim", "snapshots")
    os.makedirs(sdir, exist_ok=True)
    sp = os.path.join(sdir, "r8_%s_offline.json" % strategy)
    with open(sp, "w", encoding="utf-8") as f:
        json.dump(snap, f, ensure_ascii=False, separators=(",", ":"))
    v = CV.verify_formal(src, snap, check)
    return sp, v


def main():
    data = load_data()
    unlock = unlock_names()
    names = sys.argv[1:] or ["commercial", "garden"]
    for s in names:
        res, sim = build_sim(s, data)
        state, sim, meta = write_save(s, sim, unlock)
        snap_path, v = write_snapshot(s, state, sim)
        print("==", s, "funds", meta["funds"], "stock", meta["stock"], "pop", meta["pop"], "buildings", meta["buildings"],
              "cov %d (%.2f%%)" % (meta["coverage_cells"], meta["coverage_pct"]))
        print("   snapshot", os.path.basename(snap_path), "n", v["buildings_in_snapshot"], "by_kind", v["by_kind"],
              "cap", v["residence_capacity"], "road_match", v["road_cells_match"], "heart", v["hasHeartOfSea"])


if __name__ == "__main__":
    main()
