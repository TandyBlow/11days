# -*- coding: utf-8 -*-
"""R6 修复用网格几何：格↔像素、格多边形、线段相交与距离（与 R58/R59 工具一致）。"""
import math

GRID_W, GRID_H = 100, 130
CELL = 0.2
GRID_ORIGIN = (-4.10, -12.422)
SQRT2 = math.sqrt(2.0)


def cell_corner_world(gx, gy):
    lx = GRID_ORIGIN[0] + CELL * gx
    ly = GRID_ORIGIN[1] + CELL * gy
    return (lx - ly) / SQRT2, (lx + ly) / SQRT2 * 0.5


def world_to_grid(wx, wy):
    lx = (wx + 2.0 * wy) / SQRT2
    ly = (2.0 * wy - wx) / SQRT2
    return (lx - GRID_ORIGIN[0]) / CELL, (ly - GRID_ORIGIN[1]) / CELL


def cell_center_world(gx, gy):
    return cell_corner_world(gx + 0.5, gy + 0.5)


def cell_poly_world(x, y):
    return [cell_corner_world(x, y), cell_corner_world(x + 1, y),
            cell_corner_world(x + 1, y + 1), cell_corner_world(x, y + 1)]


def make_grid_to_px(anchor_world, anchor_px=(600.0, 1150.0), px_per_world=500.0):
    ax, ay = anchor_world
    apx, apy = anchor_px
    def to_px(gx, gy):
        wx, wy = cell_corner_world(gx, gy)
        return (apx + (wx - ax) * px_per_world, apy - (wy - ay) * px_per_world)
    return to_px


def px_to_world(px, py, anchor_world, anchor_px=(600.0, 1150.0), px_per_world=500.0):
    ax, ay = anchor_world
    apx, apy = anchor_px
    return (ax + (px - apx) / px_per_world, ay + (apy - py) / px_per_world)


def cell_poly_px(grid_to_px, x, y):
    return [grid_to_px(x, y), grid_to_px(x + 1, y), grid_to_px(x + 1, y + 1), grid_to_px(x, y + 1)]


def _cross(ax, ay, bx, by):
    return ax * by - ay * bx


def seg_intersect(a, b, c, d):
    r = (b[0] - a[0], b[1] - a[1])
    s = (d[0] - c[0], d[1] - c[1])
    den = _cross(r[0], r[1], s[0], s[1])
    if abs(den) < 1e-12:
        return False
    qp = (c[0] - a[0], c[1] - a[1])
    t = _cross(qp[0], qp[1], s[0], s[1]) / den
    u = _cross(qp[0], qp[1], r[0], r[1]) / den
    return (0.0 <= t <= 1.0) and (0.0 <= u <= 1.0)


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


def point_in_convex(pt, poly):
    sign = None
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        cr = (b[0] - a[0]) * (pt[1] - a[1]) - (b[1] - a[1]) * (pt[0] - a[0])
        if abs(cr) < 1e-9:
            continue
        s = cr > 0
        if sign is None:
            sign = s
        elif s != sign:
            return False
    return True


def dist_point_seg(p, a, b):
    vx, vy = b[0] - a[0], b[1] - a[1]
    wx, wy = p[0] - a[0], p[1] - a[1]
    L = vx * vx + vy * vy
    t = 0.0 if L == 0 else max(0.0, min(1.0, (wx * vx + wy * vy) / L))
    return math.hypot(p[0] - (a[0] + vx * t), p[1] - (a[1] + vy * t))


def dist_point_poly(p, poly):
    if point_in_convex(p, poly):
        return 0.0
    n = len(poly)
    return min(dist_point_seg(p, poly[i], poly[(i + 1) % n]) for i in range(n))


def ellipse_polyline(cx, cy, rx, ry, n=1440):
    return [(cx + rx * math.cos(2 * math.pi * i / n), cy + ry * math.sin(2 * math.pi * i / n)) for i in range(n)]


def ellipse_value(cx, cy, rx, ry, px, py):
    """<1 内部，=1 边界，>1 外部。"""
    return ((px - cx) / rx) ** 2 + ((py - cy) / ry) ** 2


def cell_vs_rim(cell_poly, rim_poly):
    """返回 (相交?, 最小距离 px)。"""
    n = len(cell_poly)
    for k in range(n):
        a = cell_poly[k]
        b = cell_poly[(k + 1) % n]
        for i in range(len(rim_poly)):
            if seg_intersect(a, b, rim_poly[i], rim_poly[(i + 1) % len(rim_poly)]):
                return True, 0.0
    mind = min(dist_point_poly(p, cell_poly) for p in rim_poly)
    return False, mind


def cell_inside_rim(cell_poly, cx, cy, rx, ry):
    return all(ellipse_value(cx, cy, rx, ry, px, py) < 1.0 for px, py in cell_poly)
