# -*- coding: utf-8 -*-
"""Render GPT open-structure selected models at the game 2:1 camera and 4x4 footprint scale.

Usage: blender.exe -b --python Tools/blender_r40_game_render.py -- hut|shop
Output: ArtSource/R40Blender/game/<name>_game_day.png / <name>_game_night.png (640x752)
"""
import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
SRC = os.path.join(ROOT, "ArtSource", "R40Blender", "gpt_source", "open_structure_pilot",
                   "11days_open_projection")
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "game")
W, H = 1200, 1024
PPU = 500.0
# ground square side (world) of the source model -> game 4x4 footprint 0.8 world
SIDE = {"hut": 4.25, "shop": 4.15}

name = sys.argv[-1]
assert name in SIDE, name
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, name + "_selected.blend"))
s = bpy.context.scene

scale = 0.8 / SIDE[name]
for o in s.objects:
    if o.type == "MESH":
        o.location = o.location * scale
        o.scale = o.scale * scale

# game view: RotX 60 / RotZ 45 == 30 deg elevation from (+X,-Y), same as the pilot camera
cam = s.camera
cam.rotation_euler = (math.radians(60), 0, math.radians(45))
cam.data.type = "ORTHO"
cam.data.ortho_scale = H / PPU
fwd = cam.rotation_euler.to_matrix() @ Vector((0, 0, -1))
right = cam.rotation_euler.to_matrix() @ Vector((1, 0, 0))
up = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))
cam.location = Vector((0, 0, 0.5)) - fwd * 4.0

s.render.resolution_x = W
s.render.resolution_y = H
s.render.film_transparent = True
s.render.image_settings.color_mode = "RGBA"
s.view_settings.view_transform = "Standard"
s.cycles.samples = 32
s.cycles.use_denoising = False


def groups():
    out = []
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        for t in m.node_tree.nodes:
            if t.bl_idname == "ShaderNodeGroup" and hasattr(t, "inputs") and "Night" in t.inputs:
                out.append(t)
    return out


def align():
    for _ in range(6):
        p = os.path.join(OUT, "_align.png")
        s.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        w2, h2 = im.size
        px = im.pixels[:]
        bottom = -1
        for r in range(h2):
            if any(px[(r * w2 + x) * 4 + 3] > 0.5 for x in range(w2)):
                bottom = r
                break
        xs = [x for x in range(w2) if px[(bottom * w2 + x) * 4 + 3] > 0.5]
        cx = (min(xs) + max(xs)) / 2.0
        bpy.data.images.remove(im)
        dx = (W / 2.0) - cx
        dy = (H - 1) - (h2 - 1 - bottom)
        if abs(dx) <= 1 and abs(dy) <= 1:
            return
        cam.location = cam.location + right * (-dx / PPU) + up * (dy / PPU)


for g in groups():
    g.inputs["Night"].default_value = 0
align()
s.render.filepath = os.path.join(OUT, name + "_game_day.png")
bpy.ops.render.render(write_still=True)

for g in groups():
    g.inputs["Night"].default_value = 1
s.render.filepath = os.path.join(OUT, name + "_game_night.png")
bpy.ops.render.render(write_still=True)
print("GAME RENDER DONE", name, "scale", scale)
