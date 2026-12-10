# -*- coding: utf-8 -*-
"""切割后地形：按 Y 采样西缘 rim X，并验证北墙是否被切除。"""
import json
import math
import os

import bpy
import numpy as np
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLEND = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_r4_westwall.blend")
with open(os.path.join(ROOT, "ArtSource", "R45Evidence", "R2", "r2_meta.json"), encoding="utf-8") as f:
    M = json.load(f)
E1 = np.array(M["frame_gl"]["e1"])
E2 = np.array(M["frame_gl"]["e2"])
NG = np.array(M["frame_gl"]["n"])
D = float(M["plane_camera_coords"]["d"])

bpy.ops.wm.open_mainfile(filepath=BLEND)
ob = bpy.data.objects["r4_whitebox"]
me = ob.data
n = len(me.vertices)
co = np.empty(n * 3)
me.vertices.foreach_get("co", co)
co = co.reshape(-1, 3)
W = co @ np.array(ob.matrix_world)[:3, :3].T + np.array(ob.matrix_world)[:3, 3]
x = W @ E1
y = W @ E2
z = W @ NG + D
print("verts", n, flush=True)
sel = z > 2.5
print("north extent check: max Y among verts z>2.5 =", round(float(y[sel].max()), 1),
      " count y>108:", int(((y > 108) & sel).sum()), flush=True)
print("west rim per Y bucket:", flush=True)
for yb in np.arange(86.0, 108.0, 1.0):
    m = sel & (y >= yb) & (y < yb + 1.0) & (x < -10)
    if not m.any():
        print("Y %4.0f : none" % yb, flush=True)
        continue
    xs = np.sort(x[m])
    print("Y %4.0f : minX %6.2f  p5 %6.2f  p25 %6.2f  maxX %6.2f"
          % (yb, xs[0], np.percentile(xs, 5), np.percentile(xs, 25), xs[-1]), flush=True)
