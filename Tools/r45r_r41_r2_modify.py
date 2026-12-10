# -*- coding: utf-8 -*-
"""R4.1 r2：Poly Haven 资产修改——rock_07 塑 A 形，rock_face_02 壳体加厚。"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
VH = os.path.join(ROOT, "ArtSource", "R45R", "vendor", "polyhaven")
OUT = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r2_polyhaven")
BLEND = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_polyhaven_mod.blend")
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
try:
    scene.render.engine = "BLENDER_EEVEE_NEXT"
except Exception:
    scene.render.engine = "BLENDER_EEVEE"
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.90, 0.91, 0.93, 1.0)
bg.inputs[1].default_value = 0.35
sun_data = bpy.data.lights.new("sun", "SUN")
sun_data.energy = 2.6
sun = bpy.data.objects.new("sun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(-50), math.radians(-30), 0.0)
fill_data = bpy.data.lights.new("fill", "SUN")
fill_data.energy = 0.9
fill = bpy.data.objects.new("fill", fill_data)
scene.collection.objects.link(fill)
fill.rotation_euler = (math.radians(50), 0.0, math.radians(35))
MAT = bpy.data.materials.new("clay")
MAT.use_nodes = True
bsdf = MAT.node_tree.nodes.get("Principled BSDF")
bsdf.inputs["Base Color"].default_value = (0.62, 0.61, 0.59, 1.0)
bsdf.inputs["Roughness"].default_value = 0.95
cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam


def set_cam(loc, target, up, lens=None, ortho_scale=None):
    loc = Vector(loc)
    target = Vector(target)
    dv = (loc - target).normalized()
    right = Vector(up).cross(dv).normalized()
    up2 = dv.cross(right).normalized()
    cam.rotation_euler = Matrix((right, up2, dv)).transposed().to_euler()
    cam.location = loc
    if ortho_scale is None:
        cam_data.type = "PERSP"
        cam_data.sensor_fit = "HORIZONTAL"
        cam_data.sensor_width = 36.0
        cam_data.lens = lens
    else:
        cam_data.type = "ORTHO"
        cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.03
    cam_data.clip_end = 200.0


def load_asset(path):
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    me = ob.data
    me.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    me.materials.clear()
    me.materials.append(MAT)
    arr = np.array([v.co[:] for v in me.vertices], np.float64)
    c = (arr.min(0) + arr.max(0)) / 2.0
    s = 6.0 / float((arr.max(0) - arr.min(0)).max())
    arr = (arr - c) * s
    arr[:, 2] -= arr[:, 2].min()
    for v, p in zip(me.vertices, arr):
        v.co = Vector(p.tolist())
    return ob


def get_arr(ob):
    return np.array([v.co[:] for v in ob.data.vertices], np.float64)


def put_arr(ob, arr):
    for v, p in zip(ob.data.vertices, arr):
        v.co = Vector(p.tolist())
    ob.data.update()


def mod_a(ob):
    arr = get_arr(ob)
    c = (arr.min(0) + arr.max(0)) / 2.0
    arr -= c
    arr[:, 0] *= 1.15  # 比例：加宽、降低、前倾
    arr[:, 2] *= 0.88
    ang = math.radians(7.0)
    ca, sa = math.cos(ang), math.sin(ang)
    x = arr[:, 0] * ca - arr[:, 2] * sa
    z = arr[:, 0] * sa + arr[:, 2] * ca
    arr[:, 0] = x
    arr[:, 2] = z
    arr += c
    arr[:, 2] -= arr[:, 2].min()
    put_arr(ob, arr)


def mod_b(ob):
    md = ob.modifiers.new("sol", "SOLIDIFY")
    md.thickness = 0.12
    md.offset = -1.0
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=md.name)
    arr = get_arr(ob)
    arr[:, 0] += 0.10 * arr[:, 2]  # 轻微倾斜
    arr[:, 2] -= arr[:, 2].min()
    put_arr(ob, arr)


def render(prefix, ob):
    co = get_arr(ob)
    c = (co.min(0) + co.max(0)) / 2.0
    size = float((co.max(0) - co.min(0)).max())
    d = size * 2.2
    for view, loc_c, up in (
        ("front", (c[0], c[1] + d, c[2]), (0, 0, 1)),
        ("side", (c[0] + d, c[1], c[2]), (0, 0, 1)),
        ("top", (c[0], c[1], c[2] + d), (0, 1, 0)),
    ):
        scene.render.resolution_x = scene.render.resolution_y = 640
        set_cam(loc_c, c, up, ortho_scale=size * 1.06)
        scene.render.filepath = os.path.join(OUT, "%s_%s.png" % (prefix, view))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)
    for k in (0, 1):
        a = math.radians(90.0 * k + 45.0)
        e = math.radians(22.0)
        loc_c = (c[0] + 2.2 * size * math.cos(a) * math.cos(e),
                 c[1] + 2.2 * size * math.sin(a) * math.cos(e),
                 c[2] + 2.2 * size * math.sin(e))
        scene.render.resolution_x = scene.render.resolution_y = 512
        set_cam(loc_c, c, (0, 0, 1), lens=50.0)
        scene.render.filepath = os.path.join(OUT, "%s_turn%d.png" % (prefix, k))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)


ob_a = load_asset(os.path.join(VH, "rock_07", "rock_07_1k.gltf"))
render("chk_rock_07_orig", ob_a)
mod_a(ob_a)
render("chk_rock_07_mod", ob_a)
ob_b = load_asset(os.path.join(VH, "rock_face_02", "rock_face_02_1k.gltf"))
render("chk_rock_face_02_orig", ob_b)
mod_b(ob_b)
render("chk_rock_face_02_mod", ob_b)

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print("saved", BLEND)
