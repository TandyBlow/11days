# -*- coding: utf-8 -*-
"""R42 P2: render 640x752 / 500 px-per-world sprite passes from the four R40 projected models.

Usage:
  blender.exe -b --python Tools/blender_r42_sprite_pass.py -- [bungalow|hut|shop|tower ...]

Outputs ArtSource/R42Sprites/<name>/{color,normal,depth,ao,glass,shadow_raw}.png and anchors.json.
The color pass uses the projected blend's existing C9 materials; the other passes share the
same scaled model, camera, canvas and alignment.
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
SRC = os.environ.get("R42_SRC") or os.path.join(ROOT, "ArtSource", "R40Blender", "projected")
OUT = os.environ.get("R42_OUT") or os.path.join(ROOT, "ArtSource", "R42Sprites")
W, H, PPU = 640, 752, 500.0
SIDE = {"bungalow": 4.05, "hut": 4.25, "shop": 4.15, "tower": 3.9}
SCALE = {k: 0.8 / v for k, v in SIDE.items()}
NORMAL_BASIS = [
    Vector((0.70710678, 0.70710678, 0.0)),
    Vector((0.61237244, -0.61237244, 0.5)),
    Vector((-0.35355339, 0.35355339, 0.86602540)),
]


def reset_scene(name: str):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, name + "_projected.blend"))
    s = bpy.context.scene
    scale = SCALE[name]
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
    axes = {
        "fwd": rot @ Vector((0, 0, -1)),
        "right": rot @ Vector((1, 0, 0)),
        "up": rot @ Vector((0, 1, 0)),
    }
    cam.location = Vector((0, 0, 0.55)) - axes["fwd"] * 4.0
    align(cam, axes)
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.use_denoising = False
    s.render.resolution_x, s.render.resolution_y = W, H
    s.render.resolution_percentage = 100
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.compression = 15
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.view_settings.exposure = 0
    s.view_settings.gamma = 1
    return s, cam, axes


def project(cam, p):
    q = cam.matrix_world.inverted() @ p
    return W * 0.5 + q.x * PPU, H * 0.5 - q.y * PPU


def evaluated_vertices(s):
    dg = bpy.context.evaluated_depsgraph_get()
    out = []
    for o in s.objects:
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
        pts = evaluated_vertices(bpy.context.scene)
        max_y = max(project(cam, p)[1] for p in pts)
        cx = project(cam, corner)[0]
        dx = W * 0.5 - cx
        dy = (H - 1) - max_y
        if abs(dx) < 0.5 and abs(dy) < 0.5:
            return
        cam.location = cam.location - axes["right"] * (dx / PPU) + axes["up"] * (dy / PPU)


def material(nodes, name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    for n in nodes:
        if n.bl_idname == "ShaderNodeEmission":
            nt.nodes.remove(n)
    return m, nt, em


def assign_all(s, mat):
    for o in s.objects:
        if o.type != "MESH":
            continue
        o.data.materials.clear()
        o.data.materials.append(mat)


def normal_material():
    m, nt, em = material([], "R42Normal")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    for i, axis in enumerate(NORMAL_BASIS):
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
    return m


def ao_material():
    m, nt, em = material([], "R42AO")
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.inputs["Color"].default_value = (1, 1, 1, 1)
    ao.inputs["Distance"].default_value = 0.3
    ao.samples = 16
    ao.only_local = False
    nt.links.new(ao.outputs["AO"], em.inputs["Color"])
    return m


def depth_material(near, far):
    m, nt, em = material([], "R42Depth")
    cam = nt.nodes.new("ShaderNodeCameraData")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = near
    mr.inputs[2].default_value = far
    mr.inputs[3].default_value = 1.0
    mr.inputs[4].default_value = 0.0
    mr.clamp = True
    nt.links.new(cam.outputs["View Z Depth"], mr.inputs[0])
    nt.links.new(mr.outputs[0], em.inputs["Color"])
    return m


def white_material():
    m, nt, em = material([], "R42White")
    em.inputs["Color"].default_value = (1, 1, 1, 1)
    return m


def render(s, path, samples, transparent=True, color_mode="RGBA", color_depth="8"):
    s.cycles.samples = samples
    s.render.film_transparent = transparent
    s.render.image_settings.color_mode = color_mode
    s.render.image_settings.color_depth = color_depth
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("WROTE", path)


def alpha_bbox(path):
    im = bpy.data.images.load(path)
    px = np.array(im.pixels[:]).reshape(H, W, 4)
    bpy.data.images.remove(im)
    m = px[..., 3] > 0.5
    ys, xs = np.nonzero(m)
    return [int(xs.min()), int(H - 1 - ys.max()), int(xs.max()), int(H - 1 - ys.min())]


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = args if args else ["bungalow", "hut", "shop", "tower"]
    os.makedirs(OUT, exist_ok=True)
    for name in names:
        assert name in SIDE, name
        s, cam, axes = reset_scene(name)
        out = os.path.join(OUT, name)
        os.makedirs(out, exist_ok=True)
        corner = project(cam, Vector((0.4, -0.4, 0.0)))
        corners = [project(cam, Vector((x, y, 0.0))) for x in (-0.4, 0.4) for y in (-0.4, 0.4)]
        width = max(p[0] for p in corners) - min(p[0] for p in corners)
        glass_objs = []
        glass_names = set()
        anchors = []
        for o in s.objects:
            if o.type == "EMPTY" and o.name.startswith("Anchor_"):
                x, y = project(cam, o.matrix_world.translation)
                anchors.append({"name": o.name, "x": round(x, 2), "y": round(y, 2)})
            if o.type == "MESH" and any(m and "glass" in m.name.lower() for m in o.data.materials):
                c = sum((o.matrix_world @ Vector(v) for v in o.bound_box), Vector()) / 8.0
                glass_objs.append((o, c))
                glass_names.add(o.name)

        color_path = os.path.join(out, "color.png")
        render(s, color_path, 48)
        color_box = alpha_bbox(color_path)

        nm = normal_material()
        assign_all(s, nm)
        normal_path = os.path.join(out, "normal.png")
        render(s, normal_path, 12)
        normal_box = alpha_bbox(normal_path)

        world = s.world
        if world is None:
            world = bpy.data.worlds.new("R42World")
            s.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        if bg is not None:
            bg.inputs[0].default_value = (1, 1, 1, 1)
            bg.inputs[1].default_value = 1.0
        am = ao_material()
        assign_all(s, am)
        ao_path = os.path.join(out, "ao.png")
        render(s, ao_path, 8)

        depths = []
        inv = cam.matrix_world.inverted()
        for p in evaluated_vertices(s):
            depths.append(-(inv @ p).z)
        near, far = min(depths) - 0.02, max(depths) + 0.02
        dm = depth_material(near, far)
        assign_all(s, dm)
        depth_path = os.path.join(out, "depth.png")
        render(s, depth_path, 12, color_mode="BW", color_depth="16")

        wm = white_material()
        for o in s.objects:
            if o.type != "MESH":
                continue
            o.hide_render = o.name not in glass_names
            if o.name in glass_names:
                o.data.materials.clear()
                o.data.materials.append(wm)
        glass_path = os.path.join(out, "glass.png")
        render(s, glass_path, 8)

        # Cast-shadow pass: hide the building from the camera, keep it as a shadow caster.
        for o in s.objects:
            if o.type == "MESH":
                o.hide_render = False
                o.visible_camera = False
        bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, -0.002))
        plane = bpy.context.active_object
        plane.name = "R42ShadowPlane"
        pm, nt, em = material([], "R42ShadowPlane")
        nt.nodes.remove(em)
        outn = next(n for n in nt.nodes if n.bl_idname == "ShaderNodeOutputMaterial")
        diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
        diff.inputs["Color"].default_value = (1, 1, 1, 1)
        nt.links.new(diff.outputs[0], outn.inputs["Surface"])
        plane.data.materials.clear()
        plane.data.materials.append(pm)
        if bg is not None:
            bg.inputs[0].default_value = (0, 0, 0, 1)
            bg.inputs[1].default_value = 0.0
        light = bpy.data.lights.new("R42Sun", "SUN")
        light.energy = 3.0
        light.angle = math.radians(2.0)
        sun = bpy.data.objects.new("R42Sun", light)
        s.collection.objects.link(sun)
        sun.rotation_euler = (math.radians(55), 0, math.radians(-35))
        shadow_path = os.path.join(out, "shadow_raw.png")
        render(s, shadow_path, 32, transparent=False, color_mode="RGB")

        data = {
            "name": name,
            "source_blend": os.path.relpath(os.path.join(SRC, name + "_projected.blend"), ROOT).replace("\\", "/"),
            "canvas": [W, H],
            "pixels_per_unit": PPU,
            "ground_side_source": SIDE[name],
            "scale_to_0_8": SCALE[name],
            "camera": {
                "rot_x_deg": 60, "rot_z_deg": 45, "ortho_scale": H / PPU,
                "position": [round(v, 6) for v in cam.location],
            },
            "ground_anchor_px": [round(corner[0], 2), round(corner[1], 2)],
            "pivot_unity": [0.5, round((H - corner[1]) / H, 6)],
            "footprint_width_px": round(width, 2),
            "model_bbox_px_color": color_box,
            "model_bbox_px_normal": normal_box,
            "depth_range": [round(near, 4), round(far, 4)],
            "window_anchors": [
                {"name": o.name, "x": round(project(cam, c)[0], 2), "y": round(project(cam, c)[1], 2)}
                for o, c in glass_objs
            ],
            "animation_anchors": anchors,
            "passes": ["color.png", "normal.png", "depth.png", "ao.png", "glass.png", "shadow_raw.png"],
        }
        with open(os.path.join(out, "anchors.json"), "w", encoding="utf-8") as f:
            json.dump(data, f, ensure_ascii=False, indent=2)
        print("DONE", name, json.dumps(data["ground_anchor_px"]), data["footprint_width_px"])


if __name__ == "__main__":
    main()
