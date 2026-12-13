# -*- coding: utf-8 -*-
"""R49C: corrected Resident_02 blockout, solid blue cabin right, veranda left."""
import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import blender_r49_types as base


def build_r02fix(m):
    for x in (-0.30, 0.30):
        for y in (-0.30, 0.30):
            base.box("stilt", (x, y, 0.20), (0.055, 0.055, 0.40), m["wood_dark"])
    for y in (-0.30, 0.30):
        base.beam("brace", (-0.22, y, 0.10), (0.22, y, 0.32), 0.03, 0.02, m["wood"])
    base.box("deck", (0, 0, 0.43), (0.72, 0.72, 0.06), m["wood"], bevel=0.006)
    base.box("cabin_core", (0.14, 0.02, 0.72), (0.34, 0.54, 0.52), m["wood_dark"], bevel=0.002)
    base.wall_plane("cabin_front", (-0.04, -0.2555), (0.32, -0.2555), 0.46, 0.98, m["blue"])
    base.wall_plane("cabin_right", (0.3205, -0.26), (0.3205, 0.30), 0.46, 0.98, m["blue"])
    base.wall_plane("cabin_left", (-0.0405, -0.26), (-0.0405, 0.30), 0.46, 0.98, m["blue"])
    base.wall_plane("cabin_back", (-0.04, 0.3005), (0.32, 0.3005), 0.46, 0.98, m["blue"])
    base.box("front_win_frame", (0.14, -0.2565, 0.62), (0.12, 0.004, 0.12), m["pale"], bevel=0)
    base.box("front_win_dark", (0.14, -0.2575, 0.62), (0.10, 0.003, 0.10), m["dark"], bevel=0)
    base.box("warm_win_frame", (0.3215, -0.08, 0.80), (0.003, 0.17, 0.15), m["pale"], bevel=0)
    base.box("warm_win_glass", (0.3235, -0.08, 0.80), (0.002, 0.15, 0.13), m["warm"], bevel=0)
    base.box("warm_win_v", (0.3248, -0.08, 0.80), (0.0015, 0.012, 0.13), m["pale"], bevel=0)
    base.box("warm_win_h", (0.3248, -0.08, 0.80), (0.0015, 0.15, 0.012), m["pale"], bevel=0)
    base.box("railpost_l", (-0.33, -0.31, 0.56), (0.035, 0.035, 0.22), m["wood"])
    base.box("railpost_l2", (-0.33, 0.30, 0.56), (0.035, 0.035, 0.22), m["wood"])
    for x in (-0.22, -0.11):
        base.box("railpost_f", (x, -0.31, 0.56), (0.03, 0.03, 0.22), m["wood"])
    for z in (0.66, 0.58):
        base.box("rail_left", (-0.33, 0, z), (0.035, 0.62, 0.03), m["wood"], bevel=0)
        base.box("rail_front", (-0.185, -0.31, z), (0.33, 0.03, 0.03), m["wood"], bevel=0)
    base.box("bench", (-0.22, 0.10, 0.54), (0.20, 0.30, 0.05), m["wood"], bevel=0.004)
    for x in (-0.30, -0.14):
        base.box("bench_leg", (x, 0.10, 0.49), (0.03, 0.26, 0.10), m["wood_dark"], bevel=0)
    for x in (-0.26, -0.10):
        base.beam("stair_stringer", (x, -0.56, 0.02), (x, -0.34, 0.46), 0.035, 0.035, m["wood"])
    for i in range(6):
        t = (i + 0.5) / 6.0
        base.box("tread", (-0.18, -0.56 + 0.22 * t, 0.02 + 0.44 * t), (0.16, 0.055, 0.02), m["wood"], bevel=0.002)
    base.beam("handrail", (-0.28, -0.56, 0.24), (-0.28, -0.34, 0.68), 0.03, 0.03, m["wood"])
    for i in range(4):
        t = (i + 0.5) / 4.0
        z0 = 0.02 + 0.44 * t
        base.box("baluster", (-0.28, -0.56 + 0.22 * t, z0 + 0.11), (0.02, 0.02, 0.22), m["wood"], bevel=0)
    base.box("lantern_bar", (0.22, -0.30, 0.38), (0.12, 0.02, 0.02), m["wood_dark"], bevel=0)
    base.box("lantern", (0.22, -0.30, 0.30), (0.08, 0.08, 0.10), m["warm"], bevel=0.004)
    roof = base.gable_roof("roof", 0.34, 0.30, 1.00, 1.28, 0.08, m["thatch"], m["wood_dark"])
    for poly in roof.data.polygons:
        poly.material_index = 0
    for o in list(bpy.data.objects):
        if o.name.startswith(("ridge", "eave")):
            bpy.data.objects.remove(o, do_unlink=True)
    for yy in (-0.38, 0.38):
        base.box("fringe", (0, yy, 0.965), (0.84, 0.03, 0.05), m["thatch"], bevel=0)
    for xx in (-0.42, 0.42):
        base.box("fringe", (xx, 0, 0.965), (0.03, 0.76, 0.05), m["thatch"], bevel=0)


