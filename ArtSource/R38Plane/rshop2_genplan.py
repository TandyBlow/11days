# -*- coding: utf-8 -*-
"""Generate rshop2_plan.json for Shop_2 (small thatched stall).

The drawn art is already consistent 2:1 iso (platform is a true 2:1 diamond,
490 px wide). Every vertex below is the world position implied by its source
point at a chosen height, so each plane's homography is the same global
scale/translate (490 -> 566 px base) and the shop's design is preserved.

Plane source quads tile the sprite: the roof quads are drawn with their outer
chords in the background, the base covers y>=150, and reciprocal edges are
shared vertex-for-vertex, so the assembler's 5 px residual cut halo always
falls on a neighbouring plane.

Calibration from the platform diamond:
  Lp(7,396) Fp(252,513) Rp(497,387) Bp(252,270) -> world (-.4,.4) (.4,.4) (.4,-.4) (-.4,-.4)
  sx = 252 + 306.2*(x-y) ; sy = 391.5 + 153.1*(x+y) - 374.8*z
"""
import json
import os

SX0, SY0, KX, KY, KZ = 252.0, 391.5, 306.2, 153.1, 374.8
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "rshop2_plan.json")


def w(sx, sy, z=0.0):
    u = (sx - SX0) / KX
    v = (sy - SY0 + KZ * z) / KY
    return [round((u + v) / 2, 5), round((v - u) / 2, 5), round(z, 5)]


def vert(name, sx, sy, z):
    return {"name": name, "world": w(sx, sy, z)}


verts = [
    # ground platform corners and rim strip inner points
    vert("ground_front", 252, 513, 0.0),
    vert("gl", 7, 396, 0.0),
    vert("gr", 497, 387, 0.0),
    vert("gfl_if", 262, 468, 0.0),
    vert("gfl_il", 20, 382, 0.0),
    vert("gfr_ir", 455, 372, 0.0),
    vert("gfr_if", 270, 466, 0.0),
    # roof: near eave corners, ridge ends, right hip outer point
    vert("wf", 258, 376, 0.50),
    vert("wl", 6, 178, 0.50),
    vert("wr", 498, 212, 0.50),
    vert("wb", 330, -8, 0.50),
    vert("rf", 35, 205, 0.80),
    vert("rb", 330, 15, 0.80),
    vert("p1", 500, 60, 0.55),
    # interior billboard corners
    vert("b0", 1, 150, 0.25),
    vert("b1", 511, 150, 0.25),
    vert("b2", 511, 516, 0.25),
    vert("b3", 1, 516, 0.25),
]

planes = [
    {"name": "interior_base",
     "vertex_names": ["b0", "b1", "b2", "b3"],
     "src_corners": [[1, 150], [511, 150], [511, 516], [1, 516]]},
    {"name": "ground_fl",
     "vertex_names": ["gl", "ground_front", "gfl_if", "gfl_il"],
     "src_corners": [[7, 396], [252, 513], [262, 468], [20, 382]]},
    {"name": "ground_fr",
     "vertex_names": ["ground_front", "gr", "gfr_ir", "gfr_if"],
     "src_corners": [[252, 513], [497, 387], [455, 372], [270, 466]]},
    {"name": "roof_fl",
     "vertex_names": ["wl", "wf", "rf"],
     "src_corners": [[6, 178], [258, 376], [35, 205]]},
    {"name": "roof_bl",
     "vertex_names": ["wl", "wb", "rb", "rf"],
     "src_corners": [[6, 178], [330, -8], [330, 15], [35, 205]]},
    {"name": "roof_br",
     "vertex_names": ["rb", "wr", "p1", "wb"],
     "src_corners": [[330, 15], [498, 212], [500, 60], [330, -8]]},
    {"name": "roof_fr",
     "vertex_names": ["wf", "wr", "rb", "rf"],
     "src_corners": [[258, 376], [498, 212], [330, 15], [35, 205]]},
]

plan = {
    "vertices": verts,
    "planes": planes,
    "canvas": [640, 608],
    "ground_offset_y": 2,
    "residual_ref": "ground_fl",
    "residual_top": True,
}

with open(OUT, "w", encoding="utf-8") as f:
    json.dump(plan, f, ensure_ascii=False, indent=1)
print("wrote", OUT)
