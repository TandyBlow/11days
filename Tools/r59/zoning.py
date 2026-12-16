# -*- coding: utf-8 -*-
"""R58 可建造判定（与 Assets/Scripts/R58Zoning.cs 同一规则）。

规则：普通建筑完整占地的每个格子，其菱形完整落在 flat_grass 多边形内即可建；
逐格例外 exceptions 优先（allow true/false）。其余标注区仅作展示/统计，不参与减法。
"""
import json
from functools import lru_cache

from config import ZONING, CELL, GRID_W, GRID_H, cell_corner_world, GRID_ORIGIN, SQRT2


def point_in_poly(px, py, poly):
    inside = False
    n = len(poly)
    j = n - 1
    for i in range(n):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > py) != (yj > py):
            if px < (xj - xi) * (py - yi) / (yj - yi) + xi:
                inside = not inside
        j = i
    return inside


def _orient(ax, ay, bx, by, cx, cy):
    return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)


def seg_intersect(a, b, c, d):
    o1 = _orient(a[0], a[1], b[0], b[1], c[0], c[1])
    o2 = _orient(a[0], a[1], b[0], b[1], d[0], d[1])
    o3 = _orient(c[0], c[1], d[0], d[1], a[0], a[1])
    o4 = _orient(c[0], c[1], d[0], d[1], b[0], b[1])
    if ((o1 > 0) != (o2 > 0)) and ((o3 > 0) != (o4 > 0)):
        return True
    return False


def cell_quad(x, y):
    return [cell_corner_world(x, y), cell_corner_world(x + 1, y),
            cell_corner_world(x + 1, y + 1), cell_corner_world(x, y + 1)]


def cell_in_poly(x, y, poly):
    q = cell_quad(x, y)
    for p in q:
        if not point_in_poly(p[0], p[1], poly):
            return False
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        for k in range(4):
            c = q[k]
            d = q[(k + 1) % 4]
            if seg_intersect(a, b, c, d):
                return False
    return True


def cell_center(x, y):
    lx = GRID_ORIGIN[0] + (x + 0.5) * CELL
    ly = GRID_ORIGIN[1] + (y + 0.5) * CELL
    return (lx - ly) / SQRT2, (lx + ly) / SQRT2 * 0.5


def cell_center_world(x, y):
    lx = GRID_ORIGIN[0] + (x + 0.5) * CELL
    ly = GRID_ORIGIN[1] + (y + 0.5) * CELL
    return (lx - ly) / SQRT2, (lx + ly) / SQRT2 * 0.5


class Zoning:
    def __init__(self, path=ZONING):
        raw = json.loads(open(path, encoding="utf-8").read())
        self.raw = raw
        zones = []
        for z in raw["zones"]:
            pts = []
            for p in z["points"]:
                if isinstance(p, dict):
                    pts.append((float(p["x"]), float(p["y"])))
                else:
                    pts.append((float(p[0]), float(p[1])))
            zz = dict(z)
            zz["points"] = pts
            zones.append(zz)
        self.zones = zones
        self.flat = next(z["points"] for z in self.zones if z["kind"] == "allow")
        self.exceptions = {}
        for e in raw.get("exceptions", []):
            self.exceptions[(int(e["x"]), int(e["y"]))] = bool(e["allow"])
        self._cell_cache = {}

    def in_flat(self, x, y):
        key = (x, y)
        v = self._cell_cache.get(key)
        if v is None:
            v = cell_in_poly(x, y, self.flat)
            self._cell_cache[key] = v
        return v

    def cell_ok(self, x, y):
        if x < 0 or y < 0 or x >= GRID_W or y >= GRID_H:
            return False
        ex = self.exceptions.get((x, y))
        if ex is not None:
            return ex
        return self.in_flat(x, y)

    def footprint_ok(self, x, y, w, h):
        for dx in range(w):
            for dy in range(h):
                if not self.cell_ok(x + dx, y + dy):
                    return False
        return True

    def valid_mask(self):
        return [[self.cell_ok(x, y) for y in range(GRID_H)] for x in range(GRID_W)]

    def placement_count(self, w, h):
        n = 0
        for x in range(0, GRID_W - w + 1):
            for y in range(0, GRID_H - h + 1):
                if all(self.cell_ok(x + dx, y + dy) for dx in range(w) for dy in range(h)):
                    n += 1
        return n

    def zone_at(self, wx, wy):
        for z in self.zones:
            if z.get("kind") == "label" and point_in_poly(wx, wy, z["points"]):
                return z["name"]
        return "未标注"


@lru_cache(maxsize=1)
def get_zoning():
    return Zoning()


def footprint_cells(x, y, w, h):
    return [(x + dx, y + dy) for dx in range(w) for dy in range(h)]
