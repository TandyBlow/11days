# -*- coding: utf-8 -*-
"""R42 P3: build solid structures from Tools/r42_p3_specs.py and render the P3 passes.

Usage:
  blender.exe -b --python Tools/blender_r42_p3_solid.py -- <spec> [<spec> ...]
  blender.exe -b --python Tools/blender_r42_p3_solid.py -- all
"""
from __future__ import annotations

import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from r42_p3_specs import SPECS  # noqa: E402

ROOT = "D:/others/TapTapGameJam/11days_2"
W, H, PPU = 640, 752, 500.0


def add_mesh(name, verts, faces, color, closed=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    if closed:
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob["p3color"] = list(color)
    return ob


def box(name, x, y, z0, z1, sx, sy, c):
    x0, x1 = x - sx / 2, x + sx / 2
    y0, y1 = y - sy / 2, y + sy / 2
    vs = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
          (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    fs = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
          (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return add_mesh(name, vs, fs, c)


def panel(name, face, x, y, z, w, h, c, off):
    if face == "py":
        vs = [(x - w / 2, y + off, z), (x + w / 2, y + off, z),
              (x + w / 2, y + off, z + h), (x - w / 2, y + off, z + h)]
        fs = [(0, 3, 2, 1)]
    elif face == "px":
        vs = [(x + off, y - w / 2, z), (x + off, y + w / 2, z),
              (x + off, y + w / 2, z + h), (x + off, y - w / 2, z + h)]
        fs = [(0, 1, 2, 3)]
    elif face == "ny":
        vs = [(x - w / 2, y - off, z), (x + w / 2, y - off, z),
              (x + w / 2, y - off, z + h), (x - w / 2, y - off, z + h)]
        fs = [(0, 1, 2, 3)]
    else:
        vs = [(x - off, y - w / 2, z), (x - off, y + w / 2, z),
              (x - off, y + w / 2, z + h), (x - off, y - w / 2, z + h)]
        fs = [(0, 3, 2, 1)]
    return add_mesh(name, vs, fs, c, closed=False)


def gable(name, x, y, z0, h, sx, sy, axis, ov, c, gc):
    hx, hy = sx / 2 + ov, sy / 2 + ov
    if axis == "y":
        e0 = (x + hx, y + hy, z0); e1 = (x + hx, y - hy, z0)
        e2 = (x - hx, y - hy, z0); e3 = (x - hx, y + hy, z0)
        r0 = (x, y + hy, z0 + h); r1 = (x, y - hy, z0 + h)
        vs = [e0, e1, e2, e3, r0, r1]
        fs = [(0, 1, 5, 4), (2, 3, 4, 5), (0, 1, 2, 3)]
        gf = [(0, 3, 4), (2, 1, 5)]
    else:
        e0 = (x + hx, y + hy, z0); e1 = (x - hx, y + hy, z0)
        e2 = (x - hx, y - hy, z0); e3 = (x + hx, y - hy, z0)
        r0 = (x + hx, y, z0 + h); r1 = (x - hx, y, z0 + h)
        vs = [e0, e1, e2, e3, r0, r1]
        fs = [(0, 1, 5, 4), (3, 2, 5, 4), (0, 3, 2, 1)]
        gf = [(3, 0, 4), (1, 2, 5)]
    return [add_mesh(name, vs, fs, c), add_mesh(name + "_gable", vs, gf, gc, closed=False)]


def hip(name, x, y, z0, h, sx, sy, ov, c, axis):
    hx, hy = sx / 2 + ov, sy / 2 + ov
    e0 = (x + hx, y + hy, z0); e1 = (x - hx, y + hy, z0)
    e2 = (x - hx, y - hy, z0); e3 = (x + hx, y - hy, z0)
    if axis == "x":
        r = max(0.0, (hx - hy))
        r0 = (x + r, y, z0 + h); r1 = (x - r, y, z0 + h)
    else:
        r = max(0.0, (hy - hx))
        r0 = (x, y + r, z0 + h); r1 = (x, y - r, z0 + h)
    vs = [e0, e1, e2, e3, r0, r1]
    fs = [(0, 1, 5, 4), (3, 2, 5, 4), (0, 3, 4), (2, 1, 5), (0, 3, 2, 1)]
    return add_mesh(name, vs, fs, c)


def cyl(name, x, y, z0, z1, r, c, seg):
    vs = []
    for z in (z0, z1):
        for i in range(seg):
            a = 2 * math.pi * i / seg
            vs.append((x + r * math.cos(a), y + r * math.sin(a), z))
    fs = []
    for i in range(seg):
        j = (i + 1) % seg
        fs.append((i, j, seg + j, seg + i))
    fs.append(tuple(range(seg - 1, -1, -1)))
    fs.append(tuple(range(seg, 2 * seg)))
    return add_mesh(name, vs, fs, c)


def build_part(spec):
    t = spec["type"]
    n = spec["name"]
    if t == "box":
        return box(n, spec["x"], spec["y"], spec["z0"], spec["z1"],
                   spec["sx"], spec["sy"], spec["color"])
    if t == "panel":
        return panel(n, spec["face"], spec["x"], spec["y"], spec["z0"],
                     spec["w"], spec["h"], spec["color"], spec["off"])
    if t == "gable":
        return gable(n, spec["x"], spec["y"], spec["z0"], spec["h"],
                     spec["sx"], spec["sy"], spec["axis"], spec["ov"],
                     spec["color"], spec.get("gable_color", spec["color"]))
    if t == "hip":
        return hip(n, spec["x"], spec["y"], spec["z0"], spec["h"],
                   spec["sx"], spec["sy"], spec["ov"], spec["color"], spec.get("axis", "x"))
    if t == "cyl":
        return cyl(n, spec["x"], spec["y"], spec["z0"], spec["z1"],
                   spec["r"], spec["color"], spec.get("seg", 8))
    raise ValueError(t)


def vertex_names(ob):
    return ["%s_v%d" % (ob.name, i) for i in range(len(ob.data.vertices))]


def emission_mat(c):
    m = bpy.data.materials.new("e")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*c, 1)
    nt.links.new(e.outputs[0], o.inputs["Surface"])
    return m


def diffuse_mat(c):
    m = bpy.data.materials.new("d")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    p = nt.nodes.new("ShaderNodeBsdfPrincipled")
    p.inputs["Base Color"].default_value = (*c, 1)
    p.inputs["Roughness"].default_value = 0.92
    nt.links.new(p.outputs[0], o.inputs["Surface"])
    return m


def white_mat():
    return emission_mat((1, 1, 1))


def depth_mat(near, far):
    m = bpy.data.materials.new("depth")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    cd = nt.nodes.new("ShaderNodeCameraData")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = near
    mr.inputs[2].default_value = far
    mr.inputs[3].default_value = 1.0
    mr.inputs[4].default_value = 0.0
    mr.clamp = True
    nt.links.new(cd.outputs["View Z Depth"], mr.inputs[0])
    nt.links.new(mr.outputs[0], e.inputs["Color"])
    nt.links.new(e.outputs[0], o.inputs["Surface"])
    return m


def set_render(s, path, color_mode="RGBA", depth=8):
    s.render.filepath = os.path.abspath(path)
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = color_mode
    s.render.image_settings.color_depth = str(depth)
    s.render.image_settings.compression = 15
    bpy.ops.render.render(write_still=True)


def build_one(name, spec, out):
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    objs = []
    for part in spec["parts"]:
        ob = build_part(part)
        objs.extend(ob if isinstance(ob, list) else [ob])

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

    pts = []
    for ob in objs:
        pts.extend(ob.matrix_world @ v.co for v in ob.data.vertices)

    def project(p):
        q = cam.matrix_world.inverted() @ p
        return W * 0.5 + q.x * PPU, H * 0.5 - q.y * PPU

    for _ in range(10):
        bpy.context.view_layer.update()
        xy = [project(p) for p in pts]
        cx = (min(x for x, y in xy) + max(x for x, y in xy)) * 0.5
        maxy = max(y for x, y in xy)
        dx = W * 0.5 - cx
        dy = (H - 1) - maxy
        if abs(dx) < 0.25 and abs(dy) < 0.25:
            break
        cam.location = cam.location - right * (dx / PPU) + up * (dy / PPU)

    bpy.context.view_layer.update()
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 16
    s.cycles.use_denoising = True
    s.render.film_transparent = True
    s.render.resolution_x, s.render.resolution_y = W, H
    s.render.resolution_percentage = 100
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"

    em = {}
    for ob in objs:
        key = tuple(round(v, 4) for v in ob["p3color"])
        if key not in em:
            em[key] = emission_mat(key)
        ob.data.materials.clear()
        ob.data.materials.append(em[key])
    set_render(s, os.path.join(out, "block.png"))

    sun_data = bpy.data.lights.new("sun", "SUN")
    sun_data.energy = 3.0
    sun_data.angle = math.radians(12)
    sun = bpy.data.objects.new("sun", sun_data)
    s.collection.objects.link(sun)
    sun.rotation_mode = "QUATERNION"
    sun.rotation_quaternion = Vector((-1, 1, -1)).to_track_quat("-Z", "Y")
    s.world = bpy.data.worlds.new("w")
    s.world.use_nodes = True
    bg = s.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.86, 0.86, 0.86, 1)
    bg.inputs[1].default_value = 0.35

    dm = {}
    for ob in objs:
        key = tuple(round(v, 4) for v in ob["p3color"])
        if key not in dm:
            dm[key] = diffuse_mat(key)
        ob.data.materials.clear()
        ob.data.materials.append(dm[key])
    set_render(s, os.path.join(out, "render.png"))

    wm = white_mat()
    for ob in objs:
        ob.data.materials.clear()
        ob.data.materials.append(wm)
    set_render(s, os.path.join(out, "sil.png"))

    inv = cam.matrix_world.inverted()
    depths = [-(inv @ p).z for p in pts]
    near, far = min(depths) - 0.02, max(depths) + 0.02
    dep = depth_mat(near, far)
    for ob in objs:
        ob.data.materials.clear()
        ob.data.materials.append(dep)
    set_render(s, os.path.join(out, "depth.png"), "BW", 8)

    verts = []
    planes = []
    for ob in objs:
        names = vertex_names(ob)
        for n, v in zip(names, ob.data.vertices):
            w = ob.matrix_world @ v.co
            verts.append({"name": n, "world": [round(c, 6) for c in w]})
        for poly in ob.data.polygons:
            planes.append({"name": ob.name, "vertex_names": [names[i] for i in poly.vertices]})

    data = {
        "name": name, "spec": "Tools/r42_p3_specs.py", "canvas": [W, H],
        "pixels_per_unit": PPU, "footprint_world": spec["footprint"], "kind": spec["kind"],
        "part_count": len(objs),
        "camera_position": [round(v, 6) for v in cam.location],
        "camera_matrix_world": [round(v, 8) for row in cam.matrix_world for v in row],
        "depth_range": [round(near, 4), round(far, 4)],
        "vertices": verts, "planes": planes,
    }
    json.dump(data, open(os.path.join(out, "camera.json"), "w", encoding="utf-8"),
              ensure_ascii=False, indent=2)
    print("DONE", name, len(objs), "parts", len(verts), "verts")


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    names = list(SPECS) if args == ["all"] else args
    for name in names:
        build_one(name, SPECS[name], os.path.join(ROOT, "ArtSource/R42Structures", name))


if __name__ == "__main__":
    main()
