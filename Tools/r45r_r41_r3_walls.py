# -*- coding: utf-8 -*-
"""R4.1 第三轮：rock_07 顶点级修改 + 左右岩壁组合小样（概念机位 + 局部多角度）。"""
import json
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VH = os.path.join(ROOT, "ArtSource", "R45R", "vendor", "polyhaven")
EV = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
WB = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_whitebox.blend")
BLEND = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_r3_walls.blend")
OUT = os.path.join(EV, "r3_walls")
os.makedirs(OUT, exist_ok=True)

with open(os.path.join(ROOT, "ArtSource", "R45Evidence", "R2", "r2_meta.json"), encoding="utf-8") as f:
    META = json.load(f)
with open(os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r4_faces.json"), encoding="utf-8") as f:
    FACES = {fc["id"]: fc for fc in json.load(f)}
E1 = Vector(META["frame_gl"]["e1"])
E2 = Vector(META["frame_gl"]["e2"])
NG = Vector(META["frame_gl"]["n"])
D = float(META["plane_camera_coords"]["d"])
FOV = META["fov"]["fov_x"]
BASIS = Matrix((E1[:], E2[:], NG[:])).transposed()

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


def world_pos(X, Y, Z):
    return E1 * X + E2 * Y + NG * (Z - D)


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
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0


def load_rock(path):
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
    s = 1.0 / float((arr.max(0) - arr.min(0)).max())
    arr = (arr - c) * s
    arr[:, 2] -= arr[:, 2].min()
    for v, p in zip(me.vertices, arr):
        v.co = Vector(p.tolist())
    for poly in me.polygons:
        poly.use_smooth = False
    me.update()
    return ob


def get_arr(ob):
    return np.array([v.co[:] for v in ob.data.vertices], np.float64)


def put_arr(ob, arr):
    for v, p in zip(ob.data.vertices, arr):
        v.co = Vector(p.tolist())
    ob.data.update()


def mod_rock07(ob):
    me = ob.data
    arr = get_arr(ob)
    arr[:, 0] *= 1.55  # 厚度（长轴为 Y）
    arr[:, 2] *= 1.22  # 高度
    arr[:, 2] += 0.14 * arr[:, 0]  # 倾斜顶面
    me.calc_loop_triangles()
    best = max(me.loop_triangles, key=lambda t: t.area)
    u = np.array(best.normal[:], np.float64)
    d = arr @ u
    lim = np.percentile(d, 95.0)  # 主断裂面微调平
    arr -= np.outer(np.maximum(d - lim, 0.0), u)
    zn = arr[:, 2] / (arr[:, 2].max() + 1e-9)
    arr[:, 0] *= 1.0 - 0.06 * zn  # 轮廓：顶部略收
    arr[:, 0] -= (arr[:, 0].min() + arr[:, 0].max()) / 2.0
    arr[:, 1] -= (arr[:, 1].min() + arr[:, 1].max()) / 2.0
    arr[:, 2] -= arr[:, 2].min()
    put_arr(ob, arr)
    dims = arr.max(0) - arr.min(0)
    print("mod dims", np.round(dims, 3), flush=True)


def render_views(prefix, ob, small=False):
    co = np.array([tuple(ob.matrix_world @ Vector(p)) for p in get_arr(ob)])
    c = (co.min(0) + co.max(0)) / 2.0
    size = float((co.max(0) - co.min(0)).max())
    d = size * 2.2
    for view, loc_c, up in (
        ("front", (c[0] + d, c[1], c[2]), (0, 0, 1)),  # +X 看宽阔面
        ("side", (c[0], c[1] + d, c[2]), (0, 0, 1)),
        ("top", (c[0], c[1], c[2] + d), (0, 1, 0)),
    ):
        scene.render.resolution_x = scene.render.resolution_y = 640
        set_cam(loc_c, c, up, ortho_scale=size * 1.06)
        scene.render.filepath = os.path.join(OUT, "%s_%s.png" % (prefix, view))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)
    scene.render.resolution_x = scene.render.resolution_y = 512
    a = math.radians(45.0)
    e = math.radians(22.0)
    loc_c = (c[0] + 2.2 * size * math.cos(a) * math.cos(e),
             c[1] + 2.2 * size * math.sin(a) * math.cos(e),
             c[2] + 2.2 * size * math.sin(e))
    set_cam(loc_c, c, (0, 0, 1), lens=50.0)
    scene.render.filepath = os.path.join(OUT, "%s_turn0.png" % prefix)
    bpy.ops.render.render(write_still=True)
    print("rendered", scene.render.filepath, flush=True)


