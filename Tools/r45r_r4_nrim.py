# -*- coding: utf-8 -*-
"""北侧高地 rim：原始白模上按 X 采样平台北缘。"""
import json
import os

import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WB = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_whitebox.blend")
with open(os.path.join(ROOT, "ArtSource", "R45Evidence", "R2", "r2_meta.json"), encoding="utf-8") as f:
    M = json.load(f)
E1 = np.array(M["frame_gl"]["e1"])
E2 = np.array(M["frame_gl"]["e2"])
NG = np.array(M["frame_gl"]["n"])
D = float(M["plane_camera_coords"]["d"])

bpy.ops.wm.open_mainfile(filepath=WB)
ob = bpy.data.objects["r4_whitebox"]
me = ob.data
co = np.empty(len(me.vertices) * 3)
me.vertices.foreach_get("co", co)
co = co.reshape(-1, 3)
W = co @ np.array(ob.matrix_world)[:3, :3].T + np.array(ob.matrix_world)[:3, 3]
x, y, z = W @ E1, W @ E2, W @ NG + D
for xb in np.arange(-14.0, 20.0, 2.0):
    m = (z > 10.5) & (x >= xb) & (x < xb + 2.0)
    if not m.any():
        print("X %4.0f : none" % xb, flush=True)
        continue
    print("X %4.0f : plateau maxY %.2f   zmax %.2f" % (xb, y[m].max(), z[m].max()), flush=True)
m = z > 2.5
print("all verts z>2.5 maxY:", round(float(y[m].max()), 2), flush=True)
