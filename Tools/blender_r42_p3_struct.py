# -*- coding: utf-8 -*-
"""R42 P3: render an R38 plan as a structural block, silhouette and depth at the game camera.

Usage:
  blender.exe -b --python Tools/blender_r42_p3_struct.py -- <plan.json> <name> <out_dir>

Outputs block.png, sil.png, depth.png and camera.json.  The plan's plane names use the R38
colour vocabulary; unknown planes fall back to neutral grey.
"""
from __future__ import annotations

import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
W, H, PPU = 640, 752, 500.0
COLORS = {
    "left_wall": (0.80, 0.70, 0.55), "right_wall": (0.62, 0.52, 0.42),
    "roof": (0.45, 0.52, 0.62), "chimney": (0.55, 0.38, 0.30),
    "step": (0.70, 0.65, 0.58), "ground": (0.58, 0.56, 0.50),
    "wall": (0.78, 0.68, 0.52), "counter": (0.58, 0.42, 0.28),
    "awning": (0.28, 0.42, 0.58), "default": (0.62, 0.62, 0.62),
}


def color_for(name: str):
    n = name.lower()
    for key, c in COLORS.items():
        if key in n:
            return c
    return COLORS["default"]


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    plan_path, name, out = args[0], args[1], args[2]
    os.makedirs(out, exist_ok=True)
    plan = json.load(open(plan_path, encoding="utf-8"))
    verts = {v["name"]: Vector(v["world"]) for v in plan["vertices"]}

    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    parts = []
    for p in plan["planes"]:
        names = [n for n in p.get("vertex_names", []) if n in verts]
        if len(names) < 3:
            print("SKIP", p.get("name"), "missing vertices")
            continue
        me = bpy.data.meshes.new(p.get("name", "plane"))
        me.from_pydata([tuple(verts[n]) for n in names], [], [tuple(range(len(names)))])
        me.update()
        ob = bpy.data.objects.new(p.get("name", "plane"), me)
        s.collection.objects.link(ob)
        m = bpy.data.materials.new(p.get("name", "plane") + "_mat")
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        outn = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Color"].default_value = (*color_for(p.get("name", "")), 1.0)
        nt.links.new(em.outputs[0], outn.inputs["Surface"])
        ob.data.materials.append(m)
        parts.append(ob)

    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = H / PPU
    cam_data.clip_start = 0.1
    cam_data.clip_end = 20
    cam = bpy.data.objects.new("cam", cam_data)
    s.collection.objects.link(cam)
    cam.rotation_euler = (math.radians(60), 0, math.radians(45))
    s.camera = cam
    rot = cam.rotation_euler.to_matrix()
    fwd = rot @ Vector((0, 0, -1))
    right = rot @ Vector((1, 0, 0))
    up = rot @ Vector((0, 1, 0))
    cam.location = Vector((0, 0, 0.7)) - fwd * 4.0
    pts = [verts[n] for n in verts]

    def project(p):
        q = cam.matrix_world.inverted() @ p
        return W * 0.5 + q.x * PPU, H * 0.5 - q.y * PPU

    for _ in range(8):
        bpy.context.view_layer.update()
        xy = [project(p) for p in pts]
        cx = (min(x for x, y in xy) + max(x for x, y in xy)) * 0.5
        maxy = max(y for x, y in xy)
        dx = W * 0.5 - cx
        dy = (H - 1) - maxy
        if abs(dx) < 0.5 and abs(dy) < 0.5:
            break
        cam.location = cam.location - right * (dx / PPU) + up * (dy / PPU)

    bpy.context.view_layer.update()
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 1
    s.cycles.use_denoising = False
    s.render.film_transparent = True
    s.render.resolution_x, s.render.resolution_y = W, H
    s.render.resolution_percentage = 100
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    s.render.image_settings.color_depth = "8"
    s.render.image_settings.compression = 15
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.render.filepath = os.path.abspath(os.path.join(out, "block.png"))
    bpy.ops.render.render(write_still=True)

    white = bpy.data.materials.new("white")
    white.use_nodes = True
    nt = white.node_tree
    nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (1, 1, 1, 1)
    nt.links.new(em.outputs[0], outn.inputs["Surface"])
    for ob in parts:
        ob.data.materials.clear()
        ob.data.materials.append(white)
    s.render.filepath = os.path.abspath(os.path.join(out, "sil.png"))
    bpy.ops.render.render(write_still=True)

    depths = [-(cam.matrix_world.inverted() @ p).z for p in pts]
    near, far = min(depths) - 0.02, max(depths) + 0.02
    dm = bpy.data.materials.new("depth")
    dm.use_nodes = True
    nt = dm.node_tree
    nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    camdata = nt.nodes.new("ShaderNodeCameraData")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = near
    mr.inputs[2].default_value = far
    mr.inputs[3].default_value = 1.0
    mr.inputs[4].default_value = 0.0
    mr.clamp = True
    nt.links.new(camdata.outputs["View Z Depth"], mr.inputs[0])
    nt.links.new(mr.outputs[0], em.inputs["Color"])
    nt.links.new(em.outputs[0], outn.inputs["Surface"])
    for ob in parts:
        ob.data.materials.clear()
        ob.data.materials.append(dm)
    s.render.image_settings.color_mode = "BW"
    s.render.image_settings.color_depth = "8"
    s.render.filepath = os.path.abspath(os.path.join(out, "depth.png"))
    bpy.ops.render.render(write_still=True)

    data = {
        "name": name, "plan": plan_path, "canvas": [W, H], "pixels_per_unit": PPU,
        "camera_position": [round(v, 6) for v in cam.location],
        "camera_matrix_world": [round(v, 8) for row in cam.matrix_world for v in row],
        "depth_range": [round(near, 4), round(far, 4)],
        "vertices": [{"name": k, "world": [float(c) for c in v]} for k, v in verts.items()],
        "planes": [{"name": p.get("name"), "vertex_names": p.get("vertex_names", [])} for p in plan["planes"]],
    }
    json.dump(data, open(os.path.join(out, "camera.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("DONE", name, len(parts), "planes")


if __name__ == "__main__":
    main()
