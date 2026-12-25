# -*- coding: utf-8 -*-
"""R8 strategy layout packer: block recipes on the macro grid + cell-level decor."""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from layout import Town, load_grid, load_defs, INTERIOR, PLAZA_CELLS  # noqa: E402

ROAD_ROWS = [15, 22, 35, 40, 45]
ROAD_COLS = [4, 9, 22, 32]
PLAZA_CX, PLAZA_CY = 31.0, 56.0
NEED_ROAD = ("residence", "commerce")
CORE_D = 13.0
MID_D = 17.5
RECIPES = {
    "core": ["public_big", "res_early", "shop_core", "res_big", "shop_mid"],
    "mid": ["res_big", "res_early", "shop_mid", "shop_core", "public_small"],
    "outer": ["production", "well", "res_big", "res_early", "shop_core", "shop_mid", "public_small"],
}

STRATEGIES = {
    "balanced": {
        "fishery": 3,
        "queues": {
            "production": [("orchard", 3), ("ranch", 2), ("farm", 12)],
            "shop_core": [("bakery", 2), ("grocery", 6), ("fish_shop", 3), ("stall", 3)],
            "shop_mid": [("cafe", 3), ("coastal_restaurant", 1), ("flower_shop", 3), ("pottery_shop", 1)],
            "res_early": [("garden_cabin", 8), ("stone_house", 6), ("harbor_hut", 2)],
            "res_big": [("courtyard_house", 15), ("villa", 2), ("row_house", 4)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 4)],
        },
        "decor": [("big_tree", 8), ("flowerbed", 6), ("bench", 6), ("lamp", 8), ("r61_street_lamp", 4),
                  ("r61_hydrangea_bush", 10), ("r61_pot_plants", 8), ("r61_notice_board", 1),
                  ("r61_bike_rack", 2), ("r61_cafe_table", 4), ("r61_red_mailbox", 2), ("r61_wood_signpost", 2),
                  ("r61_fence_white", 10), ("r61_rose_arch", 2), ("r61_octagon_gazebo", 1),
                  ("r61_waterlily_pond", 1)],
    },
    "commercial": {
        "fishery": 4,
        "queues": {
            "production": [("orchard", 4), ("ranch", 2), ("farm", 6)],
            "shop_core": [("bakery", 4), ("grocery", 8), ("fish_shop", 4), ("stall", 4)],
            "shop_mid": [("cafe", 4), ("coastal_restaurant", 1), ("flower_shop", 4), ("pottery_shop", 1)],
            "res_early": [("garden_cabin", 10), ("stone_house", 6), ("harbor_hut", 2)],
            "res_big": [("courtyard_house", 8), ("row_house", 10), ("apartment", 1)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 4)],
        },
        "decor": [("r61_street_lamp", 8), ("r61_cafe_table", 8), ("r61_notice_board", 2), ("r61_bike_rack", 3),
                  ("r61_news_kiosk", 2), ("r61_wood_signpost", 3), ("r61_red_mailbox", 3),
                  ("r61_pot_plants", 12), ("r61_hydrangea_bush", 10), ("big_tree", 6), ("flowerbed", 8),
                  ("bench", 6), ("lamp", 4), ("r61_lavender_field", 1), ("r61_sunflower_bed", 2),
                  ("r61_fence_white", 4),
                  ("r61_stone_wall", 4), ("r61_rose_arch", 2),
                  ("r61_waterlily_pond", 1), ("r61_octagon_gazebo", 1)],
    },
    "garden": {
        "fishery": 1,
        "queues": {
            "production": [("orchard", 4), ("ranch", 1), ("farm", 8)],
            "shop_core": [("bakery", 2), ("grocery", 5), ("fish_shop", 1), ("stall", 2)],
            "shop_mid": [("cafe", 2), ("flower_shop", 2)],
            "res_early": [("garden_cabin", 10), ("stone_house", 2), ("harbor_hut", 2)],
            "res_big": [("villa", 4), ("courtyard_house", 16), ("row_house", 5)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 4)],
        },
        "decor": [("big_tree", 12), ("flowerbed", 10), ("bench", 4), ("lamp", 4), ("r61_hydrangea_bush", 10),
                  ("r61_lavender_field", 4), ("r61_rose_arch", 6), ("r61_wisteria_trellis", 2),
                  ("r61_garden_rocker", 2), ("r61_wooden_swing", 2), ("r61_picnic_mat", 4),
                  ("r61_waterlily_pond", 1), ("r61_octagon_gazebo", 1), ("r61_stone_well", 1),
                  ("r61_pot_plants", 8), ("r61_fence_white", 10), ("r61_sunflower_bed", 4),
                  ("r61_lemon_pot", 4), ("r61_birdbath", 2), ("r61_koi_pool", 1), ("r61_windmill", 1)],
    },
    "residence": {
        "fishery": 2,
        "queues": {
            "production": [("orchard", 2), ("ranch", 1), ("farm", 6)],
            "shop_core": [("bakery", 2), ("grocery", 4), ("fish_shop", 2), ("stall", 2)],
            "shop_mid": [("cafe", 1), ("flower_shop", 1)],
            "res_early": [("garden_cabin", 18), ("stone_house", 10), ("harbor_hut", 6)],
            "res_big": [("courtyard_house", 22), ("villa", 4), ("row_house", 10)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 2)],
        },
        "decor": [("big_tree", 10), ("flowerbed", 8), ("bench", 6), ("lamp", 6), ("r61_pot_plants", 6),
                  ("r61_hydrangea_bush", 6), ("r61_fence_white", 6)],
    },
    "agriculture": {
        "fishery": 6,
        "queues": {
            "production": [("orchard", 8), ("ranch", 6), ("farm", 24)],
            "shop_core": [("bakery", 3), ("grocery", 6), ("fish_shop", 4), ("stall", 4)],
            "shop_mid": [("cafe", 2), ("coastal_restaurant", 1), ("flower_shop", 2)],
            "res_early": [("garden_cabin", 6), ("harbor_hut", 4), ("stone_house", 4)],
            "res_big": [("row_house", 4), ("courtyard_house", 6)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 4)],
        },
        "decor": [("big_tree", 8), ("flowerbed", 6), ("bench", 4), ("lamp", 6), ("r61_fence_white", 12),
                  ("r61_hydrangea_bush", 6), ("r61_lavender_field", 2), ("r61_sunflower_bed", 2),
                  ("r61_stone_well", 1), ("r61_windmill", 1)],
    },
    "compact": {
        "fishery": 3,
        "queues": {
            "production": [("orchard", 2), ("ranch", 1), ("farm", 6)],
            "shop_core": [("bakery", 3), ("grocery", 8), ("fish_shop", 4), ("stall", 4)],
            "shop_mid": [("cafe", 3), ("coastal_restaurant", 1), ("flower_shop", 3), ("pottery_shop", 1)],
            "res_early": [("harbor_hut", 6), ("garden_cabin", 8), ("stone_house", 10)],
            "res_big": [("row_house", 14), ("courtyard_house", 16), ("apartment", 2), ("villa", 1)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 2)],
        },
        "decor": [],
    },
    "beautify": {
        "fishery": 1,
        "queues": {
            "production": [("orchard", 3), ("ranch", 1), ("farm", 4)],
            "shop_core": [("bakery", 1), ("grocery", 3), ("fish_shop", 1), ("stall", 2)],
            "shop_mid": [("cafe", 2), ("flower_shop", 3), ("pottery_shop", 1)],
            "res_early": [("garden_cabin", 8), ("stone_house", 3), ("harbor_hut", 2)],
            "res_big": [("villa", 4), ("courtyard_house", 8), ("row_house", 3)],
            "public_big": [("market", 1), ("clinic", 1)],
            "public_small": [("clock_tower", 1), ("lookout", 1)],
            "well": [("well", 2)],
        },
        "decor": [("big_tree", 14), ("flowerbed", 16), ("bench", 12), ("lamp", 12), ("r61_hydrangea_bush", 14),
                  ("r61_lavender_field", 4), ("r61_rose_arch", 6), ("r61_wisteria_trellis", 2),
                  ("r61_garden_rocker", 2), ("r61_wooden_swing", 2), ("r61_picnic_mat", 6),
                  ("r61_waterlily_pond", 1), ("r61_octagon_gazebo", 1), ("r61_stone_well", 1),
                  ("r61_pot_plants", 12), ("r61_fence_white", 12), ("r61_sunflower_bed", 4),
                  ("r61_lemon_pot", 4), ("r61_birdbath", 2), ("r61_koi_pool", 1), ("r61_windmill", 1),
                  ("r61_street_lamp", 8), ("r61_cafe_table", 6), ("r61_notice_board", 1),
                  ("r61_bike_rack", 2), ("r61_red_mailbox", 2), ("r61_wood_signpost", 2)],
    },
}


