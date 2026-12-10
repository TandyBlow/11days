# -*- coding: utf-8 -*-
"""R2.1：MoGe 可见表面灰模渲染（统一材质 + 方向光，四个角度）。"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
mesh_path, meta_path, out_dir = argv
os.makedirs(out_dir, exist_ok=True)

with open(meta_path, encoding="utf-8") as f:
    meta = json.load(f)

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
sun_data.energy = 2.2
sun = bpy.data.objects.new("sun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), 0.0, math.radians(35))

bpy.ops.wm.ply_import(filepath=mesh_path)
ob = [o for o in bpy.context.selected_objects if o.type == "MESH"][0]
mat = bpy.data.materials.new("clay")
mat.use_nodes = True
bsdf = mat.node_tree.nodes.get("Principled BSDF")
bsdf.inputs["Base Color"].default_value = (0.62, 0.61, 0.59, 1.0)
bsdf.inputs["Roughness"].default_value = 0.95
ob.data.materials.clear()
ob.data.materials.append(mat)
bpy.context.view_layer.objects.active = ob

bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
span = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z)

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
    cam.rotation_euler = Matrix((right, up2, d)).transposed().to_euler()
    cam.location = Vector(loc)


def set_ortho(loc, target, up, scale, dist):
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = scale
    d = (Vector(loc) - Vector(target)).normalized()
    right = Vector(up).cross(d).normalized()
    up2 = d.cross(right).normalized()
    cam.rotation_euler = Matrix((right, up2, d)).transposed().to_euler()
    cam.location = Vector(loc)
    cam_data.clip_start = max(dist * 0.01, 1e-4)
    cam_data.clip_end = dist * 10


def render(name, res):
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = os.path.join(out_dir, name)
    bpy.ops.render.render(write_still=True)
    print("rendered", scene.render.filepath, flush=True)


fov_x = meta["fov"]["fov_x"]
focal = 36.0 / (2.0 * math.tan(math.radians(fov_x) / 2.0))
cam_data.clip_start = span * 0.01
cam_data.clip_end = span * 20
set_perspective((0, 0, 0), (0, 0, -1), (0, 1, 0), focal)
render("clay_concept.png", (1348, 1167))

top = meta["views_gl"]["top"]
set_ortho(top["location"], top["target"], top["up"], top["ortho_scale"], span)
render("clay_top.png", (1348, 900))

side = meta["views_gl"]["side"]
set_ortho(side["location"], side["target"], side["up"], side["ortho_scale"], span)
render("clay_side.png", (1348, 900))

e1 = Vector(meta["frame_gl"]["e1"])
e2 = Vector(meta["frame_gl"]["e2"])
ng = Vector(meta["frame_gl"]["n"])
c = Vector(top["target"])
loc = c + (e1 * 0.6 + e2 * 0.5).normalized() * span * 1.6 + ng * span * 0.8
set_ortho(tuple(loc), tuple(c), tuple(ng), span * 1.15, span)
render("clay_three_quarter.png", (1348, 900))
print("done", flush=True)
