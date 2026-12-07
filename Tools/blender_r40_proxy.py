# -*- coding: utf-8 -*-
"""R40 Blender 三渲二实验：平房真实 3D 平面 + 原画逐面 UV 投影、正交 2:1 相机。

用法：blender.exe -b --python Tools/blender_r40_proxy.py
输出：ArtSource/R40Blender/r01_proxy_flat.png / r01_proxy_solid.png（640x752，锚点居底）
"""
import json
import math
import os
import sys

import bpy
import bmesh
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource", "R40Blender")
PLAN = os.path.join(ROOT, "ArtSource", "R38Plane", "r01_plan_v2.json")
TEX = os.path.join(ROOT, "Assets", "Sprites", "Resident_01_final.png")
W, H = 640, 752
os.makedirs(OUT, exist_ok=True)

plan = json.load(open(PLAN, encoding="utf-8"))
verts = {v["name"]: Vector(v["world"]) for v in plan["vertices"]}
img = bpy.data.images.load(TEX)
tw, th = img.size

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 1
scene.render.resolution_x = W
scene.render.resolution_y = H
scene.render.film_transparent = True
scene.view_settings.view_transform = "Standard"
scene.world = bpy.data.worlds.new("w")
img = bpy.data.images.load(TEX)

for p in plan["planes"]:
    names = p["vertex_names"]
    me = bpy.data.meshes.new(p["name"])
    me.from_pydata([tuple(verts[n]) for n in names], [], [tuple(range(len(names)))])
    me.update()
    uv = me.uv_layers.new(name="UVMap")
    for i, (x, y) in enumerate(p["src_corners"]):
        uv.data[i].uv = (x / tw, 1.0 - y / th)
    ob = bpy.data.objects.new(p["name"], me)
    scene.collection.objects.link(ob)
    mat = bpy.data.materials.new(p["name"] + "_mat")
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    em = nt.nodes.new("ShaderNodeEmission")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    nt.links.new(tex.outputs["Alpha"], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], outn.inputs["Surface"])
    ob.data.materials.append(mat)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = H / 500.0
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
cam.rotation_euler = (math.radians(60), 0, math.radians(45))
scene.camera = cam
fwd = cam.rotation_euler.to_matrix() @ Vector((0, 0, -1))
right = cam.rotation_euler.to_matrix() @ Vector((1, 0, 0))
up = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))
cam.location = Vector((0, 0, 0.7)) - fwd * 4.0

# 每个面片法线朝向相机，否则背面在 3D 渲染里会采错 UV / 不显示
for ob in scene.objects:
    if ob.type != "MESH":
        continue
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    for f in bm.faces:
        if f.normal.dot(cam.location - f.calc_center_median()) < 0:
            bmesh.ops.reverse_faces(bm, faces=[f])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


def align(path):
    for _ in range(6):
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(path)
        w2, h2 = im.size
        px = im.pixels[:]
        bottom = -1
        for r in range(h2):
            if any(px[(r * w2 + x) * 4 + 3] > 0.5 for x in range(w2)):
                bottom = r
                break
        if bottom < 0:
            print("EMPTY")
            sys.exit(1)
        xs = [x for x in range(w2) if px[(bottom * w2 + x) * 4 + 3] > 0.5]
        cx = (min(xs) + max(xs)) / 2.0
        bpy.data.images.remove(im)
        dx = 320.0 - cx
        dy = 751.0 - (h2 - 1 - bottom)
        if abs(dx) <= 1 and abs(dy) <= 1:
            return
        cam.location = cam.location + right * (-dx / 500.0) + up * (dy / 500.0)


align(os.path.join(OUT, "_align.png"))
scene.render.filepath = os.path.join(OUT, "r01_proxy_flat.png")
bpy.ops.render.render(write_still=True)
print("FLAT DONE", scene.render.filepath)

# 带厚度：墙/屋面 solid 化，验证 3D 构件
for ob in scene.objects:
    if ob.type == "MESH":
        mod = ob.modifiers.new("solid", "SOLIDIFY")
        mod.thickness = 0.03
        mod.offset = 1.0
align(os.path.join(OUT, "_align.png"))
scene.render.filepath = os.path.join(OUT, "r01_proxy_solid.png")
bpy.ops.render.render(write_still=True)
print("SOLID DONE", scene.render.filepath)
