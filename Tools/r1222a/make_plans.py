# -*- coding: utf-8 -*-
"""Generate R12.2.2-A Unity -r7plan files from Python B1 simulations (no game edits)."""
import collections
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221"))
from r120lib import baseline, metrics as RM  # noqa: E402
from r1221lib import strategies, overrides  # noqa: E402

PLANS = os.path.join(HERE, "plans")
fz = baseline.fz


def new_sim_and_recorder():
    sim_data, policy_data, ctx = overrides.build_context({})
    sim = L.C.make_sim(config="B1", data=sim_data)
    recs = []
    orig = sim.place

    def wrapped(*a, **kw):
        b = orig(*a, **kw)
        if b is not None:
            recs.append({"t": int(sim.t), "bid": b.bid, "x": int(b.x), "y": int(b.y), "day": int(sim.day)})
        return b
    sim.place = wrapped
    return sim, recs


def plan_text(recs):
    return ";".join("%d,%s,%d,%d,0" % (r["t"], r["bid"], r["x"], r["y"]) for r in recs)


def plan_stats(recs, sim):
    steps = 0
    run = None
    prev = None
    for r in recs:
        if r["bid"] == "road":
            cont = (run is not None and prev is not None and r["t"] == prev[2] and
                    ((abs(r["x"] - prev[0]) == 2 and r["y"] == prev[1]) or
                     (abs(r["y"] - prev[1]) == 2 and r["x"] == prev[0])))
            if not cont:
                steps += 1
                run = True
            prev = (r["x"], r["y"], r["t"])
        else:
            steps += 1
            run = None
            prev = None
    cov = RM.coverage(sim)
    return {
        "records": len(recs),
        "est_plan_steps": steps,
        "nonroad_records": sum(1 for r in recs if r["bid"] != "road"),
        "road_blocks": sum(1 for r in recs if r["bid"] == "road"),
        "day_counts": dict(sorted(collections.Counter(r["day"] for r in recs).items())),
        "t_last": recs[-1]["t"] if recs else None,
        "sim_final": {
            "coverage_total": cov["coverage_total"], "nonroad": cov["building_count"],
            "road_cells": cov["counts"]["road"], "funds": round(float(sim.funds), 2),
            "pop": int(sim.total_pop()), "actions": sim.actions,
            "counts": dict(collections.Counter(b.bid for b in sim.buildings)),
        },
    }


def make_planned():
    sim, recs = new_sim_and_recorder()
    st = strategies.make_strategy("balanced", 5101)
    st.bind(sim)
    while sim.t < 1080:
        sim._tick(st)
    meta = plan_stats(recs, sim)
    for n in (100, 130, 160, 190, 220):
        sub = recs[:n]
        steps = 0
        run = None
        prev = None
        for r in sub:
            if r["bid"] == "road":
                cont = (run is not None and prev is not None and r["t"] == prev[2] and
                        ((abs(r["x"] - prev[0]) == 2 and r["y"] == prev[1]) or
                         (abs(r["y"] - prev[1]) == 2 and r["x"] == prev[0])))
                if not cont:
                    steps += 1
                    run = True
                prev = (r["x"], r["y"], r["t"])
            else:
                steps += 1
                run = None
                prev = None
        meta.setdefault("prefix_steps", {})[str(n)] = steps
    sub = recs[:190]
    out = {"full9": plan_text(sub), "meta": {"source": "python B1 balanced seed 5101 prefix 190",
                                              "prefix_records": 190, "full_run": meta,
                                              "prefix": plan_stats_prefix(sub)}}
    L.dump_json(os.path.join(PLANS, "planned_balanced_5101.json"), out)
    return out


def plan_stats_prefix(sub):
    steps = 0
    run = None
    prev = None
    for r in sub:
        if r["bid"] == "road":
            cont = (run is not None and prev is not None and r["t"] == prev[2] and
                    ((abs(r["x"] - prev[0]) == 2 and r["y"] == prev[1]) or
                     (abs(r["y"] - prev[1]) == 2 and r["x"] == prev[0])))
            if not cont:
                steps += 1
                run = True
            prev = (r["x"], r["y"], r["t"])
        else:
            steps += 1
            run = None
            prev = None
    return {"records": len(sub), "est_plan_steps": steps,
            "nonroad_records": sum(1 for r in sub if r["bid"] != "road"),
            "road_blocks": sum(1 for r in sub if r["bid"] == "road"),
            "day_counts": dict(sorted(collections.Counter(r["day"] for r in sub).items())),
            "t_last": sub[-1]["t"]}


