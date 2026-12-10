# -*- coding: utf-8 -*-
"""R4.1 第五轮（粗体量）：四组大型可编辑岩体表达西壁，替代 38 块小石排布。"""
import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WB = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_whitebox.blend")
BLEND = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_r5_masses.blend")
EV = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
OUT = os.path.join(EV, "r5_masses")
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
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("W5")
scene.world = world
world.use_nodes = True
nt = world.node_tree
bg = next((n for n in nt.nodes if n.type == "BACKGROUND"), None) or nt.nodes.new("ShaderNodeBackground")
outn = next((n for n in nt.nodes if n.type == "OUTPUT_WORLD"), None) or nt.nodes.new("ShaderNodeOutputWorld")
if not outn.inputs["Surface"].links:
    nt.links.new(bg.outputs[0], outn.inputs["Surface"])
bg.inputs[0].default_value = (0.90, 0.91, 0.93, 1.0)
bg.inputs[1].default_value = 0.35
sun = bpy.data.objects.get("sun")
if sun is None:
    sd = bpy.data.lights.new("sun", "SUN")
    sd.energy = 2.6
    sun = bpy.data.objects.new("sun", sd)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(-50), math.radians(-30), 0.0)
MAT = bpy.data.materials.new("clay_mass")
MAT.use_nodes = True
bsdf = next((n for n in MAT.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) \
    or MAT.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
if not any(n.type == "OUTPUT_MATERIAL" for n in MAT.node_tree.nodes):
    mo = MAT.node_tree.nodes.new("ShaderNodeOutputMaterial")
    MAT.node_tree.links.new(bsdf.outputs[0], mo.inputs["Surface"])
bsdf.inputs["Base Color"].default_value = (0.62, 0.61, 0.59, 1.0)
bsdf.inputs["Roughness"].default_value = 0.95
cam_data = bpy.data.cameras.new("cam5")
cam = bpy.data.objects.new("cam5", cam_data)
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


# ---------- 1. 切除旧薄墙（与第四轮一致） ----------
RIM_CUT = [
    (-42.0, 86.9), (-20.4, 87.1), (-19.9, 88.8), (-19.8, 90.0),
    (-19.6, 92.5), (-18.2, 95.5), (-17.6, 98.3), (-15.4, 100.2),
    (-13.6, 101.5), (-12.2, 103.1), (-42.0, 103.1),
]
NORTH_CUT = [(-45.0, 99.9), (32.0, 99.9), (32.0, 140.0), (-45.0, 140.0)]
POLYS = [np.array(RIM_CUT, np.float64), np.array(NORTH_CUT, np.float64)]
for fid in ("north_wall", "nw_band"):
    POLYS.append(np.array(FACES[fid]["hull"], np.float64))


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


bm = bmesh.new()
bm.from_mesh(WBJ.data)
kill = set()
for v in bm.verts:
    w = WBJ.matrix_world @ v.co
    if in_cut(w.dot(E1), w.dot(E2)):
        kill.add(v)
del_faces = [f for f in bm.faces if any(v in kill for v in f.verts)]
fin = []
for f in bm.faces:
    if f in del_faces:
        continue
    ws = [WBJ.matrix_world @ v.co for v in f.verts]
    zs = [w.dot(NG) + D for w in ws]
    if max(zs) - min(zs) > 1.5:
        cx = sum(w.dot(E1) for w in ws) / len(ws)
        cy = sum(w.dot(E2) for w in ws) / len(ws)
        if -30.0 < cx < -16.0 and 84.0 < cy < 90.5:
            fin.append(f)
del_faces += fin
bmesh.ops.delete(bm, geom=del_faces, context="FACES")
loose = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=loose, context="VERTS")
print("cut faces", len(del_faces), "remaining", len(bm.faces), flush=True)
bm.to_mesh(WBJ.data)
bm.free()
WBJ.data.update()

# ---------- 2. 四组大型岩体（手写角点参数的整体块体，可编辑网格） ----------
# (name, 概念区域, y0, y1, xl0, xl1, xr0, xr1, zb, zt0, zt1, bulge_v, bulge_amt, zpeak)
MASSES = [
    ("mass_A_front", "前端接触沙滩的低矮岩体",
     87.2, 91.8, -24.8, -24.4, -20.0, -19.6, -1.0, 2.6, 4.6, 0.5, 0.4, 0.0),
    ("mass_B_bulge", "中部向村庄方向突出的宽厚岩体",
     90.8, 96.6, -24.6, -23.2, -19.4, -16.6, -0.6, 6.0, 7.6, 0.45, 1.6, 1.0),
    ("mass_C_upper", "上方连续植被覆盖的高大岩体",
     93.6, 101.8, -23.6, -18.4, -18.8, -13.4, -0.4, 9.0, 11.2, 0.62, 1.2, 1.8),
    ("mass_D_rear", "向后侧岩壁延伸的连接区域",
     100.2, 106.8, -19.2, -13.2, -14.4, -8.8, -0.8, 9.4, 6.4, 0.5, 0.6, 0.0),
]


