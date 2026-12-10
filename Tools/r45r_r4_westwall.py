# -*- coding: utf-8 -*-
"""R4.1 第四轮：移除西/北旧高度场薄墙，用独立岩体手工重建西壁（逐块指定变换）。"""
import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VH = os.path.join(ROOT, "ArtSource", "R45R", "vendor", "polyhaven")
WB = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_whitebox.blend")
BLEND = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_r4_westwall.blend")
EV = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
OUT = os.path.join(EV, "r4_west")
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

bpy.ops.wm.open_mainfile(filepath=WB)
scene = bpy.context.scene
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("W4")
scene.world = world
world.use_nodes = True
nt = world.node_tree
bg = nt.nodes.get("Background") or next((n for n in nt.nodes if n.type == "BACKGROUND"), None) \
    or nt.nodes.new("ShaderNodeBackground")
out = nt.nodes.get("World Output") or nt.nodes.new("ShaderNodeOutputWorld")
if not out.inputs["Surface"].links:
    nt.links.new(bg.outputs[0], out.inputs["Surface"])
bg.inputs[0].default_value = (0.90, 0.91, 0.93, 1.0)
bg.inputs[1].default_value = 0.35
sun = bpy.data.objects.get("sun")
if sun is None:
    sd = bpy.data.lights.new("sun", "SUN")
    sd.energy = 2.6
    sun = bpy.data.objects.new("sun", sd)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(-50), math.radians(-30), 0.0)
