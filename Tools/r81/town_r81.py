# -*- coding: utf-8 -*-
"""R8.1 Part 4: three new towns with independent road networks, zone recipes and spatial decor."""
import json
import math
import os
import sys
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
from layout import Town, load_grid, load_defs, rect_cells, INTERIOR, FX, FY, FW, FH  # noqa: E402
import pack  # noqa: E402

OUT = os.path.join(ROOT, "docs", "r81", "towns")
PLAZA_CX, PLAZA_CY = 15.5, 27.75
NEED_ROAD = ("residence", "commerce")


# ---------------- road helpers

def _expand_line(a, b):
    (x0, y0), (x1, y1) = a, b
    out = []
    if x0 == x1:
        s, e = sorted((y0, y1))
        out = [(x0, y) for y in range(s, e + 1)]
    elif y0 == y1:
        s, e = sorted((x0, x1))
        out = [(x, y0) for x in range(s, e + 1)]
    else:
        raise ValueError("road segment must be axis aligned: %s -> %s" % (a, b))
    return out


def expand_roads(segs):
    blocks = []
    seen = set()
    for a, b in segs:
        for p in _expand_line(a, b):
            if p not in seen:
                seen.add(p)
                blocks.append(p)
    return blocks


class NewTown(Town):
    def __init__(self, w, h, grid, defs):
        super().__init__(w, h, grid, defs)
        self.skipped_blocks = []
        self.dropped_blocks = []
        self.reserved = set()
        self.caps = {}

    def add_tutorial(self):
        super().add_tutorial()

    def add_roads(self, blocks):
        added = []
        for mx, my in blocks:
            if (mx, my) in self.roads:
                continue
            if self.can_road(mx, my):
                self.roads.add((mx, my))
                added.append((mx, my))
            else:
                self.skipped_blocks.append((mx, my))
        for mx, my in added:
            self.mark_cells(rect_cells(2 * mx, 2 * my, 2, 2))
        drop = self.fix_roads()
        self.dropped_blocks += sorted(drop)
        return added

    def reserve(self, blocks):
        for mx, my in blocks:
            self.reserved.add((mx, my))
            self.occ.add((mx, my))

    def free_components(self):
        free = set((mx, my) for my in range(self.MH) for mx in range(self.MW)
                   if self.mland[my][mx] and (mx, my) not in self.roads
                   and (mx, my) not in self.occ and (mx, my) not in self.reserved)
        seen = set()
        comps = []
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
            blk.sort()
            cx = sum(x for x, y in blk) / len(blk)
            cy = sum(y for x, y in blk) / len(blk)
            comps.append({"blocks": blk, "cx": round(cx, 2), "cy": round(cy, 2), "n": len(blk)})
        comps.sort(key=lambda c: math.hypot(c["cx"] - PLAZA_CX, c["cy"] - PLAZA_CY))
        return comps


# ---------------- tiling (same placement grammar as R8 pack, zone queues)

def touches_road_blocks(t, cells):
    return t.touches_road_cells([(2 * mx + dx, 2 * my + dy) for mx, my in cells for dx in (0, 1) for dy in (0, 1)])


def tile_component(t, blk, prio, queues, order_key=None):
    free = set(blk)
    keys = sorted(blk, key=order_key) if order_key else sorted(blk, key=lambda p: (p[1], p[0]))
    for c in keys:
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
                if (d["cat"] in NEED_ROAD or bid == "ranch") and not touches_road_blocks(t, cells):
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


