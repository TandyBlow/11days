# -*- coding: utf-8 -*-
"""R8.1 Part 1: 2x2 cross comparison (economy params x build plan), fixed + delayed modes."""
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import core as C  # noqa: E402

OUT = os.path.join(C.ROOT, "docs", "r81", "out")
GROUPS = [
    ("A", "old", "orig", ["A", "B", "C"], "原版经济参数 + 原版建设计划"),
    ("B", "old", "r8", ["balanced", "commercial", "garden"], "原版经济参数 + R8 建设计划"),
    ("C", "r8", "orig", ["A", "B", "C"], "R8 经济参数 + 原版建设计划"),
    ("D", "r8", "r8", ["balanced", "commercial", "garden"], "R8 经济参数 + R8 建设计划"),
]
LABEL = {"A": "普通玩家", "B": "海边风景", "C": "规划者",
         "balanced": "均衡型", "commercial": "紧凑商业型", "garden": "住宅花园型"}


def plan_stats(plan):
    n_place = n_road_ops = n_road_cells = n_move = 0
    days = {}
    for d in plan["days"]:
        acts = d["actions"]
        pc = sum(1 for a in acts if a["op"] == "place")
        ro = sum(1 for a in acts if a["op"] == "road")
        rc = sum(len({tuple(c) for c in a["cells"]}) for a in acts if a["op"] == "road")
        mv = sum(1 for a in acts if a["op"] == "move")
        n_place += pc; n_road_ops += ro; n_road_cells += rc; n_move += mv
        days[str(d["day"])] = {"ops": len(acts), "place": pc, "road_ops": ro, "road_cells": rc, "move": mv}
    return {"ops": n_place + n_road_ops + n_move, "place": n_place, "road_ops": n_road_ops,
            "road_cells": n_road_cells, "move": n_move, "days": days}


def run_one(group, econ, plan_kind, town, mode, data, grid):
    plan = C.load_plan(plan_kind, town)
    res = C.replay(plan, data, mode=mode, stop_t=C.STOP_SAVE_T, grid=grid, defs=data["by_id"])
    s = res["snap_1079"]
    rows = C.daily_rows(res)
    ok_actions = sum(1 for r in res["actions_log"] if r["ok"])
    fail_reasons = {}
    for f in res["failures"]:
        fail_reasons[f["reason"]] = fail_reasons.get(f["reason"], 0) + 1
    left = []
    if mode.startswith("delayed"):
        left = [{"scheduled_day": d0, "op": a["op"], "bid": a.get("bid", ""), "x": a.get("x"), "y": a.get("y"),
                 "cells": len(a.get("cells", [])) if a["op"] == "road" else None}
                for d0, seq, a in res["pending_left"]]
        unfinished = len(left) + len(res["failures"])
    else:
        unfinished = sum(1 for r in res["actions_log"] if not r["ok"])
    out = {
        "group": group, "econ": econ, "plan_kind": plan_kind, "town": town, "label": LABEL[town],
        "mode": mode, "plan_stats": plan_stats(plan),
        "final_t1079": {k: s[k] for k in ("t", "funds", "stock", "pop", "buildings", "actions",
                                          "counts_cat", "counts_bid", "road_tiles", "coverage")},
        "daily": rows,
        "actions_executed": len(res["actions_log"]), "actions_ok": ok_actions,
        "failures": [{"day": f["day"], "t": f["t"], "op": f["op"], "bid": f["bid"], "x": f["x"], "y": f["y"],
                      "cells": f.get("cells"), "reason": f["reason"], "cost": f.get("cost"),
                      "funds_before": f.get("funds_before")} for f in res["failures"]],
        "failure_counts": fail_reasons,
        "first_insufficient": res["first_insufficient"],
        "first_low_funds": res["first_low_funds"],
        "min_slack": res["min_slack"],
        "wait_fixed_s": res["wait_fixed_s"],
        "delayed_total_wait_s": res["total_wait"],
        "delayed_waits": res["waits"][:80],
        "unfinished_plan": unfinished,
        "pending_left": left,
        "summary": {k: res["summary"].get(k) for k in ("total_income", "income_res", "income_shop", "total_spend",
                                                       "total_prod", "total_sold", "total_waste", "total_unsold",
                                                       "total_life_short", "shortage_events", "waste_events")}
        if res["summary"] else None,
    }
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    grid = C.load_grid()[2]
    data_old = C.load_data("old")
    data_r8 = C.load_data("r8")
    out = {"generated_at": time.strftime("%Y-%m-%d %H:%M:%S"), "groups": {}, "notes": {
        "replay": "Tools/r81/core.py on econlab reference engine; tutorial placements at day1 t=0; fixed op times from plan at_remaining (R8 plans) or action_log day_remaining (R7 plans)",
        "fixed": "planned action runs at scheduled tick; if unfunded/invalid it fails and is recorded, no compensation",
        "delayed": "planned action waits until affordable (no extra resources); later actions keep plan order",
        "wait_fixed_s": "ticks (seconds) before a scheduled action where funds < required cost",
    }}
    for g, econ, plan_kind, towns, desc in GROUPS:
        data = data_old if econ == "old" else data_r8
        out["groups"][g] = {"desc": desc, "econ": econ, "plan_kind": plan_kind, "towns": {}}
        for town in towns:
            for mode in ("fixed", "delayed", "delayed_skip"):
                r = run_one(g, econ, plan_kind, town, mode, data, grid)
                key = town
                out["groups"][g]["towns"].setdefault(key, {})[mode] = r
                if mode == "fixed":
                    s = r["final_t1079"]
                    print("%s %-10s FIXED   fin=%8.2f pop=%4d bld=%3d cov=%5.1f%% ok=%3d/%3d fail=%2d wait=%4ds | %s" % (
                        g, town, s["funds"], s["pop"], s["buildings"], s["coverage"]["coverage_pct"],
                        r["actions_ok"], r["actions_executed"], len(r["failures"]), r["wait_fixed_s"],
                        r["failure_counts"]))
                else:
                    s = r["final_t1079"]
                    print("%s %-10s %-7s fin=%8.2f pop=%4d bld=%3d cov=%5.1f%% ok=%3d/%3d fail=%2d left=%2d wait=%4ds" % (
                        g, town, mode.upper(), s["funds"], s["pop"], s["buildings"], s["coverage"]["coverage_pct"],
                        r["actions_ok"], r["actions_executed"], len(r["failures"]), len(r["pending_left"]),
                        r["delayed_total_wait_s"]))
    path = os.path.join(OUT, "cross.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("written", path, os.path.getsize(path), "B")


if __name__ == "__main__":
    main()