MAT = bpy.data.materials.new("clay_wall")
MAT.use_nodes = True
bsdf = next((n for n in MAT.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) \
    or MAT.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
if not any(n.type == "OUTPUT_MATERIAL" for n in MAT.node_tree.nodes):
    mo = MAT.node_tree.nodes.new("ShaderNodeOutputMaterial")
    MAT.node_tree.links.new(bsdf.outputs[0], mo.inputs["Surface"])
bsdf.inputs["Base Color"].default_value = (0.62, 0.61, 0.59, 1.0)
bsdf.inputs["Roughness"].default_value = 0.95
cam_data = bpy.data.cameras.new("cam4")
cam = bpy.data.objects.new("cam4", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
WBJ = bpy.data.objects["r4_whitebox"]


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
    cam_data.clip_end = 800.0


# ---------- 1. 切除西/北旧薄墙 ----------
# 西侧：手工 rim 线（沿实测崖缘）；北侧：整条 y>103 全切（北壁下一轮重建）
RIM_CUT = [
    (-42.0, 88.6), (-20.1, 88.8), (-19.8, 90.0), (-19.6, 92.5),
    (-19.2, 95.5), (-18.8, 98.3), (-16.0, 100.2), (-14.0, 101.5),
    (-12.4, 103.1), (-42.0, 103.1),
]
NORTH_CUT = [(-45.0, 99.9), (32.0, 99.9), (32.0, 140.0), (-45.0, 140.0)]
POLYS = [np.array(RIM_CUT, np.float64), np.array(NORTH_CUT, np.float64)]
for fid in ("north_wall", "nw_band"):
    pts = np.array(FACES[fid]["hull"], np.float64)
    POLYS.append(pts)


def in_poly(x, y, pts):
    inside = False
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1:
            inside = not inside
    return inside


def in_cut(x, y):
    for pts in POLYS:
        if in_poly(x, y, pts):
            return True
    return False


inv = WBJ.matrix_world.inverted()
bm = bmesh.new()
bm.from_mesh(WBJ.data)
kill = set()
for v in bm.verts:
    w = WBJ.matrix_world @ v.co
    if in_cut(w.dot(E1), w.dot(E2)):
        kill.add(v)
del_faces = [f for f in bm.faces if any(v in kill for v in f.verts)]
# 南段崖脚薄鳍（高差超过 2 的竖直薄片），保留低处沙滩
fin = []
for f in bm.faces:
    if f in del_faces:
        continue
    ws = [WBJ.matrix_world @ v.co for v in f.verts]
    zs = [w.dot(NG) + D for w in ws]
    if max(zs) - min(zs) > 2.0:
        cx = sum(w.dot(E1) for w in ws) / len(ws)
        cy = sum(w.dot(E2) for w in ws) / len(ws)
        if -28.0 < cx < -19.0 and 84.0 < cy < 90.5:
            fin.append(f)
del_faces += fin
print("fin shave", len(fin), flush=True)
bmesh.ops.delete(bm, geom=del_faces, context="FACES")
loose = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=loose, context="VERTS")
print("cut faces", len(del_faces), "remaining", len(bm.faces), flush=True)
bm.to_mesh(WBJ.data)
bm.free()
WBJ.data.update()
vs = np.array([tuple(WBJ.matrix_world @ v.co) for v in WBJ.data.vertices])
pxs, pys = vs @ np.array(E1[:]), vs @ np.array(E2[:])
pzs = vs @ np.array(NG[:]) + D
sel = pzs > 2.5
for yb in np.arange(88.0, 108.0, 2.0):
    m = sel & (pys >= yb) & (pys < yb + 2.0) & (pxs < -10)
    print("rim Y %3.0f : %s" % (yb, "none" if not m.any() else "minX %.2f" % pxs[m].min()), flush=True)
print("north y>108 z>2.5 count:", int(((pys > 108) & sel).sum()), flush=True)


def terrain_h(x, y):
    o = inv @ world_pos(x, y, 60.0)
    dv = (inv.to_3x3() @ (-NG)).normalized()
    hit, loc, nor, idx = WBJ.ray_cast(o, dv)
    if not hit:
        return None
    return (WBJ.matrix_world @ loc).dot(NG) + D


# ---------- 2. rock_07 v2（与第三轮相同，不变体） ----------
bpy.ops.import_scene.gltf(filepath=os.path.join(VH, "rock_07", "rock_07_1k.gltf"))
objs = [o for o in bpy.context.selected_objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
if len(objs) > 1:
    bpy.ops.object.join()
SRC = bpy.context.view_layer.objects.active
me = SRC.data
me.transform(SRC.matrix_world)
SRC.matrix_world = Matrix.Identity(4)
me.materials.clear()
me.materials.append(MAT)
arr = np.array([v.co[:] for v in me.vertices], np.float64)
c0 = (arr.min(0) + arr.max(0)) / 2.0
arr = (arr - c0) / float((arr.max(0) - arr.min(0)).max())
arr[:, 0] *= 1.55
arr[:, 2] *= 1.22
arr[:, 2] += 0.14 * arr[:, 0]
me.calc_loop_triangles()
best = max(me.loop_triangles, key=lambda t: t.area)
u = np.array(best.normal[:], np.float64)
dd = arr @ u
lim = np.percentile(dd, 95.0)
arr -= np.outer(np.maximum(dd - lim, 0.0), u)
zn = arr[:, 2] / (arr[:, 2].max() + 1e-9)
arr[:, 0] *= 1.0 - 0.06 * zn
arr[:, 0] -= (arr[:, 0].min() + arr[:, 0].max()) / 2.0
arr[:, 1] -= (arr[:, 1].min() + arr[:, 1].max()) / 2.0
arr[:, 2] -= arr[:, 2].min()
for v, p in zip(me.vertices, arr):
    v.co = Vector(p.tolist())
for poly in me.polygons:
    poly.use_smooth = False
me.update()
DIMS = arr.max(0) - arr.min(0)
print("rock dims", np.round(DIMS, 3), flush=True)

# ---------- 3. 逐块手工布石（手写坐标；主段沿西缘，北段拐向西北角） ----------
# 字段: x, y, base_z, s, sx, sy, sz, yaw(绝对), roll, pitch, region
ROCKS = [
    # 西缘主段 崖脚
    (-24.2, 88.7, -1.0, 5.6, 1.00, 1.03, 0.95, 12.0, 4, 2, "左侧岩壁-南端-滩尾"),
    (-23.4, 89.1, -1.2, 5.0, 1.04, 0.96, 1.00, 4.0, -3, 3, "左侧岩壁-南端-滩尾"),
    (-22.7, 89.4, -0.6, 5.4, 1.00, 1.05, 0.95, 8.5, 3, 2, "左侧岩壁-南段-崖脚"),
    (-22.9, 91.2, -0.7, 5.8, 1.05, 0.95, 1.00, 12.5, -4, 3, "左侧岩壁-南段-崖脚"),
    (-23.1, 93.0, -0.6, 5.2, 0.95, 1.08, 0.92, 4.5, 5, 1, "左侧岩壁-中段-崖脚"),
    (-23.3, 94.8, -0.8, 5.6, 1.08, 0.96, 1.02, 16.5, -6, 4, "左侧岩壁-中段-崖脚"),
    (-23.5, 96.6, -0.6, 5.5, 0.96, 1.04, 0.94, 2.5, 4, 2, "左侧岩壁-北段-崖脚"),
    # 西缘主段 中层
    (-21.6, 89.0, 2.0, 5.2, 1.02, 0.97, 1.00, 18.5, 2, -2, "左侧岩壁-南段-中层"),
    (-21.8, 90.8, 2.3, 5.6, 0.97, 1.06, 0.95, 0.5, -5, 3, "左侧岩壁-南段-中层"),
    (-22.0, 92.6, 2.1, 5.0, 1.05, 0.93, 1.04, 14.5, 4, -3, "左侧岩壁-中段-中层"),
    (-22.1, 94.4, 2.5, 5.8, 0.95, 1.08, 0.96, 3.5, -3, 2, "左侧岩壁-中段-中层"),
    (-22.3, 96.2, 2.2, 5.4, 1.03, 0.96, 1.02, 17.5, 6, -4, "左侧岩壁-北段-中层"),
    # 西缘主段 上层
    (-21.0, 90.6, 1.8, 5.4, 1.00, 1.02, 0.96, 13.5, 5, -3, "左侧岩壁-南段-上层"),
    (-21.1, 92.4, 4.3, 5.8, 1.06, 0.95, 1.03, 1.5, -4, 2, "左侧岩壁-南段-上层"),
    (-21.2, 94.2, 6.0, 5.6, 0.97, 1.05, 0.94, 15.5, 3, -4, "左侧岩壁-中段-上层"),
    (-21.2, 96.0, 8.3, 5.9, 1.04, 0.96, 1.00, 4.5, -6, 3, "左侧岩壁-北段-上层"),
    (-20.6, 97.6, 9.4, 5.2, 0.95, 1.06, 0.97, 19.5, 4, -2, "左侧岩壁-北段-上层"),
    # 西缘主段 崖顶
    (-20.4, 91.8, 4.6, 5.4, 1.02, 0.98, 1.02, 10.5, -3, 3, "左侧岩壁-南段-崖顶"),
    (-20.3, 92.9, 5.8, 5.0, 0.99, 1.03, 0.96, 15.5, 4, -2, "左侧岩壁-南段-崖顶"),
    (-20.3, 94.0, 7.2, 5.8, 1.05, 0.94, 0.96, 2.5, 5, -3, "左侧岩壁-中段-崖顶"),
    (-20.1, 95.1, 8.4, 5.0, 1.01, 1.02, 0.95, 11.5, -4, 2, "左侧岩壁-中段-崖顶"),
    (-19.9, 96.2, 9.9, 5.6, 1.00, 1.03, 0.95, 16.5, -2, 2, "左侧岩壁-北段-崖顶"),
    (-19.2, 97.8, 11.0, 5.0, 0.96, 1.06, 0.94, 6.5, 4, 3, "左侧岩壁-北段-崖顶"),
    (-19.5, 97.4, 8.6, 5.0, 0.97, 1.04, 0.95, -5.0, 3, 2, "左侧岩壁-北段-崖顶"),
    (-18.6, 99.0, 6.6, 5.0, 1.02, 0.98, 0.97, -12.0, -3, 3, "左侧岩壁-西北角-崖顶"),
    # 西北角段 崖脚
    (-20.3, 99.8, -0.5, 5.4, 1.00, 1.05, 0.95, -51.4, 3, 2, "左侧岩壁-西北角-崖脚"),
    (-18.3, 101.2, -0.6, 5.8, 1.05, 0.95, 1.00, -59.4, -4, 3, "左侧岩壁-西北角-崖脚"),
    (-16.3, 102.6, -0.5, 5.2, 0.95, 1.08, 0.92, -47.4, 5, 1, "左侧岩壁-西北角-崖脚"),
    (-14.5, 103.9, -0.6, 5.6, 1.08, 0.96, 1.02, -61.4, -6, 4, "左侧岩壁-西北角-崖脚"),
    # 西北角段 中层
    (-17.3, 100.6, 1.8, 5.4, 1.02, 0.97, 1.00, -63.4, 2, -2, "左侧岩壁-西北角-中层"),
    (-15.3, 101.9, 2.1, 5.6, 0.97, 1.06, 0.95, -49.4, -5, 3, "左侧岩壁-西北角-中层"),
    (-13.6, 103.4, 1.9, 5.0, 1.05, 0.93, 1.04, -57.4, 4, -3, "左侧岩壁-西北角-中层"),
    (-19.6, 99.4, 2.2, 5.4, 1.00, 1.02, 0.97, -44.4, 4, -2, "左侧岩壁-西北角-拐角"),
    (-19.8, 98.6, 5.4, 5.2, 0.98, 1.04, 0.96, -22.4, 5, -3, "左侧岩壁-西北角-拐角上层"),
    # 西北角段 上层
    (-16.4, 98.9, 3.6, 5.2, 1.00, 1.02, 0.96, -53.4, 5, -3, "左侧岩壁-西北角-上层"),
    (-14.9, 99.4, 4.2, 5.6, 1.06, 0.95, 1.03, -60.4, -4, 2, "左侧岩壁-西北角-上层"),
    # 西北角段 崖顶
    (-16.0, 98.7, 5.2, 5.2, 0.97, 1.05, 0.94, -51.4, 3, 2, "左侧岩壁-西北角-崖顶"),
    (-14.4, 99.3, 5.6, 5.4, 1.04, 0.96, 1.00, -58.4, -6, 3, "左侧岩壁-西北角-崖顶"),
]


PLAN_SHIFT = {"拐角上层": 0.3, "崖脚": 0.9, "中层": 0.7, "上层": 0.4,
              "崖顶": 0.2, "拐角": 0.6, "滩尾": 0.6}


def shift_for(region):
    for k in ("拐角上层", "崖脚", "中层", "上层", "崖顶", "拐角", "滩尾"):
        if k in region:
            return PLAN_SHIFT[k]
    return 0.0


def place_rock(i, X, Y, base_z, s, sx, sy, sz, yaw, roll, pitch, region):
    X = X + shift_for(region)  # 各行向东贴近平台唇口
    ob = SRC.copy()
    ob.data = SRC.data.copy()
    scene.collection.objects.link(ob)
    ob.name = "west_%02d" % i
    ob["region"] = region
    M = (Matrix.Translation(world_pos(X, Y, base_z)) @ BASIS.to_4x4()
         @ Matrix.Rotation(math.radians(yaw), 4, "Z")
         @ Matrix.Rotation(math.radians(roll), 4, "X")
         @ Matrix.Rotation(math.radians(pitch), 4, "Y")
         @ Matrix.Diagonal(Vector((s * sx, s * sy, s * sz, 1.0))))
    ob.matrix_world = M
    return ob


placed = [place_rock(i, *t) for i, t in enumerate(ROCKS)]

# 隐藏源 rock07 + 相机/灯
SRC.hide_render = True

# ---------- 4. 检查：覆盖 / 交叉 / 记录 ----------
E1n = np.array(E1[:])
E2n = np.array(E2[:])
NGn = np.array(NG[:])


def rock_bbox(ob):
    pts = np.array([tuple(ob.matrix_world @ Vector(p)) for p in
                    [v.co[:] for v in ob.data.vertices]])
    return pts


data = []
for i, ob in enumerate(placed):
    pts = rock_bbox(ob)
    x, y = pts @ E1n, pts @ E2n
    z = pts @ NGn + D
    data.append({
        "id": ob.name, "region": ob["region"],
        "plan_x": [round(float(x.min()), 2), round(float(x.max()), 2)],
        "plan_y": [round(float(y.min()), 2), round(float(y.max()), 2)],
        "z": [round(float(z.min()), 2), round(float(z.max()), 2)],
    })
    with open(os.path.join(OUT, "west_wall_rocks.json"), "w", encoding="utf-8") as f:
        pass

overl = 0
for i in range(len(data)):
    for j in range(i + 1, len(data)):
        a, b = data[i], data[j]
        if (a["plan_x"][0] < b["plan_x"][1] and b["plan_x"][0] < a["plan_x"][1]
                and a["plan_y"][0] < b["plan_y"][1] and b["plan_y"][0] < a["plan_y"][1]
                and a["z"][0] < b["z"][1] and b["z"][0] < a["z"][1]):
            overl += 1
print("bbox overlaps:", overl, flush=True)

gaps = []
ys = np.arange(87.2, 107.2, 0.5)
for y in ys:
    iv = []
    for it in data:
        if it["plan_y"][0] - 0.6 <= y <= it["plan_y"][1] + 0.6:
            iv.append((it["z"][0], it["z"][1]))
    iv.sort()
    top = -99.0
    for lo, hi in iv:
        if lo > top + 0.55 and top > -90:
            gaps.append((round(float(y), 1), round(top, 2), round(lo, 2)))
        top = max(top, hi)
print("vertical gaps:", len(gaps))
for gg in gaps[:20]:
    print("  gap at Y=%s z %.2f..%.2f" % gg, flush=True)

floats = []
for it in data:
    if it["z"][0] > 0.6:
        g = terrain_h(0.5 * (it["plan_x"][0] + it["plan_x"][1]), 0.5 * (it["plan_y"][0] + it["plan_y"][1]))
        floats.append((it["id"], it["z"][0], None if g is None else round(float(g), 2)))
print("rocks with base above z0.6 (need support):", floats, flush=True)

with open(os.path.join(OUT, "west_wall_rocks.json"), "w", encoding="utf-8") as f:
    json.dump({"note": "hand-authored transforms; main run yaw ~8.5 deg, nw corner yaw ~-55 deg",
               "rocks": data, "overlaps": overl, "gaps": gaps[:30]}, f, ensure_ascii=False, indent=1)

# ---------- 5. 渲染 ----------
WBJ.hide_render = True
wall_pts = np.array([tuple(ob.matrix_world.translation) for ob in placed])
wc = wall_pts.mean(0)
focal = 36.0 / (2.0 * math.tan(math.radians(FOV) / 2.0))
scene.render.resolution_x, scene.render.resolution_y = 1348, 1167

set_cam((0, 0, 0), (0, 0, -1), (0, 1, 0), lens=focal)
scene.render.filepath = os.path.join(OUT, "west_rocks_only_concept.png")
bpy.ops.render.render(write_still=True)
print("rendered rocks only", flush=True)

WBJ.hide_render = False
for ob in placed:
    ob.hide_render = True
set_cam((0, 0, 0), (0, 0, -1), (0, 1, 0), lens=focal)
scene.render.filepath = os.path.join(OUT, "terrain_cut_concept.png")
bpy.ops.render.render(write_still=True)
print("rendered terrain cut", flush=True)

for ob in placed:
    ob.hide_render = False
set_cam((0, 0, 0), (0, 0, -1), (0, 1, 0), lens=focal)
scene.render.filepath = os.path.join(OUT, "west_combined_concept.png")
bpy.ops.render.render(write_still=True)
print("rendered combined", flush=True)

# 俯视地形图（切割后 + 岩体轮廓）
cam_data.type = "ORTHO"
cam_data.ortho_scale = 72.0
dv = Vector((NG[0], NG[1], NG[2]))
up2 = Vector((E2[0], E2[1], E2[2]))
right = up2.cross(dv).normalized()
cam.rotation_euler = Matrix((right, up2, dv)).transposed().to_euler()
cam.location = world_pos(0.0, 97.0, 130.0)
scene.render.resolution_x = scene.render.resolution_y = 1024
scene.render.filepath = os.path.join(OUT, "terrain_cut_plan.png")
bpy.ops.render.render(write_still=True)
print("rendered plan", flush=True)

# 局部角度（全部从海侧看墙，避免穿视地形）
for k, (az, el) in enumerate([(235, 30), (265, 38), (215, 25)]):
    a = math.radians(az)
    e = math.radians(el)
    loc = (wc[0] + 26.0 * math.cos(a) * math.cos(e),
           wc[1] + 26.0 * math.sin(a) * math.cos(e),
           wc[2] + 26.0 * math.sin(e))
    scene.render.resolution_x = scene.render.resolution_y = 720
    set_cam(loc, wc, NG, lens=42.0)
    scene.render.filepath = os.path.join(OUT, "west_local%d.png" % k)
    bpy.ops.render.render(write_still=True)
    print("rendered local", k, flush=True)

# 衔接特写：崖脚 / 崖顶
foot = world_pos(-25.8, 92.6, 1.2)
set_cam((foot[0] - 7, foot[1] - 10, foot[2] + 6), foot, NG, lens=50.0)
scene.render.resolution_x = scene.render.resolution_y = 720
scene.render.filepath = os.path.join(OUT, "join_foot.png")
bpy.ops.render.render(write_still=True)
crest = world_pos(-24.2, 99.0, 10.6)
set_cam((crest[0] + 8, crest[1] - 9, crest[2] + 7), crest, NG, lens=50.0)
scene.render.filepath = os.path.join(OUT, "join_crest.png")
bpy.ops.render.render(write_still=True)
print("rendered joins", flush=True)

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print("saved", BLEND)
