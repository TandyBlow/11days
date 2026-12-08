# -*- coding: utf-8 -*-
"""R43 P3 C3: render structure/color passes of an R40 guide model for the R38 ControlNet workflow.

Usage: blender.exe -b --python Tools/blender_r43_c3_passes.py -- <name> [size]
Output: ArtSource/R43Buildings/c3/<name>_{block,depth,sil}.png (size x size)
"""
from __future__ import annotations

import os
import sys

import bpy

ROOT = "D:/others/TapTapGameJam/11days_2"
GUIDES = {
    "bungalow": "ArtSource/R40Blender/guides/bungalow_guide.blend",
    "hut": "ArtSource/R40Blender/gpt_source/open_structure_pilot/11days_open_projection/hut_guide.blend",
    "shop": "ArtSource/R40Blender/gpt_source/open_structure_pilot/11days_open_projection/shop_guide.blend",
    "tower": "ArtSource/R40Blender/guides/tower_guide.blend",
}
OUT = os.path.join(ROOT, "ArtSource", "R43Buildings", "c3")


def mat_base(name, color, strength=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*color[:3], 1)
    em.inputs["Strength"].default_value = strength
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def render(s, path, transparent=True, color_mode="RGBA", color_depth="8"):
    s.render.film_transparent = transparent
    s.render.image_settings.color_mode = color_mode
    s.render.image_settings.color_depth = color_depth
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("WROTE", path)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    name = args[0]
    size = int(args[1]) if len(args) > 1 else 896
    assert name in GUIDES
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, GUIDES[name]))
    s = bpy.context.scene
    s.render.resolution_x = size
    s.render.resolution_y = size
    s.render.resolution_percentage = 100
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 8
    s.cycles.use_denoising = False
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.view_settings.exposure = 0
    for l in [o for o in s.objects if o.type == "LIGHT"]:
        l.hide_render = True
    if s.world is None:
        s.world = bpy.data.worlds.new("W")
    s.world.use_nodes = True
    bg = s.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[1].default_value = 0.0

    # block: flat material colors, no light (img2img base)
    flat = []
    for o in s.objects:
        if o.type != "MESH":
            continue
        cols = []
        for slot in o.material_slots:
            c = tuple(slot.material.diffuse_color) if slot.material else (0.5, 0.5, 0.5, 1)
            cols.append((c, mat_base("C3Flat_" + o.name + "_" + str(len(flat)), c)))
            flat.append(cols[-1][1])
        for i, (_, m) in enumerate(cols):
            o.data.materials[i] = m
    render(s, os.path.join(OUT, f"{name}_block.png"))

    # depth: normalized view z, 16-bit
    depths = []
    inv = s.camera.matrix_world.inverted()
    for o in s.objects:
        if o.type != "MESH":
            continue
        for v in o.data.vertices:
            depths.append(-(inv @ (o.matrix_world @ v.co)).z)
    near, far = min(depths) - 0.05, max(depths) + 0.05
    dm = bpy.data.materials.new("C3Depth")
    dm.use_nodes = True
    nt = dm.node_tree
    nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    cd = nt.nodes.new("ShaderNodeCameraData")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = near
    mr.inputs[2].default_value = far
    mr.inputs[3].default_value = 1.0
    mr.inputs[4].default_value = 0.0
    mr.clamp = True
    nt.links.new(cd.outputs["View Z Depth"], mr.inputs[0])
    nt.links.new(mr.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], outn.inputs[0])
    for o in s.objects:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(dm)
            for p in o.data.polygons:
                p.material_index = 0
    render(s, os.path.join(OUT, f"{name}_depth.png"), color_mode="BW", color_depth="16")

    # silhouette: white on black
    wm = mat_base("C3White", (1, 1, 1, 1))
    for o in s.objects:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(wm)
            for p in o.data.polygons:
                p.material_index = 0
    if bg:
        bg.inputs[0].default_value = (0, 0, 0, 1)
        bg.inputs[1].default_value = 0.0
    render(s, os.path.join(OUT, f"{name}_sil.png"), transparent=False, color_mode="RGB")

    print("PASSES DONE", name, size, "depth", round(near, 3), round(far, 3))


if __name__ == "__main__":
    main()
