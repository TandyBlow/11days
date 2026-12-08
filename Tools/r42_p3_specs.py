# -*- coding: utf-8 -*-
"""R42 P3 solid structure specs. Coordinates: footprint centered on origin, z up."""

CREAM = (0.82, 0.77, 0.66)
CREAM2 = (0.74, 0.68, 0.58)
STONE = (0.67, 0.62, 0.51)
STONE_D = (0.52, 0.48, 0.39)
PAVE = (0.58, 0.55, 0.47)
SLATE = (0.34, 0.34, 0.36)
TILE = (0.64, 0.30, 0.17)
TILE_D = (0.48, 0.21, 0.11)
GREEN = (0.16, 0.36, 0.27)
GREEN2 = (0.22, 0.42, 0.31)
THATCH = (0.74, 0.60, 0.34)
THATCH_D = (0.58, 0.44, 0.22)
WOOD = (0.35, 0.23, 0.14)
WOOD_M = (0.52, 0.35, 0.20)
WOOD_L = (0.66, 0.50, 0.30)
GLASS = (0.16, 0.23, 0.24)
TRIM = (0.86, 0.81, 0.70)
YELLOW = (0.76, 0.62, 0.30)
RED = (0.55, 0.18, 0.12)
BLUE = (0.28, 0.40, 0.46)
SOIL = (0.34, 0.24, 0.15)
LEAF = (0.28, 0.44, 0.20)
LEAF2 = (0.36, 0.50, 0.24)
WATER = (0.32, 0.48, 0.46)
TERRA = (0.62, 0.33, 0.20)
WHITE = (0.90, 0.88, 0.82)


def B(n, x, y, z0, z1, sx, sy, c):
    return {"type": "box", "name": n, "x": x, "y": y, "z0": z0, "z1": z1,
            "sx": sx, "sy": sy, "color": c}


def P(n, face, x, y, z, w, h, c, off=0.006):
    return {"type": "panel", "name": n, "face": face, "x": x, "y": y,
            "z0": z, "w": w, "h": h, "color": c, "off": off}


def G(n, x, y, z0, h, sx, sy, axis, ov, c, gc=None):
    return {"type": "gable", "name": n, "x": x, "y": y, "z0": z0, "h": h,
            "sx": sx, "sy": sy, "axis": axis, "ov": ov, "color": c,
            "gable_color": gc or c}


def H(n, x, y, z0, h, sx, sy, ov, c, axis="x"):
    return {"type": "hip", "name": n, "x": x, "y": y, "z0": z0, "h": h,
            "sx": sx, "sy": sy, "ov": ov, "color": c, "axis": axis}


def C(n, x, y, z0, z1, r, c, seg=8):
    return {"type": "cyl", "name": n, "x": x, "y": y, "z0": z0, "z1": z1,
            "r": r, "color": c, "seg": seg}


def win(n, face, x, y, z, w, h, trim=TRIM, glass=GLASS):
    return [P(n + "_f", face, x, y, z - 0.008, w + 0.022, h + 0.022, trim, 0.004),
            P(n + "_g", face, x, y, z, w, h, glass, 0.006)]


def door(n, face, x, y, z, w, h, wood=WOOD, trim=TRIM):
    return [P(n + "_f", face, x, y, z - 0.01, w + 0.03, h + 0.03, trim, 0.004),
            P(n + "_d", face, x, y, z, w, h, wood, 0.006)]


def base(foot, c=PAVE):
    return [B("base", 0, 0, 0, 0.02, foot, foot, c)]


def steps(n, face, x, y, z, w, d, c=STONE):
    if face == "py":
        return [B(n, x, y + d / 2, z, z + 0.04, w, d, c)]
    if face == "ny":
        return [B(n, x, y - d / 2, z, z + 0.04, w, d, c)]
    if face == "px":
        return [B(n, x + d / 2, y, z, z + 0.04, d, w, c)]
    if face == "nx":
        return [B(n, x - d / 2, y, z, z + 0.04, d, w, c)]
    return []


def crate(n, x, y, z, s, c=WOOD_M):
    return B(n, x, y, z, z + s, s, s, c)


