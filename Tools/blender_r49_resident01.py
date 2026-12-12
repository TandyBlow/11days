# -*- coding: utf-8 -*-
"""Resident_01 3D pilot: build, texture, render sprite at the game 2:1 camera.
Usage: blender.exe -b --python Tools/blender_r49_resident01.py -- [--flat]
Outputs ArtSource/R49Resident01/.
"""
import bpy, math, os, sys, json
from mathutils import Vector, Matrix

ROOT = "D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource", "R49Resident01")
TEX = os.path.join(OUT, "textures")
W, H, PPU = 640, 800, 500.0
FLAT = "--flat" in sys.argv

# palette sampled from Resident_01_final.png
WOOD = (0.52, 0.34, 0.19)
WOOD_DARK = (0.40, 0.25, 0.14)
PALE = (0.52, 0.44, 0.30)
TRIM = (0.45, 0.30, 0.16)
SLATE = (0.20, 0.24, 0.34)
STONE = (0.62, 0.55, 0.47)
DARK = (0.045, 0.038, 0.032)
POT = (0.55, 0.27, 0.13)
GLASS_WARM = (1.0, 0.66, 0.30)
GLASS_COOL = (0.70, 0.78, 0.62)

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

def window(face, u, z, w, h, lit, mats):
    # face 'front' (y=-0.4) or 'right' (x=+0.4)
    d = 0.016
    if face == "front":
        c = lambda dep, dim: ((u, -0.4 - dep, z), dim)
        frame = box("frame", *c(d / 2, (w + 0.022, d, h + 0.022)), mats["pale"], bevel=0.002)
        inner = box("inner", *c(d + 0.002, (w, 0.006, h)), mats["dark"], bevel=0)
        glass = box("glass", *c(d + 0.009, (w - 0.012, 0.004, h - 0.012)), mats["warm" if lit else "cool"], bevel=0)
        box("mull_v", (u, -0.4 - d - 0.012, z), (0.012, 0.006, h - 0.01), mats["pale"], bevel=0)
        box("mull_h", (u, -0.4 - d - 0.012, z), (w - 0.01, 0.006, 0.012), mats["pale"], bevel=0)
        box("sill", (u, -0.4 - 0.022, z - h / 2 - 0.014), (w + 0.06, 0.044, 0.018), mats["pale"], bevel=0.002)
    else:
        c = lambda dep, dim: ((0.4 + dep, u, z), dim)
        frame = box("frame", *c(d / 2, (d, w + 0.022, h + 0.022)), mats["pale"], bevel=0.002)
        inner = box("inner", *c(d + 0.002, (0.006, w, h)), mats["dark"], bevel=0)
        glass = box("glass", *c(d + 0.009, (0.004, w - 0.012, h - 0.012)), mats["warm" if lit else "cool"], bevel=0)
        box("mull_v", (0.4 + d + 0.012, u, z), (0.006, 0.012, h - 0.01), mats["pale"], bevel=0)
        box("mull_h", (0.4 + d + 0.012, u, z), (0.006, w - 0.01, 0.012), mats["pale"], bevel=0)
        box("sill", (0.4 + 0.022, u, z - h / 2 - 0.014), (0.044, w + 0.06, 0.018), mats["pale"], bevel=0.002)

