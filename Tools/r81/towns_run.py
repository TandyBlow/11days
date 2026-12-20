# -*- coding: utf-8 -*-
"""R8.1 Part 4: build/validate/stats/plans/saves for the three redesigned towns."""
import collections
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
import town_r81 as T  # noqa: E402
import econ_r8 as E  # noqa: E402
import core as C  # noqa: E402
import sens as S  # noqa: E402
from layout import load_grid, rect_cells, INTERIOR, PLAZA_CELLS, FX, FY, FW, FH, TUT_STALL, TUT_HUT  # noqa: E402

TOWNS = ("A", "B", "C")
LABEL = {"A": "均衡型小镇", "B": "紧凑商业型", "C": "住宅花园型"}
OUT = os.path.join(ROOT, "docs", "r81", "out")
TOWN_DIR = os.path.join(ROOT, "docs", "r81", "towns")
PLAN_DIR = os.path.join(ROOT, "docs", "r81", "plans")
VERIFY = os.path.join(ROOT, "_r81verify")
PAN = {"cx": 50.0, "cy": 65.0, "ortho": 12.0}
SAVE_REMAINING = 0.5
COAST_BIDS = {"harbor_hut", "stilt_house", "coastal_restaurant"}


def jdump(path, obj, indent=1):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False, indent=indent)


def b_cells(bid, x, y, rot, defs):
    d = defs[bid]
    w, h = d["w"], d["h"]
    if rot & 1 and d.get("swap_footprint"):
        w, h = h, w
    return [(x + dx, y + dy) for dx in range(w) for dy in range(h)]


def _water_dist(t):
    """Distance transform (BFS) from water/rock cells on the cell grid."""
    dist = [[10 ** 9] * t.w for _ in range(t.h)]
    dq = collections.deque()
    for y in range(t.h):
        for x in range(t.w):
            if t.grid[y][x] != 0:
                dist[y][x] = 0
                dq.append((x, y))
    while dq:
        x, y = dq.popleft()
        d = dist[y][x] + 1
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < t.w and 0 <= ny < t.h and dist[ny][nx] > d:
                dist[ny][nx] = d
                dq.append((nx, ny))
    return dist