def build_mass(name, label, y0, y1, xl0, xl1, xr0, xr1, zb, zt0, zt1, bv, bamt, zpeak):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=5, use_grid_fill=True)

    def gauss(v, c, a):
        return a * math.exp(-((v - c) * 3.0) ** 2) if a else 0.0

    for v in bm.verts:
        u, vv, w = v.co.x, v.co.y, v.co.z  # -1..1
        t = (vv + 1.0) / 2.0
        xl = xl0 + (xl1 - xl0) * t
        xr = xr0 + (xr1 - xr0) * t + gauss(t, bv, bamt)
        zt = zt0 + (zt1 - zt0) * t + gauss(t, bv, zpeak)
        X = xl + (xr - xl) * (u + 1.0) / 2.0
        Y = y0 + (y1 - y0) * t
        Z = zb + (zt - zb) * (w + 1.0) / 2.0
        v.co = world_pos(X, Y, Z)
    for _ in range(4):
        bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5,
                              use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    me.materials.append(MAT)
    ob["concept_region"] = label
    return ob


masses = [build_mass(*spec) for spec in MASSES]
for ob in masses:
    for poly in ob.data.polygons:
        poly.use_smooth = False

# ---------- 3. 检查 ----------
data = []
for ob in masses:
    pts = np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices])
    x, y, z = pts @ np.array(E1[:]), pts @ np.array(E2[:]), pts @ np.array(NG[:]) + D
    data.append({"id": ob.name, "region": ob["concept_region"],
                 "x": [round(float(x.min()), 2), round(float(x.max()), 2)],
                 "y": [round(float(y.min()), 2), round(float(y.max()), 2)],
                 "z": [round(float(z.min()), 2), round(float(z.max()), 2)]})
    print(ob.name, data[-1], flush=True)
ov = 0
for i in range(len(data)):
    for j in range(i + 1, len(data)):
        a, b = data[i], data[j]
        if (a["x"][0] < b["x"][1] and b["x"][0] < a["x"][1]
                and a["y"][0] < b["y"][1] and b["y"][0] < a["y"][1]
                and a["z"][0] < b["z"][1] and b["z"][0] < a["z"][1]):
            ov += 1
print("mass bbox overlaps:", ov, flush=True)
with open(os.path.join(OUT, "r5_masses.json"), "w", encoding="utf-8") as f:
    json.dump({"masses": data, "overlaps": ov}, f, ensure_ascii=False, indent=1)

# ---------- 4. 渲染 ----------
pts = np.array([tuple(ob.matrix_world @ v.co) for ob in masses for v in ob.data.vertices])
wc = pts.mean(0)
focal = 36.0 / (2.0 * math.tan(math.radians(FOV) / 2.0))
scene.render.resolution_x, scene.render.resolution_y = 1348, 1167

WBJ.hide_render = True
set_cam((0, 0, 0), (0, 0, -1), (0, 1, 0), lens=focal)
scene.render.filepath = os.path.join(OUT, "r5_masses_only_concept.png")
bpy.ops.render.render(write_still=True)
print("rendered masses only", flush=True)

WBJ.hide_render = False
set_cam((0, 0, 0), (0, 0, -1), (0, 1, 0), lens=focal)
scene.render.filepath = os.path.join(OUT, "r5_combined_concept.png")
bpy.ops.render.render(write_still=True)
print("rendered combined", flush=True)

for k, (az, el) in enumerate([(235, 30), (265, 38), (215, 25)]):
    a = math.radians(az)
    e = math.radians(el)
    loc = (wc[0] + 26.0 * math.cos(a) * math.cos(e),
           wc[1] + 26.0 * math.sin(a) * math.cos(e),
           wc[2] + 26.0 * math.sin(e))
    scene.render.resolution_x = scene.render.resolution_y = 720
    set_cam(loc, wc, NG, lens=42.0)
    scene.render.filepath = os.path.join(OUT, "r5_local%d.png" % k)
    bpy.ops.render.render(write_still=True)
    print("rendered local", k, flush=True)

foot = world_pos(-22.5, 90.0, 1.2)
scene.render.resolution_x = scene.render.resolution_y = 720
set_cam((foot[0] - 7, foot[1] - 10, foot[2] + 6), foot, NG, lens=50.0)
scene.render.filepath = os.path.join(OUT, "r5_join_foot.png")
bpy.ops.render.render(write_still=True)
crest = world_pos(-18.0, 99.0, 11.5)
set_cam((crest[0] + 8, crest[1] - 9, crest[2] + 7), crest, NG, lens=50.0)
scene.render.filepath = os.path.join(OUT, "r5_join_crest.png")
bpy.ops.render.render(write_still=True)
print("rendered joins", flush=True)

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print("saved", BLEND)