def place_fisheries(t, n, min_ring=8.0, exclude=None):
    fw, fh = t.defs["fishery"]["w"], t.defs["fishery"]["h"]
    cands = []
    for y in range(0, t.h - fh + 1, 2):
        for x in range(0, t.w - fw + 1, 2):
            cells = [(x + dx, y + dy) for dx in range(fw) for dy in range(fh)]
            if any(c in t.blocked_cells or (c[0] // 2, c[1] // 2) in t.reserved for c in cells):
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
            if ring < min_ring:
                continue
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
    return chosen


# ---------------- decor placement

class Deco:
    def __init__(self, t):
        self.t = t
        self.counts = {}

    def fits(self, bid, x, y, rot=0):
        t = self.t
        d = t.defs[bid]
        w, h = d["w"], d["h"]
        if rot & 1 and d.get("swap_footprint"):
            w, h = h, w
        for dx in range(w):
            for dy in range(h):
                cx, cy = x + dx, y + dy
                if cx < 0 or cy < 0 or cx >= t.w or cy >= t.h:
                    return False
                if t.grid[cy][cx] != 0 or (cx, cy) in t.blocked_cells:
                    return False
        return True

    def put(self, bid, x, y, rot=0):
        t = self.t
        if not self.fits(bid, x, y, rot):
            return False
        d = t.defs[bid]
        w, h = d["w"], d["h"]
        if rot & 1 and d.get("swap_footprint"):
            w, h = h, w
        t.mark_cells(rect_cells(x, y, w, h))
        t.buildings.append((bid, x, y, rot))
        self.counts[bid] = self.counts.get(bid, 0) + 1
        return True

    def along_road(self, bid, segs, side="both", every=4, start=1, rot=0):
        """Place items on cells just outside the road along macro segments, spaced every `every` blocks."""
        t = self.t
        placed = 0
        for a, b in segs:
            blocks = _expand_line(a, b)
            for k, (mx, my) in enumerate(blocks):
                if k < start or (k - start) % every != 0:
                    continue
                sides = []
                if a[0] == b[0]:  # vertical road
                    if side in ("both", "west"):
                        sides.append((2 * mx - 2, 2 * my))
                    if side in ("both", "east"):
                        sides.append((2 * mx + 2, 2 * my))
                else:  # horizontal road
                    if side in ("both", "south"):
                        sides.append((2 * mx, 2 * my - 2))
                    if side in ("both", "north"):
                        sides.append((2 * mx, 2 * my + 2))
                for (x, y) in sides:
                    if self.put(bid, x, y, rot):
                        placed += 1
        return placed

    def road_adj(self, bid, n, region, prefer=None, radius=3, rot=0):
        """Place up to n items on land cells within `radius` cells of a road, inside macro region."""
        t = self.t
        x0, x1, y0, y1 = region
        road_cells = set()
        for mx, my in t.roads:
            if x0 <= mx <= x1 and y0 <= my <= y1:
                for dx in (0, 1):
                    for dy in (0, 1):
                        road_cells.add((2 * mx + dx, 2 * my + dy))
        if not road_cells:
            return 0
        d = t.defs[bid]
        cands = []
        for y in range(2 * y0 - 2, 2 * y1 + 4):
            for x in range(2 * x0 - 2, 2 * x1 + 4):
                if not (0 <= x < t.w and 0 <= y < t.h):
                    continue
                if t.grid[y][x] != 0:
                    continue
                near = False
                for dx in range(-radius, radius + 1):
                    for dy in range(-radius, radius + 1):
                        if (x + dx, y + dy) in road_cells:
                            near = True
                            break
                    if near:
                        break
                if not near:
                    continue
                if prefer:
                    key = prefer(x, y)
                else:
                    key = (math.hypot(x / 2.0 - PLAZA_CX, y / 2.0 - PLAZA_CY), y, x)
                cands.append((key, x, y))
        cands.sort(key=lambda c: c[0])
        placed = 0
        for _, x, y in cands:
            if placed >= n:
                break
            if self.put(bid, x, y, rot):
                placed += 1
        return placed

    def open_fill(self, bid, n, region=None, prefer=None):
        """Scatter items on any free land cells (used for tree groves / flower fields in open blocks)."""
        t = self.t
        x0, x1, y0, y1 = region if region else (0, t.MW - 1, 0, t.MH - 1)
        cands = []
        for y in range(2 * y0, 2 * y1 + 2):
            for x in range(2 * x0, 2 * x1 + 2):
                if x % 2 or y % 2:
                    continue
                key = prefer(x, y) if prefer else (round(math.hypot(x / 2.0 - PLAZA_CX, y / 2.0 - PLAZA_CY), 2), y, x)
                cands.append((key, x, y))
        cands.sort(key=lambda c: c[0])
        placed = 0
        for _, x, y in cands:
            if placed >= n:
                break
            if self.put(bid, x, y):
                placed += 1
        return placed

    def fill_offsets(self, bid, x0, y0, offsets, rot=0, limit=99):
        """Try explicit cell offsets relative to (x0,y0); used for designed garden squares."""
        placed = 0
        for dx, dy in offsets:
            if placed >= limit:
                break
            if self.put(bid, x0 + dx, y0 + dy, rot):
                placed += 1
        return placed


def load_spec_defs():
    w, h, grid = load_grid()
    cfg, defs = load_defs()
    return w, h, grid, cfg, defs


# ---------------- zone tiling (block-level zone rules)

def tile_by_zone(t, zones, default_zone, order_key=None):
    """Fill free blocks. Each block picks the first matching zone; falls back to default queues."""
    free = set((mx, my) for my in range(t.MH) for mx in range(t.MW)
               if t.mland[my][mx] and (mx, my) not in t.roads
               and (mx, my) not in t.occ and (mx, my) not in t.reserved)
    keys = sorted(free, key=order_key) if order_key else \
        sorted(free, key=lambda p: (round(math.hypot(p[0] - PLAZA_CX, p[1] - PLAZA_CY), 2), -p[1], -p[0]))
    leftover_blocks = []
    for c in keys:
        if c not in free:
            continue
        mx, my = c
        zone = None
        for z in zones:
            if z["match"](mx, my):
                zone = z
                break
        placed = False
        for z in ([zone, default_zone] if zone is not None and zone is not default_zone else [default_zone]):
            if z is None:
                continue
            for qname in z["prio"]:
                best = None
                for item in z["queues"].get(qname, []):
                    bid, rem = item
                    if rem <= 0:
                        continue
                    if bid in t.caps and t.caps[bid] <= 0:
                        continue
                    d = t.defs[bid]
                    mw, mh = d["w"] // 2, d["h"] // 2
                    cells = [(mx + dx, my + dy) for dx in range(mw) for dy in range(mh)]
                    if not all(cc in free for cc in cells):
                        continue
                    if (d["cat"] in NEED_ROAD or bid == "ranch") and not touches_road_blocks(t, cells):
                        continue
                    if best is None or mw * mh > best[0]:
                        best = (mw * mh, item, bid, mw, mh, cells)
                if best is not None:
                    _, item, bid, mw, mh, cells = best
                    for cc in cells:
                        free.discard(cc)
                    t.occ.update(cells)
                    dd = t.defs[bid]
                    t.mark_cells(rect_cells(2 * mx, 2 * my, dd["w"], dd["h"]))
                    t.buildings.append((bid, 2 * mx, 2 * my, 0))
                    if bid in t.caps:
                        t.caps[bid] -= 1
                    item[1] -= 1
                    placed = True
                    break
            if placed:
                break
        if not placed:
            leftover_blocks.append(c)
    return leftover_blocks


def preplace(t, bid, mx, my):
    d = t.defs[bid]
    x, y = 2 * mx, 2 * my
    cells = rect_cells(x, y, d["w"], d["h"])
    for (cx, cy) in cells:
        if t.grid[cy][cx] != 0 or (cx, cy) in t.blocked_cells or (cx // 2, cy // 2) in t.reserved:
            raise RuntimeError("preplace %s @ %s,%s blocked" % (bid, mx, my))
    t.mark_cells(cells)
    t.buildings.append((bid, x, y, 0))


def Q(pairs):
    return {k: [[b, n] for b, n in v] for k, v in pairs.items()}


def reserve_blocks(t, blocks):
    out = []
    for mx, my in blocks:
        if not t.in_bounds(mx, my) or not t.mland[my][mx]:
            continue
        if (mx, my) in t.roads or (mx, my) in t.occ or (mx, my) in t.reserved:
            continue
        out.append((mx, my))
    t.reserve(out)
    return out


def _h(y, x0, x1):
    return ((x0, y), (x1, y))


def _v(x, y0, y1):
    return ((x, y0), (x, y1))


A_ROADS = [
    _h(25, 12, 13), _h(25, 15, 18), _v(12, 25, 31), _v(18, 25, 31), _h(31, 12, 18), _h(30, 15, 17),
    _h(27, 18, 30), _v(30, 22, 27), _h(22, 30, 34), _h(23, 31, 32), _v(34, 21, 22),
    _h(28, 8, 12), _v(8, 17, 28), _h(17, 5, 8), _v(5, 15, 17),
    _h(22, 5, 8), _v(5, 17, 22),
    _h(19, 8, 11),
    _v(16, 31, 36), _h(36, 16, 23), _v(23, 36, 41), _h(41, 23, 30),
    _v(13, 31, 34), _h(34, 9, 13),
    _v(25, 27, 31), _h(31, 25, 27),
    _v(22, 24, 27),
    _v(28, 27, 32), _h(32, 28, 31),
    _h(18, 2, 5), _v(2, 18, 22), _h(22, 1, 5), _h(15, 1, 5), _v(2, 14, 18),
    _h(26, 2, 8), _v(2, 22, 26),
    _h(17, 8, 16), _v(16, 12, 17), _h(12, 16, 25), _v(24, 12, 14), _h(14, 24, 34),
    _v(22, 18, 24), _h(18, 22, 30), _v(30, 16, 18), _h(16, 30, 34), _v(34, 14, 16),
    _h(20, 9, 13), _v(13, 17, 20),
    _v(4, 29, 35), _h(29, 4, 8), _h(35, 4, 8), _h(32, 4, 8),
    _v(6, 31, 38), _h(38, 6, 10), _v(10, 34, 38),
    _v(12, 34, 37), _h(37, 12, 16),
    _h(36, 23, 28), _v(28, 32, 38), _h(38, 28, 34), _v(34, 32, 38), _h(32, 31, 34),
    _v(30, 41, 45), _h(44, 26, 34), _v(26, 41, 44),
    _h(31, 28, 33), _v(33, 26, 31), _h(26, 30, 33),
    _v(33, 16, 18),
]

B_ROADS = [
    _h(31, 10, 32), _h(35, 14, 30),
    _v(14, 31, 35), _v(20, 31, 35), _v(26, 31, 35), _v(30, 31, 35),
    _v(12, 25, 31), _h(25, 12, 13), _v(18, 25, 31), _h(25, 15, 18),
    _h(31, 6, 10), _v(6, 26, 31), _h(26, 4, 6), _v(4, 22, 26),
    _v(17, 35, 40), _h(40, 17, 21),
    _v(23, 35, 38), _h(38, 23, 26),
    _v(24, 26, 31), _h(26, 24, 29), _v(29, 22, 26), _h(22, 29, 33),
    _v(30, 22, 24),
    _v(6, 31, 37), _h(37, 6, 9),
    _v(4, 18, 22), _h(18, 4, 10),
    _v(6, 22, 26), _h(24, 2, 4), _v(2, 20, 24), _h(20, 2, 4),
    _v(21, 36, 40), _v(26, 35, 38),
    _v(24, 22, 26), _h(22, 24, 29),
    _h(15, 4, 10), _v(4, 15, 18), _v(10, 15, 18),
    _v(10, 26, 31), _h(26, 6, 10), _h(28, 6, 10),
    _v(30, 35, 38), _h(38, 26, 30),
    _v(8, 13, 18), _h(13, 4, 8), _v(4, 13, 18),
    _h(30, 13, 17),
]

C_ROADS = [
    _v(8, 25, 33), _h(33, 8, 20), _v(20, 25, 33), _h(25, 8, 13), _h(25, 15, 20),
    _h(27, 4, 8), _v(4, 21, 27), _h(21, 4, 10), _v(10, 18, 21), _h(18, 10, 14), _v(14, 18, 21),
    _h(29, 20, 30), _v(30, 29, 32), _h(32, 30, 33), _v(33, 28, 32), _h(28, 30, 33),
    _v(30, 22, 28), _h(22, 27, 33), _v(33, 22, 28),
    _v(14, 33, 39), _h(39, 14, 20), _v(20, 40, 42), _h(42, 20, 25), _v(25, 43, 44), _h(44, 25, 30),
    _v(8, 33, 35), _h(35, 8, 11),
    _v(4, 15, 21), _h(15, 4, 10), _v(10, 15, 18),
    _v(8, 13, 15), _h(13, 4, 8), _v(4, 13, 15),
    _v(1, 22, 27), _h(24, 1, 4), _h(22, 1, 4),
    _h(30, 4, 8), _v(4, 27, 30),
    _v(10, 33, 36), _h(36, 10, 14),
    _v(17, 33, 37), _h(37, 15, 20), _v(20, 37, 40),
    _h(27, 20, 27), _v(27, 24, 29),
    _v(23, 30, 34),
    _v(25, 22, 27), _h(27, 20, 25), _h(22, 25, 27),
    _v(19, 39, 42), _h(41, 19, 23), _v(23, 41, 43), _h(43, 23, 25),
    _h(36, 14, 27), _v(27, 36, 42),
    _h(40, 27, 32), _v(32, 40, 43),
    _h(30, 13, 17),
]


def _zones_A():
    Z = []
    Z.append({"name": "core", "match": lambda x, y: 11 <= x <= 19 and 24 <= y <= 33,
              "prio": ["public", "res", "shop"],
              "queues": Q({
                  "res": [("courtyard_house", 4), ("row_house", 3), ("garden_cabin", 5), ("stone_house", 5), ("harbor_hut", 2)],
                  "shop": [("stall", 3), ("bakery", 1), ("grocery", 2), ("flower_shop", 1)],
                  "public": [("well", 1), ("clinic", 1)],
              })})
    Z.append({"name": "mainstreet", "match": lambda x, y: 19 <= x <= 30 and 24 <= y <= 31,
              "prio": ["public", "shop", "res"],
              "queues": Q({
                  "shop": [("grocery", 4), ("fish_shop", 2), ("cafe", 3), ("flower_shop", 3), ("bakery", 2), ("pottery_shop", 1), ("stall", 2)],
                  "res": [("courtyard_house", 5), ("row_house", 4), ("villa", 1), ("stone_house", 2)],
                  "public": [],
              })})
    Z.append({"name": "coast", "match": lambda x, y: x >= 28 and y <= 24,
              "prio": ["leisure", "coast_shop", "coast_res", "prod"],
              "queues": Q({
                  "coast_res": [("harbor_hut", 4), ("stilt_house", 4), ("garden_cabin", 3), ("courtyard_house", 2)],
                  "coast_shop": [("fish_shop", 2), ("cafe", 2), ("coastal_restaurant", 1), ("stall", 2)],
                  "leisure": [],
                  "prod": [("orchard", 2), ("farm", 2), ("ranch", 1)],
              })})
    Z.append({"name": "southwest", "match": lambda x, y: x <= 11 and y <= 24,
              "prio": ["res", "shop", "prod"],
              "queues": Q({
                  "res": [("courtyard_house", 4), ("row_house", 3), ("garden_cabin", 6), ("stone_house", 4), ("harbor_hut", 2)],
                  "shop": [("grocery", 1), ("stall", 2)],
                  "prod": [("farm", 6), ("orchard", 2), ("ranch", 1), ("well", 1)],
              })})
    Z.append({"name": "north", "match": lambda x, y: y >= 34,
              "prio": ["public", "res", "prod"],
              "queues": Q({
                  "prod": [("orchard", 4), ("ranch", 3), ("farm", 8)],
                  "res": [("courtyard_house", 6), ("villa", 3), ("row_house", 4), ("garden_cabin", 5), ("stone_house", 4)],
                  "public": [("well", 2), ("clock_tower", 1)],
              })})
    default = {"name": "outer",
               "prio": ["res", "shop", "public", "prod"],
               "queues": Q({
                   "res": [("courtyard_house", 6), ("villa", 2), ("row_house", 4), ("garden_cabin", 6), ("stone_house", 4), ("harbor_hut", 2)],
                   "prod": [("farm", 8), ("orchard", 3), ("ranch", 2)],
                   "public": [("well", 2)],
                   "shop": [("grocery", 2), ("stall", 2), ("flower_shop", 2), ("cafe", 1)],
               })}
    return Z, default


def _zones_B():
    Z = []
    Z.append({"name": "shop_row", "match": lambda x, y: 14 <= x <= 30 and 32 <= y <= 34,
              "prio": ["shop"],
              "queues": Q({
                  "shop": [("bakery", 2), ("cafe", 2), ("pottery_shop", 2), ("fish_shop", 3), ("grocery", 4),
                           ("flower_shop", 4), ("stall", 3)],
              })})
    Z.append({"name": "dining_back", "match": lambda x, y: 14 <= x <= 30 and 36 <= y <= 39,
              "prio": ["dine", "res"],
              "queues": Q({
                  "dine": [("cafe", 3), ("bakery", 2), ("flower_shop", 2), ("pottery_shop", 1)],
                  "res": [("row_house", 5), ("apartment", 2), ("courtyard_house", 4), ("garden_cabin", 3), ("stone_house", 2), ("harbor_hut", 2)],
              })})
    Z.append({"name": "market_south", "match": lambda x, y: 18 <= x <= 22 and 25 <= y <= 30,
              "prio": ["market_q", "res"],
              "queues": Q({
                  "market_q": [("stall", 3), ("flower_shop", 2), ("grocery", 2)],
                  "res": [("row_house", 3), ("courtyard_house", 3), ("harbor_hut", 1)],
              })})
    Z.append({"name": "west_res", "match": lambda x, y: x <= 10 and 20 <= y <= 30,
              "prio": ["res", "shop"],
              "queues": Q({
                  "res": [("courtyard_house", 3), ("row_house", 4), ("garden_cabin", 5), ("stone_house", 4), ("harbor_hut", 2), ("stilt_house", 2)],
                  "shop": [("grocery", 1), ("stall", 1)],
              })})
    Z.append({"name": "south_res", "match": lambda x, y: 23 <= x <= 30 and 24 <= y <= 30,
              "prio": ["shop", "res"],
              "queues": Q({
                  "res": [("courtyard_house", 5), ("row_house", 5), ("garden_cabin", 3), ("stone_house", 2), ("stilt_house", 1)],
                  "shop": [("grocery", 3), ("cafe", 2), ("flower_shop", 2), ("bakery", 2), ("fish_shop", 1), ("stall", 2)],
              })})
    Z.append({"name": "coast", "match": lambda x, y: x >= 28 and y <= 23,
              "prio": ["public", "coast"],
              "queues": Q({
                  "coast": [("stilt_house", 4), ("harbor_hut", 4), ("coastal_restaurant", 1), ("fish_shop", 2),
                            ("cafe", 1), ("garden_cabin", 2), ("row_house", 1), ("courtyard_house", 1)],
                  "public": [],
              })})
    Z.append({"name": "north_res", "match": lambda x, y: 11 <= x <= 30 and 33 <= y <= 41,
              "prio": ["public", "res", "prod"],
              "queues": Q({
                  "res": [("row_house", 6), ("apartment", 2), ("courtyard_house", 5), ("garden_cabin", 4), ("stone_house", 3), ("harbor_hut", 2)],
                  "prod": [("orchard", 2), ("farm", 4), ("ranch", 1)],
                  "public": [("well", 2), ("clock_tower", 1), ("clinic", 1)],
              })})
    Z.append({"name": "westfarm", "match": lambda x, y: x <= 12 and y <= 20,
              "prio": ["prod", "res"],
              "queues": Q({
                  "prod": [("farm", 8), ("orchard", 3), ("ranch", 2)],
                  "res": [("garden_cabin", 3), ("stone_house", 2), ("harbor_hut", 1)],
              })})
    default = {"name": "outer",
               "prio": ["res", "shop", "prod", "public"],
               "queues": Q({
                   "prod": [("farm", 6), ("orchard", 2), ("ranch", 1)],
                   "res": [("courtyard_house", 4), ("row_house", 4), ("garden_cabin", 4), ("stone_house", 3), ("harbor_hut", 2)],
                   "public": [("well", 3)],
                   "shop": [("grocery", 2), ("cafe", 1), ("stall", 1)],
               })}
    return Z, default


def _zones_C():
    Z = []
    Z.append({"name": "core", "match": lambda x, y: 8 <= x <= 20 and 25 <= y <= 33,
              "prio": ["public", "core_shop", "core_res"],
              "queues": Q({
                  "core_res": [("courtyard_house", 3), ("garden_cabin", 4), ("stone_house", 3), ("row_house", 2), ("harbor_hut", 1)],
                  "core_shop": [("flower_shop", 2), ("cafe", 2), ("grocery", 2), ("bakery", 1), ("stall", 2)],
                  "public": [("well", 1), ("clinic", 1), ("clock_tower", 1)],
              })})
    Z.append({"name": "sw", "match": lambda x, y: x <= 15 and y <= 26,
              "prio": ["garden_res", "prod"],
              "queues": Q({
                  "garden_res": [("courtyard_house", 8), ("villa", 4), ("row_house", 4), ("garden_cabin", 5), ("stone_house", 4), ("harbor_hut", 2), ("stilt_house", 2)],
                  "prod": [("farm", 3), ("orchard", 2)],
              })})
    Z.append({"name": "avenue", "match": lambda x, y: 20 <= x <= 33 and 26 <= y <= 34,
              "prio": ["shop", "avenue_res"],
              "queues": Q({
                  "avenue_res": [("villa", 5), ("courtyard_house", 5), ("garden_cabin", 5), ("row_house", 4), ("stone_house", 2), ("harbor_hut", 2)],
                  "shop": [("flower_shop", 2), ("cafe", 2), ("bakery", 1), ("grocery", 1)],
              })})
    Z.append({"name": "coast", "match": lambda x, y: x >= 27 and y <= 25,
              "prio": ["public", "coast_shop", "coast_res"],
              "queues": Q({
                  "coast_res": [("stilt_house", 5), ("harbor_hut", 4), ("garden_cabin", 4), ("courtyard_house", 2), ("villa", 2)],
                  "coast_shop": [("coastal_restaurant", 1), ("fish_shop", 1), ("cafe", 1), ("flower_shop", 1), ("stall", 1)],
                  "public": [],
              })})
    Z.append({"name": "north", "match": lambda x, y: y >= 35,
              "prio": ["public", "north_res", "prod"],
              "queues": Q({
                  "north_res": [("courtyard_house", 5), ("villa", 3), ("row_house", 3), ("garden_cabin", 5), ("stone_house", 2), ("apartment", 1)],
                  "prod": [("orchard", 4), ("farm", 6), ("ranch", 2)],
                  "public": [("well", 2), ("clock_tower", 1)],
              })})
    default = {"name": "outer",
               "prio": ["res", "shop", "prod", "public"],
               "queues": Q({
                   "res": [("courtyard_house", 6), ("villa", 3), ("row_house", 3), ("garden_cabin", 5), ("stone_house", 2), ("harbor_hut", 2)],
                   "prod": [("orchard", 3), ("farm", 5), ("ranch", 1)],
                   "public": [("well", 2)],
                   "shop": [("flower_shop", 2), ("cafe", 1), ("bakery", 1), ("grocery", 1), ("stall", 1)],
               })}
    return Z, default


SPECS = {
    "A": {"label": "均衡型小镇", "roads": A_ROADS, "zones": _zones_A, "fisheries": 3, "preplace": []},
    "B": {"label": "紧凑商业型", "roads": B_ROADS, "zones": _zones_B, "fisheries": 4,
          "preplace": [("market", 19, 26)]},
    "C": {"label": "住宅花园型", "roads": C_ROADS, "zones": _zones_C, "fisheries": 2,
          "preplace": []},
}


def _layout_coverage(t):
    seen = set()
    cats = {}
    def add_cells(cells, cat):
        for (cx, cy) in cells:
            if not (0 <= cx < t.w and 0 <= cy < t.h):
                continue
            if t.grid[cy][cx] != 0 or (cx, cy) in INTERIOR:
                continue
            if (cx, cy) in seen:
                continue
            seen.add((cx, cy))
            cats[cat] = cats.get(cat, 0) + 1
    for mx, my in t.roads:
        add_cells(rect_cells(2 * mx, 2 * my, 2, 2), "road")
    for bid, x, y, rot in t.buildings:
        d = t.defs[bid]
        w, h = d["w"], d["h"]
        if rot & 1 and d.get("swap_footprint"):
            w, h = h, w
        cat = d["cat"]
        if bid == "fishery":
            cat = "production_water"
        elif cat == "production":
            cat = "farmland"
        add_cells(rect_cells(x, y, w, h), cat)
    return {"covered": len(seen), "pct": round(100.0 * len(seen) / 5052, 1), "by_cat": dict(sorted(cats.items()))}


def auto_preplace(t, entries, seed=None):
    """Place landmark buildings in suitable free road-adjacent lots before generic tiling."""
    placed = list(seed or [])
    for bid, n, pred, target in entries:
        d = t.defs[bid]
        mw, mh = d["w"] // 2, d["h"] // 2
        cands = []
        for my in range(0, t.MH - mh + 1):
            for mx in range(0, t.MW - mw + 1):
                if not pred(mx, my):
                    continue
                cells = [(mx + dx, my + dy) for dx in range(mw) for dy in range(mh)]
                if not all(t.in_bounds(cx, cy) and t.mland[cy][cx] for cx, cy in cells):
                    continue
                if any(c in t.roads or c in t.occ or c in t.reserved for c in cells):
                    continue
                if d["cat"] in NEED_ROAD and not touches_road_blocks(t, cells):
                    continue
                cx, cy = mx + mw / 2.0, my + mh / 2.0
                cands.append(((math.hypot(cx - target[0], cy - target[1]), cx, cy), mx, my))
        cands.sort()
        cnt = 0
        for _, mx, my in cands:
            if cnt >= n:
                break
            cells = [(mx + dx, my + dy) for dx in range(mw) for dy in range(mh)]
            if any(c in t.roads or c in t.occ or c in t.reserved for c in cells):
                continue
            cx, cy = mx + mw / 2.0, my + mh / 2.0
            clash = False
            for px, py, pbid in placed:
                pd = t.defs[pbid]
                pmw, pmh = pd["w"] // 2, pd["h"] // 2
                if abs(cx - px) < (mw + pmw) / 2.0 and abs(cy - py) < (mh + pmh) / 2.0:
                    clash = True
                    break
            if clash:
                continue
            t.mark_cells(rect_cells(2 * mx, 2 * my, d["w"], d["h"]))
            t.buildings.append((bid, 2 * mx, 2 * my, 0))
            placed.append((cx, cy, bid))
            cnt += 1
    return placed


def _water_dist(t):
    dq = deque()
    dist = [[10 ** 9] * t.w for _ in range(t.h)]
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


def preplace_coastal(t, bid, pred, target):
    """Place a coastal landmark on a free road-adjacent lot within 2 cells of water."""
    d = t.defs[bid]
    mw, mh = d["w"] // 2, d["h"] // 2
    wd = _water_dist(t)
    cands = []
    for my in range(0, t.MH - mh + 1):
        for mx in range(0, t.MW - mw + 1):
            if not pred(mx, my):
                continue
            cells = [(mx + dx, my + dy) for dx in range(mw) for dy in range(mh)]
            if not all(t.in_bounds(cx, cy) and t.mland[cy][cx] for cx, cy in cells):
                continue
            if any(c in t.roads or c in t.occ or c in t.reserved for c in cells):
                continue
            if not touches_road_blocks(t, cells):
                continue
            wdist = min(wd[2 * my + dy][2 * mx + dx] for dx in range(d["w"]) for dy in range(d["h"]))
            if wdist > 2:
                continue
            cx, cy = mx + mw / 2.0, my + mh / 2.0
            cands.append((wdist, round(math.hypot(cx - target[0], cy - target[1]), 2), mx, my))
    if not cands:
        return None
    cands.sort()
    _, _, mx, my = cands[0]
    t.mark_cells(rect_cells(2 * mx, 2 * my, d["w"], d["h"]))
    t.buildings.append((bid, 2 * mx, 2 * my, 0))
    return (mx + mw / 2.0, my + mh / 2.0, bid)


COAST_PRED = {
    "A": lambda x, y: x >= 26 and y <= 24,
    "B": lambda x, y: x >= 26 and y <= 23,
    "C": lambda x, y: x >= 26 and y <= 25,
}
COAST_TARGET = {"A": (30, 20), "B": (30, 20), "C": (30, 22)}

PREPLACE = {
    "A": [("market", 1, lambda x, y: 19 <= x <= 30 and 24 <= y <= 33, (25, 29)),
          ("clinic", 1, lambda x, y: 10 <= x <= 22 and 24 <= y <= 33, (17, 30)),
          ("villa", 3, lambda x, y: y >= 33, (20, 38)),
          ("garden_cabin", 3, lambda x, y: 9 <= x <= 34 and 20 <= y <= 42, (22, 28)),
          ("courtyard_house", 11, lambda x, y: 9 <= x <= 34 and 20 <= y <= 42, (23, 31))],
    "B": [("clinic", 1, lambda x, y: 10 <= x <= 24 and 24 <= y <= 35, (16, 31)),
          ("apartment", 2, lambda x, y: 11 <= x <= 30 and 33 <= y <= 41, (18, 37)),
          ("villa", 3, lambda x, y: y >= 33, (24, 40)),
          ("courtyard_house", 3, lambda x, y: 11 <= x <= 34 and 22 <= y <= 42, (24, 37)),
          ("row_house", 5, lambda x, y: 11 <= x <= 34 and y >= 24, (24, 39)),
          ("garden_cabin", 8, lambda x, y: 11 <= x <= 34 and y >= 24, (22, 38))],
    "C": [("clinic", 1, lambda x, y: 10 <= x <= 22 and 24 <= y <= 33, (16, 30)),
          ("garden_cabin", 6, lambda x, y: x <= 16 and y <= 30, (8, 22)),
          ("garden_cabin", 2, lambda x, y: y >= 30, (22, 38)),
          ("courtyard_house", 7, lambda x, y: x <= 16 and y <= 26, (8, 22)),
          ("courtyard_house", 3, lambda x, y: y >= 35, (21, 39)),
          ("row_house", 4, lambda x, y: 18 <= x <= 34 and 24 <= y <= 42, (24, 35))],
}


LIMITS = {"market": 1, "clinic": 1, "clock_tower": 1, "lookout": 1,
          "coastal_restaurant": 1, "pottery_shop": 2, "apartment": 2}
TOWN_LIMITS = {
    "A": {"harbor_hut": 3, "garden_cabin": 10, "stone_house": 8, "stilt_house": 4, "courtyard_house": 11,
          "row_house": 6, "villa": 3, "apartment": 0,
          "stall": 5, "bakery": 2, "grocery": 5, "fish_shop": 2, "flower_shop": 3, "cafe": 2, "pottery_shop": 1,
          "coastal_restaurant": 1,
          "farm": 12, "orchard": 4, "fishery": 4, "ranch": 2, "well": 6},
    "B": {"harbor_hut": 3, "garden_cabin": 10, "stone_house": 8, "stilt_house": 3, "courtyard_house": 11,
          "row_house": 7, "villa": 3, "apartment": 2, "lookout": 0,
          "stall": 7, "bakery": 4, "grocery": 6, "fish_shop": 2, "flower_shop": 4, "cafe": 4, "pottery_shop": 2,
          "coastal_restaurant": 1,
          "farm": 22, "orchard": 12, "fishery": 4, "ranch": 2, "well": 6},
    "C": {"harbor_hut": 3, "garden_cabin": 10, "stone_house": 7, "stilt_house": 0, "courtyard_house": 11,
          "row_house": 6, "villa": 0, "apartment": 0, "clock_tower": 0, "coastal_restaurant": 0,
          "stall": 4, "bakery": 2, "grocery": 4, "fish_shop": 1, "flower_shop": 3, "cafe": 2, "pottery_shop": 0,
          "farm": 24, "orchard": 8, "fishery": 2, "ranch": 1, "well": 6},
}


def _apply_limits(zs, limits):
    used = {}
    for z in zs:
        for q, items in z["queues"].items():
            for it in items:
                bid, n = it
                if bid in limits:
                    room = max(0, limits[bid] - used.get(bid, 0))
                    it[1] = min(n, room)
                    used[bid] = used.get(bid, 0) + it[1]


def build_layout(name):
    w, h, grid, cfg, defs = load_spec_defs()
    spec = SPECS[name]
    t = NewTown(w, h, grid, defs)
    t.add_tutorial()
    t.add_roads(expand_roads(spec["roads"]))
    if name == "A":
        reserve_blocks(t, [(10, 26), (11, 26), (10, 27), (11, 27),
                           (13, 30), (14, 30),
                           (31, 20), (32, 20), (33, 20), (31, 21), (32, 21), (33, 21)])
    elif name == "B":
        reserve_blocks(t, [(18, 36), (19, 36), (18, 37), (19, 37),
                           (31, 24), (32, 24), (31, 25), (32, 25), (33, 24), (33, 25)])
    elif name == "C":
        reserve_blocks(t, [(31, 29), (32, 29), (31, 30), (32, 30), (31, 31), (32, 31),
                           (5, 19), (6, 19), (7, 19), (8, 19), (5, 20), (6, 20), (7, 20), (8, 20),
                           (31, 24), (32, 24), (31, 25), (32, 25)])
    for bid, mx, my in spec.get("preplace", []):
        preplace(t, bid, mx, my)
    lk = preplace_coastal(t, "lookout", COAST_PRED[name], COAST_TARGET[name]) if TOWN_LIMITS[name].get("lookout", 1) > 0 else None
    if lk:
        t.preplaced = [lk]
    else:
        t.preplaced = []
    t.preplaced = auto_preplace(t, PREPLACE.get(name, []), seed=t.preplaced)
    zones, default = spec["zones"]()
    caps = dict(LIMITS)
    caps.update(TOWN_LIMITS[name])
    used = {}
    for bid, x, y, rot in t.buildings:
        if t.defs[bid].get("cat") != "scenery":
            used[bid] = used.get(bid, 0) + 1
    t.caps = {bid: max(0, cap - used.get(bid, 0)) for bid, cap in caps.items()}
    fzs = {}
    for stage in ("stage1", "stage2"):
        cfg = FILL[name][stage]
        fzs[stage] = {"name": "fill_" + stage, "match": lambda x, y: True, "prio": cfg["prio"],
                      "queues": Q(cfg["queues"])}
    if spec["fisheries"]:
        t.fisheries = place_fisheries(t, spec["fisheries"])
    left = tile_by_zone(t, zones, default)
    # filler passes: stage1 residences/shops/public on leftover adjacent blocks, then stage2 production/decor
    def adj_road(p):
        mx, my = p
        return 0 if any((mx + dx, my + dy) in t.roads for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))) else 1
    t.fill_leftover = {}
    for stage in ("stage1", "stage2"):
        fz = fzs[stage]
        left = tile_by_zone(t, [fz], fz, order_key=lambda p: (adj_road(p), round(math.hypot(p[0] - PLAZA_CX, p[1] - PLAZA_CY), 2), -p[1], -p[0]))
        t.fill_leftover[stage] = {k: sum(n for b, n in v) for k, v in fz["queues"].items() if any(n > 0 for b, n in v)}
    t.left_blocks = left
    t.zone_leftover = {}
    for z in zones + [default]:
        for q, items in z["queues"].items():
            rem = [(b, n) for b, n in items if n > 0]
            if rem:
                t.zone_leftover[z["name"] + "/" + q] = rem
    deco = Deco(t)
    t.decor_counts = place_decor(name, t, deco)
    decor_fill(name, t, deco)
    t.decor_fill_counts = dict(deco.counts)
    return t


FILL = {
    "A": {
        "stage1": {"prio": ["public", "res", "shop"],
                   "queues": {"res": [("courtyard_house", 6), ("villa", 3), ("row_house", 5), ("garden_cabin", 5), ("stone_house", 4), ("harbor_hut", 3), ("stilt_house", 2)],
                              "shop": [("cafe", 2), ("flower_shop", 2), ("grocery", 2), ("bakery", 1), ("fish_shop", 1), ("stall", 3)],
                              "public": [("well", 2)]}},
        "stage2": {"prio": ["prod", "public"],
                   "queues": {"prod": [("orchard", 6), ("farm", 12), ("ranch", 2)], "public": [("well", 2)]}},
    },
    "B": {
        "stage1": {"prio": ["public", "shop", "res"],
                   "queues": {"res": [("courtyard_house", 6), ("row_house", 8), ("apartment", 2), ("garden_cabin", 6), ("stone_house", 4), ("harbor_hut", 3), ("stilt_house", 3)],
                              "shop": [("grocery", 6), ("bakery", 4), ("cafe", 5), ("fish_shop", 3), ("flower_shop", 5), ("pottery_shop", 2), ("stall", 2)],
                              "public": [("well", 2)]}},
        "stage2": {"prio": ["prod", "public"],
                   "queues": {"prod": [("orchard", 11), ("farm", 22), ("ranch", 3)], "public": [("well", 2)]}},
    },
    "C": {
        "stage1": {"prio": ["public", "res", "shop"],
                   "queues": {"res": [("courtyard_house", 8), ("villa", 5), ("row_house", 4), ("garden_cabin", 6), ("stone_house", 3), ("harbor_hut", 2), ("stilt_house", 2), ("apartment", 1)],
                              "shop": [("flower_shop", 3), ("cafe", 2), ("grocery", 2), ("bakery", 1), ("stall", 2)],
                              "public": [("well", 2)]}},
        "stage2": {"prio": ["prod", "public"],
                   "queues": {"prod": [("orchard", 8), ("farm", 10)], "public": [("well", 2)]}},
    },
}


def _scatter(x, y):
    return (((x * 73856093) ^ (y * 19349663)) & 0xffff, y, x)


def decor_fill(name, t, d):
    """Open-space decor fill scattered evenly across leftover pockets (deterministic hash order)."""
    if name == "A":
        d.open_fill("big_tree", 36, prefer=_scatter)
        d.open_fill("flowerbed", 10, prefer=_scatter)
        d.open_fill("r61_hydrangea_bush", 12, prefer=_scatter)
        d.open_fill("r61_octagon_gazebo", 4, prefer=_scatter)
        d.open_fill("r61_waterlily_pond", 4, prefer=_scatter)
        d.open_fill("bench", 6, prefer=_scatter)
        d.open_fill("r61_picnic_mat", 4, prefer=_scatter)
    elif name == "B":
        d.put("big_tree", 22, 32)
        d.put("r61_hydrangea_bush", 18, 34)
        d.open_fill("big_tree", 124, prefer=_scatter)
        d.open_fill("flowerbed", 10, prefer=_scatter)
        d.open_fill("r61_lavender_field", 4, prefer=_scatter)
        d.open_fill("r61_sunflower_bed", 2, prefer=_scatter)
        d.open_fill("r61_hydrangea_bush", 20, prefer=_scatter)
        d.open_fill("bench", 4, prefer=_scatter)
        d.open_fill("r61_picnic_mat", 6, prefer=_scatter)
    elif name == "C":
        d.open_fill("big_tree", 40, prefer=_scatter)
        d.open_fill("r61_lavender_field", 4, prefer=_scatter)
        d.open_fill("r61_sunflower_bed", 4, prefer=_scatter)
        d.open_fill("flowerbed", 8, prefer=_scatter)
        d.open_fill("r61_hydrangea_bush", 8, prefer=_scatter)
        d.open_fill("r61_pot_plants", 4, prefer=_scatter)
        d.open_fill("r61_octagon_gazebo", 2, prefer=_scatter)
        d.open_fill("r61_waterlily_pond", 2, prefer=_scatter)
        d.open_fill("bench", 2, prefer=_scatter)


def place_decor(name, t, d):
    """Town-specific spatial decor. All items placed on free land cells; no corner dumping."""
    if name == "A":
        d.put("r61_octagon_gazebo", 20, 52)
        for x, y in [(23, 52), (20, 55), (23, 55)]:
            d.put("r61_hydrangea_bush", 20 + (x - 20), 52 + (y - 52))
        d.put("bench", 20, 55)
        d.put("flowerbed", 22, 54)
        d.put("big_tree", 26, 60)
        d.put("flowerbed", 28, 60)
        d.put("bench", 28, 58)
        d.put("r61_street_lamp", 31, 58)
        d.put("r61_rose_arch", 34, 58)
        d.put("r61_octagon_gazebo", 62, 40)
        d.put("r61_cafe_table", 62, 41)
        d.put("bench", 62, 40)
        d.put("bench", 64, 40)
        d.put("r61_picnic_mat", 65, 42)
        d.put("big_tree", 62, 42)
        d.put("r61_hydrangea_bush", 64, 43)
        d.put("r61_street_lamp", 66, 40)
        d.along_road("big_tree", [_h(27, 19, 27)], side="both", every=4, start=1)
        d.along_road("r61_street_lamp", [_h(27, 19, 29)], side="south", every=3, start=1)
        d.along_road("lamp", [_h(27, 18, 29)], side="north", every=4, start=0)
        d.along_road("r61_street_lamp", [_h(31, 12, 18)], side="north", every=3, start=1)
        d.along_road("flowerbed", [_h(31, 12, 18)], side="north", every=4, start=2)
        d.along_road("r61_street_lamp", [_h(22, 30, 34)], side="south", every=2, start=0)
        d.along_road("r61_bike_rack", [_h(27, 19, 24)], side="south", every=5, start=1)
        d.road_adj("r61_notice_board", 1, (18, 22, 25, 29), prefer=lambda x, y: (abs(x - 44) + abs(y - 55), y, x))
        d.road_adj("r61_wood_signpost", 2, (18, 30, 23, 28), prefer=lambda x, y: (math.hypot(x - 50, y - 54), y, x))
        d.road_adj("r61_red_mailbox", 2, (12, 30, 24, 30), prefer=lambda x, y: (math.hypot(x - 52, y - 61), y, x))
        d.road_adj("r61_cafe_table", 2, (22, 30, 25, 30), prefer=lambda x, y: (math.hypot(x - 56, y - 54), y, x))
        d.road_adj("r61_pot_plants", 3, (12, 30, 24, 32), radius=2, prefer=lambda x, y: (math.hypot(x - 40, y - 56), y, x))
        d.road_adj("big_tree", 4, (3, 12, 13, 29), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("big_tree", 3, (20, 32, 33, 44), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("flowerbed", 3, (20, 32, 33, 44), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_hydrangea_bush", 3, (2, 34, 12, 42), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_fence_white", 5, (3, 12, 14, 24), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_sunflower_bed", 1, (10, 32, 24, 42), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_lavender_field", 1, (10, 32, 24, 42), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("bench", 2, (28, 36, 14, 26), radius=3, prefer=lambda x, y: (y, x))
        d.road_adj("r61_pot_plants", 2, (3, 15, 14, 24), radius=2)
        return d.counts
    if name == "B":
        d.along_road("r61_street_lamp", [_h(31, 11, 31)], side="both", every=4, start=0)
        d.along_road("big_tree", [_h(31, 11, 14)], side="south", every=2, start=0)
        d.along_road("r61_bike_rack", [_h(31, 15, 29)], side="south", every=5, start=1)
        d.along_road("r61_notice_board", [_h(31, 21, 21)], side="south", every=1, start=0)
        d.along_road("r61_news_kiosk", [_h(31, 25, 25)], side="south", every=1, start=0)
        d.along_road("r61_cafe_table", [_h(35, 15, 29)], side="both", every=4, start=1)
        d.along_road("r61_street_lamp", [_h(35, 15, 29)], side="north", every=4, start=2)
        d.along_road("r61_pot_plants", [_h(35, 14, 30)], side="south", every=3, start=0)
        d.put("r61_octagon_gazebo", 36, 72)
        d.put("r61_hydrangea_bush", 39, 72)
        d.put("bench", 39, 73)
        d.put("flowerbed", 38, 75)
        d.put("r61_waterlily_pond", 62, 49)
        d.put("bench", 62, 48)
        d.put("bench", 64, 48)
        d.put("r61_picnic_mat", 65, 50)
        d.put("big_tree", 62, 51)
        d.put("r61_street_lamp", 66, 48)
        d.road_adj("r61_cafe_table", 2, (18, 24, 24, 32), radius=2, prefer=lambda x, y: (math.hypot(x - 44, y - 60), y, x))
        d.road_adj("r61_pot_plants", 3, (14, 30, 30, 36), radius=2, prefer=lambda x, y: (y, x))
        d.road_adj("r61_red_mailbox", 2, (12, 30, 24, 32), radius=2)
        d.road_adj("r61_wood_signpost", 2, (10, 30, 24, 36), radius=2, prefer=lambda x, y: (y, x))
        d.road_adj("flowerbed", 2, (14, 30, 32, 38), radius=2)
        d.road_adj("r61_news_kiosk", 1, (23, 29, 24, 28), radius=2)
        d.road_adj("big_tree", 3, (2, 12, 18, 30), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_hydrangea_bush", 3, (2, 12, 18, 30), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_fence_white", 3, (2, 10, 20, 29), radius=2)
        d.road_adj("big_tree", 2, (15, 27, 36, 42), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_hydrangea_bush", 3, (15, 27, 36, 42), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("flowerbed", 2, (2, 27, 34, 42), radius=3)
        d.road_adj("bench", 2, (23, 30, 25, 30), radius=2)
        d.road_adj("r61_wood_signpost", 1, (2, 12, 18, 26), radius=2)
        return d.counts
    if name == "C":
        d.along_road("big_tree", [_h(29, 21, 29)], side="both", every=3, start=1)
        d.along_road("r61_street_lamp", [_h(29, 20, 30)], side="both", every=6, start=2)
        d.along_road("r61_rose_arch", [_h(29, 22, 22)], side="north", every=1, start=0)
        d.put("r61_waterlily_pond", 62, 59)
        d.put("bench", 62, 61)
        d.put("r61_birdbath", 65, 58)
        d.put("r61_hydrangea_bush", 65, 62)
        d.put("r61_rose_arch", 64, 63)
        d.put("r61_street_lamp", 62, 63)
        d.put("r61_octagon_gazebo", 10, 38)
        d.put("r61_koi_pool", 14, 39)
        d.put("bench", 10, 40)
        d.put("bench", 12, 40)
        d.put("flowerbed", 14, 38)
        d.put("r61_hydrangea_bush", 17, 40)
        d.put("r61_lemon_pot", 10, 38 + 0)
        d.put("r61_garden_rocker", 11, 41)
        d.along_road("r61_fence_white", [_v(4, 22, 26)], side="west", every=1, start=0)
        d.along_road("r61_fence_white", [_h(27, 5, 7)], side="north", every=1, start=0)
        d.put("r61_wooden_swing", 62, 50)
        d.put("r61_picnic_mat", 64, 50)
        d.put("bench", 62, 48)
        d.put("bench", 64, 48)
        d.put("r61_street_lamp", 65, 48)
        d.along_road("bench", [_h(22, 27, 32)], side="south", every=2, start=0)
        d.along_road("r61_street_lamp", [_h(22, 27, 33)], side="south", every=3, start=1)
        d.along_road("r61_picnic_mat", [_h(22, 28, 28)], side="south", every=1, start=0)
        d.road_adj("big_tree", 4, (2, 18, 14, 28), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_hydrangea_bush", 5, (2, 18, 14, 28), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("flowerbed", 4, (2, 18, 14, 28), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_fence_white", 5, (3, 15, 20, 29), radius=2, prefer=lambda x, y: (-y, x))
        d.road_adj("big_tree", 3, (18, 33, 26, 34), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_hydrangea_bush", 4, (18, 33, 26, 34), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_lemon_pot", 2, (20, 33, 27, 33), radius=2)
        d.road_adj("r61_lavender_field", 2, (14, 32, 34, 44), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_sunflower_bed", 2, (14, 32, 34, 44), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("big_tree", 3, (13, 30, 35, 45), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_windmill", 1, (18, 30, 39, 45), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_stone_wall", 3, (18, 30, 39, 45), radius=2)
        d.road_adj("r61_garden_rocker", 1, (13, 25, 34, 44), radius=2)
        d.road_adj("r61_birdbath", 1, (13, 25, 34, 44), radius=2)
        d.road_adj("bench", 3, (13, 25, 34, 44), radius=3, prefer=lambda x, y: (-y, x))
        d.road_adj("r61_pot_plants", 3, (9, 20, 25, 34), radius=2)
        d.road_adj("r61_rose_arch", 2, (2, 14, 25, 33), radius=2)
        return d.counts
    return d.counts


if __name__ == "__main__":
    names = sys.argv[1:] or ["A", "B", "C"]
    for nm in names:
        t = build_layout(nm)
        cov = _layout_coverage(t)
        print("=== %s %s roads=%d skipped=%d dropped=%d free_left=%d buildings=%d" % (
            nm, SPECS[nm]["label"], len(t.roads), len(t.skipped_blocks), len(t.dropped_blocks),
            len(t.left_blocks), len(t.buildings)))
        print("   coverage", cov)
        print("   leftover queues", {k: sum(n for b, n in v) for k, v in t.zone_leftover.items()})
        if t.skipped_blocks:
            print("   skipped", t.skipped_blocks[:20])
        if t.dropped_blocks:
            print("   dropped", t.dropped_blocks[:20])
