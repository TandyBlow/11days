# -*- coding: utf-8 -*-
"""R4.1：岩石样本 A/B 程序化网格建模，灰模三视图与旋转视图。"""
import math
import os
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
BLEND = argv[1] if len(argv) > 1 else os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox", "r41_rocks.blend")


def _h(ix, iy, iz):
    h = (ix * 374761393 + iy * 668265263 + iz * 1440662683) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF).astype(np.float64) / 65535.0


def vnoise(p):
    f = np.floor(p)
    i = f.astype(np.int64)
    t = p - f
    t = t * t * (3.0 - 2.0 * t)
    c = {}
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                c[dx, dy, dz] = _h(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz)

    def lp(a, b, u):
        return a + (b - a) * u

    x00 = lp(c[0, 0, 0], c[1, 0, 0], t[:, 0])
    x10 = lp(c[0, 1, 0], c[1, 1, 0], t[:, 0])
    x01 = lp(c[0, 0, 1], c[1, 0, 1], t[:, 0])
    x11 = lp(c[0, 1, 1], c[1, 1, 1], t[:, 0])
    y0 = lp(x00, x10, t[:, 1])
    y1 = lp(x01, x11, t[:, 1])
    return lp(y0, y1, t[:, 2]) * 2.0 - 1.0


def fbm(p, octaves=3, freq=1.0):
    v = np.zeros(len(p))
    a = 0.5
    q = p * freq
    for _ in range(octaves):
        v += a * vnoise(q)
        q = q * 2.03 + 17.31
        a *= 0.5
    return v


def ico(subdiv):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    bm.verts.index_update()
    p = np.array([v.co[:] for v in bm.verts], np.float64)
    f = [tuple(v.index for v in fc.verts) for fc in bm.faces]
    bm.free()
    return p, f


def boxify(p, w=0.38):
    n = p / np.linalg.norm(p, axis=1, keepdims=True)
    m = np.abs(n).max(axis=1, keepdims=True)
    return p * (1.0 - w) + (n / m) * w


def rock_a():
    p, f = ico(4)
    n = p / np.linalg.norm(p, axis=1, keepdims=True)
    p = boxify(p, 0.42) * np.array([3.6, 3.0, 3.1])
    p = p + n * (0.22 * fbm(p, freq=0.5))[:, None]
    zt = 2.35 - 0.45 * p[:, 0] + 0.08 * p[:, 1]  # 倾斜顶面
    p[:, 2] = np.minimum(p[:, 2], zt)
    cuts = [((0.55, 0.74, 0.38), 2.35), ((0.85, -0.42, 0.18), 3.05), ((-0.30, 0.90, 0.10), 2.85)]
    for u, lim in cuts:
        u = np.asarray(u, np.float64)
        u /= np.linalg.norm(u)
        d = p @ u
        p -= np.outer(np.maximum(d - lim, 0.0), u)  # 宽断裂面与角切
    p = p + n * (0.05 * fbm(p, freq=2.2))[:, None]
    q, fq = ico(2)
    nq = q / np.linalg.norm(q, axis=1, keepdims=True)
    q = boxify(q, 0.45) * np.array([1.8, 1.6, 1.3])
    q[:, 2] = np.minimum(q[:, 2], 1.05 - 0.20 * q[:, 0])
    q = q + nq * (0.05 * fbm(q, freq=2.0))[:, None]
    q += np.array([1.7, 0.85, 1.7])
    verts = np.vstack([p, q])
    verts[:, 2] -= verts[:, 2].min()
    faces = f + [tuple(i + len(p) for i in fc) for fc in fq]
    return verts, faces


def ring(z, R, s, ox, oy, ph, nseg=16):
    th = np.linspace(0.0, 2.0 * np.pi, nseg, endpoint=False)
    rr = R * s * (1.0 + 0.10 * np.sin(3 * th + ph) + 0.06 * np.sin(5 * th + 2.0 * ph))
    rr *= 1.0 + 0.03 * np.sin(9 * th + 3.0 * ph)
    zz = z + 0.05 * np.sin(5 * th + ph)
    return np.c_[1.18 * rr * np.cos(th) + ox, 0.74 * rr * np.sin(th) + oy, zz]


