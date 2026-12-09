# -*- coding: utf-8 -*-
"""R1：Blender headless 渲染三组体块假设（概念机位/俯视/侧视，无贴图）。"""
import json
import os
import sys

import bmesh
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
spec_path, out_dir, blend_dir, tag = argv
os.makedirs(out_dir, exist_ok=True)
os.makedirs(blend_dir, exist_ok=True)

with open(spec_path, encoding="utf-8") as f:
    spec = json.load(f)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "FLAT"
scene.display.shading.color_type = "OBJECT"
scene.display.shading.show_cavity = True
scene.display.shading.show_shadows = False
scene.display.shading.show_specular_highlight = False
scene.display.shading.background_type = "VIEWPORT"
scene.display.shading.background_color = (0.94, 0.94, 0.96)
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False

mats = []


def add_prism(name, poly, z0, z1, shade):
    n = len(poly)
    verts = [(x, y, z0) for x, y in poly] + [(x, y, z1) for x, y in poly]
    faces = [list(range(n - 1, -1, -1)), list(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append([i, j, n + j, n + i])
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.color = (shade, shade, shade, 1.0)
    return ob


add_prism("ground", [(-20, -20), (40, -20), (40, 40), (-20, 40)], -0.06, -0.05, 0.62)

zmax = max(m["z1"] for m in spec["masses"]) or 1.0
for m in spec["masses"]:
    shade = 0.50 + 0.45 * (m["z1"] / zmax) if m["name"] != "slab_island" else 0.80
    add_prism(m["name"], [tuple(p) for p in m["poly"]], m["z0"], m["z1"], shade)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.clip_end = 500
cam = bpy.data.objects.new("cam", cam_data)
bpy.context.collection.objects.link(cam)
scene.camera = cam

for view in ("concept", "top", "side"):
    v = spec["views"][view]
    cam_data.ortho_scale = v["ortho_scale"]
    cam.location = Vector(v["location"])
    if v.get("top"):
        cam.rotation_euler = (0.0, 0.0, 0.0)
    else:
        d = Vector(v["target"]) - Vector(v["location"])
        cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x = v["res"][0]
    scene.render.resolution_y = v["res"][1]
    scene.render.filepath = os.path.join(out_dir, "%s_%s.png" % (tag, view))
    bpy.ops.render.render(write_still=True)
    print("rendered", scene.render.filepath)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(blend_dir, "%s.blend" % tag))
print("saved", tag)
