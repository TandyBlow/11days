# -*- coding: utf-8 -*-
"""R8 plan generator + economy simulator (econlab engine on the real map + r2_rec config)."""
import copy
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from layout import Town, load_grid, load_defs, FX, FY, FW, FH, TUT_ROAD, TUT_STALL, TUT_HUT  # noqa: E402
from sim_core import load_data, make_sim, coverage, EPS  # noqa: E402
import pack  # noqa: E402

ROAD_CELL_COST = 5.0
PLAZA_CX, PLAZA_CY = 15.5, 28.0
TUT_BLOCKS = {((TUT_ROAD[0] + dx) // 2, (TUT_ROAD[1] + dy) // 2) for dx in (0, 1) for dy in (0, 1)}
CAT_RANK_A = {"residence": 1, "commerce": 2, "production": 3, "public": 4, "scenery": 5}
RANK_P = {"residence": 1, "commerce": 2, "production": 3, "public": 4}
CAT_RANK_B = {"residence": 1, "commerce": 3, "production": 2, "public": 4, "scenery": 5}


def _adjacent_blocks(t, x, y, w, h):
    out = set()
    for cx in range(x, x + w):
        for cy in (y - 1, y + h):
            if 0 <= cy < t.h and 0 <= cx < t.w:
                out.add((cx // 2, cy // 2))
    for cy in range(y, y + h):
        for cx in (x - 1, x + w):
            if 0 <= cx < t.w and 0 <= cy < t.h:
                out.add((cx // 2, cy // 2))
    return set(b for b in out if b in t.roads)


def build_items(t):
    """Returns (items, unconnected_road_ops). Road ops and buildings with dict-ref prereqs."""
    road_blocks = set(t.roads) - TUT_BLOCKS
    inter = set(b for b in road_blocks if b[0] in pack.ROAD_COLS and b[1] in pack.ROAD_ROWS)
    plain = road_blocks - inter
    ops = []

    for my in pack.ROAD_ROWS:
        xs = sorted(mx for (mx, y) in plain if y == my)
        run = []
        for mx in xs:
            if run and mx != run[-1] + 1:
                ops.append({"blocks": [(m, my) for m in run], "dir": "h"})
                run = []
            run.append(mx)
        if run:
            ops.append({"blocks": [(m, my) for m in run], "dir": "h"})
    for mx in pack.ROAD_COLS:
        ys = sorted(my for (x, my) in plain if x == mx)
        run = []
        for my in ys:
            if run and my != run[-1] + 1:
                ops.append({"blocks": [(mx, m) for m in run], "dir": "v"})
                run = []
            run.append(my)
        if run:
            ops.append({"blocks": [(mx, m) for m in run], "dir": "v"})

    def attach(ib):
        mx, my = ib
        best = None
        for i, op in enumerate(ops):
            bl = op["blocks"]
            if op["dir"] == "h" and bl[0][1] == my and (bl[0][0] == mx + 1 or bl[-1][0] == mx - 1):
                cx = sum(b[0] for b in bl) / len(bl)
                score = abs(cx - PLAZA_CX) + abs(my - PLAZA_CY)
                if best is None or score < best[0]:
                    best = (score, i)
            if op["dir"] == "v" and bl[0][0] == mx and (bl[0][1] == my + 1 or bl[-1][1] == my - 1):
                cx = sum(b[1] for b in bl) / len(bl)
                score = abs(mx - PLAZA_CX) + abs(cx - PLAZA_CY)
                if best is None or score < best[0]:
                    best = (score, i)
        if best is None:
            ops.append({"blocks": [ib], "dir": "h"})
        else:
            op = ops[best[1]]
            key = (lambda b: b[0]) if op["dir"] == "h" else (lambda b: b[1])
            op["blocks"] = sorted(op["blocks"] + [ib], key=key)

    for ib in sorted(inter):
        attach(ib)

    road_items = []
    block_to_item = {}
    for op in ops:
        bl = op["blocks"]
        cells = [[2 * mx, 2 * my] for mx, my in bl]
        it = {"kind": "road", "blocks": bl, "cells": cells, "cost": ROAD_CELL_COST * len(bl),
              "unlock": 1, "prereq": [], "ring": 0.0, "cat": "road", "bid": "road", "done": False,
              "id": len(road_items)}
        road_items.append(it)
        for b in bl:
            block_to_item[b] = it

    # op graph -> parent chain from fountain seeds
    n = len(road_items)
    adj = [set() for _ in range(n)]
    for a in range(n):
        sa = set(road_items[a]["blocks"])
        for b in range(a + 1, n):
            if any(abs(ba[0] - bb[0]) + abs(ba[1] - bb[1]) == 1 for ba in sa for bb in road_items[b]["blocks"]):
                adj[a].add(b)
                adj[b].add(a)
    seeds = [i for i, it in enumerate(road_items) if set(it["blocks"]) & t.road_seed_blocks()]
    parent = {}
    dq = list(seeds)
    for s in seeds:
        parent[s] = -1
    seen = set(seeds)
    while dq:
        u = dq.pop(0)
        for v in sorted(adj[u]):
            if v not in seen:
                seen.add(v)
                parent[v] = u
                dq.append(v)
    unconn = [i for i in range(n) if i not in seen]
    for i, p in parent.items():
        if p >= 0:
            road_items[i]["prereq"].append(road_items[p])

    tut = {(TUT_STALL[0], TUT_STALL[1]), (TUT_HUT[0], TUT_HUT[1])}
    b_items = []
    for bid, x, y, rot in t.buildings:
        if (x, y) in tut:
            continue
        d = t.defs[bid]
        w, h = d["w"], d["h"]
        ab = _adjacent_blocks(t, x, y, w, h)
        pre = []
        for b in sorted(ab):
            it = block_to_item.get(b)
            if it is not None and it not in pre:
                pre.append(it)
        mx, my = x / 2.0 + w / 4.0, y / 2.0 + h / 4.0
        ring = math.hypot(mx - PLAZA_CX, my - PLAZA_CY)
        b_items.append({"kind": "place", "bid": bid, "x": x, "y": y, "rot": rot, "cost": float(d["cost"]),
                        "unlock": int(d["day"]), "prereq": pre, "ring": ring, "cat": d["cat"],
                        "area": w * h, "done": False, "id": len(road_items) + len(b_items)})
    items = road_items + b_items

    dep = {it["id"]: [99, 1e9] for it in road_items}
    for it in b_items:
        stack = list(it["prereq"])
        while stack:
            p = stack.pop()
            dep[p["id"]][0] = min(dep[p["id"]][0], it["unlock"])
            dep[p["id"]][1] = min(dep[p["id"]][1], it["ring"])
            stack.extend(p["prereq"])
    for it in road_items:
        it["unlock"] = dep[it["id"]][0] if dep[it["id"]][0] < 99 else 1
        it["ring"] = dep[it["id"]][1] if dep[it["id"]][1] < 1e9 else 99.0
    return items, unconn


def sort_items(items, mode="A"):
    roads = [it for it in items if it["kind"] == "road"]
    bld = [it for it in items if it["kind"] == "place"]
    if mode == "A":      # residence -> commerce -> production -> public -> scenery, by ring
        ranks = CAT_RANK_A
        bkey = lambda it: (it["unlock"], ranks.get(it["cat"], 9), round(it["ring"], 2), it["cost"], it["y"], it["x"])
    elif mode == "B":    # commerce before production
        ranks = CAT_RANK_B
        bkey = lambda it: (it["unlock"], ranks.get(it["cat"], 9), round(it["ring"], 2), it["cost"], it["y"], it["x"])
    elif mode == "C":    # ring first, unlock second
        bkey = lambda it: (round(it["ring"], 1), it["unlock"], CAT_RANK_A.get(it["cat"], 9), it["cost"], it["y"], it["x"])
    elif mode == "S":    # scripted strict list: unlock day, cat rank, cheap->expensive
        ranks = {"residence": 1, "commerce": 2, "production": 3, "public": 4, "scenery": 5}
        ordered = []
        inserted = set()

        def ensure_s(op):
            if op["id"] in inserted:
                return
            for p in op["prereq"]:
                ensure_s(p)
            ordered.append(op)
            inserted.add(op["id"])

        for b in sorted(bld, key=lambda it: (it["unlock"], ranks.get(it["cat"], 9), round(it["cost"], 2),
                                             round(it["ring"], 2), it["y"], it["x"])):
            for p in sorted(b["prereq"], key=lambda o: (o["ring"], o["cost"])):
                ensure_s(p)
            ordered.append(b)
        for r in roads:
            if r["id"] not in inserted:
                ensure_s(r)
        return ordered
    elif mode == "P":    # primaries only: unlock day, cat rank, cheap->expensive
        ranks = RANK_P
        ordered = []
        inserted = set()

        def ensure_p(op):
            if op["id"] in inserted:
                return
            for p in op["prereq"]:
                ensure_p(p)
            ordered.append(op)
            inserted.add(op["id"])

        for b in sorted([x for x in bld if x["cat"] != "scenery"],
                        key=lambda it: (it["unlock"], ranks.get(it["cat"], 9), round(it["cost"], 2),
                                        round(it["ring"], 2), it["y"], it["x"])):
            for p in sorted(b["prereq"], key=lambda o: (o["ring"], o["cost"])):
                ensure_p(p)
            ordered.append(b)
        for r in roads:
            if r["id"] not in inserted:
                ensure_p(r)
        return ordered
    elif mode == "D":    # decor only: unlock day, cheap->expensive, inner first
        ordered = []
        inserted = set()

        def ensure_d(op):
            if op["id"] in inserted:
                return
            for p in op["prereq"]:
                ensure_d(p)
            ordered.append(op)
            inserted.add(op["id"])

        for b in sorted([x for x in bld if x["cat"] == "scenery"],
                        key=lambda it: (it["unlock"], round(it["cost"], 2), round(it["ring"], 2),
                                        it["y"], it["x"])):
            for p in sorted(b["prereq"], key=lambda o: (o["ring"], o["cost"])):
                ensure_d(p)
            ordered.append(b)
        return ordered
    elif mode == "E":    # scripted player: unlock day, then cat, then cheap->expensive
        ranks = {"residence": 1, "commerce": 2, "production": 3, "public": 4, "scenery": 5}
        ordered = []
        inserted = set()

        def ensure_e(op):
            if op["id"] in inserted:
                return
            for p in op["prereq"]:
                ensure_e(p)
            ordered.append(op)
            inserted.add(op["id"])

        for b in sorted(bld, key=lambda it: (it["unlock"], ranks.get(it["cat"], 9), round(it["cost"], 2),
                                             round(it["ring"], 2), it["y"], it["x"])):
            for p in sorted(b["prereq"], key=lambda o: (o["ring"], o["cost"])):
                ensure_e(p)
            ordered.append(b)
        for r in roads:
            if r["id"] not in inserted:
                ensure_e(r)
        return ordered
    else:                # cheap first within unlock day
        bkey = lambda it: (it["unlock"], it["cost"], round(it["ring"], 1), it["y"], it["x"])
    primary = sorted([b for b in bld if b["cat"] != "scenery"], key=bkey)
    decor = sorted([b for b in bld if b["cat"] == "scenery"], key=lambda it: (it["unlock"], it["cost"], it["y"], it["x"]))
    ordered = []
    inserted = set()

    def ensure(op):
        if op["id"] in inserted:
            return
        for p in op["prereq"]:
            ensure(p)
        ordered.append(op)
        inserted.add(op["id"])

    for b in primary:
        for p in sorted(b["prereq"], key=lambda o: (o["ring"], o["cost"])):
            ensure(p)
        ordered.append(b)
    for r in roads:
        if r["id"] not in inserted:
            ensure(r)
    ordered.extend(decor)
    return ordered


def tutorial_setup(sim, t):
    for bid, (x, y) in (("road", TUT_ROAD), ("stall", TUT_STALL), ("harbor_hut", TUT_HUT)):
        b = sim.place(bid, x, y)
        if b is None:
            raise RuntimeError("tutorial place failed: %s @ %s" % (bid, (x, y)))
    return sim


ECON_DECOR = ("big_tree", "flowerbed", "bench", "lamp")


def pcat_of(it):
    return it.get("cat", "road")


class SharePicker:
    """Pick the next building so that category spending tracks the final layout's cost shares."""

    def __init__(self, items, weights=None, scenery=True):
        self.items = items
        self.scenery = scenery
        cats = {}
        for it in items:
            if it["kind"] == "place" and (scenery or pcat_of(it) != "scenery"):
                c = pcat_of(it)
                cats[c] = cats.get(c, 0.0) + it["cost"]
        total = sum(cats.values())
        self.target = {k: v / total for k, v in cats.items()}
        if weights:
            for k, w in weights.items():
                self.target[k] = self.target.get(k, 0.0) * w
            s = sum(self.target.values())
            self.target = {k: v / s for k, v in self.target.items()}
        self.spent = {}

    def note(self, it):
        if it["kind"] == "place":
            c = pcat_of(it)
            self.spent[c] = self.spent.get(c, 0.0) + it["cost"]

    def pick(self, sim):
        day = sim.day
        funds = sim.funds
        av = {}
        for it in self.items:
            if it["done"] or it["unlock"] > day or it["kind"] != "place":
                continue
            c = pcat_of(it)
            if c == "scenery" and not self.scenery:
                continue
            av.setdefault(c, []).append(it)
        if not av:
            return None, 0.0
        tot_spent = sum(v for k, v in self.spent.items() if self.scenery or k != "scenery")
        def deficit(cat):
            return self.target.get(cat, 0.0) - (self.spent.get(cat, 0.0) / tot_spent if tot_spent > 0 else 0.0)
        cats = sorted(av.keys(), key=lambda k: (-deficit(k), min(it["cost"] for it in av[k])))
        scored = {}
        for c in cats:
            scored[c] = []
            for it in av[c]:
                miss = {}
                _collect_missing(it, miss)
                mc = sum(o["cost"] for o in miss.values())
                scored[c].append(((round(mc, 2), it["cost"], round(it["ring"], 2), it["y"], it["x"]), mc, it))
        for c in cats:
            if deficit(c) <= 1e-9:
                continue
            aff = [x for x in scored[c] if x[2]["cost"] + x[1] <= funds + EPS]
            if aff:
                best = min(aff, key=lambda x: x[0])
                return best[2], best[2]["cost"] + best[1]
        best = min(scored[cats[0]], key=lambda x: x[0])
        return best[2], best[2]["cost"] + best[1]

    def pick_cosmetic(self, sim):
        """Cheapest affordable cosmetic decor (only used once all productive buildings are done)."""
        if any(not it["done"] and it["kind"] == "place" and pcat_of(it) != "scenery" for it in self.items):
            return None, 0.0
        av = [it for it in self.items if not it["done"] and it["unlock"] <= sim.day
              and it["kind"] == "place" and pcat_of(it) == "scenery"]
        if not av:
            return None, 0.0
        av.sort(key=lambda it: (it["cost"], it["unlock"], round(it["ring"], 2), it["y"], it["x"]))
        for it in av:
            if it["cost"] <= sim.funds + EPS:
                return it, it["cost"]
        return av[0], av[0]["cost"]


class EnginePicker:
    """Balance-driven bot: residences grow demand, shops capture it, production feeds consumption."""

    def __init__(self, items):
        self.items = items
        self.prim = [it for it in items if it["kind"] == "place" and it["cat"] in ("residence", "commerce", "production")]
        self.pub = [it for it in items if it["kind"] == "place" and it["cat"] == "public"]
        self.decor = [it for it in items if it["kind"] == "place" and it["cat"] == "scenery"]

    def note(self, it):
        pass

    @staticmethod
    def _best(cands, funds, by_total=True):
        scored = []
        for it in cands:
            miss = {}
            _collect_missing(it, miss)
            mc = sum(o["cost"] for o in miss.values())
            total = round(it["cost"] + mc, 2)
            key = (total, round(it["ring"], 2), it["y"], it["x"]) if by_total else (
                round(mc, 2), it["cost"], round(it["ring"], 2), it["y"], it["x"])
            scored.append((key, mc, it))
        scored.sort(key=lambda x: x[0])
        for key, mc, it in scored:
            if it["cost"] + mc <= funds + EPS:
                return it, it["cost"] + mc
        key, mc, it = scored[0]
        return it, it["cost"] + mc

    def pick(self, sim):
        day = sim.day
        funds = sim.funds
        av = {"residence": [], "commerce": [], "production": []}
        for it in self.prim:
            if not it["done"] and it["unlock"] <= day:
                av[it["cat"]].append(it)
        if av["residence"] or av["commerce"] or av["production"]:
            pop = sim.total_pop()
            shopcap = 0.0
            prodrate = 0.0
            for b in sim.buildings:
                if b.is_road or b.state not in (0, 1):
                    continue
                d = b.d
                cat = d["cat"]
                if cat == "residence":
                    if b.state == 0:
                        pop += d.get("pop", 0)
                    if d.get("coast_goods"):
                        prodrate += d["coast_goods"] / 60.0
                elif cat == "commerce":
                    shopcap += b.b.get("sales_ps", 0.0) if b.state == 1 else d["sales"] / 60.0
                elif cat == "production":
                    if b.state == 1 and b.b.get("cycle"):
                        prodrate += b.b["yield"] / b.b["cycle"]
                    elif b.state == 0:
                        if b.bid == "farm":
                            c = sim.crops[b.crop]
                            prodrate += c["yield"] / c["cycle"]
                        else:
                            prodrate += d.get("out", 0.0) / d["cycle"]
            dem = pop * sim.rules["shop_per_min"] / 60.0
            life = pop * sim.rules["life_per_min"] / 60.0
            cons = dem + life
            stock, cap = sim.stock, sim.cap
            cat = None
            if av["commerce"] and shopcap < dem * 1.05:
                cat = "commerce"
            elif av["production"] and ((prodrate < cons * 1.02 and stock < cap * 0.85) or stock < cap * 0.12):
                cat = "production"
            elif av["residence"] and (shopcap >= dem * 0.95 or not av["commerce"]):
                cat = "residence"
            elif av["commerce"]:
                cat = "commerce"
            elif av["residence"]:
                cat = "residence"
            else:
                cat = "production"
            return self._best(av[cat], funds)
        pub = [it for it in self.pub if not it["done"] and it["unlock"] <= day]
        if pub:
            return self._best(pub, funds)
        dec = [it for it in self.decor if not it["done"] and it["unlock"] <= day]
        if dec:
            dec.sort(key=lambda it: (it["cost"], it["unlock"], round(it["ring"], 2), it["y"], it["x"]))
            for it in dec:
                if it["cost"] <= funds + EPS:
                    return it, it["cost"]
            return dec[0], dec[0]["cost"]
        return None, 0.0


def _collect_missing(it, out):
    for p in it["prereq"]:
        if p["done"] or p["id"] in out:
            continue
        out[p["id"]] = p
        _collect_missing(p, out)


def _next_missing_prereq(it):
    """An unfinished road op in the prereq chain whose own prereqs are all done."""
    for p in it["prereq"]:
        if p["done"]:
            continue
        if all(q["done"] for q in p["prereq"]):
            return p
        r = _next_missing_prereq(p)
        if r is not None:
            return r
    return None


def run_sim(strategy, overrides=None, order_mode="A", policy=None, day_sec=None, lag=0.8, tail_margin=8.0,
            start_t=8, max_per_tick=3, verbose=False, layout=None, data=None, weights=None, min_cash=0.0, cash_buffer=False,
            stop_t=None):
    if layout is None:
        layout = pack.pack(strategy, overrides=overrides)
    t = layout
    items, unconn = build_items(t)
    ordered = sort_items(items, "S" if policy == "order" else (order_mode if policy is None else "A"))
    if policy == "share":
        picker = SharePicker(items, weights=weights)
    elif policy == "engine":
        picker = EnginePicker(items)
    else:
        picker = None
    if data is None:
        data = load_data(overrides=overrides)
    by_id = data["by_id"]
    road_unit = float(by_id["road"]["cost"])
    for it in items:
        if it["kind"] == "place":
            d = by_id[it["bid"]]
            it["cost"] = float(d["cost"])
            it["unlock"] = int(d["day"])
        else:
            it["cost"] = road_unit * len(it["blocks"])
    prim = deco = None
    decor_share = 0.0
    prim_spent = 0.0
    decor_spent = 0.0
    if policy == "order":
        prim = sort_items(items, "P")
        deco = sort_items(items, "D")
        prim_total = sum(it["cost"] for it in prim if it["kind"] == "place")
        deco_total = sum(it["cost"] for it in deco if it["kind"] == "place")
        decor_share = deco_total / prim_total if prim_total > 0 else 0.0
    rules = data["rules"]
    if day_sec is None:
        day_sec = int(rules["day_seconds"])
    days = int(rules["days"])
    sim = make_sim(data)
    tutorial_setup(sim, t)
    tail = tail_margin
    schedule = []   # list of (day, at_remaining, item)
    waits = []      # (day, t_start, gap)
    wait_start = None
    t_end = days * day_sec
    limit = t_end if stop_t is None else stop_t
    tick_gain = 0.0
    done_count = 0
    project = None
    while sim.t < limit:
        local = sim.t - (sim.day - 1) * day_sec
        need = max(min_cash, 1.1 * tick_gain + 2.0) if cash_buffer else min_cash
        can_act = sim.t >= start_t and local <= day_sec - tail and sim.day <= days
        if can_act:
            for _ in range(max_per_tick):
                head = None
                wait_flag = False
                if policy == "order":
                    prim_head = None
                    for it in prim:
                        if not it["done"]:
                            prim_head = it
                            break
                    if prim_head is None or prim_head["unlock"] > sim.day:
                        for it in deco:
                            if it["done"] or it["unlock"] > sim.day or any(not p["done"] for p in it["prereq"])                                     or sim.funds + EPS < it["cost"] + need:
                                continue
                            head = it
                            break
                        if head is None:
                            wait_flag = True
                    else:
                        if decor_spent + EPS < decor_share * prim_spent:
                            for it in deco:
                                if it["done"] or it["unlock"] > sim.day or any(not p["done"] for p in it["prereq"])                                         or sim.funds + EPS < it["cost"] + need:
                                    continue
                                head = it
                                break
                        if head is None:
                            if sim.funds + EPS >= prim_head["cost"] + need:
                                head = prim_head
                            else:
                                wait_flag = True
                    if wait_flag:
                        if wait_start is None:
                            wait_start = sim.t
                        head = None
                elif picker is None:
                    for it in ordered:
                        if it["done"] or it["unlock"] > sim.day:
                            continue
                        if any(not p["done"] for p in it["prereq"]):
                            continue
                        if sim.funds + EPS < it["cost"]:
                            continue
                        head = it
                        break
                else:
                    project, total = picker.pick(sim)
                    if project is None and hasattr(picker, "pick_cosmetic"):
                        project, total = picker.pick_cosmetic(sim)
                    if project is None:
                        road_left = [it for it in items if it["kind"] == "road" and not it["done"]]
                        if road_left:
                            road_left.sort(key=lambda r: (r["cost"], r["id"]))
                            project, total = road_left[0], road_left[0]["cost"]
                    if project is None:
                        head = None
                    elif sim.funds + EPS < total:
                        if sim.t - (wait_start if wait_start is not None else sim.t) in (0, 30, 120) and verbose:
                            print("  [save] day%d t%d funds%.1f need %.0f for %s@%d,%d" % (
                                sim.day, sim.t, sim.funds, total, project["bid"], project["x"], project["y"]))
                        if wait_start is None:
                            wait_start = sim.t
                        head = None
                    else:
                        if wait_start is not None:
                            waits.append((sim.day, wait_start, sim.t - wait_start))
                            wait_start = None
                        pre = _next_missing_prereq(project)
                        head = pre if pre is not None else project
                if head is None:
                    break
                if sim.funds + EPS < head["cost"] + need:
                    if wait_start is None:
                        wait_start = sim.t
                    break
                if wait_start is not None:
                    waits.append((sim.day, wait_start, sim.t - wait_start))
                    wait_start = None
                if head["kind"] == "road":
                    n = sim.build_road_path([tuple(c) for c in head["cells"]])
                    if n != len(head["cells"]):
                        raise RuntimeError("road op failed placed %d/%d funds %.1f cost %.1f" % (
                            n, len(head["cells"]), sim.funds, head["cost"]))
                else:
                    b = sim.place(head["bid"], head["x"], head["y"])
                    if b is None:
                        raise RuntimeError("place failed %s@%d,%d day%d funds%.1f" % (
                            head["bid"], head["x"], head["y"], sim.day, sim.funds))
                    if picker is not None:
                        picker.note(head)
                    if policy == "order":
                        if head["cat"] == "scenery":
                            decor_spent += head["cost"]
                        else:
                            prim_spent += head["cost"]
                head["done"] = True
                head["t_done"] = sim.t
                head["day_done"] = sim.day
                schedule.append((sim.day, day_sec - local - lag, head))
                done_count += 1
        _pre_tick = sim.funds
        sim._tick(None)
        tick_gain = sim.funds - _pre_tick
    if stop_t is None:
        sim.finish_game()
    # leftovers
    left_primary = [it for it in items if not it["done"] and it["cat"] != "scenery"]
    left_decor = [it for it in items if not it["done"] and it["cat"] == "scenery"]
    return {"sim": sim, "schedule": schedule, "items": items, "unconnected": unconn,
            "left_primary": left_primary, "left_decor": left_decor, "layout": t,
            "day_sec": day_sec, "days": days, "waits": waits}


def summarize(res, strategy=""):
    sim = res["sim"]
    sched = res["schedule"]
    daily = sim.daily
    n_place = sum(1 for _, _, it in sched if it["kind"] == "place")
    n_road = sum(1 for _, _, it in sched if it["kind"] == "road")
    n_decor = sum(1 for _, _, it in sched if it["kind"] == "place" and it["cat"] == "scenery")
    waits = res.get("waits", [])
    out = {"strategy": strategy, "days": res["days"], "day_sec": res["day_sec"],
           "total_wait": round(sum(w[2] for w in waits), 1), "max_wait": max([w[2] for w in waits] + [0]),
           "waits_gt15": sum(1 for w in waits if w[2] >= 15),
           "final_funds": round(sim.funds, 2), "final_stock": round(sim.stock, 2), "final_pop": sim.total_pop(),
           "actions_items": len(sched), "n_place": n_place, "n_road": n_road, "n_decor": n_decor,
           "engine_actions": sim.actions, "left_primary": len(res["left_primary"]),
           "left_decor": len(res["left_decor"]), "unconnected_ops": len(res["unconnected"]),
           "summary": {"total_income": sim.summary_data["total_income"],
                       "income_res": sim.summary_data["income_res"],
                       "income_shop": sim.summary_data["income_shop"],
                       "total_spend": sim.summary_data["total_spend"],
                       "total_prod": sim.summary_data["total_prod"],
                       "total_sold": sim.summary_data["total_sold"],
                       "total_waste": sim.summary_data["total_waste"],
                       "total_unsold": sim.summary_data["total_unsold"],
                       "total_life_short": sim.summary_data["total_life_short"],
                       "shortage_events": sim.summary_data["shortage_events"],
                       "waste_events": sim.summary_data["waste_events"]},
           "daily": [{"day": d["day"], "funds": d["funds"], "gross": d["gross_income"], "res": d["gross_res"],
                      "shop": d["gross_shop"], "spend": d["spend"], "pop": d["pop"], "stock": d["stock"],
                      "prod": d["prod"], "sold": d["sold"], "waste": d["waste"], "unsold": d["unsold"],
                      "life_short": d["life_short"], "buildings": d["building_count"], "actions": d["actions"],
                      "shortage_events": d["shortage_events"]} for d in daily]}
    return out


def export_plan(res, town_name, shots=None, stop=None):
    plan = {"town": town_name, "mode": "new", "days": [], "shots": shots or [], "stop": stop or {}}
    by_day = {}
    for day, at, it in res["schedule"]:
        at = max(round(at, 2), 0.5)
        if it["kind"] == "road":
            a = {"op": "road", "cells": it["cells"], "at_remaining": at}
        else:
            a = {"op": "place", "bid": it["bid"], "x": it["x"], "y": it["y"], "rot": it.get("rot", 0),
                 "at_remaining": at}
        by_day.setdefault(day, []).append(a)
    for day in range(1, res["days"] + 1):
        acts = by_day.get(day, [])
        acts.sort(key=lambda a: -a["at_remaining"])  # stable: keeps execution order within same time
        plan["days"].append({"day": day, "actions": acts})
    return plan


if __name__ == "__main__":
    strat = sys.argv[1] if len(sys.argv) > 1 else "balanced"
    mode = sys.argv[2] if len(sys.argv) > 2 else "A"
    res = run_sim(strat, order_mode=mode)
    s = summarize(res, strat)
    print(json.dumps({k: v for k, v in s.items() if k != "daily"}, ensure_ascii=False, indent=1))
    for d in s["daily"]:
        print(d)
