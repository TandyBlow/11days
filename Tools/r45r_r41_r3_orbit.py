# -*- coding: utf-8 -*-
"""本地旋转序列：两段岩壁各 12 视角 + 修改版岩石 12 视角（不进 git）。"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLEND = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_r3_walls.blend")
OUT = os.path.join(ROOT, "docs", "r3_orbit")
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.open_mainfile(filepath=BLEND)
scene = bpy.context.scene
cam = bpy.data.objects["cam"]
cam_data = cam.data
NG = Vector((0, 0, 1))

groups = {}
for ob in scene.objects:
    if ob.type != "MESH" or not ob.name.startswith(("west_upper", "north_wall")) and not ob.name.startswith("rock_07"):
        continue
    if ob.name.startswith("west_upper"):
        groups.setdefault("wall_west", []).append(ob)
    elif ob.name.startswith("north_wall"):
        groups.setdefault("wall_north", []).append(ob)
groups["rock07_mod"] = [ob for ob in scene.objects if ob.name == "rock_07"]

for tag, obs in groups.items():
    pts = np.array([tuple(o.matrix_world.translation) for o in obs])
    c = pts.mean(0)
    span = max(np.linalg.norm(p - c) for p in pts) * 2.0 + 4.0
    if tag == "rock07_mod":
        span = 3.0
    for k in range(12):
        a = math.radians(30.0 * k)
        e = math.radians(20.0)
        loc = (c[0] + 1.4 * span * math.cos(a) * math.cos(e),
               c[1] + 1.4 * span * math.sin(a) * math.cos(e),
               c[2] + 1.4 * span * math.sin(e))
        dv = (Vector(loc) - Vector(c)).normalized()
        right = NG.cross(dv).normalized()
        up2 = dv.cross(right).normalized()
        cam.rotation_euler = Matrix((right, up2, dv)).transposed().to_euler()
        cam.location = loc
        cam_data.type = "PERSP"
        cam_data.lens = 45.0
        scene.render.resolution_x = scene.render.resolution_y = 560
        scene.render.filepath = os.path.join(OUT, "%s_%02d.png" % (tag, k))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)