def build(mats):
    # foundation and wall body
    box("foundation", (0, 0, 0.05), (0.86, 0.86, 0.10), mats["stone"], bevel=0.012)
    box("wall_body", (0, 0, 0.425), (0.79, 0.79, 0.65), mats["wood_dark"], bevel=0.002)
    # facades
    wall_plane("wall_front", (-0.4, -0.4005), (0.4, -0.4005), 0.10, 0.75, mats["wood"])
    wall_plane("wall_right", (0.4005, -0.4), (0.4005, 0.4), 0.10, 0.75, mats["wood"])
    wall_plane("wall_back", (0.4, 0.4005), (-0.4, 0.4005), 0.10, 0.75, mats["wood"])
    wall_plane("wall_left", (-0.4005, 0.4), (-0.4005, -0.4), 0.10, 0.75, mats["wood"])
    # sill, mid rail, top plate on all four sides
    for side in range(4):
        for z, hh, ww in ((0.135, 0.06, 0.032), (0.42, 0.045, 0.024), (0.73, 0.06, 0.032)):
            if side in (0, 2):
                box("rail", (0, -0.4 if side == 0 else 0.4, z), (0.84, ww, hh), mats["wood_dark"], bevel=0.003)
            else:
                box("rail", (0.4 if side == 1 else -0.4, 0, z), (ww, 0.84, hh), mats["wood_dark"], bevel=0.003)
    # corner posts
    for x in (-0.4, 0.4):
        for y in (-0.4, 0.4):
            near = (x > 0 and y < 0)
            box("post", (x, y, 0.425), (0.06, 0.06, 0.65), mats["pale" if near else "wood_dark"], bevel=0.005)
    # knee braces on visible facades
    for u in (-0.31, 0.31):
        beam("brace_f", (u, -0.415, 0.42), (u * 1.08, -0.415, 0.70), 0.035, 0.02, mats["wood"])
    for u in (-0.31, 0.31):
        beam("brace_r", (0.415, u, 0.42), (0.415, u * 1.08, 0.70), 0.035, 0.02, mats["wood"])
    # door and steps (front)
    dx = 0.06
    box("door_frame", (dx, -0.4 - 0.012, 0.295), (0.19, 0.024, 0.27), mats["pale"], bevel=0.003)
    box("door_leaf", (dx, -0.4 - 0.026, 0.295), (0.15, 0.02, 0.25), mats["door"], bevel=0.002)
    for k in range(4):
        box("door_board", (dx - 0.055 + k * 0.037, -0.4 - 0.038, 0.295), (0.006, 0.006, 0.24), mats["wood_dark"], bevel=0)
    box("handle", (dx + 0.05, -0.4 - 0.045, 0.30), (0.018, 0.012, 0.018), mats["dark"], bevel=0.004)
    for i, (z0, y_out) in enumerate(((0.0, 0.485), (0.055, 0.462), (0.11, 0.44))):
        box("step", (dx, -0.4 - (y_out - 0.4) / 2, z0 + 0.0275), (0.20, y_out - 0.4, 0.055), mats["pale"], bevel=0.004)
    # windows
    window("front", -0.16, 0.30, 0.22, 0.16, False, mats)
    window("front", 0.16, 0.60, 0.20, 0.15, True, mats)
    window("right", 0.06, 0.30, 0.20, 0.16, True, mats)
    window("right", -0.10, 0.60, 0.20, 0.15, True, mats)
    window("right", -0.25, 0.60, 0.085, 0.13, True, mats)
    # roof solid
    E = 0.43
    ze, zp, zb = 0.75, 1.365, 1.30
    corners = [(-E, -E), (E, -E), (E, E), (-E, E)]
    verts = [(x, y, ze) for x, y in corners] + [(0, 0, zp), (0, 0, zb)]
    faces = [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4),
             (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
    me = bpy.data.meshes.new("roof")
    me.from_pydata(verts, [], faces)
    me.update()
    uv = me.uv_layers.new()
    slope = math.hypot(E * math.sqrt(2) / 2, zp - ze)
    for poly in me.polygons:
        loops = list(poly.loop_indices)
        if poly.index < 4:
            uv.data[loops[0]].uv = (0.0, 0.0)
            uv.data[loops[1]].uv = (2 * E / 0.5, 0.0)
            uv.data[loops[2]].uv = (E / 0.5, slope / 0.5)
        else:
            for li in loops:
                uv.data[li].uv = (0.0, 0.0)
    o = bpy.data.objects.new("roof", me)
    bpy.context.collection.objects.link(o)
    me.materials.append(mats["slate"])
    me.materials.append(mats["wood_dark"])
    for poly in me.polygons:
        if poly.index >= 4:
            poly.material_index = 1
    # fascia and hip caps
    for i in range(4):
        a = Vector((*corners[i], ze))
        b = Vector((*corners[(i + 1) % 4], ze))
        beam("fascia", a, b, 0.018, 0.028, mats["trim"])
        beam("hip", a, (0, 0, zp + 0.012), 0.02, 0.016, mats["wood_dark"])
    # chimneys
    box("chimney_l", (-0.14, -0.22, 1.13), (0.16, 0.16, 0.50), mats["stone"], bevel=0.006)
    box("chimney_l_cap", (-0.14, -0.22, 1.395), (0.20, 0.20, 0.035), mats["stone"], bevel=0.006)
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.058, depth=0.09, location=(-0.14, -0.22, 1.44))
    pot = bpy.context.object
    pot.data.materials.append(mats["pot"])
    box("chimney_r", (0.16, 0.10, 1.15), (0.16, 0.16, 0.36), mats["stone"], bevel=0.006)
    box("chimney_r_cap", (0.16, 0.10, 1.345), (0.19, 0.19, 0.035), mats["stone"], bevel=0.006)
    box("chimney_r_top", (0.16, 0.10, 1.375), (0.11, 0.11, 0.03), mats["stone"], bevel=0.004)