def barrel(n, x, y, z0, h, r, c=WOOD_M):
    return C(n, x, y, z0, z0 + h, r, c)


def pot(n, x, y, z0, h, r, c=TERRA):
    return C(n, x, y, z0, z0 + h, r, c)


def house_r03():
    p = base(0.8)
    p += [B("body", 0, 0, 0.02, 0.52, 0.62, 0.58, STONE),
          G("roof", 0, 0, 0.52, 0.30, 0.68, 0.64, "y", 0.035, SLATE, STONE),
          B("chimney", -0.13, 0.06, 0.58, 0.82, 0.09, 0.09, STONE_D)]
    p += door("door", "ny", -0.05, -0.29, 0.04, 0.12, 0.24)
    p += steps("step", "ny", -0.05, -0.29, 0.0, 0.16, 0.08)
    p += win("win_f", "ny", 0.17, -0.29, 0.26, 0.10, 0.10)
    p += win("win_r", "px", 0.31, 0.02, 0.26, 0.10, 0.10)
    p += [P("gable_window", "ny", 0.0, -0.29, 0.58, 0.06, 0.06, WOOD, 0.006),
          B("eave_l", -0.36, 0.0, 0.48, 0.52, 0.04, 0.7, SLATE),
          B("eave_r", 0.36, 0.0, 0.48, 0.52, 0.04, 0.7, SLATE)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def tower_r04():
    p = base(0.8)
    p += [B("plinth", 0, 0, 0, 0.12, 0.72, 0.72, STONE_D),
          B("body", 0, 0, 0.12, 1.10, 0.60, 0.60, STONE),
          B("cap", 0, 0, 1.10, 1.14, 0.68, 0.68, CREAM2)]
    for i, x in enumerate((-0.24, -0.08, 0.08, 0.24)):
        p.append(B("merlon_f%d" % i, x, -0.31, 1.14, 1.24, 0.08, 0.05, CREAM2))
    for i, y in enumerate((-0.24, -0.08, 0.08, 0.24)):
        p.append(B("merlon_r%d" % i, 0.31, y, 1.14, 1.24, 0.05, 0.08, CREAM2))
    p += door("door", "ny", 0.0, -0.31, 0.14, 0.14, 0.26, WOOD, STONE_D)
    p += steps("step", "ny", 0.0, -0.31, 0.0, 0.20, 0.09, STONE)
    p += win("win_u1", "ny", -0.12, -0.31, 0.72, 0.09, 0.18, CREAM, WOOD)
    p += win("win_u2", "ny", 0.12, -0.31, 0.72, 0.09, 0.18, CREAM, WOOD)
    p += win("win_r1", "px", 0.31, -0.06, 0.72, 0.09, 0.18, CREAM, WOOD)
    p += win("win_r2", "px", 0.31, 0.14, 0.72, 0.09, 0.18, CREAM, WOOD)
    p += win("win_l", "px", 0.31, 0.0, 0.36, 0.12, 0.20, CREAM, WOOD)
    p += [B("balcony", 0.30, -0.24, 0.46, 0.50, 0.22, 0.20, CREAM2)]
    for i in range(4):
        p.append(B("bal_post%d" % i, 0.22 + i * 0.055, -0.33, 0.50, 0.58, 0.018, 0.018, STONE_D))
    return {"footprint": 0.8, "kind": "building", "parts": p}


def courtyard_r05():
    p = base(0.8, PAVE)
    p += [B("ring_f", 0, 0.34, 0.0, 0.04, 0.8, 0.12, CREAM),
          B("ring_b", 0, -0.34, 0.0, 0.04, 0.8, 0.12, CREAM),
          B("ring_l", -0.34, 0, 0.0, 0.04, 0.12, 0.8, CREAM),
          B("ring_r", 0.34, 0, 0.0, 0.04, 0.12, 0.8, CREAM),
          B("court_floor", 0, 0, 0.0, 0.018, 0.56, 0.56, STONE_D),
          B("pond", 0.02, 0.0, 0.018, 0.028, 0.28, 0.30, WATER),
          B("wing_f", 0, -0.31, 0.04, 0.44, 0.8, 0.18, CREAM),
          B("wing_b", 0, 0.31, 0.04, 0.44, 0.8, 0.18, CREAM),
          B("wing_l", -0.31, 0, 0.04, 0.44, 0.18, 0.8, CREAM),
          B("wing_r", 0.31, 0, 0.04, 0.44, 0.18, 0.8, CREAM),
          H("roof_f", 0, -0.31, 0.44, 0.17, 0.86, 0.25, 0.03, TILE, "x"),
          H("roof_b", 0, 0.31, 0.44, 0.17, 0.86, 0.25, 0.03, TILE, "x"),
          H("roof_l", -0.31, 0, 0.44, 0.17, 0.25, 0.86, 0.03, TILE, "y"),
          H("roof_r", 0.31, 0, 0.44, 0.17, 0.25, 0.86, 0.03, TILE, "y")]
    p += door("door_f", "ny", 0.16, -0.40, 0.04, 0.10, 0.22, GREEN)
    p += win("win_f1", "ny", -0.06, -0.40, 0.16, 0.09, 0.12, TRIM, WOOD)
    p += win("win_f2", "ny", 0.30, -0.40, 0.16, 0.09, 0.12, TRIM, WOOD)
    p += door("door_r", "px", 0.40, -0.02, 0.04, 0.10, 0.22, GREEN)
    p += win("win_r1", "px", 0.40, 0.20, 0.16, 0.09, 0.12, TRIM, WOOD)
    p += win("win_r2", "px", 0.40, -0.20, 0.16, 0.09, 0.12, TRIM, WOOD)
    p += [B("court_planter", -0.14, 0.10, 0.018, 0.10, 0.10, 0.10, WOOD_M),
          C("court_pot", 0.12, -0.10, 0.018, 0.13, 0.05, TERRA),
          B("court_table", 0.05, 0.12, 0.018, 0.08, 0.10, 0.08, WOOD)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def mansion_r06():
    p = base(0.8)
    p += [B("body", 0, 0, 0.02, 0.95, 0.68, 0.62, CREAM2),
          B("corner", 0.30, 0.27, 0.02, 0.95, 0.08, 0.08, STONE),
          H("roof", 0, 0, 0.95, 0.28, 0.76, 0.70, 0.045, TILE, "x"),
          B("chimney", 0.10, -0.12, 1.0, 1.26, 0.10, 0.10, STONE_D),
          B("balcony", 0, -0.32, 0.50, 0.54, 0.52, 0.14, CREAM)]
    for i in range(5):
        p.append(B("bal_post%d" % i, -0.20 + i * 0.10, -0.38, 0.54, 0.62, 0.018, 0.018, STONE_D))
    p += door("door", "ny", 0.02, -0.31, 0.04, 0.13, 0.24, WOOD, TRIM)
    p += steps("step", "ny", 0.02, -0.31, 0.0, 0.20, 0.10, STONE)
    for i, x in enumerate((-0.22, -0.07, 0.08, 0.23)):
        p += win("win_y0_%d" % i, "ny", x, -0.31, 0.14, 0.08, 0.13)
    for i, x in enumerate((-0.20, 0.0, 0.20)):
        p += win("win_y1_%d" % i, "ny", x, -0.31, 0.58, 0.09, 0.15)
        p += win("win_y2_%d" % i, "ny", x, -0.31, 0.80, 0.08, 0.10)
    for i, y in enumerate((-0.20, 0.0, 0.20)):
        p += win("win_x0_%d" % i, "px", 0.34, y, 0.14, 0.08, 0.13)
        p += win("win_x1_%d" % i, "px", 0.34, y, 0.58, 0.09, 0.15)
    p += [B("porch", 0, -0.36, 0.60, 0.64, 0.30, 0.12, CREAM),
          B("porch_post_l", -0.13, -0.40, 0.02, 0.60, 0.025, 0.025, WOOD),
          B("porch_post_r", 0.13, -0.40, 0.02, 0.60, 0.025, 0.025, WOOD)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def shop1():
    p = base(0.8, PAVE)
    p += [B("body", 0, 0, 0.02, 0.44, 0.64, 0.60, YELLOW),
          B("lower", 0, 0.01, 0.02, 0.16, 0.66, 0.62, GREEN2),
          H("roof", 0, 0, 0.44, 0.26, 0.72, 0.68, 0.04, GREEN, "x"),
          B("ridge", 0, 0, 0.68, 0.71, 0.34, 0.06, GREEN2),
          B("awning", 0, -0.34, 0.32, 0.35, 0.48, 0.16, RED),
          B("sign", 0, -0.32, 0.36, 0.42, 0.30, 0.03, CREAM)]
    p += [B("counter", 0, -0.36, 0.02, 0.20, 0.34, 0.12, WOOD_M),
          crate("crate1", -0.28, -0.30, 0.02, 0.10),
          crate("crate2", 0.28, -0.30, 0.02, 0.10),
          crate("crate3", 0.28, -0.30, 0.12, 0.08, WOOD_L)]
    p += door("door", "ny", 0.02, -0.31, 0.04, 0.12, 0.22, WOOD, CREAM)
    p += win("shop_win", "ny", -0.18, -0.31, 0.10, 0.16, 0.14, CREAM, GLASS)
    p += win("side_win", "px", 0.32, 0.04, 0.18, 0.10, 0.12, CREAM, GLASS)
    p += [P("goods1", "ny", -0.25, -0.32, 0.24, 0.05, 0.05, TILE, 0.008),
          P("goods2", "ny", -0.18, -0.32, 0.24, 0.05, 0.05, LEAF, 0.008),
          P("goods3", "ny", 0.24, -0.32, 0.24, 0.06, 0.05, TILE_D, 0.008)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def shop2():
    p = base(0.8, PAVE)
    for i, (x, y) in enumerate(((-0.28, -0.24), (0.28, -0.24), (-0.28, 0.26), (0.28, 0.26))):
        p.append(B("post%d" % i, x, y, 0.02, 0.42, 0.05, 0.05, WOOD))
    p += [B("back", 0, 0.26, 0.02, 0.40, 0.56, 0.06, WOOD_L),
          B("counter", 0, -0.10, 0.02, 0.28, 0.50, 0.18, WOOD_M),
          G("roof", 0, 0, 0.42, 0.28, 0.68, 0.64, "x", 0.07, THATCH, THATCH),
          B("ridge", 0, 0, 0.70, 0.73, 0.62, 0.05, THATCH_D)]
    p += [barrel("barrel1", -0.30, -0.28, 0.02, 0.20, 0.06),
          barrel("barrel2", -0.20, -0.30, 0.02, 0.16, 0.05),
          crate("goods", 0.20, -0.04, 0.28, 0.09, WOOD_L)]
    p += win("side_win", "px", 0.31, -0.04, 0.14, 0.10, 0.12, WOOD, GLASS)
    return {"footprint": 0.8, "kind": "building", "parts": p}


def shop3():
    p = base(0.8, PAVE)
    p += [B("lower", 0, 0, 0.02, 0.38, 0.62, 0.56, STONE),
          B("upper", 0, 0, 0.38, 0.70, 0.66, 0.60, CREAM),
          G("roof", 0, 0, 0.70, 0.30, 0.74, 0.66, "y", 0.075, THATCH, THATCH_D),
          B("ridge", 0, 0, 0.98, 1.02, 0.66, 0.06, THATCH_D),
          B("beam1", 0, -0.28, 0.38, 0.41, 0.64, 0.03, WOOD),
          B("beam2", 0, -0.28, 0.66, 0.69, 0.64, 0.03, WOOD),
          B("porch", 0, -0.36, 0.36, 0.39, 0.52, 0.16, WOOD)]
    p += [B("porch_post_l", -0.22, -0.42, 0.02, 0.36, 0.025, 0.025, WOOD),
          B("porch_post_r", 0.22, -0.42, 0.02, 0.36, 0.025, 0.025, WOOD)]
    p += door("door", "ny", 0.02, -0.29, 0.04, 0.13, 0.24, WOOD, CREAM)
    p += win("upper_y1", "ny", -0.18, -0.31, 0.46, 0.09, 0.13)
    p += win("upper_y2", "ny", 0.18, -0.31, 0.46, 0.09, 0.13)
    p += win("upper_x", "px", 0.33, 0.0, 0.46, 0.10, 0.13)
    p += [barrel("barrel1", -0.31, -0.20, 0.02, 0.20, 0.06),
          barrel("barrel2", 0.31, -0.18, 0.02, 0.18, 0.055),
          barrel("barrel3", -0.31, -0.14, 0.02, 0.14, 0.05),
          crate("crate", 0.26, -0.06, 0.02, 0.09, WOOD_L)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def shop5():
    p = base(0.8, PAVE)
    p += [B("back", 0, 0.26, 0.02, 0.34, 0.48, 0.08, CREAM2),
          B("stone_low", 0, -0.10, 0.02, 0.10, 0.56, 0.20, STONE_D)]
    for i, (x, y) in enumerate(((-0.27, -0.22), (0.27, -0.22), (-0.27, 0.24), (0.27, 0.24))):
        p.append(B("post%d" % i, x, y, 0.02, 0.38, 0.05, 0.05, WOOD))
    p += [H("roof", 0, 0, 0.38, 0.22, 0.64, 0.58, 0.06, TILE, "x"),
          B("ridge", 0, 0, 0.60, 0.63, 0.46, 0.05, TILE_D)]
    p += [pot("pot1", -0.28, -0.12, 0.02, 0.18, 0.06),
          pot("pot2", -0.20, -0.20, 0.02, 0.13, 0.05),
          pot("pot3", 0.24, -0.16, 0.02, 0.20, 0.07),
          pot("pot4", 0.30, -0.02, 0.02, 0.12, 0.05),
          pot("pot5", 0.16, -0.22, 0.02, 0.10, 0.04),
          pot("pot6", -0.10, -0.24, 0.02, 0.15, 0.055)]
    p += [B("table", 0.02, -0.04, 0.02, 0.16, 0.24, 0.16, WOOD_M)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def shop6():
    p = base(0.8, PAVE)
    p += [B("lower", 0, 0, 0.02, 0.44, 0.60, 0.56, STONE),
          B("upper", 0, 0, 0.44, 0.86, 0.64, 0.60, CREAM),
          G("roof", 0, 0, 0.86, 0.30, 0.72, 0.66, "y", 0.075, THATCH, THATCH),
          B("ridge", 0, 0, 1.14, 1.18, 0.64, 0.06, THATCH_D),
          B("beam", 0, -0.30, 0.44, 0.47, 0.62, 0.03, WOOD),
          B("balcony", 0, -0.32, 0.44, 0.47, 0.50, 0.14, WOOD_M)]
    for i in range(5):
        p.append(B("bal_post%d" % i, -0.20 + i * 0.10, -0.38, 0.47, 0.56, 0.018, 0.018, WOOD))
    p += [B("awning", 0, -0.36, 0.34, 0.37, 0.48, 0.14, BLUE),
          B("awning_post_l", -0.22, -0.41, 0.02, 0.34, 0.025, 0.025, WOOD),
          B("awning_post_r", 0.22, -0.41, 0.02, 0.34, 0.025, 0.025, WOOD)]
    p += door("door", "ny", 0.02, -0.29, 0.04, 0.13, 0.24, WOOD, CREAM)
    p += win("lo_y", "ny", -0.18, -0.31, 0.12, 0.14, 0.14, WOOD, GLASS)
    p += win("up_y1", "ny", -0.18, -0.31, 0.56, 0.09, 0.13)
    p += win("up_y2", "ny", 0.18, -0.31, 0.56, 0.09, 0.13)
    p += win("up_x", "px", 0.33, 0.0, 0.56, 0.10, 0.13)
    p += [barrel("barrel1", -0.31, -0.16, 0.02, 0.18, 0.055),
          barrel("barrel2", 0.30, -0.10, 0.02, 0.14, 0.05),
          pot("plant", -0.28, -0.20, 0.02, 0.12, 0.05, LEAF)]
    return {"footprint": 0.8, "kind": "building", "parts": p}


def farm():
    p = [B("plot", 0, 0, 0, 0.03, 0.8, 0.8, SOIL)]
    p += [B("edge_f", 0, 0.39, 0, 0.06, 0.8, 0.035, WOOD_M),
          B("edge_b", 0, -0.39, 0, 0.06, 0.8, 0.035, WOOD_M),
          B("edge_l", -0.39, 0, 0, 0.06, 0.035, 0.8, WOOD_M),
          B("edge_r", 0.39, 0, 0, 0.06, 0.035, 0.8, WOOD_M)]
    for r in range(6):
        y = -0.30 + r * 0.12
        for i in range(5):
            x = -0.28 + i * 0.14
            p.append(C("sprout_%d_%d" % (r, i), x, y, 0.03, 0.10, 0.025, LEAF, 6))
    return {"footprint": 0.8, "kind": "ground", "parts": p}


def road():
    p = [B("road", 0, 0, 0, 0.01, 0.4, 0.4, PAVE)]
    p += [B("curb_f", 0, 0.19, 0, 0.035, 0.4, 0.02, STONE_D),
          B("curb_b", 0, -0.19, 0, 0.035, 0.4, 0.02, STONE_D),
          B("curb_l", -0.19, 0, 0, 0.035, 0.02, 0.4, STONE_D),
          B("curb_r", 0.19, 0, 0, 0.035, 0.02, 0.4, STONE_D)]
    for i in range(3):
        p.append(B("stone%d" % i, -0.10 + i * 0.10, 0.0, 0.01, 0.02, 0.06, 0.12, STONE))
    return {"footprint": 0.4, "kind": "ground", "parts": p}


def tree():
    p = [B("bed", 0, 0, 0, 0.02, 0.4, 0.4, SOIL),
         B("trunk", 0, 0, 0.02, 0.28, 0.05, 0.05, WOOD),
         C("leaf1", 0, 0, 0.20, 0.40, 0.16, LEAF, 8),
         C("leaf2", -0.06, 0.04, 0.30, 0.48, 0.12, LEAF2, 8),
         C("leaf3", 0.07, -0.03, 0.28, 0.46, 0.11, LEAF, 8)]
    return {"footprint": 0.4, "kind": "prop", "parts": p}


def fountain():
    p = [B("plinth", 0, 0, 0, 0.04, 1.6, 1.6, PAVE),
         C("basin", 0, 0, 0.04, 0.20, 0.55, STONE, 12),
         C("water", 0, 0, 0.18, 0.19, 0.48, WATER, 12),
         C("column", 0, 0, 0.20, 0.55, 0.10, STONE_D, 8),
         C("top", 0, 0, 0.52, 0.58, 0.28, STONE, 12),
         C("topwater", 0, 0, 0.56, 0.57, 0.23, WATER, 12)]
    return {"footprint": 1.6, "kind": "prop", "parts": p}


def heart():
    p = [B("plinth", 0, 0, 0, 0.05, 1.6, 1.6, PAVE),
         C("base", 0, 0, 0.05, 0.16, 0.55, STONE_D, 8),
         C("crystal", 0, 0, 0.16, 0.95, 0.30, WATER, 8),
         C("crystal2", 0, 0, 0.55, 1.15, 0.18, GREEN2, 8),
         C("tip", 0, 0, 1.15, 1.30, 0.08, WATER, 8)]
    for i, (x, y) in enumerate(((-0.5, -0.5), (0.5, -0.5), (-0.5, 0.5), (0.5, 0.5))):
        p.append(B("column%d" % i, x, y, 0.05, 0.80, 0.08, 0.08, STONE))
    return {"footprint": 1.6, "kind": "prop", "parts": p}


SPECS = {
    "Resident_03": house_r03(),
    "Resident_04": tower_r04(),
    "Resident_05": courtyard_r05(),
    "Resident_06": mansion_r06(),
    "Commercial_01": shop1(),
    "Commercial_02": shop2(),
    "Commercial_03": shop3(),
    "Commercial_05": shop5(),
    "Commercial_06": shop6(),
    "FarmLand_01": farm(),
    "Road_01": road(),
    "Decoration_01": tree(),
    "Decoration_02": fountain(),
    "Decoration_03": heart(),
}
