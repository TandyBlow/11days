# -*- coding: utf-8 -*-
"""R2：Blender 渲染 MoGe 可见表面网格（概念同机位 / 俯视 / 侧视，保留顶点原色）。"""
import json
import os
import sys

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
mesh_path, meta_path, out_dir, blend_path = argv
os.makedirs(out_dir, exist_ok=True)
os.makedirs(os.path.dirname(blend_path), exist_ok=True)

with open(meta_path, encoding="utf-8") as f:
    meta = json.load(f)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "VERTEX"
scene.display.shading.show_shadows = False
scene.display.shading.show_cavity = True
scene.display.shading.background_type = "VIEWPORT"
scene.display.shading.background_color = (0.95, 0.95, 0.97)
scene.view_settings.view_transform = "Standard"
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False

bpy.ops.wm.ply_import(filepath=mesh_path)
ob = [o for o in bpy.context.selected_objects if o.type == "MESH"][0]
me = ob.data
try:
    if me.color_attributes:
        me.color_attributes.active_color = me.color_attributes[0]
except Exception as e:
    print("color attr:", e)
bpy.context.view_layer.objects.active = ob

bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
center = (lo + hi) / 2
span = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z)
print("mesh bbox", tuple(lo), tuple(hi), flush=True)

fov_x = meta["fov"]["fov_x"]

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
bpy.context.collection.objects.link(cam)
scene.camera = cam


def set_perspective(loc, target, up, lens):
    cam_data.type = "PERSP"
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.sensor_width = 36.0
    cam_data.lens = lens
    d = (Vector(loc) - Vector(target)).normalized()
    right = Vector(up).cross(d).normalized()
    up2 = d.cross(right).normalized()
    rot = Matrix((right, up2, d)).transposed()
    cam.rotation_euler = rot.to_euler()
    cam.location = Vector(loc)


def set_ortho(loc, target, up, scale, dist):
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = scale
    d = (Vector(loc) - Vector(target)).normalized()
    right = Vector(up).cross(d).normalized()
    up2 = d.cross(right).normalized()
    rot = Matrix((right, up2, d)).transposed()
    cam.rotation_euler = rot.to_euler()
    cam.location = Vector(loc)
    cam_data.clip_start = max(dist * 0.01, 1e-4)
    cam_data.clip_end = dist * 10


def render(name, res):
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = os.path.join(out_dir, name)
    bpy.ops.render.render(write_still=True)
    print("rendered", scene.render.filepath, flush=True)


cam_data.clip_start = span * 0.01
cam_data.clip_end = span * 20
focal = 36.0 / (2.0 * __import__("math").tan(__import__("math").radians(fov_x) / 2.0))
set_perspective((0, 0, 0), (0, 0, -1), (0, 1, 0), focal)
render("mesh_concept.png", (1348, 1167))

top = meta["views_gl"]["top"]
set_ortho(top["location"], top["target"], top["up"], top["ortho_scale"], span)
render("mesh_top.png", (1348, 900))

side = meta["views_gl"]["side"]
set_ortho(side["location"], side["target"], side["up"], side["ortho_scale"], span)
render("mesh_side.png", (1348, 900))

bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("saved", blend_path)
