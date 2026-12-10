# -*- coding: utf-8 -*-
"""R4 小样：三种实现方式（高度场 / 岩体拼合 / 混合）的粗白模与对照渲染。"""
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
TA, TG, TF = g["ta"], g["tg"], g["tf"]
VA, VG = g["va"].astype(bool), g["vg"].astype(bool)
with open(faces_json, encoding="utf-8") as f:
    FACES = json.load(f)
with open(meta_path, encoding="utf-8") as f:
    META = json.load(f)
E1 = Vector(META["frame_gl"]["e1"])
E2 = Vector(META["frame_gl"]["e2"])
NG = Vector(META["frame_gl"]["n"])
D = float(META["plane_camera_coords"]["d"])
FOV = META["fov"]["fov_x"]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "SINGLE"
scene.display.shading.single_color = (0.72, 0.72, 0.72)
scene.display.shading.show_shadows = False
scene.display.shading.show_cavity = True
scene.display.shading.background_type = "VIEWPORT"
scene.display.shading.background_color = (0.92, 0.92, 0.94)
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False
scene.view_settings.view_transform = "Standard"

mat = bpy.data.materials.new("clay")
mat.use_nodes = True
bsdf = mat.node_tree.nodes.get("Principled BSDF")
bsdf.inputs["Base Color"].default_value = (0.62, 0.61, 0.59, 1.0)
bsdf.inputs["Roughness"].default_value = 0.95


def world_pos(X, Y, Z):
    return E1 * X + E2 * Y + NG * (Z - D)


def make_collection(name):
    col = bpy.data.collections.new(name)
    scene.collection.children.link(col)
    return col


def add_mesh(col, name, verts, faces):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    return ob


def build_grid(col, name, arr, valid):
    ny, nx = arr.shape
    idx = -np.ones((ny, nx), np.int64)
    verts = []
    k = 0
    for r in range(ny):
        for c in range(nx):
            if valid[r, c]:
                X = x0 + (c + 0.5) * step
                Y = y0 + (r + 0.5) * step
                verts.append(tuple(world_pos(X, Y, float(arr[r, c]))))
                idx[r, c] = k
                k += 1
    faces = []
    for r in range(ny - 1):
        for c in range(nx - 1):
            q = (idx[r, c], idx[r, c + 1], idx[r + 1, c + 1], idx[r + 1, c])
            if min(q) >= 0:
                faces.append(q)
    add_mesh(col, name, verts, faces)


def build_prism(col, name, face):
    hull = face["hull"]
    zb, zt = face["z_bottom"], face["z_top"]
    n = len(hull)
    verts = [tuple(world_pos(x, y, zb)) for x, y in hull]
    verts += [tuple(world_pos(x, y, zt)) for x, y in hull]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
    faces.append(tuple(range(n, 2 * n)))
    add_mesh(col, name, verts, faces)


colA = make_collection("variantA_heightfield")
build_grid(colA, "A_terrain", TG, VA)

colB = make_collection("variantB_masses")
build_grid(colB, "B_ground", TG, VA)
for fc in FACES:
    build_prism(colB, "B_" + fc["id"], fc)

colC = make_collection("variantC_hybrid")
build_grid(colC, "C_fit", TF, VA)
for fc in FACES:
    build_prism(colC, "C_" + fc["id"], fc)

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

views = {
    "concept": ("persp", (0, 0, 0), (0, 0, -1), (0, 1, 0), focal, (1348, 1167)),
    "top": ("ortho", META["views_gl"]["top"]["location"], META["views_gl"]["top"]["target"],
            META["views_gl"]["top"]["up"], META["views_gl"]["top"]["ortho_scale"], (1348, 900)),
}


def render(view, path):
    kind, loc, target, up, param, res = views[view]
    if kind == "persp":
        set_perspective(loc, target, up, param)
    else:
        set_ortho(loc, target, up, param, span)
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path, flush=True)


for col, tag in ((colA, "A"), (colB, "B"), (colC, "C")):
    for c in scene.collection.children:
        c.hide_render = c != col
    render("concept", os.path.join(out_dir, "sample_%s_concept.png" % tag))
    render("top", os.path.join(out_dir, "sample_%s_top.png" % tag))

bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("saved", blend_path)