def make_high_coverage():
    sim, recs = new_sim_and_recorder()
    W, H = sim.w, sim.h
    fcx, fcy = 31.0, 56.0

    def is_root_cell(i):
        return sim.road_at[i] >= 0 and i in sim.root_set

    def touches_root(x, y, w, h):
        for xx in range(x, x + w):
            for yy in (y - 1, y + h):
                if 0 <= yy < H and 0 <= xx < W:
                    i = yy * W + xx
                    if is_root_cell(i) or fz.is_adjacent_to_plaza(xx, yy):
                        return True
        for yy in range(y, y + h):
            for xx in (x - 1, x + w):
                if 0 <= xx < W and 0 <= yy < H:
                    i = yy * W + xx
                    if is_root_cell(i) or fz.is_adjacent_to_plaza(xx, yy):
                        return True
        return False

    def road_chunk():
        blocks = []
        for y in range(2, H - 2, 2):
            for x in range(2, W - 2, 2):
                if fz.hits_plaza(x, y, 2, 2):
                    continue
                if sim.can_place("road", x, y) and touches_root(x, y, 2, 2):
                    blocks.append((x, y))
        blocks.sort(key=lambda p: (abs(p[0] + 1 - fcx) + abs(p[1] + 1 - fcy), p[1], p[0]))
        best = None
        for (x, y) in blocks:
            for dx, dy in ((2, 0), (0, 2)):
                pts = [(x, y)]
                cx, cy = x, y
                for _ in range(7):
                    nx, ny = cx + dx, cy + dy
                    if nx < 0 or ny < 0 or nx + 2 > W or ny + 2 > H:
                        break
                    if fz.hits_plaza(nx, ny, 2, 2):
                        break
                    if not sim.can_place("road", nx, ny):
                        break
                    pts.append((nx, ny))
                    cx, cy = nx, ny
                if len(pts) > (best[0] if best else 0):
                    best = (len(pts), pts)
                if best and best[0] >= 8:
                    break
            if best and best[0] >= 8:
                break
        return best[1] if best else None

    def find_slot(bid):
        w = sim.by_id[bid]["w"]
        h = sim.by_id[bid]["h"]
        best = None
        bestd = 1e9
        for y in range(0, H - h + 1):
            for x in range(0, W - w + 1):
                if not sim.can_place(bid, x, y):
                    continue
                if not touches_root(x, y, w, h):
                    continue
                d = abs(x + w * 0.5 - fcx) + abs(y + h * 0.5 - fcy)
                if d < bestd:
                    bestd = d
                    best = (x, y)
        return best

    func_prio = ["harbor_hut", "stall", "garden_cabin", "farm", "stone_house", "grocery", "orchard", "stilt_house"]
    max_steps = 110
    steps = 0
    while sim.t < 1080 and steps < max_steps:
        target = ((sim.t // 10) + 1) * 10
        while sim.t < target and sim.t < 1080:
            sim._tick(None)
        if sim.t >= 1080:
            break
        sim._recompute()
        did = False
        n_nonroad = sum(1 for b in sim.buildings if not b.is_road and b.bid != "fountain")
        if n_nonroad < 6 + sim.day * 3:
            for bid in func_prio:
                if not sim.unlocked(bid):
                    continue
                if sim.funds < sim.unit_cost(bid):
                    continue
                s = find_slot(bid)
                if s is not None and sim.place(bid, s[0], s[1]) is not None:
                    did = True
                    steps += 1
                    break
            if did:
                continue
        pts = road_chunk()
        if pts and sim.funds >= 5.0 * len(pts):
            before = len(sim.buildings)
            sim.build_road_path(pts)
            if len(sim.buildings) > before:
                steps += 1
                did = True
        if did:
            continue
        if sim.funds >= 28:
            s = find_slot("big_tree")
            if s is not None and sim.place("big_tree", s[0], s[1]) is not None:
                steps += 1
                did = True
    sim._recompute()
    sim._finalize_game()
    meta = plan_stats(recs, sim)
    out = {"full9": plan_text(recs), "meta": {"source": "high-coverage greedy (roads+income+trees) on B1, 10s cadence", "stats": meta}}
    L.dump_json(os.path.join(PLANS, "high_coverage_road_5101.json"), out)
    return out


def main():
    os.makedirs(PLANS, exist_ok=True)
    a = make_planned()
    print("planned:", json.dumps({k: a["meta"][k] for k in ("prefix_records", "prefix")}, ensure_ascii=False))
    b = make_high_coverage()
    print("high_coverage:", json.dumps(b["meta"]["stats"], ensure_ascii=False))
    for n in ("planned_balanced_5101.json", "high_coverage_road_5101.json"):
        p = os.path.join(PLANS, n)
        print(n, os.path.getsize(p), L.sha256(p))


if __name__ == "__main__":
    main()
