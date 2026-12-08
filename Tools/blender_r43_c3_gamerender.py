# -*- coding: utf-8 -*-
"""R43 P3: render a projected building blend at the game 2:1 camera (640x752, 500 px/world)."""
from __future__ import annotations

import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
SIDE = {"bungalow": 4.05, "hut": 4.25, "shop": 4.15, "tower": 3.9}
W, H, PPU = 640, 752, 500.0


def project(cam, p):
    q = cam.matrix_world.inverted() @ p
    return W * 0.5 + q.x * PPU, H * 0.5 - q.y * PPU


def evaluated_vertices():
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        eo = o.evaluated_get(dg)
        me = eo.to_mesh()
        for v in me.vertices:
            pts.append(eo.matrix_world @ v.co)
        eo.to_mesh_clear()
    return pts


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    name, blend, out_path = args
    assert name in SIDE
    bpy.ops.wm.open_mainfile(filepath=blend)
    s = bpy.context.scene
    scale = 0.8 / SIDE[name]
    for o in s.objects:
        if o.parent is None and o.type != "CAMERA":
            o.location = o.location * scale
            o.scale = o.scale * scale
    for l in [o for o in s.objects if o.type == "LIGHT"]:
        l.hide_render = True
    cam = s.camera
    cam.scale = (1, 1, 1)
    cam.rotation_euler = (math.radians(60), 0, math.radians(45))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = H / PPU
    cam.data.clip_start = 0.1
    cam.data.clip_end = 20
    rot = cam.rotation_euler.to_matrix()
    axes = {"fwd": rot @ Vector((0, 0, -1)), "right": rot @ Vector((1, 0, 0)), "up": rot @ Vector((0, 1, 0))}
    cam.location = Vector((0, 0, 0.55)) - axes["fwd"] * 4.0
    corner = Vector((0.4, -0.4, 0.0))
    for _ in range(8):
        bpy.context.view_layer.update()
        pts = evaluated_vertices()
        max_y = max(project(cam, p)[1] for p in pts)
        cx = project(cam, corner)[0]
        dx = W * 0.5 - cx
        dy = (H - 1) - max_y
        if abs(dx) < 0.5 and abs(dy) < 0.5:
            break
        cam.location = cam.location - axes["right"] * (dx / PPU) + axes["up"] * (dy / PPU)
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 32
    s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = W, H
    s.render.resolution_percentage = 100
    s.render.film_transparent = True
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.view_settings.exposure = 0
    s.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    print("GAME RENDER", name, out_path)


if __name__ == "__main__":
    main()
