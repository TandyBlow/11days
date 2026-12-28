# -*- coding: utf-8 -*-
"""r1222b1-snapshot-1: Python-side snapshot builder, schema validator, Unity/Python diff."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

TOP_KEYS = ["schema", "source", "generated_at", "build_sha", "git_head", "run_id", "day", "t",
            "money", "stock", "population", "buildings", "roads", "occupancy", "building_states",
            "income", "expenses", "construction_queue", "actions", "ui_interactions", "deny_reasons",
            "action_log"]
BUILDING_KEYS = ["uid", "bid", "rot", "x", "y", "w", "h", "state", "finish_at", "paid",
                 "accessible", "income_total", "day_income", "crop"]
ROAD_KEYS = ["uid", "x", "y", "w", "h", "cells", "root_cells", "root_connected"]
ACTION_KEYS = ["seq", "real_t", "t", "engine_t", "day", "actor", "action_type", "bid", "uid", "x", "y",
               "rot", "success", "deny_reason", "deny_layer", "ui_op_id", "ui_start_s", "ui_end_s", "detail"]
UIOP_KEYS = ["ui_op_id", "action_type", "sub_type", "layer", "bid", "x", "y", "rot", "day", "t",
             "engine_t_start", "engine_t_end", "ui_start_s", "inject_s", "ui_response_s", "driver_wait_s",
             "ui_end_s", "success", "deny_reason", "deny_layer", "detail"]
ACTION_TYPES = ["building_place", "road_block_place", "road_path_drag", "crop_switch", "move", "demolish",
                "ui_navigation", "ui_catalog_open", "ui_card_select", "ui_camera_pan", "ui_preview", "ui_confirm"]
DENY_LAYERS = ["engine_deny", "ui_preview_failed", "catalog_or_card_failed", "camera_pan_failed",
               "driver_failed", "funds", "locked", "terrain_or_occupancy"]
ACTORS = ["engine", "player", "strategy"]


def python_snapshot(sim, action_log=None, run_id="", build_sha=None, git_head=None, generated_at=None, source="python"):
    """Build the same schema from a Python econlab Sim. Driver-side fields stay null."""
    blds = sorted(sim.buildings, key=lambda b: b.uid)
    buildings, roads, constructing, active, queue = [], [], [], [], []
    by_bid, by_cat = {}, {}
    W = sim.w
    for b in blds:
        buildings.append({
            "uid": b.uid, "bid": b.bid, "rot": 0, "x": b.x, "y": b.y, "w": b.w, "h": b.h,
            "state": b.state, "finish_at": b.finish_at, "paid": round(float(b.paid), 6),
            "accessible": bool(b.accessible), "income_total": round(float(b.income_total), 6),
            "day_income": round(float(b.day_income), 6), "crop": b.crop,
        })
        (constructing if b.state == 0 else active).append(b.uid)
        if b.state == 0 and not b.is_road:
            queue.append({"uid": b.uid, "bid": b.bid, "finish_at": b.finish_at})
        by_bid[b.bid] = by_bid.get(b.bid, 0) + 1
        cat = (b.d or {}).get("cat") or "public"
        by_cat[cat] = by_cat.get(cat, 0) + 1
        if b.is_road:
            cells = list(b.road_cells or [])
            root = sum(1 for i in cells if i in sim.root_set)
            roads.append({"uid": b.uid, "x": b.x, "y": b.y, "w": b.w, "h": b.h, "cells": cells,
                          "root_cells": root, "root_connected": root > 0})
    queue.sort(key=lambda q: q["finish_at"])

    legal = L.C.legal_cells()[2]
    cell_owner = []
    cat_counts = {"road": 0, "residence": 0, "commerce": 0, "production": 0, "public": 0, "scenery": 0}
    occupied = 0
    for i in range(W * sim.h):
        if i not in legal:
            cell_owner.append(-1)
            continue
        owner = sim.occ[i]
        cell_owner.append(owner)
        if owner >= 0:
            occupied += 1
            ob = sim.by_uid.get(owner)
            cat = (ob.d or {}).get("cat") or "public" if ob is not None else "public"
            if cat not in cat_counts:
                cat = "public"
            cat_counts[cat] += 1

    ds = sim.day_stats or {}
    flow = sim.flow
    log = list(action_log) if action_log is not None else None
    engine_by_type, player_by_type, strategy_by_type = {}, {}, {}
    strategy_failed = 0
    if log is not None:
        for r in log:
            m = engine_by_type if r.get("actor") == "engine" else (player_by_type if r.get("actor") == "player" else strategy_by_type)
            t = r.get("action_type", "")
            m[t] = m.get(t, 0) + 1
            if r.get("actor") == "strategy" and not r.get("success"):
                strategy_failed += 1
    ui_by_type = {}
    if log is not None:
        for r in log:
            if r.get("actor") == "player":
                ui_by_type[r.get("action_type", "")] = ui_by_type.get(r.get("action_type", ""), 0) + 1

    return {
        "schema": L.SCHEMA, "source": source,
        "generated_at": generated_at or ("python-replay t=%s" % sim.t),
        "build_sha": build_sha, "git_head": git_head, "run_id": run_id,
        "day": sim.day, "t": sim.t,
        "money": round(float(sim.funds), 6), "stock": round(float(sim.stock), 6),
        "population": int(sim.total_pop()),
        "buildings": buildings, "roads": roads,
        "occupancy": {"legal_cells": len(legal), "occupied": occupied, "by_category": cat_counts,
                      "grid_w": sim.w, "grid_h": sim.h, "cells": cell_owner,
                      "note": "cells[i] = building uid or -1 (y*grid_w+x); non-legal terrain/plaza cells are -1"},
        "building_states": {"constructing_uids": constructing, "active_uids": active,
                            "counts": {"total": len(blds), "active": len(active), "constructing": len(constructing),
                                       "by_bid": by_bid, "by_category": by_cat}},
        "income": {"cumulative": round(flow["income_res"] + flow["income_shop"], 6),
                   "res": round(flow["income_res"], 6), "shop": round(flow["income_shop"], 6),
                   "day_income": round(ds.get("gross_res", 0.0) + ds.get("gross_shop", 0.0), 6),
                   "day_res": round(ds.get("gross_res", 0.0), 6), "day_shop": round(ds.get("gross_shop", 0.0), 6),
                   "by_type": {k: round(v, 6) for k, v in (ds.get("income_by_type") or {}).items()},
                   "note": "by_type: Python day_stats keys by bid; Unity day_stats income_by_type (same source)"},
        "expenses": {"cumulative_spend": round(flow["spend"], 6), "cumulative_refund": round(flow["refund"], 6),
                     "day_spend": round(ds.get("spend", 0.0), 6), "day_refund": round(ds.get("refund", 0.0), 6),
                     "by_type": {k: round(v, 4) for k, v in (ds.get("spend_by_type") or {}).items()},
                     "note": "by_type: Python day_stats rounds to 3dp in daily row; here raw"},
        "construction_queue": queue,
        "actions": {"engine_total": int(sim.actions), "engine_failed": int(sim.failed_actions),
                    "engine_today": int(ds.get("actions", 0)),
                    "engine_by_type": engine_by_type if log is not None else None,
                    "player_interactions": (sum(1 for r in log if r.get("actor") == "player") if log is not None else None),
                    "player_by_type": player_by_type if log is not None else None,
                    "strategy_calls": (sum(1 for r in log if r.get("actor") == "strategy") if log is not None else None),
                    "strategy_failed": strategy_failed if log is not None else None,
                    "strategy_by_type": strategy_by_type if log is not None else None,
                    "note": "engine_* from Sim; player/strategy counted from the supplied Unity action log"},
        "ui_interactions": {"total": None, "by_type": ui_by_type if log is not None else None, "samples": None,
                            "note": "UI ops are driver-side; Python mirrors player action_log counts only"},
        "deny_reasons": {"counts": None, "total": None, "wait_funds_s_total": None, "wait_funds_s_by_day": None,
                         "note": "driver-side timers; not available in Python replay"},
        "action_log": log,
    }


def _keys_missing(d, keys, where, errs):
    for k in keys:
        if k not in d:
            errs.append("%s missing key %s" % (where, k))


def validate_snapshot(snap, strict_driver=True):
    """Return list of schema errors (empty = valid). strict_driver requires non-null driver fields (Unity)."""
    errs = []
    if not isinstance(snap, dict):
        return ["snapshot is not an object"]
    _keys_missing(snap, TOP_KEYS, "top", errs)
    if snap.get("schema") != L.SCHEMA:
        errs.append("schema=%r want %r" % (snap.get("schema"), L.SCHEMA))
    if snap.get("source") not in ("unity", "python"):
        errs.append("source=%r" % snap.get("source"))
    for k in ("day", "t", "money", "population"):
        if not isinstance(snap.get(k), (int, float)):
            errs.append("top.%s not numeric: %r" % (k, snap.get(k)))
    blds = snap.get("buildings")
    if not isinstance(blds, list):
        errs.append("buildings not list")
        blds = []
    uids = set()
    for i, b in enumerate(blds):
        _keys_missing(b, BUILDING_KEYS, "buildings[%d]" % i, errs)
        if b.get("uid") in uids:
            errs.append("duplicate building uid %r" % b.get("uid"))
        uids.add(b.get("uid"))
    for i, r in enumerate(snap.get("roads") or []):
        _keys_missing(r, ROAD_KEYS, "roads[%d]" % i, errs)
        if not r.get("cells"):
            errs.append("roads[%d] empty cells" % i)
    occ = snap.get("occupancy") or {}
    _keys_missing(occ, ["legal_cells", "occupied", "by_category", "grid_w", "grid_h", "cells", "note"], "occupancy", errs)
    if isinstance(occ.get("cells"), list) and isinstance(occ.get("grid_w"), int) and isinstance(occ.get("grid_h"), int):
        if len(occ["cells"]) != occ["grid_w"] * occ["grid_h"]:
            errs.append("occupancy.cells len %d != %d" % (len(occ["cells"]), occ["grid_w"] * occ["grid_h"]))
        else:
            occ_n = sum(1 for c in occ["cells"] if isinstance(c, int) and c >= 0)
            if occ_n != occ.get("occupied"):
                errs.append("occupancy.occupied %r != count(cells>=0) %d" % (occ.get("occupied"), occ_n))
    bs = snap.get("building_states") or {}
    _keys_missing(bs, ["constructing_uids", "active_uids", "counts"], "building_states", errs)
    for k in ("income", "expenses"):
        _keys_missing(snap.get(k) or {}, {"income": ["cumulative", "res", "shop", "day_income", "day_res", "day_shop", "by_type"],
                                           "expenses": ["cumulative_spend", "cumulative_refund", "day_spend", "day_refund", "by_type"]}[k], k, errs)
    for i, q in enumerate(snap.get("construction_queue") or []):
        _keys_missing(q, ["uid", "bid", "finish_at"], "construction_queue[%d]" % i, errs)
    act = snap.get("actions") or {}
    _keys_missing(act, ["engine_total", "engine_failed", "engine_today", "engine_by_type", "player_interactions",
                        "player_by_type", "strategy_calls", "strategy_failed", "strategy_by_type", "note"], "actions", errs)
    ui = snap.get("ui_interactions") or {}
    _keys_missing(ui, ["total", "by_type", "samples"], "ui_interactions", errs)
    dr = snap.get("deny_reasons") or {}
    _keys_missing(dr, ["counts", "total", "wait_funds_s_total", "wait_funds_s_by_day"], "deny_reasons", errs)
    if strict_driver:
        if snap.get("source") == "unity":
            if not snap.get("build_sha") or not snap.get("git_head"):
                errs.append("build_sha/git_head missing on unity snapshot")
            if ui.get("total") is None or dr.get("total") is None or act.get("player_interactions") is None:
                errs.append("driver counters null on unity snapshot")
            if not isinstance(snap.get("action_log"), list):
                errs.append("action_log not list")
            for i, o in enumerate(ui.get("samples") or []):
                _keys_missing(o, UIOP_KEYS, "ui_interactions.samples[%d]" % i, errs)
        for i, a in enumerate(snap.get("action_log") or []):
            _keys_missing(a, ACTION_KEYS, "action_log[%d]" % i, errs)
            if a.get("action_type") not in ACTION_TYPES:
                errs.append("action_log[%d] bad action_type %r" % (i, a.get("action_type")))
            if a.get("actor") not in ACTORS:
                errs.append("action_log[%d] bad actor %r" % (i, a.get("actor")))
            if a.get("deny_layer") is not None and a.get("deny_layer") not in DENY_LAYERS:
                errs.append("action_log[%d] bad deny_layer %r" % (i, a.get("deny_layer")))
            if a.get("success") is False and not a.get("deny_reason"):
                errs.append("action_log[%d] failed without deny_reason" % i)
    return errs


def _num_eq(a, b, tol):
    if a is None or b is None:
        return a == b
    if isinstance(a, bool) or isinstance(b, bool):
        return a == b
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        return abs(float(a) - float(b)) <= tol * max(1.0, abs(float(a)), abs(float(b)))
    return a == b


def compare_snapshots(unity, py, money_tol=0.002, num_tol=0.002):
    """Field-by-field diff Unity vs Python snapshot. Returns {ok, diffs[], checked}."""
    diffs = []
    checked = 0

    def cmp(path, a, b, tol):
        nonlocal checked
        checked += 1
        if not _num_eq(a, b, tol):
            diffs.append({"path": path, "unity": a, "python": b})

    for k in ("day", "t", "source"):
        if k == "source":
            continue
        cmp(k, unity.get(k), py.get(k), 0)
    for k in ("money", "stock"):
        cmp(k, unity.get(k), py.get(k), money_tol)
    cmp("population", unity.get("population"), py.get("population"), 0)
    ub = {b["uid"]: b for b in unity.get("buildings") or []}
    pb = {b["uid"]: b for b in py.get("buildings") or []}
    if sorted(ub) != sorted(pb):
        diffs.append({"path": "buildings.uids", "unity": sorted(ub), "python": sorted(pb)})
    for uid in sorted(set(ub) & set(pb)):
        for k in BUILDING_KEYS:
            if k in ("income_total", "day_income", "paid"):
                cmp("buildings[%d].%s" % (uid, k), ub[uid].get(k), pb[uid].get(k), num_tol)
            elif k == "rot":
                cmp("buildings[%d].rot" % uid, ub[uid].get(k), pb[uid].get(k), 0)
            else:
                cmp("buildings[%d].%s" % (uid, k), ub[uid].get(k), pb[uid].get(k), 0)
    ur = {r["uid"]: r for r in unity.get("roads") or []}
    pr = {r["uid"]: r for r in py.get("roads") or []}
    if sorted(ur) != sorted(pr):
        diffs.append({"path": "roads.uids", "unity": sorted(ur), "python": sorted(pr)})
    for uid in sorted(set(ur) & set(pr)):
        for k in ("x", "y", "w", "h", "root_cells", "root_connected"):
            cmp("roads[%d].%s" % (uid, k), ur[uid].get(k), pr[uid].get(k), 0)
        cmp("roads[%d].cells" % uid, ur[uid].get("cells"), pr[uid].get("cells"), 0)
    uo, po = unity.get("occupancy") or {}, py.get("occupancy") or {}
    for k in ("legal_cells", "occupied", "by_category", "grid_w", "grid_h"):
        cmp("occupancy.%s" % k, uo.get(k), po.get(k), 0)
    uc, pc = uo.get("cells") or [], po.get("cells") or []
    if len(uc) != len(pc):
        diffs.append({"path": "occupancy.cells.len", "unity": len(uc), "python": len(pc)})
    else:
        bad = [i for i in range(len(uc)) if uc[i] != pc[i]]
        checked += 1
        if bad:
            diffs.append({"path": "occupancy.cells", "mismatch": len(bad), "head": [(i % uo.get("grid_w", 0), i // uo.get("grid_w", 1), uc[i], pc[i]) for i in bad[:12]]})
    for k in ("constructing_uids", "active_uids"):
        cmp("building_states.%s" % k, (unity.get("building_states") or {}).get(k), (py.get("building_states") or {}).get(k), 0)
    cpath = "building_states.counts"
    cmp(cpath + ".total", (unity.get("building_states") or {}).get("counts", {}).get("total"),
        (py.get("building_states") or {}).get("counts", {}).get("total"), 0)
    cmp(cpath + ".by_bid", (unity.get("building_states") or {}).get("counts", {}).get("by_bid"),
        (py.get("building_states") or {}).get("counts", {}).get("by_bid"), 0)
    cmp(cpath + ".by_category", (unity.get("building_states") or {}).get("counts", {}).get("by_category"),
        (py.get("building_states") or {}).get("counts", {}).get("by_category"), 0)
    ui_, pi_ = unity.get("income") or {}, py.get("income") or {}
    for k in ("cumulative", "res", "shop", "day_income", "day_res", "day_shop"):
        cmp("income.%s" % k, ui_.get(k), pi_.get(k), num_tol)
    ubt, pbt = ui_.get("by_type") or {}, pi_.get("by_type") or {}
    for k in sorted(set(ubt) | set(pbt)):
        cmp("income.by_type.%s" % k, ubt.get(k, 0.0), pbt.get(k, 0.0), num_tol)
    ue, pe = unity.get("expenses") or {}, py.get("expenses") or {}
    for k in ("cumulative_spend", "cumulative_refund", "day_spend", "day_refund"):
        cmp("expenses.%s" % k, ue.get(k), pe.get(k), num_tol)
    uet, pet = ue.get("by_type") or {}, pe.get("by_type") or {}
    for k in sorted(set(uet) | set(pet)):
        cmp("expenses.by_type.%s" % k, uet.get(k, 0.0), pet.get(k, 0.0), num_tol)
    uq = [(q["uid"], q["bid"], q["finish_at"]) for q in unity.get("construction_queue") or []]
    pq = [(q["uid"], q["bid"], q["finish_at"]) for q in py.get("construction_queue") or []]
    cmp("construction_queue", uq, pq, 0)
    ua, pa = unity.get("actions") or {}, py.get("actions") or {}
    skipped = []
    for k in ("engine_total", "engine_failed", "engine_today", "engine_by_type", "player_interactions",
              "player_by_type", "strategy_calls", "strategy_failed", "strategy_by_type"):
        if pa.get(k) is None and py.get("source") == "python":
            skipped.append("actions.%s" % k)
            continue
        cmp("actions.%s" % k, ua.get(k), pa.get(k), 0)
    cmp("ui_interactions.total", (unity.get("ui_interactions") or {}).get("total"),
        sum((unity.get("ui_interactions") or {}).get("by_type", {}).values()), 0)
    return {"ok": not diffs, "checked": checked, "diff_count": len(diffs), "diffs": diffs, "skipped": skipped}


def main():
    cmd = sys.argv[1] if len(sys.argv) > 1 else "validate"
    if cmd == "validate":
        snap = L.load_json(sys.argv[2])
        errs = validate_snapshot(snap)
        print(json.dumps({"file": sys.argv[2], "ok": not errs, "errors": errs[:40]}, ensure_ascii=False))
        sys.exit(0 if not errs else 1)
    if cmd == "compare":
        u, p = L.load_json(sys.argv[2]), L.load_json(sys.argv[3])
        res = compare_snapshots(u, p)
        print(json.dumps(res, ensure_ascii=False)[:4000])
        sys.exit(0 if res["ok"] else 1)
    print("usage: snapshot.py validate <file> | compare <unity.json> <python.json>")
    sys.exit(2)


if __name__ == "__main__":
    main()
