# -*- coding: utf-8 -*-
"""Render Unity-space normal and AO maps for the R40 projected buildings (R41 L2).

Usage:
  blender.exe -b --python Tools/r41_light_bake.py -- <name>

Reads ArtSource/R40Blender/projected/<name>_projected.blend, writes
ArtSource/R40Blender/lighting/<name>_normal.png and <name>_ao.png.
"""
import os
import sys

import bpy
from mathutils import Matrix, Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "lighting")
RB = Vector((0.70710678, 0.70710678, 0.0))
UB = Vector((-0.35355339, 0.35355339, 0.86602540))
FB = Vector((-0.61237244, 0.61237244, -0.5))


def clear_materials(obj):
    obj.data.materials.clear()


def make_normal_material():
    m = bpy.data.materials.new("R41NormalPass")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    for i, axis in enumerate((RB, -FB, UB)):
        dot = nt.nodes.new("ShaderNodeVectorMath")
        dot.operation = "DOT_PRODUCT"
        dot.inputs[1].default_value = axis
        nt.links.new(geo.outputs["Normal"], dot.inputs[0])
        nt.links.new(dot.outputs["Value"], comb.inputs[i])
    half = nt.nodes.new("ShaderNodeVectorMath")
    half.operation = "MULTIPLY_ADD"
    half.inputs[1].default_value = (0.5, 0.5, 0.5)
    half.inputs[2].default_value = (0.5, 0.5, 0.5)
    nt.links.new(comb.outputs[0], half.inputs[0])
    nt.links.new(half.outputs[0], em.inputs["Color"])
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def make_ao_material():
    m = bpy.data.materials.new("R41AOPass")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diff.inputs["Color"].default_value = (1, 1, 1, 1)
    diff.inputs["Roughness"].default_value = 1.0
    nt.links.new(diff.outputs[0], out.inputs["Surface"])
    return m


def assign_all(scene, material):
    for o in scene.objects:
        if o.type != "MESH":
            continue
        o.data.materials.clear()
        o.data.materials.append(material)


def render_pass(scene, material, path):
    assign_all(scene, material)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("WROTE", path)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = args if args else ["hut", "shop", "bungalow", "tower"]
    os.makedirs(OUT, exist_ok=True)
    for name in names:
        blend = os.path.join(ROOT, "ArtSource", "R40Blender", "projected", name + "_projected.blend")
        if not os.path.exists(blend):
            print("MISSING", blend)
            continue
        bpy.ops.wm.open_mainfile(filepath=blend)
        s = bpy.context.scene
        s.render.engine = "CYCLES"
        s.cycles.samples = 32
        s.cycles.use_denoising = False
        s.render.film_transparent = True
        s.render.image_settings.file_format = "PNG"
        s.render.image_settings.color_mode = "RGBA"
        s.render.image_settings.color_depth = "8"
        s.render.image_settings.compression = 15
        s.view_settings.view_transform = "Standard"
        s.view_settings.look = "None"
        s.view_settings.exposure = 0
        s.view_settings.gamma = 1
        s.render.resolution_x = 1200
        s.render.resolution_y = 1200
        s.render.resolution_percentage = 100
        if s.world is not None:
            s.world.use_nodes = True
            bg = s.world.node_tree.nodes.get("Background")
            if bg is not None:
                bg.inputs[0].default_value = (1, 1, 1, 1)
                bg.inputs[1].default_value = 1.0
        normal = make_normal_material()
        render_pass(s, normal, os.path.join(OUT, name + "_normal.png"))
        ao = make_ao_material()
        render_pass(s, ao, os.path.join(OUT, name + "_ao.png"))
        print("DONE", name)


if __name__ == "__main__":
    main()