def pca_line(face):
    pts = np.array(face["hull"], np.float64)
    c = pts.mean(0)
    w, v = np.linalg.eigh(np.cov((pts - c).T))
    axis = v[:, np.argmax(w)]
    axis /= np.linalg.norm(axis)
    proj = (pts - c) @ axis
    return c, axis, float(proj.min()), float(proj.max())


def place(rock, name, X, Y, Z, yaw, scale, sx=1.0, sy=1.0, sz=1.0, roll=0.0, pitch=0.0):
    ob = rock.copy()
    ob.data = rock.data.copy()
    scene.collection.objects.link(ob)
    ob.name = name
    M = (Matrix.Translation(world_pos(X, Y, Z)) @ BASIS.to_4x4()
         @ Matrix.Rotation(math.radians(yaw), 4, "Z")
         @ Matrix.Rotation(math.radians(roll), 4, "X")
         @ Matrix.Rotation(math.radians(pitch), 4, "Y")
         @ Matrix.Diagonal(Vector((scale * sx, scale * sy, scale * sz, 1.0))))
    ob.matrix_world = M
    return ob


def build_wall(face_id, rock, placements, tier):
    face = FACES[face_id]
    c, axis, lo, hi = pca_line(face)
    perp = np.array([-axis[1], axis[0]])
    # 朝向相机一侧
    if perp @ np.array([0.022, -0.844]) < 0:
        perp = -perp
    obs = []
    for i, (t, out, embed, yaw, s, roll, pitch) in enumerate(placements):
        p0 = c + axis * (lo + (hi - lo) * t)
        best = None
        for o in np.arange(-7.0, 7.01, 0.4):  # 沿墙横向扫描找脊线
            p = p0 + perp * o
            h = terrain_h(p[0], p[1])
            if h is not None and (best is None or h > best[0]):
                best = (h, p)
        if best is None:
            continue
        h, p = best
        p = p + perp * out
        hl = terrain_h(p[0], p[1])
        if hl is None:
            hl = h - 0.5 * out  # 出界时按坡度下探
        z = hl - embed * 0.614 * s  # embed = 岩石高度埋入比例
        yaw_w = math.degrees(math.atan2(axis[1], axis[0])) - 90.0 + yaw  # 长轴 Y 沿墙
        obs.append(place(rock, "%s_%s_%d" % (face_id, tier, i), p[0], p[1], z,
                         yaw_w, s, roll=roll, pitch=pitch))
    return obs


def local_shots(prefix, obs, angles):
    pts = np.array([tuple(o.matrix_world.translation) for o in obs])
    c = pts.mean(0)
    span = max(np.linalg.norm(p - c) for p in pts) * 2.0 + 4.0
    for k, (az, el) in enumerate(angles):
        a = math.radians(az)
        e = math.radians(el)
        loc_c = (c[0] + 1.4 * span * math.cos(a) * math.cos(e),
                 c[1] + 1.4 * span * math.sin(a) * math.cos(e),
                 c[2] + 1.4 * span * math.sin(e))
        scene.render.resolution_x = scene.render.resolution_y = 640
        set_cam(loc_c, c, NG, lens=45.0)
        scene.render.filepath = os.path.join(OUT, "%s_local%d.png" % (prefix, k))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)


bpy.ops.wm.append(filename="r4_whitebox", directory=WB.replace("\\", "/") + "/Object/")
WBJ = bpy.data.objects["r4_whitebox"]
WB_INV = WBJ.matrix_world.inverted()
WB_DIR = (WB_INV.to_3x3() @ (-NG)).normalized()


