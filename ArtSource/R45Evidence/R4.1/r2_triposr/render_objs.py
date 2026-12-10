import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OBJ_DIR = argv[0] if len(argv) > 0 else HERE
OUT_DIR = argv[1] if len(argv) > 1 else os.path.join(HERE, "renders")
NAMES = [
    "rockA_cutout",
    "rockA_repaint",
    "rockA_photo",
    "rockB_cutout",
    "rockB_repaint",
    "rockB_photo",
]
if len(argv) > 2:
    NAMES = argv[2:]

os.makedirs(OUT_DIR, exist_ok=True)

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
    cam_data.clip_start = 0.05
    cam_data.clip_end = 200.0


def import_obj(path):
    bpy.ops.wm.obj_import(filepath=path, forward_axis="Y", up_axis="Z")
    objs = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    if not objs:
        return None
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
    # TripoSR front is +X; rig front camera sits on +Y.
    me.transform(Matrix.Rotation(math.radians(90.0), 4, "Z"))
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.materials.clear()
    me.materials.append(MAT)
    for poly in me.polygons:
        poly.use_smooth = False
    me.update()
    return ob


def render_views(name, ob):
    co = np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices])
    c = (co.min(axis=0) + co.max(axis=0)) / 2.0
    size = float((co.max(axis=0) - co.min(axis=0)).max())
    d = size * 2.2
    views = [
        ("front", (c[0], c[1] + d, c[2]), (0, 0, 1)),
        ("side", (c[0] + d, c[1], c[2]), (0, 0, 1)),
        ("top", (c[0], c[1], c[2] + d), (0, 1, 0)),
    ]
    scene.render.resolution_x = scene.render.resolution_y = 640
    for view, loc_c, up in views:
        set_cam(loc_c, c, up, ortho_scale=size * 1.06)
        scene.render.filepath = os.path.join(OUT_DIR, "%s_%s.png" % (name, view))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)
    scene.render.resolution_x = scene.render.resolution_y = 512
    for k in range(8):
        a = math.radians(45.0 * k)
        e = math.radians(22.0)
        loc_c = (
            c[0] + 2.2 * size * math.cos(a) * math.cos(e),
            c[1] + 2.2 * size * math.sin(a) * math.cos(e),
            c[2] + 2.2 * size * math.sin(e),
        )
        set_cam(loc_c, c, (0, 0, 1), lens=50.0)
        scene.render.filepath = os.path.join(OUT_DIR, "%s_turn%d.png" % (name, k))
        bpy.ops.render.render(write_still=True)
        print("rendered", scene.render.filepath, flush=True)
    scene.render.resolution_x = scene.render.resolution_y = 640
    a = math.radians(45.0)
    e = math.radians(33.0)
    loc_c = (
        c[0] + 2.2 * size * math.cos(a) * math.cos(e),
        c[1] + 2.2 * size * math.sin(a) * math.cos(e),
        c[2] + 2.2 * size * math.sin(e),
    )
    set_cam(loc_c, c, (0, 0, 1), lens=50.0)
    scene.render.filepath = os.path.join(OUT_DIR, "%s_threequarter.png" % name)
    bpy.ops.render.render(write_still=True)
    print("rendered", scene.render.filepath, flush=True)


for name in NAMES:
    path = os.path.join(OBJ_DIR, name + ".obj")
    if not os.path.isfile(path):
        print("missing", path, flush=True)
        continue
    ob = import_obj(path)
    if ob is None:
        print("no mesh", path, flush=True)
        continue
    print("imported", path, "faces=%d" % len(ob.data.polygons), flush=True)
    render_views(name, ob)
    me = ob.data
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.meshes.remove(me)