def block_d(blk):
    cx = sum(x for x, y in blk) / len(blk)
    cy = sum(y for x, y in blk) / len(blk)
    return math.hypot(cx - PLAZA_CX, cy - PLAZA_CY)


def free_blocks(t):
    free = set((mx, my) for my in range(t.MH) for mx in range(t.MW)
               if t.mland[my][mx] and (mx, my) not in t.roads and (mx, my) not in t.occ)
    seen = set()
    blocks = []
    for c in sorted(free):
        if c in seen:
            continue
        st = [c]
        seen.add(c)
        blk = []
        while st:
            x, y = st.pop()
            blk.append((x, y))
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if n in free and n not in seen:
                    seen.add(n)
                    st.append(n)
        blocks.append(blk)
    blocks.sort(key=block_d)
    return blocks


def touches_road_cells(t, cells):
    return t.touches_road_cells([(2 * mx + dx, 2 * my + dy) for mx, my in cells for dx in (0, 1) for dy in (0, 1)])


def tile_block(t, blk, prio, queues):
    free = set(blk)
    for c in sorted(blk, key=lambda p: (p[1], p[0])):
        if c not in free:
            continue
        for qname in prio:
            placed = False
            for item in queues.get(qname, []):
                bid, rem = item
                if rem <= 0:
                    continue
                d = t.defs[bid]
                if d["w"] % 2 or d["h"] % 2:
                    continue
                mw, mh = d["w"] // 2, d["h"] // 2
                mx, my = c
                cells = [(mx + dx, my + dy) for dx in range(mw) for dy in range(mh)]
                if not all(cc in free for cc in cells):
                    continue
                if (d["cat"] in NEED_ROAD or bid == "ranch") and not touches_road_cells(t, cells):
                    continue
                for cc in cells:
                    free.discard(cc)
                t.occ.update(cells)
                t.buildings.append((bid, 2 * mx, 2 * my, 0))
                item[1] = rem - 1
                placed = True
                break
            if placed:
                break
    return free


