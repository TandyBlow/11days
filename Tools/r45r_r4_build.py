# -*- coding: utf-8 -*-
"""R4 整岛白模：高度场网格 + 底部裙边 + 岸礁块，四视角渲染。"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
grid_npz, faces_json, meta_path, out_dir, blend_path = argv
os.makedirs(out_dir, exist_ok=True)

g = np.load(grid_npz)
x0, y0, step = float(g["x0"]), float(g["y0"]), float(g["step"])
TG = g["tg"]
VA = g["va"].astype(bool)
with open(faces_json, encoding="utf-8") as f:
    FACES = json.load(f)
with open(meta_path, encoding="utf-8") as f:
    META = json.load(f)
E1 = Vector(META["frame_gl"]["e1"])
E2 = Vector(META["frame_gl"]["e2"])
NG = Vector(META["frame_gl"]["n"])
D = float(META["plane_camera_coords"]["d"])
FOV = META["fov"]["fov_x"]
ZBASE = -0.6

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
try:
    scene.render.engine = "BLENDER_EEVEE_NEXT"
except Exception:
    scene.render.engine = "BLENDER_EEVEE"
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.90, 0.91, 0.93, 1.0)
bg.inputs[1].default_value = 0.35
sun_data = bpy.data.lights.new("sun", "SUN")
sun_data.energy = 2.6
sun = bpy.data.objects.new("sun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(-50), math.radians(-30), 0.0)
fill_data = bpy.data.lights.new("fill", "SUN")
fill_data.energy = 0.9
fill = bpy.data.objects.new("fill", fill_data)
scene.collection.objects.link(fill)
fill.rotation_euler = (math.radians(50), 0.0, math.radians(35))
mat = bpy.data.materials.new("clay")
mat.use_nodes = True
bsdf = mat.node_tree.nodes.get("Principled BSDF")
bsdf.inputs["Base Color"].default_value = (0.62, 0.61, 0.59, 1.0)
bsdf.inputs["Roughness"].default_value = 0.95


def world_pos(X, Y, Z):
    return E1 * X + E2 * Y + NG * (Z - D)


def add_mesh(name, verts, faces):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob


ny, nx = TG.shape
idx = -np.ones((ny, nx), np.int64)
verts = []
vxy = []
k = 0
for r in range(ny):
    for c in range(nx):
        if VA[r, c]:
            X = x0 + (c + 0.5) * step
            Y = y0 + (r + 0.5) * step
            verts.append(tuple(world_pos(X, Y, float(TG[r, c]))))
            vxy.append((X, Y))
            idx[r, c] = k
            k += 1
faces = []
for r in range(ny - 1):
    for c in range(nx - 1):
        q = (idx[r, c], idx[r, c + 1], idx[r + 1, c + 1], idx[r + 1, c])
        if min(q) >= 0:
            faces.append(q)

# 边界裙边：仅被一个面使用的边，向下延伸到绝对高度 ZBASE
edge_use = {}
for f in faces:
    for i in range(4):
        a, b = f[i], f[(i + 1) % 4]
        key = (min(a, b), max(a, b))
        edge_use[key] = edge_use.get(key, 0) + 1
base_idx = {}
for (a, b), cnt in edge_use.items():
    if cnt != 1:
        continue
    pair = []
    for v in (a, b):
        if v not in base_idx:
            X, Y = vxy[v]
            base_idx[v] = len(verts)
            verts.append(tuple(world_pos(X, Y, ZBASE)))
        pair.append(base_idx[v])
    faces.append((a, b, pair[1], pair[0]))

for fc in FACES:
    if not fc["id"].startswith("shore_rock"):
        continue
    hull = fc["hull"]
    zb, zt = fc["z_bottom"], fc["z_top"]
    n = len(hull)
    off = len(verts)
    verts += [tuple(world_pos(x, y, zb)) for x, y in hull]
    verts += [tuple(world_pos(x, y, zt)) for x, y in hull]
    for i in range(n):
        j = (i + 1) % n
        faces.append((off + i, off + j, off + n + j, off + n + i))
    faces.append(tuple(range(off + n, off + 2 * n)))

add_mesh("r4_whitebox", verts, faces)

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam


def set_perspective(loc, target, up, lens):
    cam_data.type = "PERSP"
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.sensor_width = 36.0
    cam_data.lens = lens
    dv = (Vector(loc) - Vector(target)).normalized()
    right = Vector(up).cross(dv).normalized()
    up2 = dv.cross(right).normalized()
    cam.rotation_euler = Matrix((right, up2, dv)).transposed().to_euler()
    cam.location = Vector(loc)


def set_ortho(loc, target, up, scale, dist):
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = scale
    dv = (Vector(loc) - Vector(target)).normalized()
    right = Vector(up).cross(dv).normalized()
    up2 = dv.cross(right).normalized()
    cam.rotation_euler = Matrix((right, up2, dv)).transposed().to_euler()
    cam.location = Vector(loc)
    cam_data.clip_start = max(dist * 0.01, 1e-4)
    cam_data.clip_end = dist * 10


span = 62.0
cam_data.clip_start = span * 0.01
cam_data.clip_end = span * 20
focal = 36.0 / (2.0 * math.tan(math.radians(FOV) / 2.0))
top = META["views_gl"]["top"]
c = Vector(top["target"])
VIEW_UP = Vector((0.0, 1.0, 0.0))
views = {
    "concept": ("persp", (0, 0, 0), (0, 0, -1), (0, 1, 0), focal, (1348, 1167)),
    "top": ("ortho", tuple(c + VIEW_UP * span * 2), tuple(c), (0, 0, -1), span * 1.15, (1348, 1167)),
    "side": ("ortho", tuple(c + Vector((span * 2, 0, 0))), tuple(c), tuple(VIEW_UP), span * 1.15, (1348, 900)),
    "back": ("ortho", tuple(c - Vector((0, 0, span * 2))), tuple(c), tuple(VIEW_UP), span * 1.15, (1348, 900)),
    "plan": ("ortho", tuple(c + NG * span * 2), tuple(c), tuple(-E2), span * 1.15, (1348, 1167)),
}
for name, (kind, loc, target, up, param, res) in views.items():
    if kind == "persp":
        set_perspective(loc, target, up, param)
    else:
        set_ortho(loc, target, up, param, span)
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = os.path.join(out_dir, "whitebox_%s.png" % name)
    bpy.ops.render.render(write_still=True)
    print("rendered", scene.render.filepath, flush=True)

bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("saved", blend_path)
