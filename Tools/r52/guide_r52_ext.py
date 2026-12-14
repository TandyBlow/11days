# -*- coding: utf-8 -*-
"""Extra 2D/2.5D primitives for R52 building guides (painter order = append order)."""
import math
import numpy as np
from iso_guide import PALETTE as C


def add2d(g, pts2, color, lw=2.0, depth=120, tag="d2"):
    g.items.append((tag, pts2, color, lw, depth))


def hull(points):
    pts = sorted(set((round(float(x), 2), round(float(y), 2)) for x, y in points))
    if len(pts) <= 2:
        return pts
    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo = []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    up = []
    for p in reversed(pts):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0:
            up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]


def ell(cx, cy, rx, ry, n=24, a0=0.0, a1=2 * math.pi, rot=0.0):
    cr, sr = math.cos(rot), math.sin(rot)
    out = []
    for i in range(n):
        a = a0 + (a1 - a0) * i / max(1, n - 1 if abs(a1 - a0) < 2 * math.pi - 1e-6 else n)
        x, y = rx * math.cos(a), ry * math.sin(a)
        out.append((cx + x * cr - y * sr, cy + x * sr + y * cr))
    return out


def round_tower(g, gx, gy, r, z0, z1, col_lit, col_shade, cap=None, dome=0.0, dome_col=None, lw=2.4, tag="tower"):
    cb = g.P(gx, gy, z0)
    ct = g.P(gx, gy, z1)
    rx = r * math.sqrt(2.0) * g.k
    ry = rx * 0.5
    eb = [(cb[0] + rx * math.cos(a), cb[1] + ry * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 28)[:-1]]
    et = [(ct[0] + rx * math.cos(a), ct[1] + ry * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 28)[:-1]]
    dep = 120 + gx + gy
    add2d(g, hull(eb + et), col_shade, lw, dep, tag)
    left = [(cb[0] + rx * math.cos(a), cb[1] + ry * math.sin(a)) for a in np.linspace(math.pi / 2, 1.5 * math.pi, 14)]
    left += [(ct[0] + rx * math.cos(a), ct[1] + ry * math.sin(a)) for a in np.linspace(1.5 * math.pi, math.pi / 2, 14)]
    add2d(g, left, col_lit, 1.6, dep, tag + ":lit")
    # bottom rim hint
    add2d(g, ell(cb[0], cb[1], rx, ry, 20, 0.15, math.pi - 0.15) + [], col_shade, 1.6, dep, tag + ":rim")
    # top cap
    cap = cap or col_lit
    add2d(g, ell(ct[0], ct[1], rx, ry, 24), cap, 2.0, dep, tag + ":cap")
    if dome > 0:
        dcol = dome_col or cap
        pts = [(ct[0] + rx * 0.94 * math.cos(a), ct[1] - dome * g.zs * math.sin(a) * 1.15 - ry * 0.15)
               for a in np.linspace(0, math.pi, 18)]
        pts += [(ct[0] - rx * 0.94, ct[1]), (ct[0] + rx * 0.94, ct[1])]
        add2d(g, pts, dcol, 2.2, dep, tag + ":dome")
        hi = ell(ct[0] - rx * 0.32, ct[1] - dome * g.zs * 0.55, rx * 0.34, ry * 0.5, 10)
        add2d(g, hi, C["white"], 0.0, dep, tag + ":dome_hi")


def cone_roof(g, gx, gy, r, z, h, col, col_dark, tag="cone"):
    ct = g.P(gx, gy, z)
    rx = r * math.sqrt(2.0) * g.k
    ry = rx * 0.5
    apex = (ct[0], ct[1] - h * g.zs)
    dep = 120 + gx + gy
    add2d(g, ell(ct[0], ct[1], rx, ry, 22, 0.0, math.pi), col_dark, 2.0, dep, tag)
    add2d(g, [(ct[0] - rx, ct[1])] + [(ct[0] - rx * (1 - t), ct[1] - h * g.zs * t) for t in (0.25, 0.5, 0.75)] + [apex,
            (ct[0] + rx * 0.55, ct[1] - h * g.zs * 0.4), (ct[0] + rx, ct[1])], col, 2.2, dep, tag + ":lit")
    add2d(g, [(ct[0] + rx * 0.4, ct[1] - h * g.zs * 0.05), (ct[0] + rx * 0.9, ct[1] - ry * 0.1), apex], col_dark, 1.6, dep, tag + ":shd")
    return apex