def setup_camera(s):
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
    target = (320.0, 769.9)  # footprint near corner, 30px bottom margin
    for _ in range(8):
        bpy.context.view_layer.update()
        x, y = project((0.4, -0.4, 0.0))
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

def render_passes(s, cam):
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
    s.render.filepath = os.path.join(OUT, "resident01_depth.png")
    bpy.ops.render.render(write_still=True)
    restore(saved)
    white = emission_white()
    saved = set_all(s, white)
    # lineart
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
    s.render.filepath = os.path.join(OUT, "resident01_line.png")
    bpy.ops.render.render(write_still=True)
    # silhouette
    s.render.use_freestyle = False
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bg.inputs[1].default_value = 0.0
    s.render.filepath = os.path.join(OUT, "resident01_sil.png")
    bpy.ops.render.render(write_still=True)
    restore(saved)
    s.render.film_transparent = True
    s.render.use_freestyle = False
    bg.inputs[0].default_value = (0.34, 0.40, 0.48, 1)
    bg.inputs[1].default_value = 0.55

def main():
    s = reset()
    mats = {
        "wood": mat_flat("wood", WOOD),
        "wood_dark": mat_flat("wood_dark", WOOD_DARK),
        "pale": mat_flat("pale", PALE),
        "trim": mat_flat("trim", TRIM),
        "slate": mat_flat("slate", SLATE, rough=0.65),
        "stone": mat_flat("stone", STONE),
        "dark": mat_flat("dark", DARK),
        "pot": mat_flat("pot", POT, rough=0.7),
        "door": mat_flat("door", WOOD_DARK),
        "warm": mat_flat("warm", GLASS_WARM, emit=1.8),
        "cool": mat_flat("cool", GLASS_COOL, emit=0.5),
    }
    if not FLAT:
        for key, file, nrm, coord, scale in (("wood", "wood.png", "wood_n.png", "UV", 1),
                                             ("slate", "slate.png", "slate_n.png", "UV", 1),
                                             ("stone", "stone.png", "stone_n.png", "OBJ", 3.2),
                                             ("door", "door.png", "door_n.png", "UV", 1)):
            if os.path.exists(os.path.join(TEX, file)):
                mats[key] = mat_image(key, file, normal=nrm, coord=coord, scale=scale)
    build(mats)
    cam, project = setup_camera(s)
    os.makedirs(OUT, exist_ok=True)
    s.render.filepath = os.path.join(OUT, "resident01_color.png")
    bpy.ops.render.render(write_still=True)
    render_passes(s, cam)
    corner = project((0.4, -0.4, 0.0))
    info = {"canvas": [W, H], "ppu": PPU, "pivot": [0.5, round((H - corner[1]) / H, 6)],
            "ground_anchor_px": [round(corner[0], 2), round(corner[1], 2)],
            "footprint": 0.8, "camera": {"rot_x": 60, "rot_z": 45, "ortho": H / PPU},
            "note": "Resident_01 pilot, model @R49"}
    with open(os.path.join(OUT, "anchors.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, ensure_ascii=False, indent=2)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "resident01.blend"))
    print("DONE", s.render.filepath, json.dumps(info))

if __name__ == "__main__":
    main()
