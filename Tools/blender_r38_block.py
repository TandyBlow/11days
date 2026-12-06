# -*- coding: utf-8 -*-
"""方向 B：用顶点共享平面渲染平涂结构块（供 AI 水彩化处理）。

用法：blender.exe -b --python Tools/blender_r38_block.py
输出：ArtSource/R38Blender/<plan stem>_block.png（640x752 RGBA，锚点居底）
"""
import json
import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource", "R38Blender")
PLAN = os.path.join(ROOT, "ArtSource", "R38Plane", "r01_plan_v2.json")
STEM = os.path.splitext(os.path.basename(PLAN))[0].replace("_plan_v2", "")
os.makedirs(OUT, exist_ok=True)

COLORS = {
    "left_wall": (0.80, 0.70, 0.55), "right_wall": (0.62, 0.52, 0.42),
    "roof": (0.45, 0.52, 0.62), "chimney": (0.55, 0.38, 0.30),
    "steps": (0.70, 0.65, 0.58), "default": (0.7, 0.7, 0.7),
}

plan = json.load(open(PLAN, encoding="utf-8"))
verts = {v["name"]: Vector(v["world"]) for v in plan["vertices"]}

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
root = bpy.data.objects.new("root", None)
scene.collection.objects.link(root)

for p in plan["planes"]:
    names = p["vertex_names"]
    me = bpy.data.meshes.new(p["name"])
    me.from_pydata([tuple(verts[n]) for n in names], [], [tuple(range(len(names)))])
    me.update()
    ob = bpy.data.objects.new(p["name"], me)
    scene.collection.objects.link(ob)
    mat = bpy.data.materials.new(p["name"] + "_mat")
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    key = next((k for k in COLORS if k in p["name"]), "default")
    em.inputs["Color"].default_value = (*COLORS[key], 1.0)
    nt.links.new(em.outputs["Emission"], outn.inputs["Surface"])
    ob.data.materials.append(mat)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = 752.0 / 500.0
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
cam.rotation_euler = (math.radians(60), 0, math.radians(45))
scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.samples = 1
scene.render.resolution_x = 640
scene.render.resolution_y = 752
scene.render.film_transparent = True
scene.world = bpy.data.worlds.new("w")

fwd = cam.rotation_euler.to_matrix() @ Vector((0, 0, -1))
right = cam.rotation_euler.to_matrix() @ Vector((1, 0, 0))
up = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))
cam.location = Vector((0, 0, 0.7)) - fwd * 4.0

for it in range(5):
    scene.render.filepath = os.path.join(OUT, "_align_block.png")
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(os.path.join(OUT, "_align_block.png"))
    w2, h2 = img.size
    px = img.pixels[:]
    bottom_row = -1
    for r in range(h2):
        if any(px[(r * w2 + x) * 4 + 3] > 0.5 for x in range(w2)):
            bottom_row = r
            break
    if bottom_row < 0:
        print("EMPTY")
        sys.exit(1)
    xs = [x for x in range(w2) if px[(bottom_row * w2 + x) * 4 + 3] > 0.5]
    cx = (min(xs) + max(xs)) / 2.0
    bpy.data.images.remove(img)
    dx_px = 320.0 - cx
    dy_px = 751.0 - (h2 - 1 - bottom_row)
    if abs(dx_px) <= 1 and abs(dy_px) <= 1:
        break
    cam.location = cam.location + right * (-dx_px / 500.0) + up * (dy_px / 500.0)

scene.render.filepath = os.path.join(OUT, STEM + "_block.png")
bpy.ops.render.render(write_still=True)
print("BLOCK DONE", scene.render.filepath, {"dx": dx_px, "dy": dy_px})
