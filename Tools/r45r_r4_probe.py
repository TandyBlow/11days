# -*- coding: utf-8 -*-
"""西壁重建前的地形剖面探针：输出若干 Y 上沿 X 的高度。"""
import json
import math
import os

import bpy
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WB = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_whitebox.blend")
R2 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R2", "r2_meta.json")
with open(R2, encoding="utf-8") as f:
    M = json.load(f)
E1 = Vector(M["frame_gl"]["e1"])
E2 = Vector(M["frame_gl"]["e2"])
NG = Vector(M["frame_gl"]["n"])
D = float(M["plane_camera_coords"]["d"])

bpy.ops.wm.open_mainfile(filepath=WB)
ob = bpy.data.objects["r4_whitebox"]
inv = ob.matrix_world.inverted()
dobj = (inv.to_3x3() @ (-NG)).normalized()


def h_at(x, y):
    o = inv @ (E1 * x + E2 * y + NG * (60.0 - D))
    hit, loc, nor, idx = ob.ray_cast(o, dobj)
    if not hit:
        return None
    return (ob.matrix_world @ loc).dot(NG) + D


xs = [round(-30 + 0.5 * i, 1) for i in range(25)]
ys = [86, 88, 90, 92, 94, 96, 98, 100, 102, 104, 106, 108]
print("X: " + " ".join("%5.1f" % x for x in xs), flush=True)
for y in ys:
    row = []
    for x in xs:
        h = h_at(x, y)
        row.append("  .  " if h is None else "%5.2f" % h)
    print("Y=%d " % y + " ".join(row), flush=True)