def place_fisheries(t, n):
    """Fishery needs water + (land or shallow); this map's shore is rock-rimmed, so use shallow-water rects."""
    fw, fh = t.defs["fishery"]["w"], t.defs["fishery"]["h"]
    cands = []
    for y in range(0, t.h - fh + 1, 2):
        for x in range(0, t.w - fw + 1, 2):
            cells = [(x + dx, y + dy) for dx in range(fw) for dy in range(fh)]
            if any(c in t.blocked_cells for c in cells):
                continue
            vals = [t.grid[cy][cx] for cx, cy in cells]
            if 3 in vals:
                continue
            land = sum(1 for v in vals if v == 0)
            shallow = sum(1 for v in vals if v == 1)
            sea = sum(1 for v in vals if v == 2)
            water = shallow + sea
            if water == 0 or (land + shallow) == 0:
                continue
            ring = math.hypot(x / 2.0 + fw / 4.0 - PLAZA_CX, y / 2.0 + fh / 4.0 - PLAZA_CY)
            cands.append((round(ring, 2), -shallow, -land, x, y))
    cands.sort(key=lambda c: (-c[0], c[1], c[2]))
    chosen = []
    for ring, nsh, nland, x, y in cands:
        if len(chosen) >= n:
            break
        cells = set((x + dx, y + dy) for dx in range(fw) for dy in range(fh))
        if cells & t.blocked_cells:
            continue
        t.mark_cells(cells)
        t.buildings.append(("fishery", x, y, 0))
        chosen.append((x, y))
    if len(chosen) < n:
        print("  !! fishery spots only", len(chosen), "of", n)
    return chosen


