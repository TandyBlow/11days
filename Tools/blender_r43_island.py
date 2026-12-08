# -*- coding: utf-8 -*-
"""R43 P2: rebuild the island as a 3D heightfield from the painting, iso camera + camera UVs.

Usage: blender.exe -b --python Tools/blender_r43_island.py -- geo|render [out_dir]
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
IMG = ROOT + "/Assets/Resources/IslandR21/island_hand.png"
W, H = 2738, 2370
STEP = 8
PLATEAU = 1.0
BEACH_H = 0.22
ORTHO = 31.0
CAM_ROT = (math.radians(60), 0.0, math.radians(45))
UNITY_SCALE = 27.38 / ORTHO


def out_dir():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return args[1] if len(args) > 1 else ROOT + "/ArtSource/R43Island"


def load_masks():
    im = bpy.data.images.load(IMG)
    im.scale(W // STEP, H // STEP)
    px = np.array(im.pixels[:], dtype=np.float32).reshape(H // STEP, W // STEP, 4)[::-1]
    bpy.data.images.remove(im)
    rgb = np.clip(px[..., :3], 0, 1)
    srgb = np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(np.maximum(rgb, 1e-6), 1 / 2.4) - 0.055)
    rgb255 = srgb * 255.0
    alpha = px[..., 3]
    r, g, b = rgb255[..., 0], rgb255[..., 1], rgb255[..., 2]
    land = alpha > 0.5
    grass = (g > r * 1.06) & (g > b * 1.15) & (g > 70)
    sand = (r > 170) & (g > 140) & (b < 150) & (r > b + 55) & ~grass
    h, w = land.shape
    yy, xx = np.mgrid[0:h, 0:w]
    beach_zone = (yy > h * 0.60) & (xx < w * 0.55)
    sand = sand & beach_zone
    rock = land & ~grass & ~sand
    return land, grass, sand, rock, (h, w), rgb255


def distance(mask):
    """Chamfer distance in cells from the mask boundary, propagated over the whole grid."""
    d = np.full(mask.shape, 1e6, np.float32)
    inner = mask & ~np.pad(mask, 1)[1:-1, 1:-1]
    d[inner] = 0
    for _ in range(120):
        before = d.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            shifted = np.roll(np.roll(d, dy, 0), dx, 1)
            if dy == 1: shifted[0, :] = 1e6
            if dy == -1: shifted[-1, :] = 1e6
            if dx == 1: shifted[:, 0] = 1e6
            if dx == -1: shifted[:, -1] = 1e6
            d = np.minimum(d, shifted + (1.4142 if dy and dx else 1.0))
        if np.array_equal(before, d):
            break
    return d


def smoothstep(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def fill_holes(mask):
    """Fill enclosed holes (not connected to the border) of a boolean mask."""
    from collections import deque
    h, w = mask.shape
    reach = np.zeros_like(mask, bool)
    dq = deque()
    for y in range(h):
        for x in (0, w - 1):
            if not mask[y, x] and not reach[y, x]:
                reach[y, x] = True
                dq.append((y, x))
    for x in range(w):
        for y in (0, h - 1):
            if not mask[y, x] and not reach[y, x]:
                reach[y, x] = True
                dq.append((y, x))
    while dq:
        y, x = dq.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and not mask[ny, nx] and not reach[ny, nx]:
                reach[ny, nx] = True
                dq.append((ny, nx))
    return mask | (~mask & ~reach)


def heights(land, grass, sand, rock):
    grass = fill_holes(grass)
    d_land = distance(land)
    d_grass = distance(grass)
    total = np.maximum(d_land + d_grass, 1e-3)
    t = d_land / total  # 0 at coast, 1 at grass edge
    h = np.zeros(land.shape, np.float32)
    h[grass] = PLATEAU
    h[sand] = BEACH_H * smoothstep(t[sand])
    h[rock] = PLATEAU * smoothstep(t[rock])
    h[~land] = -0.25
    # keep the plateau genuinely flat: mask noise must not dent the meadow
    h[land & (d_land > 6) & ~sand] = PLATEAU
    return h


def cam_rays():
    cx, cy, cz = CAM_ROT
    rx = np.array([[1, 0, 0], [0, math.cos(cx), -math.sin(cx)], [0, math.sin(cx), math.cos(cx)]])
    rz = np.array([[math.cos(cz), -math.sin(cz), 0], [math.sin(cz), math.cos(cz), 0], [0, 0, 1]])
    m = rz @ rx
    right, up, fwd = m[:, 0], m[:, 1], -m[:, 2]
    return right, up, fwd


def build(out):
    for name in ("Cube", "Light", "Camera"):
        o = bpy.data.objects.get(name)
        if o is not None:
            bpy.data.objects.remove(o, do_unlink=True)
    land, grass, sand, rock, (h, w), rgb = load_masks()
    hmap = heights(land, grass, sand, rock)
    right, up, fwd = cam_rays()
    cam = np.array([0.0, 0.0, 0.0])
    sx = (np.arange(w) + 0.5) * STEP / W - 0.5
    sy = 0.5 - (np.arange(h) + 0.5) * STEP / H
    verts = []
    index = {}
    colors = []
    for gy in range(h):
        for gx in range(w):
            if not land[gy, gx] and not land[max(0, gy - 1):gy + 2, max(0, gx - 1):gx + 2].any():
                continue
            z = float(hmap[gy, gx])
            u = sx[gx] * ORTHO
            v = sy[gy] * ORTHO * (H / W)
            o = cam + right * u + up * v
            tt = (z - o[2]) / fwd[2]
            p = o + fwd * tt
            index[(gx, gy)] = len(verts)
            verts.append((float(p[0]), float(p[1]), z))
            c = rgb[gy, gx] / 255.0
            colors.append((float(c[0]), float(c[1]), float(c[2]), 1.0))
    faces = []
    face_mats = []
    for gy in range(h - 1):
        for gx in range(w - 1):
            ids = [index.get((gx, gy)), index.get((gx + 1, gy)), index.get((gx + 1, gy + 1)), index.get((gx, gy + 1))]
            if any(i is None for i in ids):
                continue
            corners = [(gx, gy), (gx + 1, gy), (gx + 1, gy + 1), (gx, gy + 1)]
            if any(not land[cy, cx] for cx, cy in corners):
                continue  # keep the mesh inside the painted silhouette
            faces.append(ids)
            if grass[gy, gx] or grass[gy, gx + 1] or grass[gy + 1, gx + 1] or grass[gy + 1, gx]:
                face_mats.append(0)
            elif sand[gy, gx] or sand[gy + 1, gx + 1] or sand[gy, gx + 1] or sand[gy + 1, gx]:
                face_mats.append(2)
            else:
                face_mats.append(1)
    mesh = bpy.data.meshes.new("IslandMesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("Island", mesh)
    bpy.context.collection.objects.link(obj)
    for i, mat_name in enumerate(("Grass", "Rock", "Sand", "Skirt")):
        m = bpy.data.materials.new(mat_name)
        m.use_nodes = True
        m.diffuse_color = [(0.42, 0.62, 0.25, 1), (0.55, 0.50, 0.42, 1), (0.86, 0.79, 0.52, 1), (0.30, 0.35, 0.40, 1)][i]
        mesh.materials.append(m)
    for f, mi in zip(mesh.polygons, face_mats):
        f.material_index = mi
    # camera-projected UVs: the pixel each vertex was inverse-projected from
    uv = mesh.uv_layers.new(name="PaintUV")
    coords = {vi: ((gx + 0.5) * STEP / W, 1.0 - (gy + 0.5) * STEP / H) for (gx, gy), vi in index.items()}
    for loop in mesh.loops:
        uv.data[loop.index].uv = coords[loop.vertex_index]
    col = mesh.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="POINT")
    for i, c in enumerate(colors):
        col.data[i].color = c
    img = bpy.data.images.load(IMG)
    img.pack()
    for m in mesh.materials:
        nt = m.node_tree
        nt.nodes.clear()
        outn = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        uvn = nt.nodes.new("ShaderNodeUVMap")
        uvn.uv_map = "PaintUV"
        nt.links.new(uvn.outputs[0], tex.inputs[0])
        nt.links.new(tex.outputs[0], em.inputs[0])
        nt.links.new(em.outputs[0], outn.inputs[0])
    cam_data = bpy.data.cameras.new("IsoCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ORTHO
    cam_obj = bpy.data.objects.new("IsoCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.rotation_euler = CAM_ROT
    cam_obj.location = Vector((-float(fwd[0]), -float(fwd[1]), -float(fwd[2]))) * 50
    bpy.context.scene.camera = cam_obj
    s = bpy.context.scene
    try:
        s.render.engine = "BLENDER_EEVEE"
    except Exception:
        s.render.engine = "BLENDER_EEVEE"
    s.render.resolution_x = W
    s.render.resolution_y = H
    s.render.film_transparent = True
    s.view_settings.view_transform = "Standard"
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=out + "/island_geo.blend")
    print("GEO verts", len(verts), "faces", len(faces), "hmax", float(hmap.max()))
    s.render.resolution_x = 684
    s.render.resolution_y = 592
    s.render.filepath = out + "/geo_probe.png"
    bpy.ops.render.render(write_still=True)
    print("PROBE", s.render.filepath)


def set_input(mod, name, value):
    ng = mod.node_group
    ins = mod.properties.inputs
    for it in ng.interface.items_tree:
        if getattr(it, "item_type", "") == "SOCKET" and it.in_out == "INPUT" and it.name == name:
            getattr(ins, it.identifier).value = value
            return True
    return False


def add_brush_layer(island, mat, width, density, seed, color):
    bpy.context.view_layer.objects.active = island
    island.select_set(True)
    before = set(bpy.data.objects)
    bpy.ops.brushstroke_tools.new_brushstrokes()
    new = [o for o in bpy.data.objects if o not in before]
    layer = [o for o in new if o.type == "CURVES" and "FLOW" not in o.name and "- Brushstrokes" in o.name][0]
    for m in layer.modifiers:
        ng = m.node_group
        if not ng:
            continue
        if ng.name.endswith("mask_surface"):
            set_input(m, "Enabled", True)
            set_input(m, "Menu", "Material")
            set_input(m, "Material", mat)
        if ng.name.endswith("surface_fill"):
            set_input(m, "Brush Width", width)
            set_input(m, "Density", density)
            set_input(m, "Seed", seed)
            set_input(m, "Stroke Resolution", 10)
            set_input(m, "Method", "Surface Attribute")
            set_input(m, "Trim to Mesh", True)
            set_input(m, "Single Color", color)
            for it in ng.interface.items_tree:
                if getattr(it, "item_type", "") == "SOCKET" and it.name == "Surface Attribute":
                    s = getattr(m.properties.inputs, it.identifier)
                    s.value = color
                    s.attribute_name = "Col"
    return layer


def brush(out):
    bpy.ops.preferences.addon_enable(module="bl_ext.user_default.brushstroke_tools")
    bpy.ops.wm.open_mainfile(filepath=out + "/island_geo.blend")
    island = bpy.data.objects["Island"]
    grass = bpy.data.materials["Grass"]
    rock = bpy.data.materials["Rock"]
    la = add_brush_layer(island, grass, 0.07, 8.0, 4301, (0.45, 0.66, 0.26, 1.0))
    for o in bpy.data.objects:
        if o.type == "CURVES" and o.name.endswith("-FLOW"):
            o.hide_render = True
            o.hide_viewport = True
    # sun for the stroke shading
    light = bpy.data.lights.new("Sun", "SUN")
    light.energy = 3.0
    lo = bpy.data.objects.new("Sun", light)
    bpy.context.collection.objects.link(lo)
    lo.rotation_euler = (math.radians(50), 0, math.radians(30))
    s = bpy.context.scene
    s.render.resolution_x = 684
    s.render.resolution_y = 592
    s.render.filepath = out + "/brush_probe.png"
    bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=out + "/island_brush.blend")
    print("BRUSH layers", la.name, "probe", s.render.filepath)


def override_material(name, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], outn.inputs[0])
    build(nt, em)
    return m


def assign_all(objs, mat):
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
        for p in getattr(o.data, "polygons", []):
            p.material_index = 0


def render(s, path, engine, samples=24, transparent=True, color_mode="RGBA", color_depth="8"):
    s.render.engine = engine
    if engine == "CYCLES":
        s.cycles.samples = samples
        s.cycles.use_denoising = True
    s.render.film_transparent = transparent
    s.render.image_settings.color_mode = color_mode
    s.render.image_settings.color_depth = color_depth
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("WROTE", path)


def passes(out, src="island_brush.blend"):
    bpy.ops.wm.open_mainfile(filepath=out + "/" + src)
    s = bpy.context.scene
    s.render.resolution_x = W
    s.render.resolution_y = H
    keep = [o for o in s.objects if o.type in ("MESH", "CURVES") and
            (o.name == "Island" or "Brushstroke" in o.name) and not o.name.startswith("BSBST")]
    for o in keep:
        o.hide_render = False
    for o in s.objects:
        if o.type == "CURVES" and o.name.endswith("-FLOW"):
            o.hide_render = True
    d = out + "/b1"
    os.makedirs(d, exist_ok=True)
    render(s, d + "/color.png", "BLENDER_EEVEE", 32)
    # normal: geometry normal -> rgb
    nm = bpy.data.materials.new("R43Normal")
    nm.use_nodes = True
    nt = nm.node_tree
    nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    vc = nt.nodes.new("ShaderNodeVectorMath")
    vc.operation = "MULTIPLY_ADD"
    vc.inputs[1].default_value = (0.5, 0.5, 0.5)
    vc.inputs[2].default_value = (0.5, 0.5, 0.5)
    nt.links.new(geo.outputs["Normal"], vc.inputs[0])
    nt.links.new(vc.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], outn.inputs[0])
    cam = s.camera
    depths = []
    inv = cam.matrix_world.inverted()
    for o in keep:
        if o.type != "MESH":
            continue
        for v in o.data.vertices:
            depths.append(-(inv @ (o.matrix_world @ v.co)).z)
    near, far = (min(depths) - 0.5, max(depths) + 0.5) if depths else (1.0, 60.0)
    dm = bpy.data.materials.new("R43Depth")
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
    ao_m = bpy.data.materials.new("R43AO")
    ao_m.use_nodes = True
    nt = ao_m.node_tree
    nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.inputs["Color"].default_value = (1, 1, 1, 1)
    ao.inputs["Distance"].default_value = 2.0
    ao.only_local = True
    nt.links.new(ao.outputs["AO"], em.inputs[0])
    nt.links.new(em.outputs[0], outn.inputs[0])
    for mat, name, engine, samples in ((nm, "normal.png", "BLENDER_EEVEE", 16),
                                       (dm, "depth.png", "BLENDER_EEVEE", 16)):
        assign_all(keep, mat)
        render(s, d + "/" + name, engine, samples, transparent=True, color_mode="BW" if name.startswith("depth") else "RGBA",
               color_depth="16" if name.startswith("depth") else "8")
    assign_all(keep, ao_m)
    s.render.resolution_x = W // 2
    s.render.resolution_y = H // 2
    render(s, d + "/ao.png", "CYCLES", 16)
    print("PASSES", d, "depth_range", round(near, 2), round(far, 2))


def export(out):
    """Bake the R40 iso camera into vertices and export a Unity-ready FBX."""
    bpy.ops.wm.open_mainfile(filepath=out + "/island_geo.blend")
    island = bpy.data.objects["Island"]
    rb = Vector((0.70710678, 0.70710678, 0.0))
    ub = Vector((-0.35355339, 0.35355339, 0.86602540))
    fb = Vector((-0.61237244, 0.61237244, -0.5))
    m = Matrix(((rb.x, rb.y, rb.z), (ub.x, ub.y, ub.z), (fb.x, fb.y, fb.z))) * UNITY_SCALE
    mesh = island.data
    for v in mesh.vertices:
        x, y, z = m @ v.co
        # FBX axis conversion + Unity import net flip X; cancel it so local = screen space
        v.co = (-x, y, z)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    for o in bpy.context.scene.objects:
        o.select_set(o == island)
    bpy.context.view_layer.objects.active = island
    d = out + "/b2"
    os.makedirs(d, exist_ok=True)
    fbx = d + "/island_b2.fbx"
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", path_mode="COPY", embed_textures=False,
    )
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    meta = {
        "unity_bbox_min": [round(min(xs), 4), round(min(ys), 4), round(min(zs), 4)],
        "unity_bbox_max": [round(max(xs), 4), round(max(ys), 4), round(max(zs), 4)],
        "unity_w": round(max(xs) - min(xs), 4),
        "unity_h": round(max(ys) - min(ys), 4),
        "scale": round(UNITY_SCALE, 6),
        "camera": "baked RotX60/RotZ45, ortho 31 -> 27.38",
    }
    with open(d + "/meta.json", "w", encoding="utf-8") as f:
        import json
        json.dump(meta, f, indent=1)
    print("EXPORT", fbx, meta)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = args[1] if len(args) > 1 else ROOT + "/ArtSource/R43Island"
    stage = args[0] if args else "geo"
    if stage == "brush":
        brush(out)
    elif stage == "passes":
        passes(out)
    elif stage == "passes_clean":
        passes(out, "island_geo.blend")
    elif stage == "export":
        export(out)
    else:
        build(out)


if __name__ == "__main__":
    main()
