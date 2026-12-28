# -*- coding: utf-8 -*-
"""Generate road-pan-safe -r7plan files: roads first at full9-proven row y=44, then scheduled builds."""
import collections
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221"))
from r120lib import baseline, metrics as RM  # noqa: E402
from r1221lib import overrides  # noqa: E402

PLANS = os.path.join(HERE, "plans")
fz = baseline.fz
FCX, FCY = float(fz.CENTER_X), float(fz.CENTER_Y)
SLOT_OFFSETS = [16 + 8 * k for k in range(12)]
ROAD_T12 = list(range(23, 4, -2))
ROAD_T13 = list(range(29, 40, 2))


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
    sim._recompute()
    cov = RM.coverage(sim)
    return {"records": len(recs), "est_plan_steps": steps,
            "nonroad_records": sum(1 for r in recs if r["bid"] != "road"),
            "road_blocks": sum(1 for r in recs if r["bid"] == "road"),
            "day_counts": dict(sorted(collections.Counter((r["t"] // 120) + 1 for r in recs).items())),
            "day_actions": dict(sorted(collections.Counter((r["t"] // 120) + 1 for r in recs if not (r["bid"] == "road" and r["t"] <= 13)).items())),
            "t_last": recs[-1]["t"] if recs else None,
            "sim_final": {
                "coverage_total": cov["coverage_total"], "nonroad": cov["building_count"],
                "road_cells": cov["counts"]["road"], "funds": round(float(sim.funds), 2),
                "pop": int(sim.total_pop()), "empty": cov["empty"],
                "counts": dict(collections.Counter(b.bid for b in sim.buildings))}}


def root_road_cells(sim):
    out = []
    for i in sim.root_set:
        if sim.road_at[i] >= 0:
            out.append((i % sim.w, i // sim.w))
    return out


def connected_slots(sim, bid, root_cells):
    d = sim.by_id[bid]
    w, h = d["w"], d["h"]
    seen = set()
    best = None
    bestd = 1e9
    for rx, ry in root_cells:
        cand = []
        for yy in range(ry - h + 1, ry + 1):
            cand.append((rx - w, yy))
            cand.append((rx + 1, yy))
        for xx in range(rx - w + 1, rx + 1):
            cand.append((xx, ry - h))
            cand.append((xx, ry + 1))
        for x, y in cand:
            key = (x, y)
            if key in seen:
                continue
            seen.add(key)
            if not sim.can_place(bid, x, y):
                continue
            dd = abs(x + w * 0.5 - FCX) + abs(y + h * 0.5 - FCY)
            if dd < bestd:
                bestd = dd
                best = (x, y)
    return best


def anywhere_slot(sim, bid, near=True):
    d = sim.by_id[bid]
    w, h = d["w"], d["h"]
    best = None
    bestd = 1e9
    for y in range(0, sim.h - h + 1):
        for x in range(0, sim.w - w + 1):
            if not sim.can_place(bid, x, y):
                continue
            if not near:
                return (x, y)
            dd = abs(x + w * 0.5 - FCX) + abs(y + h * 0.5 - FCY)
            if dd < bestd:
                bestd = dd
                best = (x, y)
    return best


B_PATTERN = ["harbor_hut", "farm", "stall", "garden_cabin", "stone_house", "grocery", "stilt_house",
             "orchard", "harbor_hut", "stall", "farm", "garden_cabin", "well", "courtyard_house",
             "row_house", "pottery_shop", "fishery", "villa", "apartment", "bakery", "clinic",
             "market", "coastal_restaurant", "cafe", "fish_shop", "flower_shop", "big_tree",
             "harbor_hut", "stall", "stone_house", "grocery", "stilt_house", "orchard",
             "garden_cabin", "courtyard_house", "row_house", "apartment", "villa", "flowerbed",
             "lamp", "bench", "farm", "stall", "harbor_hut"]

C_INCOME = ["harbor_hut", "farm", "stall", "garden_cabin", "stall", "harbor_hut", "farm"]


class Sched:
    def __init__(self, style, seed):
        self.style = style
        self.seed = seed
        self.ptr = 0
        self.root_cells = None
        self.log = []
        self.done_slots = 0
        self.skipped_slots = 0
        self.placed_nonroad = collections.Counter()
        self.bseq = B_PATTERN[seed % len(B_PATTERN):] + B_PATTERN[:seed % len(B_PATTERN)]

    def act(self, sim):
        t = int(sim.t)
        if t == 12:
            for x in ROAD_T12:
                sim.place("road", x, 44)
            return
        if t == 13:
            for x in ROAD_T13:
                sim.place("road", x, 44)
            sim._recompute()
            self.root_cells = root_road_cells(sim)
            return
        if sim.day < 1 or sim.day > 9:
            return
        off = t - (sim.day - 1) * 120
        if off not in SLOT_OFFSETS:
            return
        if self.style == "planned":
            self.do_planned(sim, t)
        else:
            self.do_highcov(sim, t)

    def connected_slots_set(self, sim, bid):
        return connected_slots(sim, bid, self.root_cells or root_road_cells(sim))

    def pick_slot(self, sim, bid, prefer_connected):
        cat = sim.by_id[bid]["cat"]
        slot = None
        if prefer_connected and cat in ("residence", "commerce", "production", "public"):
            slot = self.connected_slots_set(sim, bid)
        if slot is None:
            slot = anywhere_slot(sim, bid, near=True)
        return slot

    def do_planned(self, sim, t):
        seq = self.bseq
        for k in range(len(seq)):
            idx = (self.ptr + k) % len(seq)
            bid = seq[idx]
            if bid.startswith("r61_"):
                continue
            if not sim.unlocked(bid):
                continue
            cost = float(sim.unit_cost(bid))
            if sim.funds < cost + 20.0:
                continue
            slot = self.pick_slot(sim, bid, True)
            if slot is None:
                continue
            b = sim.place(bid, slot[0], slot[1])
            if b is None:
                continue
            self.ptr = (idx + 1) % len(seq)
            self.done_slots += 1
            self.placed_nonroad[bid] += 1
            self.log.append({"t": t, "day": sim.day, "bid": bid, "x": slot[0], "y": slot[1], "funds_after": round(sim.funds, 2)})
            return
        self.skipped_slots += 1

    def do_highcov(self, sim, t):
        n = sum(self.placed_nonroad.values())
        cands = []
        for bid, d in sim.by_id.items():
            if bid in ("fountain", "road") or bid.startswith("r61_") or d.get("gift"):
                continue
            if not sim.unlocked(bid):
                continue
            area = float(d["w"] * d["h"])
            if area < 16:
                continue
            cost = float(sim.unit_cost(bid))
            if sim.funds < cost + 12.0:
                continue
            ratio = area / max(1.0, cost)
            tie = ((sum(ord(c) for c in bid) * 7 + self.seed * 13 + int(area)) % 997) / 997.0 * 0.002
            inc_bonus = 2.0 if d["cat"] in ("residence", "commerce") else 0.0
            cands.append((-(area + inc_bonus + tie), cost, -ratio, bid))
        cands.sort()
        for _, cost, _, bid in cands:
            slot = self.pick_slot(sim, bid, True)
            if slot is None:
                continue
            if sim.place(bid, slot[0], slot[1]) is None:
                continue
            self.done_slots += 1
            self.placed_nonroad[bid] += 1
            self.log.append({"t": t, "day": sim.day, "bid": bid, "x": slot[0], "y": slot[1], "funds_after": round(sim.funds, 2)})
            return
        self.skipped_slots += 1


def build(name, style, seed):
    sim_data, pol, ctx = overrides.build_context({})
    sim = L.C.make_sim(config="B1", data=sim_data)
    sim.rules["order_interval"] = 0.0
    recs = []
    orig = sim.place

    def wrapped(*a, **kw):
        b = orig(*a, **kw)
        if b is not None:
            recs.append({"t": int(sim.t), "bid": b.bid, "x": int(b.x), "y": int(b.y)})
        return b
    sim.place = wrapped
    st = Sched(style, seed)
    while sim.t < 1080:
        sim._tick(st)
    sim._recompute()
    sim._finalize_game()
    meta = plan_stats(recs, sim)
    meta.update({"style": style, "seed": seed, "slots_done": st.done_slots, "slots_skipped": st.skipped_slots,
                 "nonroad_counts": dict(st.placed_nonroad),
                 "funds_end": round(sim.funds, 2), "income_total": round(float(sim.summary_data.get("total_income", 0.0)), 2),
                 "pop_end": int(sim.total_pop())})
    out = {"full9": plan_text(recs), "meta": meta}
    p = os.path.join(PLANS, name + ".json")
    L.dump_json(p, out)
    return p, meta, recs, st


def main():
    os.makedirs(PLANS, exist_ok=True)
    which = sys.argv[1:] or ["B2_planned_5101", "C2_highcov_5101"]
    for name in which:
        style = "planned" if name.startswith("B") else "highcov"
        seed = int(name.rsplit("_", 1)[1])
        p, meta, recs, st = build(name, style, seed)
        print(name, os.path.getsize(p), L.sha256(p)[:16])
        print("  ", json.dumps({k: meta[k] for k in ("records", "est_plan_steps", "nonroad_records", "day_counts", "sim_final", "slots_skipped", "nonroad_counts", "income_total", "funds_end", "pop_end")}, ensure_ascii=False))
        print("   B/C cursor ptr", st.ptr)


if __name__ == "__main__":
    main()
