# -*- coding: utf-8 -*-
"""R8 town layout on the 2x2 macro grid. Tutorial buildings use the real DriveEntryFlow spots."""
import json
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
MAP_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
CFG_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R61_PATH = os.path.join(ROOT, "Assets", "Resources", "R61", "r61_decoration_economy.json")

FX, FY, FW, FH = 27, 52, 8, 8


def _in_disc(x, y):
    dx = x - 31 if x > 31 else (31 - (x + 1) if 31 > x + 1 else 0)
    dy = y - 56 if y > 56 else (56 - (y + 1) if 56 > y + 1 else 0)
    return dx * dx + dy * dy < 100


# R11.3 FountainZone: 344-cell disc ban; road start shares an edge with the outer plaza edge.
PLAZA_CELLS = set((x, y) for x in range(19, 43) for y in range(43, 68) if _in_disc(x, y))
INTERIOR = PLAZA_CELLS
# real tutorial placements produced by DriveEntryFlow (road first, then harbor_hut / stall via F9PlaceReal)
TUT_ROAD = (25, 44)
TUT_STALL = (27, 44)
TUT_HUT = (26, 40)


def load_grid():
    m = json.load(open(MAP_PATH, encoding="utf-8-sig"))
    w, h = m["w"], m["h"]
    cells = [0] * (w * h)
    p = 0
    for code, n in m["rle"]:
        for _ in range(int(n)):
            cells[p] = int(code)
            p += 1
    return w, h, [[cells[y * w + x] for x in range(w)] for y in range(h)]


def load_defs():
    cfg = json.load(open(CFG_PATH, encoding="utf-8-sig"))
    defs = {b["id"]: dict(b) for b in cfg["buildings"]}
    r61 = json.load(open(R61_PATH, encoding="utf-8-sig"))
    for e in r61["entries"]:
        defs[e["id"]] = {"id": e["id"], "name": e["name"], "cat": "scenery", "day": int(e.get("unlock_day", 1)),
                         "w": int(e["w"]), "h": int(e["h"]), "cost": float(e["price"]), "r61": True,
                         "swap_footprint": bool(e.get("swap_footprint"))}
    return cfg, defs


def rect_cells(x, y, w, h):
    return set((x + dx, y + dy) for dx in range(w) for dy in range(h))