def rock_b():
    L = [
        (0.00, 1.06, 0.00, 0.00, 0.3),
        (1.10, 1.02, 0.05, -0.03, 0.8),
        (1.10, 0.92, 0.09, -0.05, 1.2),
        (1.80, 0.95, 0.10, -0.04, 1.7),
        (1.80, 0.84, 0.06, 0.00, 2.1),
        (2.95, 0.88, 0.02, 0.03, 2.6),
        (2.95, 0.80, -0.01, 0.04, 3.0),
        (3.55, 0.84, -0.05, 0.05, 3.4),
        (3.55, 0.94, -0.07, 0.04, 3.9),
        (4.55, 0.97, -0.09, 0.02, 4.3),
        (4.55, 0.82, -0.11, 0.00, 4.7),
        (5.75, 0.95, -0.13, -0.02, 5.2),
    ]
    rings = [ring(z, 2.2, s, ox, oy, ph) for z, s, ox, oy, ph in L]
    verts = np.vstack(rings)
    nseg = 16
    faces = []
    for k in range(len(rings) - 1):
        a = k * nseg
        b = (k + 1) * nseg
        for j in range(nseg):
            j2 = (j + 1) % nseg
            faces.append((a + j, a + j2, b + j2, b + j))
    faces.append(tuple(range(nseg - 1, -1, -1)))  # 底盖
    top = (len(rings) - 1) * nseg
    faces.append(tuple(top + j for j in range(nseg)))  # 顶盖
    r = np.stack([verts[:, 0] - 0.0, verts[:, 1] - 0.0], 1)
    rl = np.linalg.norm(r, axis=1, keepdims=True)
    rl[rl == 0] = 1.0
    d = 0.13 * fbm(verts, freq=0.6) + 0.05 * fbm(verts, freq=2.0)
    verts[:, :2] += (r / rl) * d[:, None]
    verts[:, 2] += 0.05 * fbm(verts, freq=1.1)
    verts[:, 0] += 0.10 * verts[:, 2]  # 轻微倾斜
    return verts, faces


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


def make_obj(name, verts, faces, loc):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    me.materials.append(MAT)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.location = loc
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(6.0), verts=bm.verts, edges=bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for poly in me.polygons:
        poly.use_smooth = False
    me.update()
    return ob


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
    cam_data.clip_start = 0.05
    cam_data.clip_end = 200.0


def render_rock(name, verts, loc, subdiv_hint=0):
    v = verts + np.array(loc)
    c = (v.min(axis=0) + v.max(axis=0)) / 2.0
    size = float((v.max(axis=0) - v.min(axis=0)).max())
    d = size * 4.0
    views = [
        ("front", (c[0], c[1] + d, c[2]), (0, 0, 1)),
        ("side", (c[0] + d, c[1], c[2]), (0, 0, 1)),
        ("top", (c[0], c[1], c[2] + d), (0, 1, 0)),
    ]
    scene.render.resolution_x = scene.render.resolution_y = 640
    for view, loc_c, up in views:
        set_cam(loc_c, c, up, ortho_scale=size * 1.25)
        scene.render.filepath = os.path.join(OUT, "%s_%s.png" % (name, view))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)
    scene.render.resolution_x = scene.render.resolution_y = 512
    for k in range(8):
        a = math.radians(45.0 * k)
        e = math.radians(22.0)
        loc_c = (c[0] + 3.4 * size * math.cos(a) * math.cos(e),
                 c[1] + 3.4 * size * math.sin(a) * math.cos(e),
                 c[2] + 3.4 * size * math.sin(e))
        set_cam(loc_c, c, (0, 0, 1), lens=50.0)
        scene.render.filepath = os.path.join(OUT, "%s_turn%d.png" % (name, k))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)


va, fa = rock_a()
ob_a = make_obj("rockA", va, fa, (0.0, 0.0, 0.0))
render_rock("rockA", va, (0.0, 0.0, 0.0))
vb, fb = rock_b()
ob_b = make_obj("rockB", vb, fb, (12.0, 0.0, 0.0))
render_rock("rockB", vb, (12.0, 0.0, 0.0))

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print("saved", BLEND)
