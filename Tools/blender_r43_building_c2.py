# -*- coding: utf-8 -*-
"""R43 P3 C2: Brushstroke Tools fill layer on one R40 building at game scale.

Usage: blender.exe -b --python Tools/blender_r43_building_c2.py -- <name> <style> <width> <density>
"""
from __future__ import annotations

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
GUIDES = {
    "bungalow": "ArtSource/R40Blender/guides/bungalow_guide.blend",
    "hut": "ArtSource/R40Blender/gpt_source/open_structure_pilot/11days_open_projection/hut_guide.blend",
    "shop": "ArtSource/R40Blender/gpt_source/open_structure_pilot/11days_open_projection/shop_guide.blend",
    "tower": "ArtSource/R40Blender/guides/tower_guide.blend",
}
SIDE = {"bungalow": 4.05, "hut": 4.25, "shop": 4.15, "tower": 3.9}
OUT = os.path.join(ROOT, "ArtSource", "R43Buildings", "c2")
W, H, PPU = 640, 752, 500.0


def set_input(mod, name, value):
    ng = mod.node_group
    ins = mod.properties.inputs
    for it in ng.interface.items_tree:
        if getattr(it, "item_type", "") == "SOCKET" and it.in_out == "INPUT" and it.name == name:
            getattr(ins, it.identifier).value = value
            return True
    return False


def project(cam, p):
    q = cam.matrix_world.inverted() @ p
    return W * 0.5 + q.x * PPU, H * 0.5 - q.y * PPU


def evaluated_vertices():
    dg = bpy.context.evaluated_depsgraph_get()
    out = []
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        eo = o.evaluated_get(dg)
        me = eo.to_mesh()
        for v in me.vertices:
            out.append(eo.matrix_world @ v.co)
        eo.to_mesh_clear()
    return out


def align(cam, axes):
    corner = Vector((0.4, -0.4, 0.0))
    for _ in range(8):
        bpy.context.view_layer.update()
        pts = evaluated_vertices()
        max_y = max(project(cam, p)[1] for p in pts)
        cx = project(cam, corner)[0]
        dx = W * 0.5 - cx
        dy = (H - 1) - max_y
        if abs(dx) < 0.5 and abs(dy) < 0.5:
            return
        cam.location = cam.location - axes["right"] * (dx / PPU) + axes["up"] * (dy / PPU)


def join_meshes():
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = "C2Surface"
    return ob


def add_palette_colors(ob):
    me = ob.data
    cols = me.color_attributes
    if "Col" in [c.name for c in cols]:
        cols.remove(cols["Col"])
    ca = cols.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
    slot_col = [tuple(m.diffuse_color) if m else (0.5, 0.5, 0.5, 1) for m in me.materials]
    if not slot_col:
        slot_col = [(0.5, 0.5, 0.5, 1)]
    for poly in me.polygons:
        c = slot_col[min(poly.material_index, len(slot_col) - 1)]
        for li in poly.loop_indices:
            ca.data[li].color = (c[0], c[1], c[2], 1.0)
    me.color_attributes.active_color = ca


def add_fill_layer(surface, style, width, density):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    surface.select_set(True)
    bpy.context.view_layer.objects.active = surface
    before = set(bpy.data.objects)
    bpy.ops.brushstroke_tools.new_brushstrokes()
    new = [o for o in bpy.data.objects if o not in before]
    layer = [o for o in new if o.type == "CURVES" and "FLOW" not in o.name and "- Brushstrokes" in o.name][0]
    mat = layer.data.materials[0] if layer.data.materials else None
    if mat is not None and style:
        try:
            mat.brush_style = style
        except Exception as e:
            print("STYLE FAIL", style, e)
    for m in layer.modifiers:
        ng = m.node_group
        if not ng:
            continue
        if ng.name.endswith("mask_surface"):
            set_input(m, "Enabled", False)
        if ng.name.endswith("surface_fill"):
            set_input(m, "Brush Width", width)
            set_input(m, "Density", density)
            set_input(m, "Seed", 4302)
            set_input(m, "Stroke Resolution", 10)
            set_input(m, "Method", "Surface Attribute")
            set_input(m, "Trim to Mesh", True)
            for it in ng.interface.items_tree:
                if getattr(it, "item_type", "") == "SOCKET" and it.name == "Surface Attribute":
                    s = getattr(m.properties.inputs, it.identifier)
                    s.attribute_name = "Col"
    return layer


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    name = args[0] if args else "bungalow"
    style = args[1] if len(args) > 1 else "Feathery"
    width = float(args[2]) if len(args) > 2 else 0.006
    density = float(args[3]) if len(args) > 3 else 20.0
    assert name in GUIDES
    os.makedirs(OUT, exist_ok=True)

    bpy.ops.preferences.addon_enable(module="bl_ext.user_default.brushstroke_tools")
    bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, GUIDES[name]))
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
    align(cam, axes)

    surface = join_meshes()
    add_palette_colors(surface)
    layer = add_fill_layer(surface, style, width, density)
    for o in bpy.data.objects:
        if o.type == "CURVES" and o.name.endswith("-FLOW"):
            o.hide_render = True

    # light the underlying model; strokes carry their own shading
    light = bpy.data.lights.new("Sun", "SUN")
    light.energy = 2.2
    light.color = (1.0, 0.95, 0.86)
    sun = bpy.data.objects.new("Sun", light)
    s.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-40))
    fill = bpy.data.lights.new("Fill", "SUN")
    fill.energy = 0.8
    fill.color = (0.82, 0.9, 1.0)
    fo = bpy.data.objects.new("Fill", fill)
    s.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(140))
    if s.world is None: s.world = bpy.data.worlds.new("W")
    s.world.use_nodes = True
    bg = s.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.85, 0.88, 0.92, 1)
        bg.inputs[1].default_value = 0.35

    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 24
    s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = W, H
    s.render.resolution_percentage = 100
    s.render.film_transparent = True
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    s.view_settings.view_transform = "Standard"
    s.render.filepath = os.path.join(OUT, f"{name}_c2_{style.split()[0].lower()}_{int(width*1000)}w{int(density)}d.png")
    bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"{name}_c2_last.blend"))
    print("C2 DONE", s.render.filepath, "style", style, "width", width, "density", density,
          "strokes", len(layer.data.splines) if hasattr(layer.data, "splines") else "?")


if __name__ == "__main__":
    main()