class Town:
    def __init__(self, w, h, grid, defs):
        self.w, self.h, self.grid, self.defs = w, h, grid, defs
        self.MW, self.MH = w // 2, h // 2
        self.mland = [[all(grid[2 * my + dy][2 * mx + dx] == 0 for dx in (0, 1) for dy in (0, 1))
                       for mx in range(self.MW)] for my in range(self.MH)]
        self.roads = set()          # macro blocks
        self.occ = set()            # macro blocks fully or partially used by buildings/roads/tutorial
        self.blocked_cells = set(PLAZA_CELLS) | set(INTERIOR)
        for (cx, cy) in PLAZA_CELLS:
            self.occ.add((cx // 2, cy // 2))
        self.buildings = []         # (bid, x, y, rot)
        self.tutorial = []

    def in_bounds(self, mx, my):
        return 0 <= mx < self.MW and 0 <= my < self.MH

    def mark_cells(self, cells):
        self.blocked_cells |= cells
        for cx, cy in cells:
            mx, my = cx // 2, cy // 2
            if self.in_bounds(mx, my):
                self.occ.add((mx, my))

    def can_road(self, mx, my):
        if not self.in_bounds(mx, my) or not self.mland[my][mx]:
            return False
        for dx in (0, 1):
            for dy in (0, 1):
                if (2 * mx + dx, 2 * my + dy) in self.blocked_cells:
                    return False
        return (mx, my) not in self.roads

    def add_tutorial(self):
        road_w, road_h = self.defs["road"]["w"], self.defs["road"]["h"]
        self.tutorial = [("road", TUT_ROAD[0], TUT_ROAD[1], road_w, road_h),
                         ("stall", TUT_STALL[0], TUT_STALL[1], self.defs["stall"]["w"], self.defs["stall"]["h"]),
                         ("harbor_hut", TUT_HUT[0], TUT_HUT[1], self.defs["harbor_hut"]["w"], self.defs["harbor_hut"]["h"])]
        for dx in range(0, road_w, 2):
            for dy in range(0, road_h, 2):
                self.roads.add(((TUT_ROAD[0] + dx) // 2, (TUT_ROAD[1] + dy) // 2))
        for bid, x, y, bw, bh in self.tutorial:
            self.mark_cells(rect_cells(x, y, bw, bh))
            if bid != "road":
                self.buildings.append((bid, x, y, 0))

    def can_building(self, bid, mx, my):
        d = self.defs[bid]
        w, h = d["w"], d["h"]
        if w % 2 or h % 2:
            return False
        for cx in range(2 * mx, 2 * mx + w):
            for cy in range(2 * my, 2 * my + h):
                if cx < 0 or cy < 0 or cx >= self.w or cy >= self.h:
                    return False
                if self.grid[cy][cx] != 0 or (cx, cy) in self.blocked_cells:
                    return False
        return True

    def touches_road_cells(self, cells):
        for (cx, cy) in cells:
            for n in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                if n[1] // 2 < self.MH and n[0] // 2 < self.MW and (n[0] // 2, n[1] // 2) in self.roads:
                    return True
        return False

    def place_building(self, bid, mx, my, rot=0):
        d = self.defs[bid]
        x, y = 2 * mx, 2 * my
        self.mark_cells(rect_cells(x, y, d["w"], d["h"]))
        self.buildings.append((bid, x, y, rot))
        return True

    def build_streets(self, rows, cols):
        added = []
        for my in rows:
            for mx in range(self.MW):
                if self.can_road(mx, my):
                    self.roads.add((mx, my))
                    added.append((mx, my))
        for mx in cols:
            for my in range(self.MH):
                if self.can_road(mx, my):
                    self.roads.add((mx, my))
                    added.append((mx, my))
        for mx, my in added:
            self.mark_cells(rect_cells(2 * mx, 2 * my, 2, 2))
        return added

    def road_seed_blocks(self):
        seeds = set()
        for mx, my in self.roads:
            for dx in (0, 1):
                for dy in (0, 1):
                    cx, cy = 2 * mx + dx, 2 * my + dy
                    if any((cx + a, cy + b) in PLAZA_CELLS for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                        seeds.add((mx, my))
                        break
        return seeds

    def road_components(self):
        seeds = self.road_seed_blocks()
        seen = set(seeds)
        dq = deque(seeds)
        while dq:
            mx, my = dq.popleft()
            for nx, ny in ((mx + 1, my), (mx - 1, my), (mx, my + 1), (mx, my - 1)):
                if (nx, ny) in self.roads and (nx, ny) not in seen:
                    seen.add((nx, ny))
                    dq.append((nx, ny))
        return seen

    def fix_roads(self):
        root = self.road_components()
        drop = self.roads - root
        self.roads &= root
        return drop

    def stats(self):
        used = set()
        cats = {}
        for bid, x, y, rot in self.buildings:
            d = self.defs[bid]
            w, h = d["w"], d["h"]
            if rot & 1 and d.get("swap_footprint"):
                w, h = h, w
            cat = d["cat"]
            for dx in range(w):
                for dy in range(h):
                    c = (x + dx, y + dy)
                    if c not in used:
                        used.add(c)
                        cats[cat] = cats.get(cat, 0) + 1
        road_cells = set()
        for mx, my in self.roads:
            for dx in (0, 1):
                for dy in (0, 1):
                    road_cells.add((2 * mx + dx, 2 * my + dy))
        return {"used": len(used), "cats": cats, "road_cells": len(road_cells), "roads": len(self.roads),
                "buildings": len(self.buildings)}

    def ascii(self):
        code = {"residence": "R", "commerce": "C", "production": "F", "public": "P", "scenery": "d", "road": "#"}
        g = [[" " for _ in range(self.MW)] for _ in range(self.MH)]
        for my in range(self.MH):
            for mx in range(self.MW):
                if self.mland[my][mx]:
                    g[my][mx] = "."
        for mx, my in self.occ:
            if self.in_bounds(mx, my) and g[my][mx] == "." and (mx, my) not in self.roads:
                g[my][mx] = "o"
        for mx, my in self.roads:
            g[my][mx] = "#"
        for bid, x, y, rot in self.buildings:
            d = self.defs[bid]
            w, h = d["w"], d["h"]
            if rot & 1 and d.get("swap_footprint"):
                w, h = h, w
            ch = code.get(d["cat"], "?")
            for dx in range(w // 2 + (w % 2)):
                for dy in range(h // 2 + (h % 2)):
                    gx, gy = x // 2 + dx, y // 2 + dy
                    if 0 <= gx < self.MW and 0 <= gy < self.MH:
                        g[gy][gx] = ch
        lines = []
        for my in range(self.MH - 1, -1, -1):
            if any(c != " " for c in g[my]):
                lines.append("%2d %s" % (my, "".join(g[my])))
        return "\n".join(lines)


if __name__ == "__main__":
    w, h, grid = load_grid()
    cfg, defs = load_defs()
    t = Town(w, h, grid, defs)
    t.add_tutorial()
    t.build_streets(rows=[15, 22, 35, 40, 45], cols=[4, 9, 22, 32])
    drop = t.fix_roads()
    print("dropped disconnected road blocks:", len(drop))
    print(t.ascii())
    print(t.stats())