def tree(g, gx, gy, h=3.0, r=1.0, seed=1, blossom=None, trunk_h=None, tag="tree", depth=None):
    p0 = g.P(gx, gy, 0.0)
    pt_top = g.P(gx, gy, h)
    dep = 320 + gx + gy if depth is None else depth
    tr_h = trunk_h if trunk_h is not None else h * 0.62
    w = 0.16 * g.k
    ty = p0[1] - tr_h * g.zs
    add2d(g, [(p0[0] - w, p0[1]), (p0[0] + w, p0[1]), (p0[0] + w * 0.8, ty), (p0[0] - w * 0.8, ty)], C["wood_shade"], 1.8, dep, tag + ":trunk")
    add2d(g, [(p0[0] - w, p0[1]), (p0[0] - w * 0.1, p0[1]), (p0[0] - w * 0.1, ty), (p0[0] - w * 0.8, ty)], C["wood_lit"], 1.0, dep, tag + ":trunk")
    rng = np.random.RandomState(seed)
    R = r * g.k * 1.25
    cy = pt_top[1] + R * 0.62
    layers = [
        (0.0, 0.10 * R, 1.02, C["leaf_dark"]),
        (-0.28 * R, -0.10 * R, 0.86, C["leaf"]),
        (0.25 * R, 0.02 * R, 0.82, C["leaf"]),
        (-0.10 * R, -0.34 * R, 0.72, C["leaf_light"]),
    ]
    for dx, dy, s, col in layers:
        add2d(g, ell(p0[0] + dx, cy + dy, R * s, R * s * 0.86, 18), col, 1.8, dep, tag)
    for i in range(5):
        a = rng.uniform(0, 2 * math.pi)
        rr = rng.uniform(0.1, 0.6) * R
        add2d(g, ell(p0[0] + math.cos(a) * rr - R * 0.12, cy + math.sin(a) * rr * 0.8 - R * 0.2, R * 0.16, R * 0.13, 8),
              C["leaf_light"] if i % 2 else C["white"], 0.0, dep, tag + ":hl")
    if blossom:
        for i in range(9):
            a = rng.uniform(0, 2 * math.pi)
            rr = rng.uniform(0.15, 0.85) * R
            add2d(g, ell(p0[0] + math.cos(a) * rr, cy + math.sin(a) * rr * 0.8 - R * 0.12, R * 0.1, R * 0.085, 7),
                  blossom if i % 3 else C["white"], 0.0, dep, tag + ":flower")


def parasol(g, gx, gy, c1=None, c2=None, h=1.55, r=0.62, tag="parasol"):
    c1 = c1 or C["awning_red"]
    c2 = c2 or C["cream"]
    p = g.P(gx, gy, 0.0)
    top = g.P(gx, gy, h)
    rx = r * g.k * 1.35
    ry = rx * 0.5
    dep = 300 + gx + gy
    add2d(g, [(p[0] - 2, p[1]), (p[0] + 2, p[1]), (top[0] + 2, top[1]), (top[0] - 2, top[1])], C["frame"], 1.2, dep, tag + ":pole")
    n = 8
    rim = [(top[0] + rx * math.cos(a), top[1] + ry * math.sin(a)) for a in np.linspace(0, 2 * math.pi, n, endpoint=False)]
    apex = (top[0], top[1] - 0.32 * g.zs)
    for i in range(n):
        a, b = rim[i], rim[(i + 1) % n]
        add2d(g, [apex, a, b], c1 if i % 2 == 0 else c2, 1.6, dep, tag)
    add2d(g, [(top[0], top[1] + ry * 0.35), (top[0] + rx * 0.5, top[1] + ry * 0.3), (top[0], top[1] - 0.2 * g.zs), (top[0] - rx * 0.5, top[1] + ry * 0.3)], c1, 1.4, dep, tag + ":front")
    add2d(g, ell(top[0], top[1] + ry * 0.55, rx * 0.92, ry * 0.5, 14, 0.08, math.pi - 0.08), c2, 1.2, dep, tag + ":under")


