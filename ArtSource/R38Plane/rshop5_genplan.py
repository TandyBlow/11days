# -*- coding: utf-8 -*-
"""Generate rshop5_plan.json for Shop_5 (pottery shop).

The drawn art is close to 2:1 iso on the base diamond (left edge exactly 0.5
slope, right edge drawn at 0.555), so the whole sprite is mapped as one
calibrated billboard (z=0.25, the z is a no-op in this projection) and only
the right ground rim is re-warped: its outer source edge (253,446)->(500,309)
is mapped onto the exact 2:1 line through the front vertex, i.e. the corner is
treated as if drawn at (500,322.5).

Calibration from the platform diamond:
  F(253,446), width 510 px, height 255 px ->
  u = x-y = (sx-253)/318.75 ; v = x+y = (sy-318.5)/159.375 ; z px scale 390.2
Assembled: 566 px wide base (scale 1.1092), front vertex at canvas bottom.
"""
import json
import os

SX0, SY0 = 253.0, 318.5
KX, KY, KZ = 318.75, 159.375, 390.2
SCENE_Z = 0.25
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "rshop5_plan.json")


def w(sx, sy, z=0.0):
    u = (sx - SX0) / KX
    v = (sy - SY0 + KZ * z) / KY
    return [round((u + v) / 2, 5), round((v - u) / 2, 5), round(z, 5)]


def vert(name, sx, sy, z=0.0):
    return {"name": name, "world": w(sx, sy, z)}


verts = [
    vert("ground_front", 253, 446, 0.0),
    # calibrated billboard corners (whole sprite)
    vert("sc_tl", 0, 0, SCENE_Z),
    vert("sc_tr", 512, 0, SCENE_Z),
    vert("sc_br", 512, 449, SCENE_Z),
    vert("sc_bl", 0, 449, SCENE_Z),
    # right rim strip: outer endpoint uses the virtual iso corner (500,322.5)
    vert("sr_out", 500, 322.5, 0.0),
    vert("sr_in", 485, 283, 0.0),
    vert("sf_in", 238, 420, 0.0),
]

planes = [
    {"name": "scene",
     "vertex_names": ["sc_tl", "sc_tr", "sc_br", "sc_bl"],
     "src_corners": [[0, 0], [512, 0], [512, 449], [0, 449]]},
    {"name": "ground_fr",
     "vertex_names": ["ground_front", "sr_out", "sr_in", "sf_in"],
     "src_corners": [[253, 446], [500, 309], [485, 283], [238, 420]]},
]

plan = {
    "vertices": verts,
    "planes": planes,
    "canvas": [640, 608],
    "ground_offset_y": 2,
    "residual_ref": "scene",
}

with open(OUT, "w", encoding="utf-8") as f:
    json.dump(plan, f, ensure_ascii=False, indent=1)
print("wrote", OUT)