_orig_make_mats = base.make_mats


def make_mats():
    m = _orig_make_mats()
    m["blue"] = base.mat_flat("blue", (0.14, 0.28, 0.38))
    return m


base.make_mats = make_mats
base.OUTBASE = os.path.join(ROOT, "ArtSource", "R49C")
base.BUILDERS["resident02fix"] = (build_r02fix, (0.32, -0.32, 0.0), 0.85)

_orig_reset = base.reset


def reset():
    s = _orig_reset()
    bg = s.world.node_tree.nodes["Background"]
    bg.inputs[1].default_value = 0.9
    fill = bpy.data.lights.new("Fill", "SUN")
    fill.energy = 1.4
    fill.angle = math.radians(25)
    fill.color = (0.82, 0.88, 1.0)
    fo = bpy.data.objects.new("Fill", fill)
    bpy.context.collection.objects.link(fo)
    fo.rotation_mode = "QUATERNION"
    fo.rotation_quaternion = Vector((0.75, 0.35, 0.56)).normalized().to_track_quat("Z", "Y")
    return s


def render_passes(s, cam, out, prefix):
    s.cycles.samples = 8
    s.render.film_transparent = False
    bg = s.world.node_tree.nodes["Background"]
    inv = cam.matrix_world.inverted()
    ds = []
    for o in s.objects:
        if o.type != "MESH":
            continue
        for v in o.bound_box:
            ds.append(-(inv @ (o.matrix_world @ Vector(v))).z)
    near, far = min(ds) - 0.05, max(ds) + 0.05
    saved = base.set_all(s, base.depth_mat(near, far))
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bg.inputs[1].default_value = 0.0
    s.render.filepath = os.path.join(out, prefix + "_depth.png")
    bpy.ops.render.render(write_still=True)
    base.restore(saved)
    white = base.emission_white()
    saved = base.set_all(s, white)
    s.render.use_freestyle = True
    vl = s.view_layers[0]
    fs = vl.freestyle_settings
    for l in list(fs.linesets):
        fs.linesets.remove(l)
    ls = fs.linesets.new("lines")
    ls.select_silhouette = True
    ls.select_crease = True
    ls.select_border = False
    ls.linestyle.color = (0, 0, 0)
    ls.linestyle.thickness = 1.4
    s.render.line_thickness_mode = "ABSOLUTE"
    s.render.line_thickness = 1.2
    bg.inputs[0].default_value = (1, 1, 1, 1)
    bg.inputs[1].default_value = 1.0
    s.render.filepath = os.path.join(out, prefix + "_line.png")
    bpy.ops.render.render(write_still=True)
    s.render.use_freestyle = False
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bg.inputs[1].default_value = 0.0
    s.render.filepath = os.path.join(out, prefix + "_sil.png")
    bpy.ops.render.render(write_still=True)
    base.restore(saved)
    s.render.film_transparent = True
    bg.inputs[0].default_value = (0.34, 0.40, 0.48, 1)
    bg.inputs[1].default_value = 0.9


base.reset = reset
base.render_passes = render_passes

if __name__ == "__main__":
    base.run("resident02fix")
