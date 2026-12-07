# -*- coding: utf-8 -*-
"""Project an AI whole-building paint onto a guide model as baked vertex UVs (C route).

Usage: blender.exe -b --python Tools/blender_r40_project.py -- <name> <guide.blend> <paint.png> <out_dir>
Output: <name>_projected.blend + <name>_proj_day.png / _proj_night.png (1200x1200, guide camera)
"""
import json
import os
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"


def wire(node, key, value):
    if isinstance(value, (tuple, list, float, int)):
        node.inputs[key].default_value = value
    else:
        node.id_data.links.new(value, node.inputs[key])


def build_group(paint_path):
    g = bpy.data.node_groups.new("Fixed view paint (mesh UV)", "ShaderNodeTree")
    for nm, ty, val in [("Fallback", "NodeSocketColor", (.3, .3, .3, 1)),
                        ("Night", "NodeSocketFloat", 0), ("Glass", "NodeSocketFloat", 0)]:
        g.interface.new_socket(name=nm, in_out="INPUT", socket_type=ty).default_value = val
    g.interface.new_socket(name="Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    n = g.nodes
    l = g.links
    gi = n.new("NodeGroupInput")
    go = n.new("NodeGroupOutput")
    uv = n.new("ShaderNodeUVMap")
    uv.uv_map = "PaintUV"
    t = n.new("ShaderNodeTexImage")
    img = bpy.data.images.load(paint_path)
    img.pack()
    t.image = img
    t.extension = "CLIP"
    t.interpolation = "Linear"
    l.new(uv.outputs[0], t.inputs["Vector"])
    weight = n.new("ShaderNodeMath")
    weight.operation = "MINIMUM"
    m = n.new("ShaderNodeMath")
    m.operation = "MULTIPLY"
    l.new(t.outputs["Alpha"], m.inputs[0])
    m.inputs[1].default_value = 1.15
    l.new(m.outputs[0], weight.inputs[0])
    weight.inputs[1].default_value = 1.0
    paint = n.new("ShaderNodeMixRGB")
    paint.blend_type = "MIX"
    l.new(weight.outputs[0], paint.inputs[0])
    l.new(gi.outputs["Fallback"], paint.inputs[1])
    l.new(t.outputs["Color"], paint.inputs[2])
    night = n.new("ShaderNodeMixRGB")
    night.blend_type = "MULTIPLY"
    night.inputs[0].default_value = 1
    night.inputs[2].default_value = (.23, .35, .57, 1)
    l.new(paint.outputs[0], night.inputs[1])
    glass = n.new("ShaderNodeMixRGB")
    glass.blend_type = "MIX"
    l.new(gi.outputs["Glass"], glass.inputs[0])
    l.new(night.outputs[0], glass.inputs[1])
    glass.inputs[2].default_value = (1, .50, .14, 1)
    final = n.new("ShaderNodeMixRGB")
    final.blend_type = "MIX"
    l.new(gi.outputs["Night"], final.inputs[0])
    l.new(paint.outputs[0], final.inputs[1])
    l.new(glass.outputs[0], final.inputs[2])
    l.new(final.outputs[0], go.inputs["Color"])
    return g


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    name, guide, paint, out_dir = args
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=guide)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples = 32
    s.cycles.use_denoising = False
    s.cycles.seed = 0
    s.render.film_transparent = True
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.view_settings.exposure = 0
    s.view_settings.gamma = 1
    cam = s.camera
    right = cam.matrix_world.to_3x3() @ Vector((1, 0, 0))
    up = cam.matrix_world.to_3x3() @ Vector((0, 1, 0))
    scale = cam.data.ortho_scale
    for o in [o for o in s.objects if o.type == "MESH"]:
        if o.name.startswith("FlagCloth"):
            o.hide_render = True
            continue
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
        uv = o.data.uv_layers.new(name="PaintUV")
        o.data.uv_layers.active = uv
        for lp in o.data.loops:
            p = o.matrix_world @ o.data.vertices[lp.vertex_index].co - cam.location
            uv.data[lp.index].uv = (.5 + right.dot(p) / scale, .5 + up.dot(p) / scale)
    group = build_group(paint)
    groups = []
    for m in bpy.data.materials:
        if not m.use_nodes or m.name == "flagcloth":
            continue
        mn = m.node_tree.nodes
        ml = m.node_tree.links
        color = tuple(m.diffuse_color)
        mn.clear()
        em = mn.new("ShaderNodeEmission")
        out = mn.new("ShaderNodeOutputMaterial")
        q = mn.new("ShaderNodeGroup")
        q.node_tree = group
        ng = mn.new("ShaderNodeNewGeometry")
        dot = mn.new("ShaderNodeVectorMath")
        dot.operation = "DOT_PRODUCT"
        dot.inputs[1].default_value = (.25, -.45, .85)
        ml.new(ng.outputs["Normal"], dot.inputs[0])
        ramp = mn.new("ShaderNodeMapRange")
        ramp.inputs["From Min"].default_value = -1
        ramp.inputs["From Max"].default_value = 1
        ramp.inputs["To Min"].default_value = .45
        ramp.inputs["To Max"].default_value = 1.25
        ml.new(dot.outputs["Value"], ramp.inputs["Value"])
        mult = mn.new("ShaderNodeMixRGB")
        mult.blend_type = "MULTIPLY"
        mult.inputs[0].default_value = 1
        mult.inputs[1].default_value = color
        ml.new(ramp.outputs[0], mult.inputs[2])
        ml.new(mult.outputs[0], q.inputs["Fallback"])
        q.inputs["Glass"].default_value = float(m.name == "glass")
        q.inputs["Night"].default_value = 0
        ml.new(q.outputs[0], em.inputs[0])
        ml.new(em.outputs[0], out.inputs["Surface"])
        groups.append(q)
    s.render.filepath = os.path.join(out_dir, name + "_proj_day.png")
    bpy.ops.render.render(write_still=True)
    for q in groups:
        q.inputs["Night"].default_value = 1
    s.render.filepath = os.path.join(out_dir, name + "_proj_night.png")
    bpy.ops.render.render(write_still=True)
    for q in groups:
        q.inputs["Night"].default_value = 0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, name + "_projected.blend"))
    print("PROJECT DONE", name)


if __name__ == "__main__":
    main()
