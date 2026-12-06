# -*- coding: utf-8 -*-
"""方向 C 实验：Blender UV Project 单视角纹理投射 + 烘焙 + 正交重渲染（对照 Python 逐平面单应）。

用法（headless）：
  D:/tools/blender-5.3.0-windows-x64/blender.exe -b --python Tools/blender_r38_uvproj.py
输入：ArtSource/R38Plane/r01_plan_v2.json（顶点共享平面）、Assets/Sprites/Resident_01_final.png
输出：ArtSource/R38Blender/uvproj_baked.png（烘焙贴图）、uvproj_render.png（重渲染）、uvproj_report.json
"""
import json
import math
import os

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource", "R38Blender")
PLAN = os.path.join(ROOT, "ArtSource", "R38Plane", "r01_plan_v2.json")
SPRITE = os.path.join(ROOT, "Assets", "Sprites", "Resident_01_final.png")
os.makedirs(OUT, exist_ok=True)

plan = json.load(open(PLAN, encoding="utf-8"))
verts = {v["name"]: Vector(v["world"]) for v in plan["vertices"]}

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# 1) 结构代理：每个平面一个面片（这是“结构模型”，不是简化盒子）
mesh = bpy.data.meshes.new("building")
bm_verts, faces = [], []
for p in plan["planes"]:
    names = p["vertex_names"]
    base = len(bm_verts)
    for n in names:
        bm_verts.append(tuple(verts[n]))
    faces.append(tuple(range(base, base + len(names))))
mesh.from_pydata(bm_verts, [], faces)
mesh.update()
ob = bpy.data.objects.new("building", mesh)
scene.collection.objects.link(ob)

img = bpy.data.images.load(SPRITE)
mat = bpy.data.materials.new("art")
mat.use_nodes = True
nt = mat.node_tree
for n in list(nt.nodes):
    nt.nodes.remove(n)
out_node = nt.nodes.new("ShaderNodeOutputMaterial")
emit = nt.nodes.new("ShaderNodeEmission")
tex = nt.nodes.new("ShaderNodeTexImage")
tex.image = img
nt.links.new(tex.outputs["Color"], emit.inputs["Color"])
nt.links.new(emit.outputs["Emission"], out_node.inputs["Surface"])
ob.data.materials.append(mat)

# 2) 投射相机：2:1 等距（RotX 60 / RotZ 45，ortho），覆盖整张原画
proj_data = bpy.data.cameras.new("projector")
proj_data.type = "ORTHO"
proj_data.ortho_scale = img.size[0] / 500.0
proj = bpy.data.objects.new("projector", proj_data)
scene.collection.objects.link(proj)
proj.rotation_euler = (math.radians(60), 0, math.radians(45))
center = Vector((0, 0, 0.7))
fwd = proj.rotation_euler.to_matrix() @ Vector((0, 0, -1))
proj.location = center - fwd * 4.0

mod = ob.modifiers.new("uvp", "UV_PROJECT")
mod.projector_count = 1
mod.projectors[0].object = proj
mod.uv_layer = "UVMap"
mod.aspect_x = 1.0
mod.aspect_y = img.size[1] / img.size[0]

bpy.context.view_layer.objects.active = ob
ob.select_set(True)
bpy.ops.object.modifier_apply(modifier=mod.name)

# 3) 第二 UV + Smart UV Project + 烘焙
ob.data.uv_layers.new(name="BAKE")
bpy.context.object.data.uv_layers.active = ob.data.uv_layers["BAKE"]
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
bpy.ops.object.mode_set(mode="OBJECT")

bake_img = bpy.data.images.new("baked", 1024, 1024, alpha=True)
tx = mat.node_tree.nodes.new("ShaderNodeTexImage")
tx.image = bake_img
mat.node_tree.nodes.active = tx
scene.render.engine = "CYCLES"
scene.cycles.samples = 1
scene.cycles.use_denoising = False
scene.render.bake.use_pass_direct = False
scene.render.bake.use_pass_indirect = False
scene.render.bake.use_pass_color = True
bpy.ops.object.bake(type="DIFFUSE")
bake_img.filepath_raw = os.path.join(OUT, "uvproj_baked.png")
bake_img.file_format = "PNG"
bake_img.save()

# 4) 重渲染：同一 2:1 正交机位，对齐到 640x752 画布（前地角在底边中点）
render_data = bpy.data.cameras.new("render")
render_data.type = "ORTHO"
render_data.ortho_scale = 752.0 / 500.0
cam = bpy.data.objects.new("render", render_data)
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
cam.location = center - fwd * 4.0
report = {}
for it in range(5):
    scene.render.filepath = os.path.join(OUT, "_align.png")
    bpy.ops.render.render(write_still=True)
    img2 = bpy.data.images.load(os.path.join(OUT, "_align.png"))
    w2, h2 = img2.size
    px = img2.pixels[:]
    # Blender 像素第 0 行在底部；最低内容行 = 自底向上第一行有 alpha 的行
    bottom_row = -1
    for r in range(h2):
        if any(px[(r * w2 + x) * 4 + 3] > 0.5 for x in range(w2)):
            bottom_row = r
            break
    if bottom_row < 0:
        bpy.data.images.remove(img2)
        report["error"] = "empty render"
        break
    xs = [x for x in range(w2) if px[(bottom_row * w2 + x) * 4 + 3] > 0.5]
    cx = (min(xs) + max(xs)) / 2.0
    bpy.data.images.remove(img2)
    screen_low_y = h2 - 1 - bottom_row
    dx_px = 320.0 - cx
    dy_px = 751.0 - screen_low_y
    report["iter_%d" % it] = {"screen_low_y": screen_low_y, "cx": cx, "dx_px": dx_px, "dy_px": dy_px}
    if abs(dx_px) <= 1 and abs(dy_px) <= 1:
        break
    cam.location = cam.location + right * (-dx_px / 500.0) + up * (dy_px / 500.0)

scene.render.filepath = os.path.join(OUT, "uvproj_render.png")
bpy.ops.render.render(write_still=True)

with open(os.path.join(OUT, "uvproj_report.json"), "w", encoding="utf-8") as f:
    json.dump(report, f, ensure_ascii=False, indent=1)
print("DONE", report)
