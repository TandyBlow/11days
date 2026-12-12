"""Export the evaluated Blender scene to the Unity showcase ScriptedImporter.

blender -b ArtSource/Strata/Strata.blend -P Tools/StrataUnityExport.py [-- path.strata]
The open .blend is never written. Values are little endian, in Unity coordinates.
"""
import bpy
import numpy as np
from pathlib import Path
import struct
import sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import shutil

root = Path(__file__).resolve().parents[1]
path = root / "Assets/StrataShowcase/Island.strata"
if "--" in sys.argv:
    path = Path(sys.argv[sys.argv.index("--")+1])
path.parent.mkdir(parents=True, exist_ok=True)

objects = sorted((o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.hide_render),
                 key=lambda o: o.name)
scene = bpy.context.evaluated_depsgraph_get()
for obj in objects:
    if obj.name not in {"Tide", "Scrub_Foothills"} and len(obj.data.polygons)>6000:
        count = len(obj.evaluated_get(scene).data.polygons)
        ratio = .32 if obj.name.startswith("Scrub_") else (48000/count if obj.name=="Terrace" else .52)
        obj.modifiers.new("Realtime", "DECIMATE").ratio = min(1,ratio)
depsgraph = bpy.context.evaluated_depsgraph_get()

def values(source, prop, width, dtype=np.float32):
    arr = np.empty(len(source)*width, dtype=dtype)
    source.foreach_get(prop, arr)
    return arr.reshape(-1, width)

def name(s):
    b = s.encode("utf-8")
    file.write(struct.pack("<I",len(b)))
    file.write(b)

def build_bvh():
    verts, tris = [], []
    for obj in objects:
        if obj.name=="Tide":
            continue
        e = obj.evaluated_get(depsgraph)
        m = e.to_mesh()
        m.transform(e.matrix_world)
        m.calc_loop_triangles()
        tris.extend((values(m.loop_triangles, "vertices", 3, np.int32)+len(verts)).tolist())
        verts.extend(values(m.vertices, "co", 3).tolist())
        e.to_mesh_clear()
    return BVHTree.FromPolygons(verts, tris, all_triangles=True)

tree = build_bvh()
directions = []
for k in range(28):
    z = 2*(k+.5)/28-1
    angle = k*2.399963
    directions.append(Vector((np.cos(angle)*np.sqrt(1-z*z),np.sin(angle)*np.sqrt(1-z*z),z)))

def occlusion(vert):
    if vert.co.z < -.25:
        return 1.
    normal = vert.normal
    origin = vert.co + .045*normal
    blocked = 0.
    for d in directions:
        weight = normal.dot(d)
        if weight<=0:
            continue
        distance = tree.ray_cast(origin,d,2.5)[3]
        if distance is not None:
            blocked += weight*(1-distance/2.5)
    return max(.28, 1.-.105*blocked)

def export(obj):
    e = obj.evaluated_get(depsgraph)
    m = e.to_mesh()
    m.transform(e.matrix_world)
    if not obj.name.startswith('Scrub_') and obj.name not in ('Tide','Terrace'):
        m.polygons.foreach_set('use_smooth',np.ones(len(m.polygons),bool))
        m.set_sharp_from_angle(angle=np.radians(31.0))
        m.update()
    m.calc_loop_triangles()
    t = m.loop_triangles
    faces = values(t, "loops", 3, np.int32)[:,[0,2,1]]
    idx = values(m.loops, "vertex_index", 1, np.int32).ravel()
    xyz = values(m.vertices, "co", 3)[idx][:,[0,2,1]]
    normals = values(m.corner_normals, "vector", 3)[:,[0,2,1]]
    if m.uv_layers.active:
        uv = values(m.uv_layers.active.data, "uv", 2)
    else:
        # Dominant plane UVs keep texel size similar on vertical walls and grass.
        n = values(m.polygons, "normal", 3)
        axis = np.abs(n).argmax(axis=1)
        axis = np.repeat(axis, values(m.polygons,"loop_total",1,np.int32).ravel())
        uv = np.stack((np.where(axis==0, xyz[:,2], xyz[:,0]),
                       np.where(axis==2, xyz[:,2], xyz[:,1])),axis=1)*.25
    rgb = np.ones_like(xyz)
    if len(m.color_attributes):
        layer = m.color_attributes[0]
        rgb = values(layer.data, "color", 4)[:,:3]
        if layer.domain=="POINT":
            rgb = rgb[idx]
    if obj.name!="Tide":
        ao = np.array([occlusion(v) for v in m.vertices],np.float32)[idx,None]
        rgb = rgb * ao
    packed = np.column_stack((xyz, normals, uv, rgb)).astype("<f4")
    unique, inv = np.unique(packed, axis=0, return_inverse=True)
    indices = inv.ravel()[faces].astype("<i4")
    name(obj.name)
    file.write(struct.pack("<I",len(unique)))
    file.write(unique.tobytes())
    slots = list(m.materials) or [None]
    matindex = values(t, "material_index",1,np.int32).ravel()
    used = np.unique(matindex)
    file.write(struct.pack("<I",len(used)))
    for slot in used:
        mat = slots[slot]
        name(mat.name if mat else "Stone")
        rgb = mat.diffuse_color[:3] if mat else (.5,.45,.4)
        f = indices[matindex==slot]
        file.write(struct.pack("<3fI",*rgb,f.size))
        file.write(f.tobytes())
    print(obj.name, len(unique), len(t))
    count = len(t)
    e.to_mesh_clear()
    return count

tmp = path.with_suffix(".strata~")
with tmp.open("wb") as file:
    file.write(struct.pack("<4sI",b"ST01",len(objects)))
    count = sum(export(obj) for obj in objects)
tmp.replace(path)
layout = root / "ArtSource/Strata/Fit/placements.csv"
if layout.exists():
    shutil.copyfile(layout, path.with_name("Footprints.csv"))
print(path, count, "triangles")


