# -*- coding: utf-8 -*-
"""R52 building guide definitions (all 17 town keys + farm stages) for the 2:1 isometric grid.
Usage: python guide_r52.py [key ...]   (default: all)
"""
import math
import sys
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import iso_guide as ig
from iso_guide import PALETTE as C
from guide_r52_ext import (add2d, hull, ell, round_tower, cone_roof, tree, parasol, table_set, crate,
                           stall, clock_face, windmill_sails, winding_path)
from guide_res01 import build_res01

OUT = Path(r"D:/others/TapTapGameJam/11days_2/_simshots/r52/guides")


def wall_win(g, face, a0, a1, z0, z1, shutter=None, box=True):
    g.window(face, a0, a1, z0, z1, shutters=shutter is not None, box=box,
             shutter_col=shutter or C["shutter_green"])


def jar(g, gx, gy, h=0.75, col=None, col_d=None, tag="jar"):
    col = col or C["terracotta_lit"]
    col_d = col_d or C["terracotta"]
    p = g.P(gx, gy, 0.0)
    zs = g.zs
    dep = 280 + gx + gy
    w = 0.2 * g.k * (0.7 + 0.3 * h)
    yb = p[1]
    yt = p[1] - h * zs
    body = [(p[0] - w * 0.55, yb), (p[0] + w * 0.55, yb), (p[0] + w, yb - h * zs * 0.45),
            (p[0] + w * 0.62, yt + h * zs * 0.16), (p[0] + w * 0.8, yt), (p[0] - w * 0.8, yt),
            (p[0] - w * 0.62, yt + h * zs * 0.16), (p[0] - w, yb - h * zs * 0.45)]
    add2d(g, body, col_d, 1.8, dep, tag)
    add2d(g, [(p[0] - w, yb - h * zs * 0.45), (p[0] - w * 0.55, yb), (p[0] - w * 0.1, yb),
              (p[0] - w * 0.2, yt + h * zs * 0.16), (p[0] - w * 0.62, yt + h * zs * 0.16)], col, 1.0, dep, tag + ":lit")
    add2d(g, ell(p[0], yt, w * 0.8, w * 0.28, 12), col, 1.6, dep, tag + ":rim")


def arch_bush_row(g, gx0, gy0, gx1, gy1, n=5, seed=2, r=0.34, h=0.55):
    rng = np.random.RandomState(seed)
    for i in range(n):
        t = (i + 0.5) / n
        g.bush(gx0 + (gx1 - gx0) * t, gy0 + (gy1 - gy0) * t, r=r * rng.uniform(0.85, 1.1), h=h)


# ------------------------------------------------------------------ Resident
def build_res02():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    g.path_slabs([(0.62, 1.32), (0.28, 0.78), (0.08, 0.16)], width=0.62)
    g.flower_bed(2.55, 0.25, 3.8, 0.72, n=8, seed=5)
    g.flower_bed(0.25, 2.9, 1.3, 3.75, n=6, seed=8)
    g.bush(3.62, 3.6, r=0.5, h=0.75)
    g.fence("back_left"); g.fence("back_right")
    x0, y0, x1, y1 = 0.55, 0.85, 3.45, 3.38
    H = 5.0
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.6, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    # left (lit) face
    g.door("left", 1.02, 1.64, 0.0, 2.05)
    wall_win(g, "left", 2.2, 2.95, 0.98, 2.05, C["shutter_green"], True)
    wall_win(g, "left", 0.95, 1.62, 3.12, 4.15, C["shutter_green"], True)
    wall_win(g, "left", 2.2, 2.95, 3.12, 4.15, C["shutter_green"], True)
    # right (shade) face
    wall_win(g, "right", 0.95, 1.6, 0.98, 2.05, C["shutter_green"], True)
    wall_win(g, "right", 2.42, 3.05, 0.98, 2.05, C["shutter_green"], False)
    wall_win(g, "right", 0.95, 1.6, 3.12, 4.15, C["shutter_green"], False)
    wall_win(g, "right", 2.42, 3.05, 3.12, 4.15, C["shutter_green"], True)
    # belt course between storeys
    g._add([(x0, y0, 2.62), (x1, y0, 2.62)], C["frame_light"], 2.0, tag="belt")
    g._add([(x0, y1, 2.62), (x0, y0, 2.62)], C["frame_light"], 2.0, tag="belt")
    g.gable_roof(x0, y0, x1, y1, H, rise=2.35, over=0.46, ridge="gy",
                 col=C["slate_lit"], col_dark=C["slate_dark"], col_gable=C["stucco_lit"], gable_window=True)
    # tile courses on visible slope (faces -x): lines parallel to ridge
    gx_m = (x0 + x1) / 2.0
    for t in (0.3, 0.6):
        gx_l = (x0 - 0.46) + (gx_m - (x0 - 0.46)) * t
        zz = H + 2.35 * t
        g._add([(gx_l, y0 - 0.46, zz), (gx_l, y1 + 0.46, zz)], C["slate_dark"], 1.2, tag="roof:course")
    g.chimney(2.78, 2.55, H + 1.0, h=1.15, w=0.56, d=0.5)
    g.fence("front_left", gap=(0.0, 0.34), h=0.62)
    g.fence("front_right")
    # small dormer bump on slope
    dp = g.P(gx_m - 0.25, (y0 + y1) / 2.0, H + 1.35)
    add2d(g, [(dp[0] - 32, dp[1] + 8), (dp[0] + 32, dp[1] + 8), (dp[0] + 32, dp[1] - 26), (dp[0] - 32, dp[1] - 26)], C["stucco_lit"], 2.0, 90, "dormer")
    add2d(g, [(dp[0] - 20, dp[1] + 2), (dp[0] + 20, dp[1] + 2), (dp[0] + 20, dp[1] - 18), (dp[0] - 20, dp[1] - 18)], C["glass"], 1.6, 90, "dormer:win")
    add2d(g, [(dp[0] - 40, dp[1] - 24), (dp[0], dp[1] - 48), (dp[0] + 40, dp[1] - 24)], C["terracotta_dark"], 2.0, 90, "dormer:roof")
    return g


