# -*- coding: utf-8 -*-
"""R49B: Resident_02 / Shop_1 / Tower 3D blockouts at the 2:1 game camera.
Usage: blender.exe -b --python Tools/blender_r49_types.py -- [kind ...]
"""
import bpy, math, os, sys, json
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
OUTBASE = os.path.join(ROOT, "ArtSource", "R49BTypes")
TEX = os.path.join(OUTBASE, "textures")
W, H, PPU = 640, 800, 500.0

WOOD = (0.52, 0.34, 0.19)
WOOD_DARK = (0.40, 0.25, 0.14)
PALE = (0.52, 0.44, 0.30)
STONE = (0.62, 0.55, 0.47)
DARK = (0.045, 0.038, 0.032)
WARM = (1.0, 0.66, 0.30)
CRYSTAL = (0.35, 0.75, 1.0)
FLAG = (0.62, 0.12, 0.10)
VEG_G = (0.30, 0.52, 0.22)
VEG_O = (0.82, 0.48, 0.14)

def mat_flat(name, rgb, rough=0.85, emit=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = emit
    return m

def mat_image(name, file, rough=0.85, normal=None, coord="UV", scale=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes.get("Principled BSDF")
    b.inputs["Roughness"].default_value = rough
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(TEX, file), check_existing=True)
    tex.extension = "REPEAT"
    if coord == "OBJ":
        tex.projection = "BOX"
        tex.projection_blend = 0.2
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        nt.links.new(mp.outputs["Vector"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], b.inputs["Base Color"])
    if normal and os.path.exists(os.path.join(TEX, normal)):
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(os.path.join(TEX, normal), check_existing=True)
        ntex.image.colorspace_settings.name = "Non-Color"
        ntex.extension = "REPEAT"
        if coord == "OBJ":
            ntex.projection = "BOX"
            ntex.projection_blend = 0.2
            nt.links.new(mp.outputs["Vector"], ntex.inputs["Vector"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 0.8
        nt.links.new(ntex.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    return m

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 64
    s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = W, H
    s.render.resolution_percentage = 100
    s.render.film_transparent = True
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.view_settings.exposure = 0
    s.view_settings.gamma = 1
    w = bpy.data.worlds.new("World")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.34, 0.40, 0.48, 1)
    bg.inputs[1].default_value = 0.55
    s.world = w
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.2
    sun.angle = math.radians(6)
    sun.color = (1.0, 0.93, 0.82)
    so = bpy.data.objects.new("Sun", sun)
    bpy.context.collection.objects.link(so)
    so.rotation_mode = "QUATERNION"
    so.rotation_quaternion = Vector((-0.55, -0.50, 0.68)).normalized().to_track_quat("Z", "Y")
    return s

def box(name, loc, dim, mat, rot=None, bevel=0.004):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object
    o.name = name
    o.dimensions = dim
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if rot:
        o.rotation_euler = rot
    o.data.materials.append(mat)
    if bevel:
        bm = o.modifiers.new("bev", "BEVEL")
        bm.width = bevel
        bm.segments = 2
    return o

def beam(name, p1, p2, w, t, mat):
    p1, p2 = Vector(p1), Vector(p2)
    d = p2 - p1
    bpy.ops.mesh.primitive_cube_add(size=1, location=(p1 + p2) / 2)
    o = bpy.context.object
    o.name = name
    o.dimensions = (w, t, d.length)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = d.to_track_quat("Z", "Y")
    o.data.materials.append(mat)
    return o

def wall_plane(name, p0, p1, z0, z1, mat, tile=0.52):
    v = [(*p0, z0), (*p1, z0), (*p1, z1), (*p0, z1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], [(0, 1, 2, 3)])
    me.update()
    L = (Vector((*p1, 0)) - Vector((*p0, 0))).length
    uv = me.uv_layers.new()
    uvs = [(0, 0), (L / tile, 0), (L / tile, (z1 - z0) / tile), (0, (z1 - z0) / tile)]
    for i, lp in enumerate(me.loops):
        uv.data[lp.index].uv = uvs[i]
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    me.materials.append(mat)
    return o

def quad(name, pts, mat, tile=1.0):
    me = bpy.data.meshes.new(name)
    me.from_pydata(pts, [], [(0, 1, 2, 3)])
    me.update()
    uv = me.uv_layers.new()
    for i, lp in enumerate(me.loops):
        uv.data[lp.index].uv = [(0, 0), (tile, 0), (tile, 1), (0, 1)][i]
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    me.materials.append(mat)
    solid = o.modifiers.new("sol", "SOLIDIFY")
    solid.thickness = 0.01
    return o

def add_window(axis, wall, u, z, w, h, lit, mats, d=0.016):
    if axis == "y":
        c = lambda dep, dim: ((u, wall - dep, z), dim)
    else:
        c = lambda dep, dim: ((wall + dep, u, z), dim)
    box("frame", *c(d / 2, (w + 0.022, d, h + 0.022)), mats["pale"], bevel=0.002)
    box("inner", *c(d + 0.002, (w, 0.006, h)), mats["dark"], bevel=0)
    box("glass", *c(d + 0.009, (w - 0.012, 0.004, h - 0.012)), mats["warm" if lit else "cool"], bevel=0)
    if axis == "y":
        box("mull_v", (u, wall - d - 0.012, z), (0.012, 0.006, h - 0.01), mats["pale"], bevel=0)
        box("mull_h", (u, wall - d - 0.012, z), (w - 0.01, 0.006, 0.012), mats["pale"], bevel=0)
        box("sill", (u, wall - 0.022, z - h / 2 - 0.014), (w + 0.06, 0.044, 0.018), mats["pale"], bevel=0.002)
    else:
        box("mull_v", (wall + d + 0.012, u, z), (0.006, 0.012, h - 0.01), mats["pale"], bevel=0)
        box("mull_h", (wall + d + 0.012, u, z), (0.006, w - 0.01, 0.012), mats["pale"], bevel=0)
        box("sill", (wall + 0.022, u, z - h / 2 - 0.014), (0.044, w + 0.06, 0.018), mats["pale"], bevel=0.002)

def add_door(axis, wall, u, z0, w, h, mats, steps=0):
    if axis == "y":
        box("door_frame", (u, wall - 0.012, z0 + h / 2), (w + 0.04, 0.024, h + 0.035), mats["pale"], bevel=0.003)
        box("door_leaf", (u, wall - 0.026, z0 + h / 2), (w, 0.02, h), mats["door"], bevel=0.002)
        for k in range(3):
            box("door_board", (u - w / 2 + 0.03 + k * (w - 0.06) / 2, wall - 0.038, z0 + h / 2), (0.006, 0.006, h - 0.02), mats["wood_dark"], bevel=0)
        box("handle", (u + w / 2 - 0.03, wall - 0.045, z0 + h * 0.45), (0.016, 0.012, 0.016), mats["dark"], bevel=0.004)
        for i in range(steps):
            yy = wall - 0.06 - i * 0.05
            box("step", (u, yy, z0 - 0.02 - i * 0.045), (w + 0.06, 0.07, 0.045), mats["pale"], bevel=0.004)

def hip_roof(name, hx, hy, eave, apex, over, top, under, tile=0.5):
    E, F = hx + over, hy + over
    corners = [(-E, -F), (E, -F), (E, F), (-E, F)]
    verts = [(x, y, eave) for x, y in corners] + [(0, 0, apex), (0, 0, apex - 0.05)]
    faces = [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4),
             (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    uv = me.uv_layers.new()
    slope = math.hypot((E + F) / 2, apex - eave)
    for poly in me.polygons:
        loops = list(poly.loop_indices)
        if poly.index < 4:
            uv.data[loops[0]].uv = (0, 0)
            uv.data[loops[1]].uv = (2 * E / tile, 0)
            uv.data[loops[2]].uv = (E / tile, slope / tile)
        else:
            for li in loops:
                uv.data[li].uv = (0, 0)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    me.materials.append(top)
    me.materials.append(under)
    for poly in me.polygons:
        if poly.index >= 4:
            poly.material_index = 1
    for i in range(4):
        a = Vector((*corners[i], eave))
        b = Vector((*corners[(i + 1) % 4], eave))
        beam("fascia", a, b, 0.02, 0.03, under)
        beam("hip", a, (0, 0, apex + 0.012), 0.022, 0.018, under)
    return o

def gable_roof(name, hx, hy, eave, apex, over, top, under, tile=0.5):
    E, F = hx + over, hy + over
    v = [(-E, -F, eave), (E, -F, eave), (E, F, eave), (-E, F, eave),
         (-E, 0, apex), (E, 0, apex)]
    f = [(0, 1, 5, 4), (3, 2, 5, 4), (0, 4, 3), (1, 2, 5), (0, 3, 2, 1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], f)
    me.update()
    uv = me.uv_layers.new()
    slope = math.hypot(F, apex - eave)
    for poly in me.polygons:
        loops = list(poly.loop_indices)
        if poly.index == 0:
            for li, uvv in zip(loops, [(0, 0), (2 * E / tile, 0), (2 * E / tile, slope / tile), (0, slope / tile)]):
                uv.data[li].uv = uvv
        elif poly.index == 1:
            for li, uvv in zip(loops, [(0, 0), (2 * E / tile, 0), (2 * E / tile, slope / tile), (0, slope / tile)]):
                uv.data[li].uv = uvv
        else:
            for li in loops:
                uv.data[li].uv = (0, 0)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    me.materials.append(top)
    me.materials.append(under)
    for poly in me.polygons:
        if poly.index >= 2:
            poly.material_index = 1
    beam("ridge", (-E, 0, apex), (E, 0, apex), 0.05, 0.05, under)
    for yy in (-F, F):
        beam("eave", (-E, yy, eave), (E, yy, eave), 0.02, 0.04, under)
    return o

def build_resident02(m):
    for x in (-0.28, 0.28):
        for y in (-0.28, 0.28):
            box("stilt", (x, y, 0.20), (0.05, 0.05, 0.40), m["wood_dark"])
    for y in (-0.28, 0.28):
        beam("brace", (-0.22, y, 0.10), (0.22, y, 0.32), 0.03, 0.02, m["wood"])
    box("deck", (0, 0, 0.43), (0.72, 0.72, 0.06), m["wood"], bevel=0.006)
    box("lower_room", (0, 0.08, 0.60), (0.60, 0.34, 0.30), m["wood_dark"], bevel=0.002)
    wall_plane("lower_front", (-0.30, -0.0805), (0.30, -0.0805), 0.46, 0.75, m["wood"])
    wall_plane("lower_right", (0.3005, -0.08), (0.3005, 0.25), 0.46, 0.75, m["wood"])
    box("upper_body", (0, 0, 0.86), (0.64, 0.56, 0.22), m["wood_dark"], bevel=0.002)
    wall_plane("upper_front", (-0.32, -0.2805), (0.32, -0.2805), 0.75, 0.97, m["wood"])
    wall_plane("upper_right", (0.3205, -0.28), (0.3205, 0.28), 0.75, 0.97, m["wood"])
    for x in (-0.30, 0.30):
        for y in (-0.31, 0.31):
            box("post", (x, y, 0.60), (0.05, 0.05, 0.34), m["wood_dark"])
    for x in (-0.16, 0.00, 0.16):
        box("railpost", (x, -0.31, 0.52), (0.03, 0.03, 0.16), m["wood"])
    box("rail", (0, -0.31, 0.60), (0.62, 0.03, 0.035), m["wood"])
    add_window("y", -0.2805, -0.08, 0.86, 0.18, 0.14, True, m)
    add_window("x", 0.3205, -0.02, 0.86, 0.18, 0.14, True, m)
    add_window("x", 0.3005, 0.04, 0.60, 0.16, 0.13, False, m)
    box("doorway", (0.10, -0.085, 0.60), (0.16, 0.02, 0.28), m["dark"], bevel=0)
    for x in (-0.25, -0.17):
        beam("ladder_rail", (x, -0.54, 0.02), (x, -0.34, 0.46), 0.028, 0.028, m["wood"])
    for i in range(6):
        t = 0.12 + i * 0.15
        p1 = (-0.25, -0.54 + 0.20 * t, 0.02 + 0.44 * t)
        p2 = (-0.17, -0.54 + 0.20 * t, 0.02 + 0.44 * t)
        beam("rung", p1, p2, 0.022, 0.022, m["wood"])
    box("lantern_bar", (0.24, -0.34, 0.62), (0.14, 0.02, 0.02), m["wood_dark"], bevel=0)
    box("lantern", (0.26, -0.34, 0.55), (0.07, 0.07, 0.10), m["warm"], bevel=0.004)
    gable_roof("roof", 0.34, 0.30, 1.00, 1.28, 0.08, m["thatch"], m["wood_dark"])

def build_shop1(m):
    box("foundation", (0, 0, 0.05), (0.84, 0.76, 0.10), m["stone"], bevel=0.01)
    box("body", (0, 0, 0.39), (0.76, 0.64, 0.58), m["plaster"], bevel=0.002)
    box("wainscot", (0, 0, 0.20), (0.78, 0.66, 0.20), m["teal"], bevel=0.002)
    wall_plane("front_up", (-0.38, -0.3205), (0.38, -0.3205), 0.30, 0.66, m["plaster"])
    wall_plane("right_up", (0.3805, -0.32), (0.3805, 0.32), 0.30, 0.66, m["plaster"])
    wall_plane("front_low", (-0.39, -0.3305), (0.39, -0.3305), 0.10, 0.30, m["teal"])
    wall_plane("right_low", (0.3905, -0.33), (0.3905, 0.33), 0.10, 0.30, m["teal"])
    add_door("y", -0.3205, -0.16, 0.10, 0.18, 0.30, m, steps=2)
    add_window("x", 0.3805, 0.02, 0.38, 0.18, 0.14, True, m)
    add_window("y", -0.3205, 0.18, 0.38, 0.16, 0.13, True, m)
    quad("awning_f", [(-0.32, -0.32, 0.56), (0.32, -0.32, 0.56), (0.32, -0.48, 0.46), (-0.32, -0.48, 0.46)], m["awning"], tile=1.0)
    quad("awning_r", [(0.38, -0.32, 0.56), (0.38, 0.30, 0.56), (0.54, 0.30, 0.46), (0.54, -0.32, 0.46)], m["awning"], tile=1.0)
    for x in (-0.32, 0.32):
        box("awn_post", (x, -0.46, 0.23), (0.025, 0.025, 0.46), m["wood"], bevel=0)
    box("counter", (0.08, -0.46, 0.22), (0.40, 0.16, 0.12), m["wood"], bevel=0.004)
    for i, (x, y, z) in enumerate(((-0.22, -0.48, 0.10), (0.30, -0.50, 0.10), (0.28, -0.44, 0.35))):
        box("crate", (x, y, z + 0.07), (0.15, 0.13, 0.14), m["wood"], bevel=0.004)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=0.035, location=(x, y, z + 0.17))
        sp = bpy.context.object
        sp.data.materials.append(m["veg_g" if i % 2 == 0 else "veg_o"])
    box("sign", (0, -0.44, 0.50), (0.34, 0.02, 0.10), m["green"], bevel=0.004)
    hip_roof("roof", 0.38, 0.32, 0.68, 1.06, 0.02, m["green"], m["wood_dark"])

def build_tower(m):
    box("plinth", (0, 0, 0.03), (0.60, 0.60, 0.06), m["stone"], bevel=0.006)
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam("leg", (sx * 0.28, sy * 0.28, 0.06), (sx * 0.14, sy * 0.14, 0.60), 0.028, 0.028, m["wood_dark"])
    for y in (-0.21, 0.21):
        beam("xbrace", (-0.21, y, 0.18), (0.21, y, 0.42), 0.018, 0.018, m["wood"])
        beam("xbrace", (0.21, y, 0.18), (-0.21, y, 0.42), 0.018, 0.018, m["wood"])
    for x in (-0.21, 0.21):
        beam("xbrace", (x, -0.21, 0.18), (x, 0.21, 0.42), 0.018, 0.018, m["wood"])
        beam("xbrace", (x, 0.21, 0.18), (x, -0.21, 0.42), 0.018, 0.018, m["wood"])
    box("deck", (0, 0, 0.60), (0.42, 0.42, 0.05), m["wood"], bevel=0.005)
    for x in (-0.19, 0.19):
        for y in (-0.19, 0.19):
            box("railpost", (x, y, 0.64), (0.028, 0.028, 0.12), m["wood"])
    for z in (0.74, 0.67):
        for y in (-0.19, 0.19):
            box("rail", (0, y, z), (0.38, 0.02, 0.02), m["wood"], bevel=0)
        for x in (-0.19, 0.19):
            box("rail", (x, 0, z), (0.02, 0.38, 0.02), m["wood"], bevel=0)
    box("pedestal", (0, 0, 0.68), (0.12, 0.12, 0.07), m["wood_dark"], bevel=0.004)
    v = [(0, 0, 0.95), (0.09, 0, 0.82), (0, 0.09, 0.82), (-0.09, 0, 0.82), (0, -0.09, 0.82), (0, 0, 0.70)]
    f = [(0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1), (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4)]
    me = bpy.data.meshes.new("crystal_diamond")
    me.from_pydata(v, [], f)
    me.update()
    o = bpy.data.objects.new("crystal_diamond", me)
    bpy.context.collection.objects.link(o)
    me.materials.append(m["crystal"])
    bpy.ops.mesh.primitive_torus_add(major_radius=0.11, minor_radius=0.012, major_segments=24, minor_segments=8, location=(0, 0, 0.82))
    ring = bpy.context.object
    ring.data.materials.append(m["trim"])
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.009, depth=0.20, location=(0.13, 0.04, 0.78))
    pole = bpy.context.object
    pole.data.materials.append(m["wood_dark"])
    box("flag", (0.20, 0.04, 0.86), (0.13, 0.009, 0.08), m["flag"], bevel=0)
    for i, x in enumerate((0.14, 0.18)):
        beam("charm", (x, -0.18, 0.60), (x, -0.18, 0.50), 0.006, 0.006, m["trim"])
        box("charm_bead", (x, -0.18, 0.48), (0.026, 0.026, 0.04), m["crystal"] if i == 0 else m["trim"], bevel=0)

BUILDERS = {
    "resident02": (build_resident02, (0.32, -0.32, 0.0), 0.85),
    "shop1": (build_shop1, (0.42, -0.38, 0.0), 0.80),
    "tower": (build_tower, (0.30, -0.30, 0.0), 0.60),
}

def setup_camera(s, near):
    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = H / PPU
    cam = bpy.data.objects.new("cam", cam_data)
    bpy.context.collection.objects.link(cam)
    s.camera = cam
    cam.rotation_euler = (math.radians(60), 0, math.radians(45))
    rot = cam.rotation_euler.to_matrix()
    fwd, right, up = rot @ Vector((0, 0, -1)), rot @ Vector((1, 0, 0)), rot @ Vector((0, 1, 0))
    cam.location = Vector((0, 0, 0.8)) - fwd * 4.0
    def project(p):
        q = cam.matrix_world.inverted() @ Vector(p)
        return W * 0.5 + q.x * PPU, H * 0.5 - q.y * PPU
    target = (320.0, 769.9)
    for _ in range(8):
        bpy.context.view_layer.update()
        x, y = project(near)
        dx, dy = target[0] - x, target[1] - y
        if abs(dx) < 0.2 and abs(dy) < 0.2:
            break
        cam.location = cam.location - right * (dx / PPU) + up * (dy / PPU)
    return cam, project

def emission_white():
    m = bpy.data.materials.new("pass_white")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (1, 1, 1, 1)
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m

def depth_mat(near, far):
    m = bpy.data.materials.new("pass_depth")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    cd = nt.nodes.new("ShaderNodeCameraData")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = near
    mr.inputs[2].default_value = far
    mr.inputs[3].default_value = 1.0
    mr.inputs[4].default_value = 0.0
    mr.clamp = True
    nt.links.new(cd.outputs["View Z Depth"], mr.inputs[0])
    nt.links.new(mr.outputs[0], em.inputs["Color"])
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m

def set_all(s, mat):
    saved = []
    for o in s.objects:
        if o.type != "MESH":
            continue
        saved.append((o, [m for m in o.data.materials]))
        o.data.materials.clear()
        o.data.materials.append(mat)
    return saved

def restore(saved):
    for o, mats in saved:
        o.data.materials.clear()
        for m in mats:
            o.data.materials.append(m)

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
    saved = set_all(s, depth_mat(near, far))
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bg.inputs[1].default_value = 0.0
    s.render.filepath = os.path.join(out, prefix + "_depth.png")
    bpy.ops.render.render(write_still=True)
    restore(saved)
    white = emission_white()
    saved = set_all(s, white)
    s.render.use_freestyle = True
    vl = s.view_layers[0]
    fs = vl.freestyle_settings
    for l in list(fs.linesets):
        fs.linesets.remove(l)
    ls = fs.linesets.new("lines")
    ls.select_silhouette = True
    ls.select_crease = True
    ls.select_border = True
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
    restore(saved)
    s.render.film_transparent = True
    bg.inputs[0].default_value = (0.34, 0.40, 0.48, 1)
    bg.inputs[1].default_value = 0.55

def make_mats():
    m = {
        "wood": mat_flat("wood", WOOD),
        "wood_dark": mat_flat("wood_dark", WOOD_DARK),
        "pale": mat_flat("pale", PALE),
        "stone": mat_flat("stone", STONE),
        "dark": mat_flat("dark", DARK),
        "door": mat_flat("door", WOOD_DARK),
        "warm": mat_flat("warm", WARM, emit=1.8),
        "cool": mat_flat("cool", (0.70, 0.78, 0.62), emit=0.5),
        "thatch": mat_flat("thatch", (0.38, 0.58, 0.54)),
        "green": mat_flat("green", (0.18, 0.38, 0.28)),
        "plaster": mat_flat("plaster", (0.83, 0.72, 0.52)),
        "teal": mat_flat("teal", (0.20, 0.41, 0.41)),
        "awning": mat_flat("awning", (0.70, 0.30, 0.24)),
        "crystal": mat_flat("crystal", CRYSTAL, emit=0.9),
        "trim": mat_flat("trim", (0.30, 0.32, 0.34), rough=0.5),
        "flag": mat_flat("flag", FLAG),
        "veg_g": mat_flat("veg_g", VEG_G),
        "veg_o": mat_flat("veg_o", VEG_O),
    }
    for key, file, nrm, coord, scale in (("wood", "wood.png", "wood_n.png", "UV", 1),
                                         ("stone", "stone.png", "stone_n.png", "OBJ", 3.2),
                                         ("thatch", "thatch.png", "thatch_n.png", "UV", 1),
                                         ("green", "green.png", "green_n.png", "UV", 1),
                                         ("plaster", "plaster.png", "plaster_n.png", "UV", 1),
                                         ("teal", "teal.png", "teal_n.png", "UV", 1),
                                         ("awning", "awning.png", "awning_n.png", "UV", 1)):
        if os.path.exists(os.path.join(TEX, file)):
            m[key] = mat_image(key, file, normal=nrm, coord=coord, scale=scale)
    return m

def run(kind):
    out = os.path.join(OUTBASE, kind)
    os.makedirs(out, exist_ok=True)
    s = reset()
    m = make_mats()
    fn, near, footprint = BUILDERS[kind]
    fn(m)
    cam, project = setup_camera(s, near)
    s.render.filepath = os.path.join(out, kind + "_color.png")
    bpy.ops.render.render(write_still=True)
    render_passes(s, cam, out, kind)
    corner = project(near)
    info = {"canvas": [W, H], "ppu": PPU, "pivot": [0.5, round((H - corner[1]) / H, 6)],
            "ground_anchor_px": [round(corner[0], 2), round(corner[1], 2)],
            "footprint": footprint, "kind": kind,
            "camera": {"rot_x": 60, "rot_z": 45, "ortho": H / PPU}}
    with open(os.path.join(out, "anchors.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, ensure_ascii=False, indent=2)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, kind + ".blend"))
    print("DONE", kind, json.dumps(info))

if __name__ == "__main__":
    args = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    for k in (args or list(BUILDERS)):
        run(k)