def table_set(g, gx, gy, c1=None, c2=None, chairs=2, seed=0, tag="table"):
    p = g.P(gx, gy, 0.0)
    dep = 300 + gx + gy
    rng = np.random.RandomState(seed)
    rx = 0.34 * g.k * 1.3
    ry = rx * 0.5
    th = 0.62 * g.zs
    add2d(g, [(p[0] - 1.5, p[1]), (p[0] - 1.5, p[1] - th), (p[0] + 1.5, p[1] - th), (p[0] + 1.5, p[1])], C["frame"], 1.2, dep, tag + ":leg")
    add2d(g, ell(p[0], p[1] - th, rx, ry, 14), C["wood_lit"], 1.6, dep, tag + ":top")
    add2d(g, ell(p[0], p[1] - th - 2, rx * 0.8, ry * 0.8, 12), C["white"], 0.8, dep, tag + ":cloth")
    for i in range(chairs):
        ang = 0.35 + i * (math.pi - 0.7) / max(1, chairs - 1) if chairs > 1 else 0.35
        if chairs == 1:
            ang = 0.35
        cxx = p[0] + math.cos(ang + 0.9) * rx * 1.5
        cyy = p[1] - th + math.sin(ang + 0.9) * ry * 1.3 + ry * 0.4
        add2d(g, [(cxx - 0.09 * g.k, cyy + 6), (cxx + 0.09 * g.k, cyy + 6), (cxx + 0.09 * g.k, cyy - 0.36 * g.zs), (cxx - 0.09 * g.k, cyy - 0.36 * g.zs)],
              C["wood_shade"] if i % 2 else C["wood_lit"], 1.4, dep, tag + ":chair")


def crate(g, gx, gy, w=0.34, h=0.34, col_lit=None, col_shade=None, produce=None, tag="crate"):
    col_lit = col_lit or C["wood_lit"]
    col_shade = col_shade or C["wood_shade"]
    g.box(gx, gy, gx + w, gy + w, 0, h, col_lit, col_shade, 1.6, top=C["wood_lit"], tag=tag)
    if produce:
        for i in range(3):
            p = g.P(gx + w * (0.25 + 0.25 * i), gy + w * 0.5, h + 0.05)
            add2d(g, ell(p[0], p[1] - 6, 0.1 * g.k * 0.8, 0.1 * g.k * 0.65, 8), produce, 1.0, 200 + gx + gy, tag + ":fruit")


def stall(g, gx, gy, w=1.7, d=0.9, h=1.35, c1=None, c2=None, goods=None):
    """Front-facing market stall (counter + posts + striped awning + goods)."""
    c1 = c1 or C["awning_red"]
    c2 = c2 or C["cream"]
    goods = goods or [C["orange"], C["yellow"], C["leaf_light"], C["pink"]]
    # counter
    g.box(gx, gy, gx + d, gy + w, 0, h * 0.55, C["wood_lit"], C["wood_shade"], 2.0, top=C["wood_lit"], tag="stall:counter")
    # posts
    for t in (0.06, 0.94):
        px, py = gx, gy + w * t
        a = g.P(px, py, 0)
        b = g.P(px, py, h)
        add2d(g, [(a[0] - 2, a[1]), (a[0] + 2, a[1]), (b[0] + 2, b[1]), (b[0] - 2, b[1])], C["frame"], 1.8, 180 + gx + gy, "stall:post")
    # awning: slope from wall-side high to front low
    n = 7
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        col = c1 if i % 2 == 0 else c2
        a0 = g.P(gx, gy + w * t0, h)
        a1 = g.P(gx, gy + w * t1, h)
        b1 = g.P(gx - 0.62, gy + w * t1, h - 0.5)
        b0 = g.P(gx - 0.62, gy + w * t0, h - 0.5)
        add2d(g, [a0, a1, b1, b0], col, 1.8, 170 + gx + gy, "stall:awning")
        add2d(g, [b0, b1, ((b0[0] + b1[0]) / 2, (b0[1] + b1[1]) / 2 + 0.16 * g.zs)], col, 1.4, 160 + gx + gy, "stall:scallop")
    # goods on counter
    for i in range(4):
        p = g.P(gx + 0.15, gy + w * (0.14 + 0.22 * i), h * 0.55 + 0.12)
        add2d(g, ell(p[0], p[1] - 4, 0.16 * g.k, 0.12 * g.k, 9), goods[i % len(goods)], 1.4, 150 + gx + gy, "stall:goods")