def terrain_h(x, y):
    o = WB_INV @ world_pos(x, y, 60.0)
    hit, loc, nor, idx = WBJ.ray_cast(o, WB_DIR)
    if not hit:
        return None
    return (WBJ.matrix_world @ loc).dot(NG) + D

rock07 = load_rock(os.path.join(VH, "rock_07", "rock_07_1k.gltf"))
render_views("a_orig", rock07)
mod_rock07(rock07)
render_views("a_mod", rock07)
boulder = load_rock(os.path.join(VH, "boulder_01", "boulder_01_1k.gltf"))
rock09 = load_rock(os.path.join(VH, "rock_09", "rock_09_1k.gltf"))

WEST_UP = [
    (0.08, 0.4, 0.45, -10, 5.8, 6, 4),
    (0.36, 0.9, 0.45, 8, 6.8, -5, 6),
    (0.40, 1.7, 0.50, 18, 4.8, 9, 8),   # 叠在主石外侧
    (0.68, 0.3, 0.45, -16, 5.2, 4, 2),
    (0.92, 0.7, 0.45, 12, 6.2, -7, 5),
]
WEST_MID = [
    (0.20, 1.6, 0.55, -6, 5.4, 10, 6),
    (0.74, 1.8, 0.55, 22, 4.8, -12, 7),
]
WEST_LO = [
    (0.30, 3.4, 0.45, 28, 4.4, 8, 5),
    (0.62, 3.8, 0.45, -4, 4.2, -8, 6),
]
WEST_BO = [
    (0.48, 2.6, 0.40, 22, 3.4, -8, 0),
]
NORTH_UP = [
    (0.10, 0.4, 0.45, 6, 5.6, 5, 3),
    (0.42, 1.0, 0.45, -9, 6.6, -6, 6),
    (0.46, 1.8, 0.50, 14, 4.8, 8, 7),
    (0.76, 0.3, 0.45, -12, 5.4, 4, 3),
    (0.95, 0.8, 0.45, 10, 6.0, -5, 5),
]
NORTH_MID = [
    (0.28, 1.5, 0.55, -6, 5.2, 9, 5),
    (0.62, 1.7, 0.55, 18, 4.8, -10, 6),
]
NORTH_LO = [
    (0.36, 3.3, 0.45, 24, 4.6, 8, 4),
    (0.70, 3.7, 0.45, -5, 4.4, -7, 5),
]
NORTH_BO = [
    (0.55, 3.4, 0.40, -20, 3.4, 7, 0),
]
west = build_wall("west_upper", rock07, WEST_UP, "up")
west += build_wall("west_upper", rock07, WEST_MID, "mid")
west += build_wall("west_upper", rock07, WEST_LO, "lo")
west += build_wall("west_upper", boulder, WEST_BO, "bo")
north = build_wall("north_wall", rock07, NORTH_UP, "up")
north += build_wall("north_wall", rock07, NORTH_MID, "mid")
north += build_wall("north_wall", rock07, NORTH_LO, "lo")
north += build_wall("north_wall", boulder, NORTH_BO, "bo")

for tag, obs in (("west", west), ("north", north)):
    pts = np.array([tuple(o.matrix_world.translation) for o in obs])
    p = pts.mean(0)
    f = 674.0 / math.tan(math.radians(FOV) / 2.0)
    print("%s centroid world=(%.1f, %.1f, %.1f) px=(%.0f, %.0f)"
          % (tag, p[0], p[1], p[2], 674.0 + f * p[0] / -p[2], 583.5 - f * p[1] / -p[2]), flush=True)

focal = 36.0 / (2.0 * math.tan(math.radians(FOV) / 2.0))
scene.render.resolution_x, scene.render.resolution_y = 1348, 1167
set_cam((0, 0, 0), (0, 0, -1), (0, 1, 0), lens=focal)
scene.render.filepath = os.path.join(OUT, "walls_concept.png")
bpy.ops.render.render(write_still=True)
print("rendered", scene.render.filepath, flush=True)

local_shots("wall_west", west, [(215, 18), (260, 32), (170, 26)])
local_shots("wall_north", north, [(55, 20), (100, 30), (15, 24)])

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print("saved", BLEND)