def pack(strategy, use_decor=True, overrides=None):
    w, h, grid = load_grid()
    cfg, defs = load_defs()
    if overrides:
        for bid, ov in overrides.get("buildings", {}).items():
            if bid in defs:
                defs[bid].update(ov)
    t = Town(w, h, grid, defs)
    t.add_tutorial()
    t.build_streets(rows=ROAD_ROWS, cols=ROAD_COLS)
    drop = t.fix_roads()
    if drop:
        print("  !! dropped disconnected road blocks:", len(drop))
    spec = STRATEGIES[strategy]
    queues = {k: [[bid, n] for bid, n in v] for k, v in spec["queues"].items()}
    place_fisheries(t, int(spec.get("fishery", 0)))
    blocks = free_blocks(t)
    left = set()
    for blk in blocks:
        d = block_d(blk)
        zone = "core" if d <= CORE_D else ("mid" if d <= MID_D else "outer")
        left |= tile_block(t, blk, RECIPES[zone], queues)
    short = []
    for cat, q in queues.items():
        for bid, rem in q:
            if rem > 0:
                short.append((bid, rem))
    if short:
        print("  !! short:", short)
    t.left_cells = left
    if use_decor:
        n = add_cell_decor(t, spec["decor"])
        t.decor_placed = n
    return t


def _used_cells(t):
    used = set()
    for bid, x, y, rot in t.buildings:
        d = t.defs[bid]
        w, h = d["w"], d["h"]
        if rot & 1 and d.get("swap_footprint"):
            w, h = h, w
        for dx in range(w):
            for dy in range(h):
                used.add((x + dx, y + dy))
    for mx, my in t.roads:
        for dx in (0, 1):
            for dy in (0, 1):
                used.add((2 * mx + dx, 2 * my + dy))
    used |= set(INTERIOR) | PLAZA_CELLS
    return used


def add_cell_decor(t, counts):
    used = _used_cells(t)

    def fits(x, y, w, h):
        for dx in range(w):
            for dy in range(h):
                cx, cy = x + dx, y + dy
                if cx < 0 or cy < 0 or cx >= t.w or cy >= t.h:
                    return False
                if t.grid[cy][cx] != 0 or (cx, cy) in used:
                    return False
        return True

    def near_used(x, y, w, h, radius=2):
        for dx in range(-radius, w + radius):
            for dy in range(-radius, h + radius):
                if (x + dx, y + dy) in used:
                    return True
        return False

    all_cells = [(x, y) for y in range(t.h) for x in range(t.w) if t.grid[y][x] == 0]
    all_cells.sort(key=lambda p: (abs(p[0] - PLAZA_CX * 2 - 1) + abs(p[1] - PLAZA_CY * 2), p[1], p[0]))
    placed = {}
    total_cells = 0
    for bid, n in counts:
        d = t.defs[bid]
        done = 0
        for x, y in all_cells:
            if done >= n:
                break
            if not fits(x, y, d["w"], d["h"]):
                continue
            if not near_used(x, y, d["w"], d["h"], 2):
                continue
            for dx in range(d["w"]):
                for dy in range(d["h"]):
                    used.add((x + dx, y + dy))
            t.buildings.append((bid, x, y, 0))
            done += 1
            total_cells += d["w"] * d["h"]
        placed[bid] = done
    t.decor_missing = {k: (v, n) for (k, n), v in zip(counts, placed.values()) if v < n}
    return total_cells


def totals(t):
    cost = 0.0
    cats = {}
    counts = {}
    for bid, x, y, rot in t.buildings:
        d = t.defs[bid]
        if bid == "road":
            continue
        cost += d["cost"]
        a = d["w"] * d["h"]
        cats[d["cat"]] = cats.get(d["cat"], 0) + a
        counts[bid] = counts.get(bid, 0) + 1
    cost += 5.0 * len(t.roads)
    st = t.stats()
    return {"cost": cost, "cats": cats, "counts": counts, "used": st["used"], "road_cells": st["road_cells"],
            "buildings": len(t.buildings)}


if __name__ == "__main__":
    strat = sys.argv[1] if len(sys.argv) > 1 else "balanced"
    t = pack(strat)
    print(t.ascii())
    print(t.stats())
    print(totals(t))
    print("decor missing", getattr(t, "decor_missing", None))