def awning_flat(g, face, a0, a1, z_top, drop, out, c1, c2, stripes=6):
    g.awning(face, a0, a1, z_top, drop=drop, out=out, c1=c1, c2=c2, stripes=stripes)


def clock_face(g, face, a, z, r=0.5, col=None):
    col = col or C["cream"]
    if face == "left":
        c = g.P(g.plane_left - 0.05, a, z)
    else:
        c = g.P(a, g.plane_right - 0.05, z)
    rx = r * g.k * 1.6
    dep = 100 + a
    add2d(g, ell(c[0], c[1], rx, rx * 0.95, 18), C["frame"], 2.2, dep, "clock:rim")
    add2d(g, ell(c[0], c[1], rx * 0.82, rx * 0.78, 18), col, 1.6, dep, "clock:face")
    add2d(g, [(c[0], c[1]), (c[0], c[1] - rx * 0.55)], C["frame"], 2.4, dep, "clock:hand")
    add2d(g, [(c[0], c[1]), (c[0] + rx * 0.4, c[1] + rx * 0.12)], C["frame"], 2.4, dep, "clock:hand")
    add2d(g, ell(c[0], c[1], rx * 0.1, rx * 0.1, 8), C["frame"], 1.0, dep, "clock:pin")


def windmill_sails(g, gx, gy, z, r=1.6, col=None, col2=None, n=4, rot0=0.55, tag="sail"):
    col = col or C["cream"]
    col2 = col2 or C["wood_lit"]
    hub = g.P(gx, gy, z)
    dep = 80 + gx + gy
    L = r * g.k * 1.55
    W = 0.2 * g.k
    for i in range(n):
        a = rot0 + i * 2 * math.pi / n
        dx, dy = math.cos(a), math.sin(a)
        px, py = -dy, dx
        p1 = (hub[0] + dx * L, hub[1] + dy * L)
        b1 = (hub[0] + dx * L * 0.24 + px * W, hub[1] + dy * L * 0.24 + py * W)
        b2 = (hub[0] + dx * L * 0.24 - px * W, hub[1] + dy * L * 0.24 - py * W)
        add2d(g, [hub, b1, p1, b2], col, 2.0, dep, tag)
        m1 = (hub[0] + dx * L * 0.62 + px * W * 0.9, hub[1] + dy * L * 0.62 + py * W * 0.9)
        add2d(g, [b1, m1], col2, 2.0, dep, tag + ":rib")
        add2d(g, [(hub[0] + dx * L * 0.45, hub[1] + dy * L * 0.45), p1], col2, 1.2, dep, tag + ":rib")
    add2d(g, ell(hub[0], hub[1], 0.14 * g.k, 0.14 * g.k, 10), C["frame"], 1.8, dep + 1, tag + ":hub")


def winding_path(g, gx, gy, r=0.55, col=None, tag="drum"):
    """Low round stone ring (well / basin)."""
    col = col or C["stone_lit"]
    round_tower(g, gx, gy, r, 0.0, 0.5, col, C["stone_shade"], cap=C["path"], lw=2.0, tag=tag)