def build_res03():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    # house at back; courtyard wall in front
    x0, y0, x1, y1 = 0.5, 1.85, 2.95, 3.55
    H = 3.6
    g.set_planes(x0, y0)
    # courtyard paving
    g.poly([(0.45, 0.42, 0.01), (3.6, 0.42, 0.01), (3.6, 1.85, 0.01), (0.45, 1.85, 0.01)], C["path"], 1.6, depth=-0.4, tag="path")
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.55, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.set_planes(x0, y0)
    g.door("left", 1.08, 1.66, 0.0, 2.0)
    wall_win(g, "left", 2.05, 2.72, 0.98, 1.98, C["shutter_green"], True)
    wall_win(g, "right", 0.95, 1.55, 0.98, 1.98, C["shutter_green"], True)
    wall_win(g, "right", 2.15, 2.75, 0.98, 1.98, C["shutter_green"], False)
    g.gable_roof(x0, y0, x1, y1, H, rise=2.2, over=0.44, ridge="gx",
                 col=C["straw"], col_dark=C["straw_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.3, 0.6):
        zz = H + 2.2 * t
        gy = (y0 - 0.44) + ((y0 + y1) / 2 - (y0 - 0.44)) * t
        g._add([(x0 - 0.44, gy, zz), (x1 + 0.44, gy, zz)], C["straw_dark"], 1.2, tag="roof:course")
    g.chimney(2.45, 2.6, H + 0.7, h=1.1, w=0.52, d=0.48)
    # courtyard walls (stone) along front_right edge and back_right edge
    wy = 0.42
    for (a, b) in [((0.45, wy), (1.55, wy)), ((2.25, wy), (3.6, wy))]:
        g.box(a[0], a[1] - 0.09, b[0], b[1] + 0.09, 0, 0.82, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="cwall")
    g.box(3.51, 0.42, 3.69, 1.85, 0, 0.82, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="cwall")
    # gate posts
    for gx in (1.55, 2.25):
        g.box(gx - 0.1, wy - 0.1, gx + 0.1, wy + 0.1, 0, 1.12, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="gatepost")
    # garden path from gate to door
    g.path_slabs([(1.2, 1.35), (0.86, 0.9), (1.9, 1.55)], width=0.5)
    g.flower_bed(2.35, 0.7, 3.4, 1.7, n=9, seed=6)
    g.flower_bed(0.55, 1.85, 1.4, 2.0, n=4, seed=3)
    tree(g, 2.9, 1.15, h=2.5, r=0.78, seed=3, blossom=C["pink"], depth=310)
    g.bush(0.72, 0.62, r=0.36, h=0.5)
    # little bench at courtyard wall
    g.box(0.55, 0.62, 1.05, 0.82, 0.3, 0.42, C["wood_lit"], C["wood_shade"], 1.6, top=C["wood_lit"], tag="bench")
    return g


def build_res04():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    # front plaza paving
    g.poly([(0.35, 0.3, 0.01), (3.65, 0.3, 0.01), (3.65, 1.5, 0.01), (0.35, 1.5, 0.01)], C["path"], 1.6, depth=-0.4, tag="path")
    g.path_slabs([(1.25, 0.3), (1.0, 0.66)], width=0.6)
    tree(g, 3.55, 3.5, h=2.7, r=0.8, seed=5, blossom=C["pink"], depth=330)
    x0, y0, x1, y1 = 0.42, 1.0, 2.72, 3.45
    H = 4.9
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.58, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    # grand door + steps (left face)
    g.door("left", 0.95, 1.72, 0.0, 2.35, arch=True)
    g.box(x0 - 0.75, 0.78, x0 - 0.02, 1.9, 0, 0.3, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="step")
    g.box(x0 - 0.5, 0.86, x0 - 0.02, 1.82, 0.3, 0.48, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="step")
    wall_win(g, "left", 2.02, 2.55, 1.0, 2.05, C["shutter_green"], True)
    wall_win(g, "left", 0.95, 1.5, 3.0, 4.0, C["shutter_green"], True)
    wall_win(g, "left", 2.0, 2.55, 3.0, 4.0, C["shutter_green"], True)
    wall_win(g, "right", 0.85, 1.45, 1.0, 2.05, C["shutter_green"], True)
    wall_win(g, "right", 2.0, 2.6, 1.0, 2.05, C["shutter_green"], False)
    wall_win(g, "right", 0.85, 1.45, 3.0, 4.0, C["shutter_green"], False)
    wall_win(g, "right", 2.0, 2.6, 3.0, 4.0, C["shutter_green"], True)
    g.hip_roof(x0, y0, x1, y1, H, rise=2.15, over=0.44, inset=0.5, col=C["teal"], col_dark=C["teal_dark"])
    # central roof lantern
    g.box(1.05, 1.85, 1.75, 2.55, H + 1.7, H + 2.65, C["stucco_lit"], C["stucco_shade"], 2.0, top=C["teal_lit"], tag="lantern")
    g.set_planes(1.05, 1.85)
    wall_win(g, "left", 2.0, 2.35, H + 1.85, H + 2.45, None, False)
    wall_win(g, "right", 1.2, 1.6, H + 1.85, H + 2.45, None, False)
    # clock tower (front-right corner, square)
    tx0, ty0, tx1, ty1 = 2.32, 0.78, 3.62, 2.0
    TH = 7.3
    g.box(tx0, ty0, tx1, ty1, 0, TH, C["stucco_lit"], C["stucco_shade"], 2.6, tag="tower")
    g.box(tx0 - 0.04, ty0 - 0.04, tx1 + 0.04, ty1 + 0.04, 0, 0.58, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    # belfry
    g.box(tx0 - 0.12, ty0 - 0.12, tx1 + 0.12, ty1 + 0.12, TH, TH + 1.15, C["stucco2_lit"], C["stucco2_shade"], 2.4, top=C["teal_lit"], tag="belfry")
    g.set_planes(tx0 - 0.12, ty0 - 0.12)
    for a0, a1 in [(0.35, 0.72), (1.0, 1.37)]:
        g._add([(tx0 - 0.12, a0, TH + 0.28), (tx0 - 0.12, a1, TH + 0.28), (tx0 - 0.12, a1, TH + 0.92), (tx0 - 0.12, a0, TH + 0.92)],
               C["glass_dark"], 1.8, tag="belfry:arch")
    for a0, a1 in [(0.4, 0.78), (1.05, 1.43)]:
        g._add([(a0, ty0 - 0.12, TH + 0.28), (a1, ty0 - 0.12, TH + 0.28), (a1, ty0 - 0.12, TH + 0.92), (a0, ty0 - 0.12, TH + 0.92)],
               C["glass_dark"], 1.8, tag="belfry:arch")
    g.set_planes(tx0, ty0)
    # clock face on left face of tower (center a = (ty0+ty1)/2)
    clock_face(g, "left", (ty0 + ty1) / 2, 6.05, r=0.52)
    # tower windows below clock
    wall_win(g, "left", 1.02, 1.45, 3.2, 4.15, None, False)
    wall_win(g, "left", 1.02, 1.45, 1.75, 2.5, None, False)
    wall_win(g, "right", 2.6, 3.1, 3.2, 4.15, None, False)
    wall_win(g, "right", 2.6, 3.1, 1.75, 2.5, None, False)
    g.box(tx0 - 0.16, ty0 - 0.16, tx1 + 0.16, ty1 + 0.16, TH + 1.15, TH + 1.32, C["teal_dark"], C["teal_dark"], 2.0, top=C["teal"], tag="tower:cornice")
    # pyramid spire
    ox = 0.2
    A = (tx0 - ox, ty0 - ox); B = (tx1 + ox, ty0 - ox); D = (tx0 - ox, ty1 + ox)
    apex = (TH + 1.3 + 1.75)
    E = g.P((tx0 + tx1) / 2, (ty0 + ty1) / 2, apex)
    pa, pb, pd = g.P(A[0], A[1], TH + 1.3), g.P(B[0], B[1], TH + 1.3), g.P(D[0], D[1], TH + 1.3)
    add2d(g, [pd, pa, E], C["teal_lit"], 2.4, 60, "spire:left")
    add2d(g, [pa, pb, E], C["teal_dark"], 2.4, 60, "spire:right")
    # flag
    add2d(g, [(E[0], E[1]), (E[0], E[1] - 46)], C["frame"], 2.0, 50, "flag:pole")
    add2d(g, [(E[0], E[1] - 46), (E[0] + 34, E[1] - 38), (E[0], E[1] - 26)], C["awning_red"], 1.8, 50, "flag")
    # garden
    g.flower_bed(0.35, 0.28, 1.9, 0.92, n=8, seed=11, z=0.02)
    g.flower_bed(2.9, 2.5, 3.85, 3.8, n=7, seed=12)
    g.bush(0.5, 3.6, r=0.42, h=0.6)
    return g


def build_res05():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    # back wing (two-storey)
    bx0, by0, bx1, by1 = 0.42, 2.28, 3.58, 3.5
    BH = 4.75
    g.set_planes(bx0, by0)
    g.box(bx0, by0, bx1, by1, 0, BH, C["stucco_lit"], C["stucco_shade"], 2.6, tag="backwall")
    g.box(bx0 - 0.04, by0 - 0.04, bx1 + 0.04, by1 + 0.04, 0, 0.56, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    wall_win(g, "left", 2.5, 3.1, 1.0, 2.05, C["shutter_green"], True)
    wall_win(g, "left", 2.5, 3.1, 3.05, 4.05, C["shutter_green"], True)
    wall_win(g, "right", 2.55, 3.2, 3.05, 4.05, C["shutter_green"], False)
    wall_win(g, "right", 0.85, 1.45, 3.05, 4.05, C["shutter_green"], True)
    g.gable_roof(bx0, by0, bx1, by1, BH, rise=2.1, over=0.44, ridge="gx",
                 col=C["slate_lit"], col_dark=C["slate_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.3, 0.6):
        zz = BH + 2.1 * t
        gy = (by0 - 0.44) + ((by0 + by1) / 2 - (by0 - 0.44)) * t
        g._add([(bx0 - 0.44, gy, zz), (bx1 + 0.44, gy, zz)], C["slate_dark"], 1.2, tag="roof:course")
    g.chimney(3.05, 3.15, BH + 1.0, h=1.1, w=0.52, d=0.48)
    # courtyard paving on right-front
    g.poly([(1.98, 0.42, 0.01), (3.62, 0.42, 0.01), (3.62, 2.28, 0.01), (1.98, 2.28, 0.01)], C["path"], 1.6, depth=1.0, tag="path")
    # small basin + tree + beds in courtyard
    winding_path(g, 2.85, 1.3, r=0.42, tag="basin")
    tree(g, 3.22, 1.95, h=2.6, r=0.72, seed=2, blossom=C["pink"], depth=295)
    # front wing (single storey, nearer)
    fx0, fy0, fx1, fy1 = 0.42, 0.55, 1.9, 2.28
    FH = 3.55
    g.set_planes(fx0, fy0)
    g.box(fx0, fy0, fx1, fy1, 0, FH, C["stucco_lit"], C["stucco_shade"], 2.6, tag="frontwall")
    g.box(fx0 - 0.04, fy0 - 0.04, fx1 + 0.04, fy1 + 0.04, 0, 0.56, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.door("left", 0.78, 1.36, 0.0, 1.98)
    wall_win(g, "left", 1.62, 2.12, 0.95, 1.95, C["shutter_green"], True)
    wall_win(g, "right", 0.85, 1.5, 0.95, 1.95, C["shutter_green"], True)
    g.gable_roof(fx0, fy0, fx1, fy1, FH, rise=2.0, over=0.44, ridge="gy",
                 col=C["terracotta_lit"], col_dark=C["terracotta_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.3, 0.6):
        gx = (fx0 - 0.44) + ((fx0 + fx1) / 2 - (fx0 - 0.44)) * t
        zz = FH + 2.0 * t
        g._add([(gx, fy0 - 0.44, zz), (gx, fy1 + 0.44, zz)], C["terracotta_dark"], 1.2, tag="roof:course")
    # courtyard gate (two posts + arch beam) on front edge near right
    g.box(2.62, 0.38, 2.78, 0.54, 0, 1.25, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="gate")
    g.box(3.42, 0.38, 3.58, 0.54, 0, 1.25, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="gate")
    a0 = g.P(2.7, 0.46, 1.25); a1 = g.P(3.5, 0.46, 1.25)
    add2d(g, [(a0[0], a0[1]), (a1[0], a1[1]), (a1[0], a1[1] - 0.18 * g.zs), (a0[0], a0[1] - 0.18 * g.zs)], C["wood_lit"], 2.0, 170, "gate:beam")
    g.path_slabs([(0.3, 0.44), (2.2, 0.18), (3.05, 0.16)], width=0.52)
    g.flower_bed(0.3, 0.3, 0.66, 0.72, n=4, seed=4)
    g.flower_bed(2.0, 0.72, 2.62, 2.1, n=8, seed=7)
    g.bush(0.5, 3.62, r=0.42, h=0.6)
    g.fence("front_right", gap=(0.32, 0.72), h=0.66)
    return g


def build_res06():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    tree(g, 3.6, 3.6, h=2.8, r=0.8, seed=4, blossom=C["pink"], depth=330)
    # main block (two storeys)
    x0, y0, x1, y1 = 0.45, 1.3, 3.4, 3.52
    H = 5.15
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.62, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    # left face: arched door + windows + upper windows
    g.door("left", 1.05, 1.72, 0.0, 2.3, arch=True)
    g.box(x0 - 0.7, 0.92, x0 - 0.02, 1.86, 0, 0.28, C["stone_lit"], C["stone_shade"], 1.8, top=C["stone_lit"], tag="step")
    wall_win(g, "left", 2.1, 2.8, 0.98, 2.05, C["shutter_green"], True)
    wall_win(g, "left", 0.9, 1.5, 3.2, 4.25, C["shutter_green"], True)
    wall_win(g, "left", 2.35, 2.95, 3.2, 4.25, C["shutter_green"], True)
    wall_win(g, "right", 0.9, 1.5, 0.98, 2.05, C["shutter_green"], True)
    wall_win(g, "right", 2.3, 2.95, 0.98, 2.05, C["shutter_green"], False)
    wall_win(g, "right", 0.9, 1.5, 3.2, 4.25, C["shutter_green"], False)
    wall_win(g, "right", 2.3, 2.95, 3.2, 4.25, C["shutter_green"], True)
    g._add([(x0, y0, 2.72), (x1, y0, 2.72)], C["frame_light"], 2.0, tag="belt")
    g._add([(x0, y1, 2.72), (x0, y0, 2.72)], C["frame_light"], 2.0, tag="belt")
    # balcony on left face at upper floor
    g.box(x0 - 0.5, 0.95, x0 + 0.02, 2.05, 2.78, 2.95, C["wood_lit"], C["wood_shade"], 1.8, top=C["wood_lit"], tag="balcony")
    for a in (0.98, 1.3, 1.66, 2.0):
        p0 = g.P(x0 - 0.46, a, 2.95); p1 = g.P(x0 - 0.46, a, 3.45)
        add2d(g, [(p0[0], p0[1]), (p1[0], p1[1])], C["white"], 2.2, 110, "rail")
    p0 = g.P(x0 - 0.46, 0.96, 3.45); p1 = g.P(x0 - 0.46, 2.04, 3.45)
    add2d(g, [(p0[0], p0[1]), (p1[0], p1[1])], C["white"], 3.0, 110, "rail:top")
    # hip roof with central gable
    g.hip_roof(x0, y0, x1, y1, H, rise=2.25, over=0.46, inset=0.55, col=C["teal"], col_dark=C["teal_dark"])
    # central front gable (on -y slope) with window
    gx_m = (x0 + x1) / 2.0
    A = g.P(gx_m - 0.75, y0 - 0.47, H)
    B = g.P(gx_m + 0.75, y0 - 0.47, H)
    Tp = g.P(gx_m, y0 - 0.47, H + 2.3)
    add2d(g, [A, B, Tp], C["stucco_lit"], 2.4, 70, "gable")
    add2d(g, [g.P(gx_m - 0.32, y0 - 0.5, H + 0.35), g.P(gx_m + 0.32, y0 - 0.5, H + 0.35), g.P(gx_m + 0.32, y0 - 0.5, H + 1.15), g.P(gx_m - 0.32, y0 - 0.5, H + 1.15)],
          C["glass"], 1.8, 70, "gable:win")
    g.chimney(0.95, 2.7, H + 0.9, h=1.25, w=0.58, d=0.52)
    g.chimney(2.95, 2.85, H + 0.9, h=1.25, w=0.58, d=0.52)
    # front-right wing / terrace pavilion
    wx0, wy0, wx1, wy1 = 1.95, 0.45, 3.42, 1.3
    WH = 3.1
    g.set_planes(wx0, wy0)
    g.box(wx0, wy0, wx1, wy1, 0, WH, C["stucco_lit"], C["stucco_shade"], 2.4, tag="wing")
    wall_win(g, "left", 0.55, 1.05, 0.95, 1.9, C["shutter_green"], True)
    wall_win(g, "right", 2.35, 2.9, 0.95, 1.9, C["shutter_green"], True)
    g.box(wx0 - 0.25, wy0 - 0.25, wx1 + 0.25, wy1 + 0.25, WH, WH + 0.18, C["stucco_shade"], C["stucco_shade"], 1.8, top=C["path"], tag="terrace")
    # terrace balustrade posts
    for i in range(6):
        px = wx0 - 0.2 + (wx1 - wx0 + 0.4) * i / 5
        p0 = g.P(px, wy0 - 0.2, WH + 0.18); p1 = g.P(px, wy0 - 0.2, WH + 0.62)
        add2d(g, [(p0[0], p0[1]), (p1[0], p1[1])], C["white"], 2.6, 150, "baluster")
    for j in range(4):
        py = wy0 - 0.2 + (wy1 - wy0 + 0.4) * j / 3
        p0 = g.P(wx0 - 0.2, py, WH + 0.18); p1 = g.P(wx0 - 0.2, py, WH + 0.62)
        add2d(g, [(p0[0], p0[1]), (p1[0], p1[1])], C["white"], 2.6, 150, "baluster")
    # pergola + fountain + garden on front-left
    g.poly([(0.4, 0.42, 0.01), (1.9, 0.42, 0.01), (1.9, 1.3, 0.01), (0.4, 1.3, 0.01)], C["path"], 1.6, depth=-0.4, tag="path")
    winding_path(g, 0.95, 0.86, r=0.4, tag="pond")
    add2d(g, ell(*g.P(0.95, 0.86, 0.5), 0.3 * g.k, 0.15 * g.k, 12), C["glass"], 1.2, 260, "pond:water")
    g.path_slabs([(0.15, 0.3), (0.52, 0.62), (0.62, 1.15)], width=0.46)
    g.flower_bed(1.25, 0.35, 1.9, 1.2, n=7, seed=15)
    arch_bush_row(g, 0.42, 1.34, 1.9, 1.34, n=4, seed=3, r=0.36, h=0.6)
    g.bush(0.55, 3.62, r=0.45, h=0.65)
    g.fence("front_left", gap=(0.05, 0.3), h=0.68)
    g.fence("front_right", gap=(0.0, 0.28), h=0.68)
    return g


# ------------------------------------------------------------------ Commercial
def build_com01():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    g.poly([(0.35, 0.35, 0.01), (3.65, 0.35, 0.01), (3.65, 2.9, 0.01), (0.35, 2.9, 0.01)], C["path"], 1.8, depth=-0.4, tag="path")
    # paving joints
    for i in range(1, 5):
        t = i / 5.0
        g._add([(0.35 + 3.3 * t, 0.35, 0.02), (0.35 + 3.3 * t, 2.9, 0.02)], C["path_dark"], 1.0, tag="joint")
    for j in range(1, 3):
        t = j / 3.0
        g._add([(0.35, 0.35 + 2.55 * t, 0.02), (3.65, 0.35 + 2.55 * t, 0.02)], C["path_dark"], 1.0, tag="joint")
    tree(g, 3.25, 2.55, h=2.7, r=0.78, seed=6, blossom=None, depth=330)
    # main stall (red/cream)
    stall(g, 1.15, 1.45, w=1.9, d=0.95, h=1.45, c1=C["awning_red"], goods=[C["orange"], C["yellow"], C["leaf_light"], C["pink"]])
    # crates & barrel front
    crate(g, 0.72, 0.85, w=0.42, h=0.4, produce=C["orange"])
    crate(g, 0.6, 1.42, w=0.38, h=0.36, produce=C["leaf_light"])
    crate(g, 2.3, 0.85, w=0.44, h=0.42, produce=C["yellow"])
    round_tower(g, 2.6, 1.75, 0.26, 0.0, 0.72, C["wood_lit"], C["wood_shade"], cap=C["wood_lit"], lw=1.8, tag="barrel")
    # hanging sign on post
    p = g.P(0.55, 2.0, 0)
    add2d(g, [(p[0], p[1]), (p[0], p[1] - 2.2 * g.zs)], C["frame"], 3.0, 150, "post")
    add2d(g, [(p[0], p[1] - 2.1 * g.zs), (p[0] + 0.85 * g.k, p[1] - 2.1 * g.zs), (p[0] + 0.85 * g.k, p[1] - 1.55 * g.zs), (p[0], p[1] - 1.55 * g.zs)], C["sign"], 2.0, 140, "hangsign")
    add2d(g, ell(p[0] + 0.42 * g.k, p[1] - 1.82 * g.zs, 0.2 * g.k, 0.2 * g.k, 10), C["orange"], 1.8, 130, "hangsign:fruit")
    # second tiny stall: pots/flowers under blue/cream parasol
    parasol(g, 2.95, 0.95, c1=C["awning_blue"], c2=C["cream"], h=1.5, r=0.55)
    table_set(g, 2.95, 0.95, chairs=1, seed=2)
    cup = g.P(2.95, 0.95, 0.72)
    add2d(g, ell(cup[0], cup[1], 0.1 * g.k, 0.1 * g.k, 8), C["pink"], 1.2, 290, "flowerpot")
    # tree back-right + flower bed + fence
    g.flower_bed(0.35, 2.92, 1.6, 3.84, n=8, seed=5)
    g.flower_bed(2.0, 3.25, 3.8, 3.82, n=8, seed=9)
    g.fence("back_left"); g.fence("back_right")
    g.bush(0.5, 0.55, r=0.3, h=0.45)
    return g


def build_com02():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    tree(g, 3.5, 3.62, h=2.7, r=0.74, seed=5, blossom=C["pink"], depth=340)
    x0, y0, x1, y1 = 0.5, 1.45, 3.15, 3.45
    H = 3.5
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.55, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.set_planes(x0, y0)
    g.door("left", 1.02, 1.58, 0.0, 1.98)
    g.window("left", 1.82, 2.85, 0.82, 2.0, shutters=False, box=False, glass=C["glass"])
    g.sign("left", 1.95, 2.75, 2.42, 2.78)
    wall_win(g, "right", 0.92, 1.5, 0.92, 1.9, C["shutter_green"], True)
    wall_win(g, "right", 2.05, 2.65, 0.92, 1.9, C["shutter_green"], False)
    g.gable_roof(x0, y0, x1, y1, H, rise=2.05, over=0.44, ridge="gx",
                 col=C["terracotta_lit"], col_dark=C["terracotta_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.3, 0.6):
        zz = H + 2.05 * t
        gy = (y0 - 0.44) + ((y0 + y1) / 2 - (y0 - 0.44)) * t
        g._add([(x0 - 0.44, gy, zz), (x1 + 0.44, gy, zz)], C["terracotta_dark"], 1.2, tag="roof:course")
    g.chimney(2.62, 2.45, H + 0.8, h=1.05, w=0.52, d=0.48)
    # awning over front (orange/cream)
    g.awning("left", 0.9, 2.9, 2.3, drop=0.55, out=0.62, c1=C["awning_yellow"], c2=C["cream"], stripes=8)
    # outdoor terrace front-right
    g.poly([(0.85, 0.35, 0.01), (3.62, 0.35, 0.01), (3.62, 1.42, 0.01), (2.2, 1.42, 0.01), (0.85, 1.0, 0.01)], C["path"], 1.6, depth=-0.3, tag="path")
    for i in range(4):
        u = 0.2 + 0.2 * i
        g._add([(0.85 + 2.77 * u, 0.35, 0.02), (0.85 + 2.77 * u, 1.42, 0.02)][:2], C["path_dark"], 1.0, tag="joint")
    parasol(g, 1.45, 0.86, c1=C["awning_red"], c2=C["cream"], h=1.55, r=0.55)
    table_set(g, 1.45, 0.86, chairs=2, seed=1)
    parasol(g, 2.65, 0.9, c1=C["awning_yellow"], c2=C["cream"], h=1.55, r=0.55)
    table_set(g, 2.65, 0.9, chairs=2, seed=2)
    # A-board + flower planters
    p = g.P(0.72, 0.62, 0)
    add2d(g, [(p[0] - 12, p[1]), (p[0] + 12, p[1]), (p[0] + 8, p[1] - 34), (p[0] - 8, p[1] - 34)], C["wood_lit"], 2.0, 180, "aboard")
    add2d(g, [(p[0] - 6, p[1] - 8), (p[0] + 6, p[1] - 8), (p[0] + 5, p[1] - 24), (p[0] - 5, p[1] - 24)], C["white"], 1.0, 180, "aboard:a")
    g.flower_bed(0.35, 2.9, 1.4, 3.8, n=8, seed=7)
    g.flower_bed(3.3, 1.6, 3.86, 3.0, n=6, seed=3)
    g.fence("back_left"); g.fence("back_right")
    return g


def build_com03():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    tree(g, 3.58, 3.66, h=2.8, r=0.76, seed=7, blossom=C["pink"], depth=340)
    x0, y0, x1, y1 = 0.45, 1.4, 3.15, 3.5
    H = 5.0
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco2_lit"], C["stucco2_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.58, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.set_planes(x0, y0)
    g.door("left", 1.1, 1.65, 0.0, 2.05)
    g.window("left", 1.95, 2.9, 0.82, 2.05, shutters=False, box=False)
    wall_win(g, "left", 0.85, 1.45, 3.1, 4.15, C["shutter_green"], True)
    wall_win(g, "left", 2.05, 2.75, 3.1, 4.15, C["shutter_green"], True)
    wall_win(g, "right", 0.9, 1.5, 0.95, 2.0, C["shutter_green"], True)
    wall_win(g, "right", 2.2, 2.85, 0.95, 2.0, C["shutter_green"], True)
    wall_win(g, "right", 0.9, 1.5, 3.1, 4.15, C["shutter_green"], False)
    wall_win(g, "right", 2.2, 2.85, 3.1, 4.15, C["shutter_green"], True)
    g._add([(x0, y0, 2.68), (x1, y0, 2.68)], C["frame_light"], 2.0, tag="belt")
    g._add([(x0, y1, 2.68), (x0, y0, 2.68)], C["frame_light"], 2.0, tag="belt")
    g.gable_roof(x0, y0, x1, y1, H, rise=2.3, over=0.46, ridge="gy",
                 col=C["slate_lit"], col_dark=C["slate_dark"], col_gable=C["stucco2_lit"], gable_window=True)
    for t in (0.3, 0.6):
        gx = (x0 - 0.46) + ((x0 + x1) / 2 - (x0 - 0.46)) * t
        zz = H + 2.3 * t
        g._add([(gx, y0 - 0.46, zz), (gx, y1 + 0.46, zz)], C["slate_dark"], 1.2, tag="roof:course")
    g.chimney(2.7, 2.7, H + 1.0, h=1.15, w=0.54, d=0.48)
    # terrace paving
    g.poly([(0.7, 0.3, 0.01), (3.62, 0.3, 0.01), (3.62, 1.38, 0.01), (2.1, 1.38, 0.01), (0.7, 0.95, 0.01)], C["path"], 1.6, depth=-0.3, tag="path")
    g.path_slabs([(0.3, 0.25), (0.75, 0.55), (1.0, 0.9)], width=0.5)
    # big red/white awning over ground floor front
    g.awning("left", 0.82, 2.98, 2.42, drop=0.6, out=0.72, c1=C["awning_red"], c2=C["cream"], stripes=9)
    g.sign("left", 1.7, 2.55, 2.74, 3.04)
    # terrace: 3 parasols + tables
    for i, (gx, gy, ca, sd) in enumerate([(1.35, 0.82, C["awning_red"], 1), (2.45, 0.86, C["awning_green"], 2), (3.25, 0.72, C["awning_pink"] if "awning_pink" in C else C["pink"], 3)]):
        parasol(g, gx, gy, c1=ca, c2=C["cream"], h=1.58, r=0.52, tag="parasol")
        table_set(g, gx, gy, chairs=2, seed=sd)
    # planters & hedge
    arch_bush_row(g, 0.45, 1.24, 0.95, 1.24, n=2, seed=4, r=0.3, h=0.5)
    g.flower_bed(3.35, 1.5, 3.86, 3.02, n=6, seed=8)
    g.flower_bed(0.3, 2.9, 1.2, 3.8, n=8, seed=6)
    g.fence("back_left"); g.fence("back_right")
    return g


def build_com04():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    tree(g, 3.45, 3.62, h=2.8, r=0.78, seed=4, blossom=None, depth=340)
    x0, y0, x1, y1 = 0.5, 1.5, 3.2, 3.45
    H = 3.55
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.55, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.set_planes(x0, y0)
    g.door("left", 1.02, 1.58, 0.0, 1.98, col=C["awning_blue"])
    g.window("left", 1.82, 2.88, 0.8, 2.0, shutters=False, box=False)
    g.sign("left", 1.55, 2.4, 2.42, 2.82)
    # fish icon on sign board
    fp = g.P(x0 - 0.2, 2.0, 2.62)
    add2d(g, ell(fp[0], fp[1], 22, 10, 12), C["shutter_blue"], 1.6, 90, "sign:fish")
    add2d(g, [(fp[0] + 20, fp[1]), (fp[0] + 32, fp[1] - 8), (fp[0] + 32, fp[1] + 8)], C["shutter_blue"], 1.6, 90, "sign:tail")
    wall_win(g, "right", 0.92, 1.52, 0.95, 1.95, C["shutter_blue"], True)
    wall_win(g, "right", 2.1, 2.72, 0.95, 1.95, C["shutter_blue"], False)
    g.gable_roof(x0, y0, x1, y1, H, rise=2.08, over=0.44, ridge="gx",
                 col=C["slate_lit"], col_dark=C["slate_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.3, 0.6):
        zz = H + 2.08 * t
        gy = (y0 - 0.44) + ((y0 + y1) / 2 - (y0 - 0.44)) * t
        g._add([(x0 - 0.44, gy, zz), (x1 + 0.44, gy, zz)], C["slate_dark"], 1.2, tag="roof:course")
    g.chimney(2.68, 2.55, H + 0.8, h=1.05, w=0.52, d=0.48)
    # blue/white striped awning
    g.awning("left", 0.86, 2.95, 2.3, drop=0.6, out=0.74, c1=C["awning_blue"], c2=C["cream"], stripes=9)
    # paving terrace front-right
    g.poly([(0.78, 0.34, 0.01), (3.62, 0.34, 0.01), (3.62, 1.85, 0.01), (0.78, 1.5, 0.01)], C["path"], 1.6, depth=-0.3, tag="path")
    # fish crates on ice + barrels
    crate(g, 1.05, 0.7, w=0.5, h=0.3, col_lit=C["white"], col_shade=C["slate_lit"], produce=None, tag="icebox")
    ib = g.P(1.3, 0.95, 0.34)
    for i, dx in enumerate((-16, 0, 16)):
        add2d(g, ell(ib[0] + dx, ib[1] - 4, 14, 6, 10), C["slate_lit"], 1.4, 220, "fish")
    crate(g, 1.95, 0.62, w=0.42, h=0.3, col_lit=C["white"], col_shade=C["slate_lit"], tag="icebox2")
    ib2 = g.P(2.15, 0.82, 0.34)
    add2d(g, ell(ib2[0], ib2[1] - 4, 16, 7, 10), C["shutter_blue"], 1.4, 220, "fish2")
    round_tower(g, 2.65, 1.1, 0.27, 0.0, 0.72, C["wood_lit"], C["wood_shade"], cap=C["wood_lit"], lw=1.8, tag="barrel")
    round_tower(g, 3.05, 1.45, 0.25, 0.0, 0.66, C["wood_lit"], C["wood_shade"], cap=C["wood_lit"], lw=1.8, tag="barrel")
    # hanging lantern + nets
    add2d(g, ell(1.55, g.P(0, 1.05, 2.15)[1], 8, 10, 8), C["lantern"], 1.4, 160, "lantern")
    # flower bed + tree + fence
    g.flower_bed(0.3, 2.95, 1.3, 3.82, n=8, seed=7)
    arch_bush_row(g, 3.35, 1.0, 3.8, 1.5, n=2, seed=5, r=0.32, h=0.52)
    g.fence("back_left"); g.fence("back_right")
    return g


def build_com05():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    tree(g, 0.62, 3.45, h=2.4, r=0.66, seed=2, blossom=None, depth=360)
    x0, y0, x1, y1 = 0.38, 1.6, 2.15, 3.45
    H = 3.45
    # kiln behind/right: draw round tower after hall because it is nearer right-front
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.55, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.set_planes(x0, y0)
    g.door("left", 0.95, 1.5, 0.0, 1.95)
    g.window("left", 1.65, 2.2, 0.9, 1.9, shutters=True, box=True, shutter_col=C["shutter_red"])
    wall_win(g, "right", 0.92, 1.5, 0.92, 1.9, C["shutter_red"], True)
    g.gable_roof(x0, y0, x1, y1, H, rise=2.0, over=0.42, ridge="gx",
                 col=C["terracotta_lit"], col_dark=C["terracotta_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.3, 0.6):
        zz = H + 2.0 * t
        gy = (y0 - 0.42) + ((y0 + y1) / 2 - (y0 - 0.42)) * t
        g._add([(x0 - 0.42, gy, zz), (x1 + 0.42, gy, zz)], C["terracotta_dark"], 1.2, tag="roof:course")
    g.chimney(1.7, 2.6, H + 0.7, h=0.95, w=0.48, d=0.44)
    # yellow/cream awning over shop front
    g.awning("left", 0.82, 2.22, 2.24, drop=0.55, out=0.6, c1=C["awning_yellow"], c2=C["cream"], stripes=7)
    g.sign("left", 1.55, 2.15, 2.42, 2.76)
    # round kiln tower
    kx, ky, kr = 2.92, 1.55, 0.86
    round_tower(g, kx, ky, kr, 0.0, 0.42, C["stone_lit"], C["stone_shade"], cap=C["stone_lit"], lw=2.0, tag="kiln:base")
    round_tower(g, kx, ky, kr * 0.92, 0.42, 5.35, C["brick_lit"], C["brick_shade"], cap=C["terracotta_lit"], lw=2.6, tag="kiln")
    # horizontal brick bands
    for zz in (1.5, 2.55, 3.6, 4.6):
        c = g.P(kx, ky, zz)
        rx = kr * 0.92 * math.sqrt(2.0) * g.k
        add2d(g, ell(c[0], c[1], rx, rx * 0.5, 20, 0.08, math.pi - 0.08), C["brick_shade"], 1.6, 126, "kiln:band")
    # dome
    round_tower(g, kx, ky, kr * 0.92, 5.35, 5.4, C["terracotta_lit"], C["terracotta_dark"], cap=C["terracotta_lit"], dome=1.15,
                dome_col=C["terracotta_lit"], lw=2.4, tag="kiln:dome")
    # fire opening (arched, glowing) on front-left base
    fp = g.P(kx - 0.36, ky - 0.3, 0.0)
    op = [(fp[0] - 30, fp[1] - 4), (fp[0] - 30, fp[1] - 50), (fp[0] - 14, fp[1] - 72), (fp[0] + 14, fp[1] - 72), (fp[0] + 30, fp[1] - 50), (fp[0] + 30, fp[1] - 4)]
    add2d(g, op, C["frame"], 2.2, 118, "kiln:mouth")
    add2d(g, [(fp[0] - 20, fp[1] - 8), (fp[0] - 20, fp[1] - 45), (fp[0] - 9, fp[1] - 60), (fp[0] + 9, fp[1] - 60), (fp[0] + 20, fp[1] - 45), (fp[0] + 20, fp[1] - 8)], C["orange"], 1.6, 117, "kiln:fire")
    add2d(g, ell(fp[0], fp[1] - 26, 13, 19, 9), C["yellow"], 1.0, 116, "kiln:firecore")
    # little flue on dome
    add2d(g, [(g.P(kx + 0.45, ky + 0.38, 6.1)[0] - 8, g.P(kx + 0.45, ky + 0.38, 6.1)[1] + 14), (g.P(kx + 0.45, ky + 0.38, 6.1)[0] + 8, g.P(kx + 0.45, ky + 0.38, 6.1)[1] + 14),
              (g.P(kx + 0.45, ky + 0.38, 6.1)[0] + 8, g.P(kx + 0.45, ky + 0.38, 6.55)[1]), (g.P(kx + 0.45, ky + 0.38, 6.1)[0] - 8, g.P(kx + 0.45, ky + 0.38, 6.55)[1])], C["stone_shade"], 1.8, 100, "kiln:flue")
    # pottery display: jars & pots on ground front-right
    g.poly([(0.35, 0.35, 0.01), (3.65, 0.35, 0.01), (3.65, 1.55, 0.01), (0.35, 1.55, 0.01)], C["path"], 1.6, depth=-0.3, tag="path")
    jar(g, 0.72, 0.72, 0.86, C["terracotta_lit"], C["terracotta"])
    jar(g, 1.15, 0.62, 0.58, C["stucco_lit"], C["stone_lit"])
    jar(g, 1.55, 0.8, 0.72, C["slate_lit"], C["slate"])
    jar(g, 2.0, 0.62, 0.95, C["terracotta_lit"], C["terracotta_dark"])
    jar(g, 2.45, 0.78, 0.62, C["teal_lit"], C["teal"])
    jar(g, 3.25, 0.78, 0.8, C["terracotta_lit"], C["terracotta"])
    jar(g, 3.55, 1.35, 0.66, C["stone_lit"], C["stone_shade"])
    crate(g, 0.45, 1.1, w=0.34, h=0.3, produce=C["terracotta_lit"])
    g.path_slabs([(0.3, 0.28), (0.72, 0.84), (0.95, 1.5)], width=0.46)
    g.flower_bed(0.3, 3.05, 1.2, 3.84, n=7, seed=8)
    g.fence("back_left"); g.fence("back_right")
    return g


def build_com06():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    tree(g, 3.6, 3.66, h=2.8, r=0.78, seed=3, blossom=C["pink"], depth=350)
    x0, y0, x1, y1 = 0.4, 1.25, 3.5, 3.5
    H = 5.1
    g.set_planes(x0, y0)
    g.box(x0, y0, x1, y1, 0, H, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wall")
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0, 0.6, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
    g.set_planes(x0, y0)
    g.door("left", 1.48, 2.08, 0.0, 2.1)
    g.window("left", 0.72, 1.32, 0.78, 2.05, shutters=False, box=False)
    g.window("left", 2.25, 2.85, 0.78, 2.05, shutters=False, box=False)
    wall_win(g, "left", 0.8, 1.4, 3.15, 4.15, C["shutter_green"], True)
    wall_win(g, "left", 1.85, 2.45, 3.15, 4.15, C["shutter_green"], True)
    wall_win(g, "left", 2.9, 3.4, 3.15, 4.15, C["shutter_green"], False)
    wall_win(g, "right", 0.9, 1.5, 0.95, 2.0, C["shutter_green"], True)
    wall_win(g, "right", 2.2, 2.85, 0.95, 2.0, C["shutter_green"], True)
    wall_win(g, "right", 0.9, 1.5, 3.15, 4.15, C["shutter_green"], False)
    wall_win(g, "right", 2.2, 2.85, 3.15, 4.15, C["shutter_green"], True)
    g._add([(x0, y0, 2.72), (x1, y0, 2.72)], C["frame_light"], 2.0, tag="belt")
    g._add([(x0, y1, 2.72), (x0, y0, 2.72)], C["frame_light"], 2.0, tag="belt")
    g.gable_roof(x0, y0, x1, y1, H, rise=2.35, over=0.46, ridge="gx",
                 col=C["teal"], col_dark=C["teal_dark"], col_gable=C["stucco_lit"], gable_window=True)
    for t in (0.28, 0.56):
        zz = H + 2.35 * t
        gy = (y0 - 0.46) + ((y0 + y1) / 2 - (y0 - 0.46)) * t
        g._add([(x0 - 0.46, gy, zz), (x1 + 0.46, gy, zz)], C["teal_dark"], 1.2, tag="roof:course")
    g.chimney(0.95, 2.6, H + 0.9, h=1.2, w=0.56, d=0.5)
    g.chimney(3.0, 2.8, H + 0.9, h=1.2, w=0.56, d=0.5)
    # wide red/cream awning + big sign
    g.awning("left", 0.62, 2.98, 2.42, drop=0.62, out=0.78, c1=C["awning_red"], c2=C["cream"], stripes=10)
    g.sign("left", 1.35, 2.5, 2.75, 3.12)
    # front terrace
    g.poly([(0.72, 0.34, 0.01), (3.66, 0.34, 0.01), (3.66, 1.22, 0.01), (0.72, 1.22, 0.01)], C["path"], 1.6, depth=-0.3, tag="path")
    stall(g, 2.9, 0.95, w=1.1, d=0.72, h=1.15, c1=C["awning_yellow"], c2=C["cream"], goods=[C["orange"], C["leaf_light"], C["pink"], C["yellow"]])
    crate(g, 0.95, 0.62, w=0.4, h=0.36, produce=C["orange"])
    crate(g, 1.45, 0.66, w=0.36, h=0.34, produce=C["yellow"])
    round_tower(g, 2.05, 0.82, 0.26, 0.0, 0.68, C["wood_lit"], C["wood_shade"], cap=C["wood_lit"], lw=1.8, tag="barrel")
    g.path_slabs([(0.34, 0.3), (0.9, 0.6), (1.3, 1.0)], width=0.48)
    g.flower_bed(0.3, 2.95, 1.2, 3.85, n=8, seed=6)
    g.flower_bed(3.3, 1.5, 3.84, 3.0, n=5, seed=4)
    g.fence("back_left"); g.fence("back_right")
    return g


# ------------------------------------------------------------------ Decorations
def build_deco01():
    g = ig.IsoGuide(cells=2)
    g.lawn()
    cx, cy = 1.0, 1.0
    # circular flower bed ring
    add2d(g, ell(*g.P(cx, cy, 0.02), 0.82 * g.k * 1.35, 0.82 * g.k * 0.68, 22), C["leaf_dark"], 2.0, -0.4, "bed")
    add2d(g, ell(*g.P(cx, cy, 0.03), 0.66 * g.k * 1.35, 0.66 * g.k * 0.68, 20), C["leaf"], 1.4, -0.3, "bed2")
    rng = np.random.RandomState(11)
    for i in range(16):
        a = 2 * math.pi * i / 16 + rng.uniform(-0.1, 0.1)
        rr = rng.uniform(0.55, 0.85)
        p = g.P(cx + 0.25 * rr * math.cos(a), cy + 0.25 * rr * math.sin(a), 0.04)
        add2d(g, ell(p[0], p[1], 7, 5, 7), [C["pink"], C["yellow"], C["white"], C["leaf_light"]][i % 4], 1.0, -0.2, "flower")
    # low white fence ring
    for i in range(10):
        a = 2 * math.pi * i / 10 + 0.3
        p = g.P(cx + 0.86 * math.cos(a), cy + 0.86 * math.sin(a), 0.0)
        add2d(g, [(p[0] - 3, p[1]), (p[0] + 3, p[1]), (p[0] + 3, p[1] - 0.55 * g.zs), (p[0] - 3, p[1] - 0.55 * g.zs)], C["white"], 1.8, 320, "picket")
    # small bench in front
    g.box(0.35, 0.28, 0.8, 0.48, 0.28, 0.4, C["wood_lit"], C["wood_shade"], 1.6, top=C["wood_lit"], tag="bench")
    # big blossom tree
    tree(g, cx, cy, h=5.7, r=2.55, seed=4, blossom=C["pink"], depth=300)
    return g


def build_deco02():
    g = ig.IsoGuide(cells=8)
    g.lawn()
    # paving: layered diamonds
    def dia(m, col, lw=1.8, dep=-0.4, tag="pave"):
        g.poly([(m, m, 0.01), (8 - m, m, 0.01), (8 - m, 8 - m, 0.01), (m, 8 - m, 0.01)], col, lw, depth=dep, tag=tag)
    dia(0.45, C["path"])
    dia(0.95, C["cream"], 1.4)
    dia(1.35, C["path"], 1.4)
    dia(2.3, C["path_dark"], 1.4)
    dia(2.55, C["path"], 1.4)
    # radial joints
    for i in range(8):
        a = math.pi / 4 * i
        g._add([(4 + 1.5 * math.cos(a), 4 + 1.5 * math.sin(a), 0.02), (4 + 5.5 * math.cos(a), 4 + 5.5 * math.sin(a), 0.02)],
               C["path_dark"], 1.2, tag="joint")
    # circular rings around fountain
    for rr, col in [(2.45, C["path_dark"]), (2.65, C["cream"]), (3.3, C["path_dark"])]:
        pts = [(4 + rr * math.cos(a), 4 + rr * math.sin(a), 0.03) for a in np.linspace(0, 2 * math.pi, 48, endpoint=False)]
        g._add(pts, col, 1.6, depth=-0.5, tag="ring")
    # fountain in center
    round_tower(g, 4, 4, 1.25, 0.0, 0.55, C["stone_lit"], C["stone_shade"], cap=C["stone_lit"], lw=2.4, tag="basin")
    add2d(g, ell(*g.P(4, 4, 0.57), 1.25 * math.sqrt(2) * g.k * 0.94, 1.25 * math.sqrt(2) * g.k * 0.47, 22), C["glass"], 2.0, 120, "water")
    add2d(g, ell(*g.P(4, 4, 0.6), 1.0 * math.sqrt(2) * g.k * 0.94, 1.0 * math.sqrt(2) * g.k * 0.47, 20), C["shutter_blue"], 1.4, 118, "water2")
    round_tower(g, 4, 4, 0.5, 0.55, 1.55, C["stucco_lit"], C["stucco_shade"], cap=C["stucco_lit"], lw=2.0, tag="tier2")
    round_tower(g, 4, 4, 0.72, 1.55, 1.72, C["stone_lit"], C["stone_shade"], cap=C["path"], lw=1.8, tag="bowl")
    add2d(g, ell(*g.P(4, 4, 1.73), 0.72 * math.sqrt(2) * g.k * 0.9, 0.72 * math.sqrt(2) * g.k * 0.45, 16), C["glass"], 1.2, 100, "bowl:water")
    round_tower(g, 4, 4, 0.22, 1.72, 2.55, C["stucco_lit"], C["stucco_shade"], cap=C["gold"] if "gold" in C else C["yellow"], lw=1.8, tag="jet")
    for i in range(8):
        a = 2 * math.pi * i / 8
        p0 = g.P(4 + 0.55 * math.cos(a), 4 + 0.55 * math.sin(a), 1.32)
        p1 = g.P(4 + 1.05 * math.cos(a), 4 + 1.05 * math.sin(a), 0.72)
        add2d(g, [(p0[0], p0[1]), ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2 - 14), (p1[0], p1[1])], C["white"], 2.2, 104, "spray")
    # 4 corner flower beds, trees, benches, lamps
    for i, (mx, my) in enumerate([(1.35, 1.35), (6.65, 1.35), (1.35, 6.65), (6.65, 6.65)]):
        g.flower_bed(mx - 0.55, my - 0.55, mx + 0.55, my + 0.55, n=10, seed=20 + i)
    for i, (tx, ty) in enumerate([(1.05, 1.05), (6.95, 1.05), (1.05, 6.95), (6.95, 6.95)]):
        tree(g, tx, ty, h=2.9, r=0.82, seed=30 + i, blossom=C["pink"] if i % 2 == 0 else None, depth=380)
    # lamps around plaza
    for i in range(8):
        a = math.pi / 4 * i + math.pi / 8
        lx, ly = 4 + 3.85 * math.cos(a), 4 + 3.85 * math.sin(a)
        p = g.P(lx, ly, 0.0)
        add2d(g, [(p[0], p[1]), (p[0], p[1] - 1.9 * g.zs)], C["metal"], 3.0, 340, "lamp")
        add2d(g, ell(p[0], p[1] - 1.9 * g.zs, 8, 10, 8), C["lantern"], 1.6, 339, "lamp:head")
    # benches
    for (bx, by) in [(3.1, 2.4), (4.9, 5.6)]:
        g.box(bx - 0.35, by - 0.15, bx + 0.35, by + 0.15, 0.22, 0.34, C["wood_lit"], C["wood_shade"], 1.8, top=C["wood_lit"], tag="bench")
    return g


def build_deco03():
    g = ig.IsoGuide(cells=8)
    g.lawn()
    g.poly([(0.5, 0.5, 0.01), (7.5, 0.5, 0.01), (7.5, 7.5, 0.01), (0.5, 7.5, 0.01)], C["path"], 2.0, depth=-0.4, tag="pave")
    g.poly([(1.3, 1.3, 0.01), (6.7, 1.3, 0.01), (6.7, 6.7, 0.01), (1.3, 6.7, 0.01)], C["cream"], 1.4, depth=-0.35, tag="pave2")
    # rear side wings (behind dome)
    for (wx0, wy0, wx1, wy1) in [(0.9, 3.0, 2.6, 5.2), (5.4, 3.0, 7.1, 5.2)]:
        g.set_planes(wx0, wy0)
        g.box(wx0, wy0, wx1, wy1, 0, 3.3, C["stucco_lit"], C["stucco_shade"], 2.6, tag="wing")
        g.box(wx0 - 0.04, wy0 - 0.04, wx1 + 0.04, wy1 + 0.04, 0, 0.5, C["stone_lit"], C["stone_shade"], 2.0, tag="plinth")
        g.set_planes(wx0, wy0)
        for a0 in (0.5, 1.4):
            g.window("left", a0, a0 + 0.55, 1.1, 2.3, shutters=False, box=False)
        g.hip_roof(wx0, wy0, wx1, wy1, 3.3, rise=1.25, over=0.38, inset=0.4, col=C["teal"], col_dark=C["teal_dark"])
    # front parterre flower beds & hedges (drawn before central pavilion)
    for i, (mx, my) in enumerate([(1.55, 1.55), (6.45, 1.55), (1.55, 6.45), (6.45, 6.45)]):
        g.flower_bed(mx - 0.62, my - 0.62, mx + 0.62, my + 0.62, n=12, seed=40 + i)
    # grand round pavilion
    cx, cy = 4.0, 4.0
    round_tower(g, cx, cy, 2.05, 0.0, 0.5, C["stone_lit"], C["stone_shade"], cap=C["stone_lit"], lw=2.4, tag="drum:base")
    round_tower(g, cx, cy, 1.95, 0.5, 3.55, C["stucco_lit"], C["stucco_shade"], cap=C["stucco_lit"], lw=2.6, tag="drum")
    # columns & tall arched glass between them (screen-space along the drum front)
    for i in range(9):
        a = math.radians(200 + i * 17.5)  # front arc facing camera-left..right
        px = g.P(cx + 1.95 * math.cos(a), cy + 1.95 * math.sin(a), 0.55)
        rx = 1.95 * math.sqrt(2) * g.k
        # position on silhouette approx: use ellipse param for screen
        ex = g.P(cx, cy, 0.55)[0] + rx * math.cos(a) * 0.98
        ey = g.P(cx, cy, 0.55)[1] + rx * 0.5 * math.sin(a) * 0.98
        top = ey - (3.55 - 0.55) * g.zs
        add2d(g, [(ex - 7, ey), (ex + 7, ey), (ex + 7, top), (ex - 7, top)], C["stucco2_lit"], 1.6, 98 + i, "column")
        if i < 8:
            a2 = math.radians(200 + (i + 0.5) * 17.5)
            gx2 = g.P(cx, cy, 0.55)[0] + rx * math.cos(a2) * 0.9
            gy2 = g.P(cx, cy, 0.55)[1] + rx * 0.5 * math.sin(a2) * 0.9
            add2d(g, [(gx2 - 14, gy2 - 6), (gx2 + 14, gy2 - 6), (gx2 + 14, gy2 - 2.2 * g.zs), (gx2 - 14, gy2 - 2.2 * g.zs)], C["glass"], 1.4, 97 + i, "glass")
    # entablature ring
    round_tower(g, cx, cy, 2.08, 3.55, 3.85, C["stucco2_lit"], C["stucco2_shade"], cap=C["stucco_lit"], lw=2.4, tag="entab")
    # dome
    round_tower(g, cx, cy, 1.9, 3.85, 3.9, C["teal_lit"], C["teal_dark"], cap=C["teal_lit"], dome=2.3, dome_col=C["teal"], lw=2.8, tag="dome")
    # dome ribs
    top = g.P(cx, cy, 3.9)
    rx = 1.9 * math.sqrt(2.0) * g.k
    for i in range(-3, 4):
        t = i / 3.5
        add2d(g, [(top[0] + rx * t * 0.92, top[1] - rx * 0.5 * 0.08), (top[0] + rx * t * 0.35, top[1] - 2.3 * g.zs * 0.86)],
              C["teal_dark"], 1.8, 60, "dome:rib")
    # lantern + gold finial
    round_tower(g, cx, cy, 0.42, 3.9 + 1.95, 3.9 + 2.5, C["stucco_lit"], C["stucco_shade"], cap=C["teal_lit"], dome=0.45, dome_col=C["teal_lit"], lw=2.0, tag="lantern")
    fp = g.P(cx, cy, 3.9 + 2.95)
    add2d(g, ell(fp[0], fp[1] - 6, 9, 9, 10), C["yellow"], 1.6, 40, "finial")
    add2d(g, [(fp[0], fp[1] - 12), (fp[0], fp[1] - 38)], C["yellow"], 2.6, 40, "finial:spire")
    # grand front steps (towards front-left / bottom of diamond)
    g.box(3.0, 1.75, 5.0, 2.15, 0.0, 0.34, C["stone_lit"], C["stone_shade"], 2.0, top=C["stone_lit"], tag="stairs")
    g.box(3.15, 2.15, 4.85, 2.6, 0.0, 0.5, C["stone_lit"], C["stone_shade"], 2.0, top=C["stone_lit"], tag="stairs")
    # rose arch at entrance
    for ax in (3.3, 4.7):
        p = g.P(ax, 1.15, 0.0)
        add2d(g, [(p[0] - 5, p[1]), (p[0] + 5, p[1]), (p[0] + 5, p[1] - 1.9 * g.zs), (p[0] - 5, p[1] - 1.9 * g.zs)], C["leaf"], 1.8, 360, "arch:post")
        for k in range(5):
            add2d(g, ell(p[0] + (k % 2) * 4 - 2, p[1] - (0.3 + 0.35 * k) * g.zs, 5, 4, 6), C["pink"] if k % 2 else C["leaf_light"], 0.8, 359, "arch:rose")
    pa0 = g.P(3.3, 1.15, 1.9); pa1 = g.P(4.7, 1.15, 1.9)
    add2d(g, [(pa0[0], pa0[1]), (pa0[0], pa0[1] - 34), (pa1[0], pa1[1] - 34), (pa1[0], pa1[1])], C["leaf"], 6.0, 358, "arch:top")
    # corner trees
    for i, (tx, ty) in enumerate([(0.85, 0.85), (7.15, 0.85), (0.85, 7.15), (7.15, 7.15)]):
        tree(g, tx, ty, h=3.0, r=0.85, seed=50 + i, blossom=C["pink"] if i % 2 == 0 else None, depth=390)
    return g


def build_deco04():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    cx, cy = 2.0, 2.0
    # stone base & shaft
    round_tower(g, cx, cy, 1.05, 0.0, 0.9, C["stone_lit"], C["stone_shade"], cap=C["stone_lit"], lw=2.2, tag="base")
    round_tower(g, cx, cy, 0.86, 0.9, 4.4, C["stucco_lit"], C["stucco_shade"], cap=C["stone_lit"], lw=2.6, tag="shaft")
    # stone bands
    for zz in (2.0, 3.1, 4.2):
        c = g.P(cx, cy, zz)
        rx = 0.86 * math.sqrt(2) * g.k
        add2d(g, ell(c[0], c[1], rx, rx * 0.5, 20, 0.08, math.pi - 0.08), C["stone_shade"], 1.6, 126, "band")
    # door arch at base (facing front-left)
    dp = g.P(cx - 0.35, cy - 0.42, 0.0)
    add2d(g, [(dp[0] - 20, dp[1]), (dp[0] - 20, dp[1] - 34), (dp[0] - 8, dp[1] - 48), (dp[0] + 8, dp[1] - 48), (dp[0] + 20, dp[1] - 34), (dp[0] + 20, dp[1])],
          C["wood_shade"], 2.0, 122, "door")
    # wooden gallery (ring platform + railing)
    round_tower(g, cx, cy, 1.22, 4.4, 4.58, C["wood_lit"], C["wood_shade"], cap=C["wood_lit"], lw=2.0, tag="gallery")
    for i in range(12):
        a = math.pi * (0.05 + 0.9 * i / 11)
        px = g.P(cx, cy, 4.58)[0] + 1.22 * math.sqrt(2) * g.k * math.cos(a)
        py = g.P(cx, cy, 4.58)[1] + 1.22 * math.sqrt(2) * g.k * 0.5 * abs(math.sin(a)) * 0.98
        add2d(g, [(px, py), (px, py - 0.62 * g.zs)], C["wood_shade"], 2.6, 120, "railing")
    # upper cabin
    round_tower(g, cx, cy, 0.82, 4.58, 5.9, C["stucco_lit"], C["stucco_shade"], cap=C["wood_lit"], lw=2.4, tag="cabin")
    # windows (screen slots)
    for dx, w in [(-0.55, 18), (0.15, 18), (0.62, 14)]:
        wp = g.P(cx + dx * 0.8, cy - 0.6, 5.22)
        add2d(g, [(wp[0] - w / 2, wp[1] + 10), (wp[0] + w / 2, wp[1] + 10), (wp[0] + w / 2, wp[1] - 16), (wp[0] - w / 2, wp[1] - 16)], C["glass_dark"], 1.8, 116, "cabin:win")
    # cone roof + flag
    apex = cone_roof(g, cx, cy, 1.05, 5.9, 1.85, C["teal"], C["teal_dark"])
    add2d(g, [(apex[0], apex[1]), (apex[0], apex[1] - 44)], C["frame"], 2.2, 50, "flagpole")
    add2d(g, [(apex[0], apex[1] - 44), (apex[0] + 34, apex[1] - 36), (apex[0], apex[1] - 24)], C["awning_red"], 1.8, 50, "flag")
    # base dressing: bushes, rocks, flowers, signpost
    g.bush(0.7, 3.1, r=0.45, h=0.62)
    g.bush(3.3, 3.2, r=0.4, h=0.55)
    g.flower_bed(0.35, 0.35, 1.25, 1.2, n=7, seed=13)
    g.flower_bed(2.9, 0.35, 3.8, 1.1, n=7, seed=14)
    p = g.P(0.75, 0.95, 0)
    add2d(g, [(p[0], p[1]), (p[0], p[1] - 1.5 * g.zs)], C["frame"], 3.0, 330, "signpost")
    add2d(g, [(p[0] + 4, p[1] - 1.45 * g.zs), (p[0] + 40, p[1] - 1.45 * g.zs), (p[0] + 40, p[1] - 1.18 * g.zs), (p[0] + 4, p[1] - 1.18 * g.zs)], C["sign"], 1.8, 329, "signboard")
    g.path_slabs([(0.2, 0.2), (0.65, 0.62), (1.05, 1.05)], width=0.5)
    return g


# ------------------------------------------------------------------ Farm
def build_farm(stage="harvest"):
    g = ig.IsoGuide(cells=4)
    g.lawn()
    # field plots on left-front
    px0, py0, px1, py1 = 0.4, 0.4, 2.45, 3.4
    g.poly([(px0, py0, 0.02), (px1, py0, 0.02), (px1, py1, 0.02), (px0, py1, 0.02)], C["soil"], 2.0, depth=-0.3, tag="field")
    rows = 8
    rng = np.random.RandomState(8)
    for r in range(rows):
        t = (r + 0.5) / rows
        if stage == "plantable":
            g._add([(px0 + 0.14, py0 + (py1 - py0) * t, 0.03), (px1 - 0.12, py0 + (py1 - py0) * t, 0.03)], C["path_dark"], 6.0, tag="furrow")
            for i in range(6):
                p = g.P(px0 + 0.25 + (px1 - px0 - 0.45) * i / 5, py0 + (py1 - py0) * t, 0.05)
                add2d(g, ell(p[0], p[1], 5, 4, 6), C["leaf_light"], 1.2, 200, "sprout")
        else:
            col = C["straw"] if stage == "harvest" else C["leaf"]
            cold = C["straw_dark"] if stage == "harvest" else C["leaf_dark"]
            for i in range(6):
                gx = px0 + 0.25 + (px1 - px0 - 0.45) * i / 5
                gy = py0 + (py1 - py0) * t
                p = g.P(gx, gy, 0.05)
                hh = 0.55 if stage == "harvest" else 0.42
                add2d(g, ell(p[0], p[1] - hh * g.zs * 0.5, 0.14 * g.k, hh * g.zs * 0.52, 9), cold if (i + r) % 2 else col, 1.4, 200, "crop")
    # back path
    g.path_slabs([(0.3, 3.72), (2.0, 3.72), (3.4, 3.4)], width=0.42)
    # small windmill at back-right
    wx, wy = 3.05, 1.2
    round_tower(g, wx, wy, 0.62, 0.0, 3.9, C["stucco_lit"], C["stucco_shade"], cap=C["stucco_lit"], lw=2.4, tag="mill")
    round_tower(g, wx, wy, 0.66, 3.2, 3.42, C["wood_lit"], C["wood_shade"], cap=C["wood_lit"], lw=1.8, tag="mill:gallery")
    cone_roof(g, wx, wy, 0.7, 3.9, 1.0, C["terracotta_lit"], C["terracotta_dark"], tag="mill:roof")
    # door + window on mill
    dp = g.P(wx - 0.4, wy - 0.4, 0.0)
    add2d(g, [(dp[0] - 13, dp[1]), (dp[0] - 13, dp[1] - 34), (dp[0] + 13, dp[1] - 34), (dp[0] + 13, dp[1])], C["wood_shade"], 1.8, 122, "mill:door")
    wp = g.P(wx - 0.1, wy - 0.55, 2.3)
    add2d(g, ell(wp[0], wp[1], 10, 10, 10), C["glass"], 1.6, 120, "mill:win")
    windmill_sails(g, wx - 0.15, wy - 0.45, 3.65, r=1.25, rot0=0.62)
    # wooden fence at back edges
    g.fence("back_left", col=C["wood_lit"], h=0.62)
    g.fence("back_right", col=C["wood_lit"], h=0.62)
    # pumpkins / hay bales at front-right
    if stage == "harvest":
        for (gx, gy) in [(2.7, 0.62), (3.25, 0.7), (2.95, 0.42)]:
            p = g.P(gx, gy, 0.0)
            add2d(g, ell(p[0], p[1] - 10, 16, 12, 10), C["orange"], 1.8, 280, "pumpkin")
            add2d(g, [(p[0], p[1] - 20), (p[0] + 3, p[1] - 26)], C["leaf_dark"], 2.0, 279, "stem")
    else:
        g.bush(2.95, 0.55, r=0.3, h=0.4)
    # scarecrow
    sp = g.P(2.55, 3.1, 0.0)
    add2d(g, [(sp[0], sp[1]), (sp[0], sp[1] - 1.55 * g.zs)], C["frame"], 3.0, 230, "scare")
    add2d(g, [(sp[0] - 22, sp[1] - 1.05 * g.zs), (sp[0] + 22, sp[1] - 1.05 * g.zs)], C["frame"], 3.0, 230, "scare:arm")
    add2d(g, ell(sp[0], sp[1] - 1.28 * g.zs, 12, 12, 9), C["straw"], 1.8, 229, "scare:head")
    add2d(g, [(sp[0] - 18, sp[1] - 1.42 * g.zs), (sp[0], sp[1] - 1.68 * g.zs), (sp[0] + 18, sp[1] - 1.42 * g.zs)], C["straw_dark"], 1.8, 228, "scare:hat")
    return g


BUILDERS = {
    "res01": build_res01, "res02": build_res02, "res03": build_res03, "res04": build_res04,
    "res05": build_res05, "res06": build_res06,
    "com01": build_com01, "com02": build_com02, "com03": build_com03, "com04": build_com04,
    "com05": build_com05, "com06": build_com06,
    "deco01": build_deco01, "deco02": build_deco02, "deco03": build_deco03, "deco04": build_deco04,
    "farm01": lambda: build_farm("harvest"),
}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    keys = sys.argv[1:] or list(BUILDERS.keys())
    for k in keys:
        if k not in BUILDERS:
            print("skip", k); continue
        g = BUILDERS[k]()
        g.render(str(OUT / k))
        print("rendered", k)
    # farm variants
    if not sys.argv[1:]:
        for k, st in [("farm_p2", "plantable"), ("farm_p3", "growing")]:
            build_farm(st).render(str(OUT / k))
            print("rendered", k)


if __name__ == "__main__":
    main()