def validate(t, name):
    defs = t.defs
    errs = []
    warns = []
    road_cells = {}
    for (mx, my) in t.roads:
        if not t.mland[my][mx]:
            errs.append("road on non-land block %s" % ((mx, my),))
        for c in rect_cells(2 * mx, 2 * my, 2, 2):
            road_cells[c] = "road"
    owner = {}
    cell_sets = {}
    nondecor = []
    for idx, (bid, x, y, rot) in enumerate(t.buildings):
        d = defs[bid]
        cells = b_cells(bid, x, y, rot, defs)
        cell_sets[idx] = set(cells)
        is_decor = d.get("cat") == "scenery"
        for (cx, cy) in cells:
            if cx < 0 or cy < 0 or cx >= t.w or cy >= t.h:
                errs.append("%s out of bounds @%d,%d" % (bid, x, y))
                continue
            if (cx, cy) in road_cells:
                errs.append("%s overlaps road cell %s" % (bid, (cx, cy)))
            if (cx, cy) in owner:
                errs.append("%s overlaps %s at %s" % (bid, owner[(cx, cy)], (cx, cy)))
            owner[(cx, cy)] = bid
            is_tut = (bid == "stall" and (x, y) == TUT_STALL) or (bid == "harbor_hut" and (x, y) == TUT_HUT)
            if (cx, cy) in PLAZA_CELLS or (cx, cy) in INTERIOR:
                if is_tut and (cx, cy) in PLAZA_CELLS and (cx, cy) not in INTERIOR:
                    warns.append("tutorial %s overlaps plaza edge at %s (known R7 issue)" % (bid, (cx, cy)))
                else:
                    errs.append("%s inside plaza/interior at %s" % (bid, (cx, cy)))
            v = t.grid[cy][cx]
            if bid == "fishery":
                if v == 3:
                    errs.append("fishery on rock")
            else:
                if v != 0:
                    errs.append("%s on terrain %d at %s" % (bid, v, (cx, cy)))
        if bid == "fishery":
            vals = [t.grid[cy][cx] for cx, cy in cells]
            if not any(v in (1, 2) for v in vals) or not any(v in (0, 1) for v in vals):
                errs.append("fishery not on shore")
        if not is_decor:
            nondecor.append((idx, bid, x, y, rot, cells))
    # reachability for residence/commerce
    for idx, bid, x, y, rot, cells in nondecor:
        d = defs[bid]
        if d["cat"] in ("residence", "commerce"):
            if not t.touches_road_cells(set(cells)):
                errs.append("%s @%d,%d not road-adjacent" % (bid, x, y))
    # reserved keeps only decor
    for idx, bid, x, y, rot, cells in nondecor:
        for (cx, cy) in cells:
            if (cx // 2, cy // 2) in t.reserved:
                errs.append("%s occupies reserved garden block" % bid)
                break
    # road connectivity from fountain seeds
    comp = t.road_components()
    if comp != t.roads:
        errs.append("road blocks not connected to fountain: %d" % len(t.roads - comp))
    # tutorial skip is expected
    expected_skip = None
    for bid, x, y, bw, bh in t.tutorial:
        if bid != "road":
            for c in rect_cells(x, y, bw, bh):
                expected_skip = expected_skip or set()
                expected_skip.add((c[0] // 2, c[1] // 2))
    for sk in t.skipped_blocks:
        if sk not in expected_skip:
            errs.append("unexpected skipped road block %s" % (sk,))
    if t.dropped_blocks:
        errs.append("dropped road blocks %s" % (t.dropped_blocks,))
    # landmarks / coastal check
    wd = _water_dist(t)
    marks = {}
    for idx, bid, x, y, rot, cells in nondecor:
        if bid in ("clinic", "clock_tower", "lookout", "market", "coastal_restaurant", "tower"):
            marks.setdefault(bid, []).append((x, y, round(x / 2.0, 1), round(y / 2.0, 1)))
        if bid in ("lookout", "coastal_restaurant"):
            md = min(wd[cy][cx] for cx, cy in cells)
            if md > 6:
                errs.append("%s not coastal (water dist %d)" % (bid, md))
    # reserved garden decor
    garden_decor = 0
    for (bid, x, y, rot) in t.buildings:
        if defs[bid].get("cat") != "scenery":
            continue
        for c in b_cells(bid, x, y, rot, defs):
            if (c[0] // 2, c[1] // 2) in t.reserved:
                garden_decor += 1
                break
    res = {"errors": errs, "warnings": warns, "landmarks": marks,
           "reserved_blocks": len(t.reserved), "reserved_decor_items": garden_decor,
           "skipped_blocks": t.skipped_blocks, "dropped_blocks": t.dropped_blocks,
           "road_blocks": len(t.roads), "road_cells": len(road_cells)}
    return res


def plan_stats(t, plan, data):
    defs = data["by_id"]
    seq = []
    road_ops = 0
    road_blocks_planned = 0
    for d in plan["days"]:
        for a in d["actions"]:
            if a["op"] == "road":
                road_ops += 1
                road_blocks_planned += len({tuple(c) for c in a["cells"]})
            elif a["op"] == "place":
                seq.append(a["bid"])
    # consecutive same-building in plan order (non-road placements)
    runs = []
    cur = None
    n = 0
    for bid in seq:
        if bid == cur:
            n += 1
        else:
            if cur is not None:
                runs.append((cur, n))
            cur, n = bid, 1
    if cur is not None:
        runs.append((cur, n))
    runs_sorted = sorted(runs, key=lambda r: (-r[1], r[0]))
    per_bid_max = {}
    for bid, n in runs:
        per_bid_max[bid] = max(per_bid_max.get(bid, 0), n)
    prim_seq = [b for b in seq if defs[b]["cat"] != "scenery"]
    prim_runs = []
    cur = None
    n = 0
    for bid in prim_seq:
        if bid == cur:
            n += 1
        else:
            if cur is not None:
                prim_runs.append((cur, n))
            cur, n = bid, 1
    if cur is not None:
        prim_runs.append((cur, n))
    # spatial same-bid clusters (edge adjacent footprints)
    occ = {}
    items = []
    for i, (bid, x, y, rot) in enumerate(t.buildings):
        if defs[bid].get("cat") == "scenery":
            continue
        cells = set(b_cells(bid, x, y, rot, defs))
        items.append((i, bid, cells))
        for c in cells:
            occ[c] = i
    parent = {i: i for i, _, _ in items}
    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    items_by_i = {i: (i, bid, cells) for i, bid, cells in items}
    by_bid = collections.defaultdict(list)
    for i, bid, _ in items:
        by_bid[bid].append(i)
    cell_item = {}
    for i, bid, cells in items:
        for c in cells:
            cell_item[c] = i
    for bid, idxs in by_bid.items():
        for i in idxs:
            cells = items_by_i[i][2]
            nbrs = set()
            for (cx, cy) in cells:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    j = cell_item.get((cx + dx, cy + dy))
                    if j is not None and j != i and items_by_i[j][1] == bid:
                        nbrs.add(j)
            for j in nbrs:
                ra, rb = find(i), find(j)
                if ra != rb:
                    parent[ra] = rb
    clusters = collections.Counter()
    for i, bid, _ in items:
        clusters[(bid, find(i))] += 1
    cl = sorted([(bid, n) for (bid, root), n in clusters.items() if n >= 2], key=lambda r: (-r[1], r[0]))
    return {"placements": len(seq), "primary_placements": len(prim_seq), "decor_placements": len(seq) - len(prim_seq),
            "road_ops": road_ops, "road_blocks_planned": road_blocks_planned,
            "plan_order_max_run": runs_sorted[0] if runs_sorted else None,
            "plan_order_runs_ge3": [(b, n) for b, n in runs_sorted if n >= 3],
            "plan_order_runs_ge3_count": sum(1 for b, n in runs if n >= 3),
            "per_bid_max_run": dict(sorted(per_bid_max.items(), key=lambda kv: (-kv[1], kv[0]))),
            "primary_max_run": max([n for b, n in prim_runs] + [0]),
            "primary_runs_ge3": sorted([(b, n) for b, n in prim_runs if n >= 3], key=lambda r: (-r[1], r[0])),
            "spatial_same_bid_clusters": cl[:15]}


def layout_stats(t, name):
    defs = t.defs
    cov = T._layout_coverage(t)
    counts = collections.Counter()
    cats = collections.Counter()
    decor = collections.Counter()
    for bid, x, y, rot in t.buildings:
        d = defs[bid]
        if d.get("cat") == "scenery":
            decor[bid] += 1
        else:
            counts[bid] += 1
            cats[d["cat"]] += 1
    res_mix = {bid: n for bid, n in counts.items() if defs[bid]["cat"] == "residence"}
    res = sum(res_mix.values())
    road_cells = cov["by_cat"].get("road", 0)
    out = {"name": name, "label": LABEL[name], "coverage": cov, "road_share_pct": round(100.0 * road_cells / cov["covered"], 1),
           "category_buildings": dict(sorted(cats.items())), "building_counts": dict(sorted(counts.items())),
           "residence_mix": dict(sorted(res_mix.items())), "residence_types": len(res_mix),
           "decor_counts": dict(sorted(decor.items())), "decor_types": len(decor), "decor_items": sum(decor.values()),
           "fisheries": [list(xy) for xy in getattr(t, "fisheries", [])],
           "preplaced": [[b, round(x, 1), round(y, 1)] for x, y, b in getattr(t, "preplaced", [])],
           "left_blocks": len(getattr(t, "left_blocks", [])),
           "leftover_queues": {k: sum(n for b, n in v) for k, v in getattr(t, "zone_leftover", {}).items()},
           "buildings": [[b, x, y, rot] for b, x, y, rot in t.buildings],
           "roads": sorted([list(r) for r in t.roads])}
    # building-type shares
    out["top_building_types"] = sorted(counts.items(), key=lambda kv: (-kv[1], kv[0]))[:12]
    out["residence_max_share"] = round(max(res_mix.values()) / res, 3) if res else 0.0
    return out


def road_overlap(towns):
    roads = {k: set(towns[k].roads) for k in TOWNS}
    out = {}
    for a, b in (("A", "B"), ("A", "C"), ("B", "C")):
        inter = roads[a] & roads[b]
        union = roads[a] | roads[b]
        out[a + b] = {"inter": len(inter), "union": len(union),
                      "jaccard_pct": round(100.0 * len(inter) / len(union), 2) if union else 0.0,
                      "overlap_min_pct": round(100.0 * len(inter) / min(len(roads[a]), len(roads[b])), 2),
                      "overlap_a_pct": round(100.0 * len(inter) / len(roads[a]), 2),
                      "overlap_b_pct": round(100.0 * len(inter) / len(roads[b]), 2)}
    import pack
    r8 = set(pack.pack("balanced").roads)
    for k in TOWNS:
        inter = roads[k] & r8
        out["vs_R8_" + k] = {"r8_blocks": len(r8), "blocks": len(roads[k]), "inter": len(inter),
                             "jaccard_pct": round(100.0 * len(inter) / len(roads[k] | r8), 2),
                             "overlap_r8_pct": round(100.0 * len(inter) / len(r8), 2),
                             "overlap_town_pct": round(100.0 * len(inter) / len(roads[k]), 2)}
    out["r8_pairwise"] = {"note": "R8 three towns share the same 319-block template", "r8_blocks": len(r8)}
    return out


def do_stats():
    towns = {}
    out = {"towns": {}, "road_overlap": None}
    for nm in TOWNS:
        t = T.build_layout(nm)
        towns[nm] = t
        v = validate(t, nm)
        ls = layout_stats(t, nm)
        tjson = {k: ls[k] for k in ls if k not in ("buildings", "roads")}
        tjson["validation"] = v
        jdump(os.path.join(TOWN_DIR, "town_%s.json" % nm), {"meta": tjson, "buildings": ls["buildings"], "roads": ls["roads"]})
        out["towns"][nm] = {"label": LABEL[nm], "validation": v, "stats": {k: ls[k] for k in ls if k not in ("buildings", "roads")}}
        print("==", nm, LABEL[nm], "cov", ls["coverage"]["pct"], ls["coverage"]["by_cat"], "errs", len(v["errors"]),
              "warns", len(v["warnings"]), "road_share", ls["road_share_pct"], "res_mix", ls["residence_mix"])
        for e in v["errors"][:10]:
            print("   ERR", e)
        print("   landmarks", v["landmarks"], "garden_decor", v["reserved_decor_items"], "/", v["reserved_blocks"])
    out["road_overlap"] = road_overlap(towns)
    jdump(os.path.join(OUT, "towns_r81.json"), out)
    print("road overlap:")
    for k, v in out["road_overlap"].items():
        if k == "r8_pairwise":
            continue
        print("  ", k, v)


def closeups(t, data):
    by_id = data["by_id"]
    groups = {"residence": [], "commerce": [], "production": [], "coast": []}
    for bid, x, y, rot in t.buildings:
        d = by_id[bid]
        if d.get("cat") == "scenery":
            continue
        c = (x + d["w"] / 2.0, y + d["h"] / 2.0)
        if d["cat"] in groups:
            groups[d["cat"]].append(c)
        if bid in COAST_BIDS:
            groups["coast"].append(c)
    out = {"fountain": (FX + FW / 2.0, FY + FH / 2.0, 2.6)}
    for k, rad, ortho in (("residence", 16.0, 3.8), ("commerce", 14.0, 3.4), ("production", 20.0, 4.0), ("coast", 16.0, 4.0)):
        c = dense(groups[k], rad)
        out[k] = (c[0], c[1], ortho) if c else (50.0, 65.0, ortho)
    return out


def dense(pts, radius):
    if not pts:
        return None
    best = None
    for cx, cy in pts:
        near = [(x, y) for x, y in pts if math.hypot(x - cx, y - cy) <= radius]
        key = (len(near), -sum(math.hypot(x - cx, y - cy) for x, y in near))
        if best is None or key > best[0]:
            best = (key, (sum(x for x, _ in near) / len(near), sum(y for _, y in near) / len(near)))
    return best[1]


def make_shots(nm, t, data, min_at):
    cu = closeups(t, data)
    shots = []
    for d in (1, 3, 6):
        at = round(max(min_at.get(d, 5.0) - 1.0, 0.6), 2)
        shots.append({"day": d, "file": "%s_d%d_panorama.png" % (nm, d), "at_remaining": at, **PAN,
                      "label": "day%d panorama" % d})
    last = min_at.get(9, 5.0)
    day9 = [("panorama", PAN, last - 0.6)]
    for k, (name, key) in enumerate((("fountain", "fountain"), ("main_street", "commerce"),
                                     ("residential", "residence"), ("coast", "coast"), ("farmland", "production"))):
        cx, cy, ortho = cu[key]
        day9.append((name, {"cx": round(cx, 2), "cy": round(cy, 2), "ortho": ortho}, last - 0.6 - 0.3 * (k + 1)))
    for name, cam, fixed in day9:
        at = round(max(fixed, 0.5), 2)
        shots.append({"day": 9, "file": "%s_d9_%s.png" % (nm, name), "at_remaining": at, **cam, "label": "day9 " + name})
    return shots


def build_items_new(t):
    """Generic road-op grouping for non-R8 road networks (replaces econ_r8.build_items)."""
    road_blocks = sorted(set(t.roads) - {E.TUT_BLOCK})
    free = set(road_blocks)
    ops = []
    for (x, y) in road_blocks:
        if (x, y) not in free:
            continue
        hr = []
        nx = x
        while (nx, y) in free:
            hr.append((nx, y))
            nx -= 1
        nx = x + 1
        while (nx, y) in free:
            hr.append((nx, y))
            nx += 1
        vr = []
        ny = y
        while (x, ny) in free:
            vr.append((x, ny))
            ny -= 1
        ny = y + 1
        while (x, ny) in free:
            vr.append((x, ny))
            ny += 1
        if len(hr) >= len(vr):
            run = sorted(hr)
            d = "h"
        else:
            run = sorted(vr)
            d = "v"
        for c in run:
            free.discard(c)
        ops.append({"blocks": run, "dir": d})
    road_items = []
    block_to_item = {}
    for op in ops:
        bl = op["blocks"]
        cells = [[2 * mx, 2 * my] for mx, my in bl]
        it = {"kind": "road", "blocks": bl, "cells": cells, "cost": E.ROAD_CELL_COST * len(bl),
              "unlock": 1, "prereq": [], "ring": 0.0, "cat": "road", "bid": "road", "done": False,
              "id": len(road_items)}
        road_items.append(it)
        for b in bl:
            block_to_item[b] = it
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
    tut = {(E.TUT_STALL[0], E.TUT_STALL[1]), (E.TUT_HUT[0], E.TUT_HUT[1])}
    b_items = []
    for bid, x, y, rot in t.buildings:
        if (x, y) in tut:
            continue
        d = t.defs[bid]
        w, h = d["w"], d["h"]
        ab = E._adjacent_blocks(t, x, y, w, h)
        pre = []
        for b in sorted(ab):
            it = block_to_item.get(b)
            if it is not None and it not in pre:
                pre.append(it)
        mx, my = x / 2.0 + w / 4.0, y / 2.0 + h / 4.0
        ring = math.hypot(mx - E.PLAZA_CX, my - E.PLAZA_CY)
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


def run_r81(nm, t, data, stop_t=None, min_cash=0.0):
    return E.run_sim(nm, policy="engine", data=data, layout=t, min_cash=min_cash, stop_t=stop_t)


def do_plans():
    E.build_items = build_items_new
    data = C.load_data("r8")
    grid = load_grid()[2]
    meta = {}
    all_stats = {}
    for nm in TOWNS:
        t = T.build_layout(nm)
        res = run_r81(nm, t, data, stop_t=None, min_cash=0.0)
        sm = E.summarize(res, nm)
        print("==", nm, "left_primary", sm["left_primary"], "left_decor", sm["left_decor"], "actions", sm["actions_items"],
              "fin", sm["final_funds"], "pop", sm["final_pop"], "wait", sm["total_wait"], "max_wait", sm["max_wait"])
        if sm["left_primary"] or sm["left_decor"]:
            lp = [(it["bid"], it.get("x"), it.get("y"), it["unlock"]) for it in res["left_primary"][:12]]
            ld = [(it["bid"], it.get("x"), it.get("y"), it["unlock"]) for it in res["left_decor"][:12]]
            print("   leftover primary", len(res["left_primary"]), lp)
            print("   leftover decor", len(res["left_decor"]), ld)
            continue
        by_day = collections.defaultdict(list)
        for day, at, it in res["schedule"]:
            by_day[day].append(at)
        min_at = {d: min(v) for d, v in by_day.items()}
        shots = make_shots(nm, t, data, min_at)
        stop = {"type": "day_end", "day": 9, "save_remaining": SAVE_REMAINING}
        plan = E.export_plan(res, nm, shots=shots, stop=stop)
        pp = os.path.join(PLAN_DIR, "plan_r81_%s.json" % nm)
        jdump(pp, plan)
        # replay validation
        rp = C.replay(plan, data, mode="fixed", stop_t=1079, grid=grid, defs=data["by_id"])
        res0 = run_r81(nm, t, data, stop_t=1079)
        sim0 = res0["sim"]
        snap = rp["snap_1079"]
        same = {"funds": round(snap["funds"] - sim0.funds, 2) if snap else None,
                "pop": snap["pop"] - sim0.total_pop() if snap else None,
                "buildings": snap["buildings"] - len(sim0.buildings) if snap else None,
                "cov": snap["coverage"]["coverage_pct"] if snap else None,
                "failures": len(rp["failures"]), "executed": len(rp["actions_log"])}
        print("   shots", len(shots), "plan", os.path.getsize(pp), "B  replay check", same)
        ps = plan_stats(t, plan, data)
        all_stats[nm] = ps
        meta[nm] = {"summary": {k: sm[k] for k in ("final_funds", "final_stock", "final_pop", "n_place", "n_road", "n_decor",
                                                    "actions_items", "left_primary", "left_decor", "total_wait", "max_wait", "waits_gt15")},
                    "min_at": min_at, "shots": shots, "stop": stop,
                    "actions_per_day": {str(d): len(v) for d, v in by_day.items()},
                    "daily": sm["daily"], "replay": same,
                    "plan_stats": ps}
        for sh in shots:
            print("   ", sh["file"], "day", sh["day"], "at", sh["at_remaining"], "cam", sh["cx"], sh["cy"], sh["ortho"])
    jdump(os.path.join(PLAN_DIR, "plans_meta_r81.json"), meta)
    jdump(os.path.join(OUT, "towns_plan_stats.json"), all_stats)


def do_econ():
    E.build_items = build_items_new
    grid = load_grid()[2]
    layouts = {nm: T.build_layout(nm) for nm in TOWNS}
    configs = {
        "old": C.load_data("old"),
        "r8": C.load_data("r8"),
        "cost0.80_price1.10_f800_g120": C.load_data("old", overrides=S.make_overrides(0.80, 1.10, 800, 120)),
        "cost0.75_price1.10_f800_g120": C.load_data("old", overrides=S.make_overrides(0.75, 1.10, 800, 120)),
        "cost0.72_price1.10_f800_g120": C.load_data("old", overrides=S.make_overrides(0.72, 1.10, 800, 120)),
        "cost0.69_price1.05_f800_g120": C.load_data("old", overrides=S.make_overrides(0.69, 1.05, 800, 120)),
        "cost0.69_price1.10_f800_g80": C.load_data("old", overrides=S.make_overrides(0.69, 1.10, 800, 80)),
        "cost0.69_price1.10_f700_g120": C.load_data("old", overrides=S.make_overrides(0.69, 1.10, 700, 120)),
    }
    out = {}
    for cname, data in configs.items():
        out[cname] = {}
        for nm in TOWNS:
            res = E.run_sim(nm, policy="engine", data=data, layout=layouts[nm], min_cash=0.0)
            sm = E.summarize(res, nm)
            sim = res["sim"]
            cov = C.coverage_of_state(sim, grid, data["by_id"])
            out[cname][nm] = {"complete": sm["left_primary"] == 0 and sm["left_decor"] == 0,
                              "left_primary": sm["left_primary"], "left_decor": sm["left_decor"],
                              "actions_items": sm["actions_items"], "total_wait": sm["total_wait"],
                              "final_funds": sm["final_funds"], "final_pop": sm["final_pop"],
                              "coverage_pct": cov["coverage_pct"], "coverage_by_cat": cov["by_cat"]}
            print("ECON %-30s %s complete=%s left=%d/%d acts=%d wait=%.0f funds=%.0f pop=%d cov=%.1f%%" % (
                cname, nm, out[cname][nm]["complete"], sm["left_primary"], sm["left_decor"],
                sm["actions_items"], sm["total_wait"], sm["final_funds"], sm["final_pop"], cov["coverage_pct"]))
    jdump(os.path.join(OUT, "towns_econ.json"), out)


def do_saves():
    E.build_items = build_items_new
    import offline_save as OS
    OS.OUT_ROOT = VERIFY
    data = C.load_data("r8")
    unlock = OS.unlock_names()
    os.makedirs(PLAN_DIR, exist_ok=True)
    meta = {}
    for nm in TOWNS:
        t = T.build_layout(nm)
        res = E.run_sim(nm, policy="engine", data=data, layout=t, min_cash=0.0, stop_t=1079)
        sim = res["sim"]
        if res["left_primary"] or res["left_decor"]:
            raise RuntimeError("%s incomplete at 1079: %d/%d" % (nm, len(res["left_primary"]), len(res["left_decor"])))
        state, sim, m = OS.write_save(nm, sim, unlock, sub="offline_save")
        day_timer = 40.0
        _, sim2, m2 = OS.write_save(nm, sim, unlock, sub="offline_view", kind="offline_simulation_view_save", day_timer=day_timer)
        cu = closeups(t, data)
        start = round(min(day_timer - 2.4, 37.6), 2)
        shots = [{"day": 9, "file": "%s_d9_panorama.png" % nm, "at_remaining": start, **PAN, "label": "day9 panorama"}]
        for k, (name, key) in enumerate((("fountain", "fountain"), ("main_street", "commerce"),
                                         ("residential", "residence"), ("coast", "coast"))):
            cx, cy, ortho = cu[key]
            shots.append({"day": 9, "file": "%s_d9_%s.png" % (nm, name), "at_remaining": round(start - 0.1 * (k + 1), 2),
                          "cx": round(cx, 2), "cy": round(cy, 2), "ortho": ortho, "label": "day9 " + name})
        plan = {"town": nm + "_view", "mode": "continue", "days": [], "shots": shots,
                "stop": {"type": "day_end", "day": 9, "save_remaining": 0.25}}
        jdump(os.path.join(PLAN_DIR, "plan_r81_%s_view.json" % nm), plan)
        meta[nm] = {"stop_t": 1079, "natural_day_timer": 0.2, "day_timer": day_timer,
                    "day_timer_overridden": bool(m2["day_timer_overridden"]),
                    "funds": m["funds"], "stock": m["stock"], "pop": m["pop"], "buildings": m["buildings"],
                    "coverage_cells": m["coverage_cells"], "coverage_pct": m["coverage_pct"],
                    "offline_save": os.path.relpath(os.path.join(VERIFY, nm, "offline_save"), ROOT).replace("\\", "/"),
                    "offline_view": os.path.relpath(os.path.join(VERIFY, nm, "offline_view"), ROOT).replace("\\", "/"),
                    "shots": shots}
        print("== save", nm, "stop_t", 1079, "timer", day_timer, "overridden", meta[nm]["day_timer_overridden"],
              "funds", m["funds"], "stock", m["stock"], "pop", m["pop"], "bld", m["buildings"], "cov", m["coverage_pct"])
        for sh in shots:
            print("   ", sh["file"], "at", sh["at_remaining"], "cam", sh["cx"], sh["cy"], sh["ortho"])
    jdump(os.path.join(PLAN_DIR, "views_meta_r81.json"), meta)


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "stats"
    t0 = time.time()
    if cmd == "stats":
        do_stats()
    elif cmd == "plans":
        do_plans()
    elif cmd == "econ":
        do_econ()
    elif cmd == "saves":
        do_saves()
    else:
        raise SystemExit("unknown cmd " + cmd)
    print("done %.1fs" % (time.time() - t0))
