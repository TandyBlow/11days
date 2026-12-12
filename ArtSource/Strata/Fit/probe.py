"""Run via blender -b ArtSource/Strata/Strata.blend -P ArtSource/Strata/Fit/probe.py"""
from pathlib import Path
import bpy, numpy as np
import hashlib
digest=hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest()
from mathutils.bvhtree import BVHTree
from mathutils import Vector

scene=bpy.context.scene
graph=bpy.context.evaluated_depsgraph_get()
out=Path(__file__).parent
# Evaluate modifiers without altering any authoring object.
def tree(objects):
    verts, faces=[],[]
    for obj in objects:
        ev=obj.evaluated_get(graph)
        m=ev.to_mesh()
        n=len(verts)
        verts.extend(ev.matrix_world @ v.co for v in m.vertices)
        faces.extend(tuple(n+i for i in p.vertices) for p in m.polygons)
        ev.to_mesh_clear()
    return BVHTree.FromPolygons(verts,faces)
land=tree([scene.objects['Terrace']])
solids=[o for o in scene.objects if o.type=='MESH' and o.name not in ('Terrace','Tide') and not o.hide_render]
print('Obstructions:',[o.name for o in solids])
obstacles=tree(solids)
samples=25
coords=np.arange(-18*samples,18*samples+1)/samples
depths=np.arange(-23*samples,23*samples+1)/samples
h=np.full((len(depths),len(coords)), -100, dtype='f')
rock=np.zeros_like(h,dtype=bool)
vertical=Vector((0,0,-1))
for j,y in enumerate(depths):
    for i,x in enumerate(coords):
        eye=Vector((x,y,40))
        point=land.ray_cast(eye,vertical)[0]
        if point:
            h[j,i]=point.z
            rock[j,i]=obstacles.ray_cast(eye,vertical,40-point.z+0.01)[0] is not None
# The grid is seen from south at 30 degrees in gameplay. Test a 0.03-unit clearance at the surface.
blocked=np.zeros_like(rock)
towards_eye=Vector((0,-3**.5/2,.5))
for j,y in enumerate(depths):
    for i in np.where((abs(h[j]-.75)<.04)&~rock[j])[0]:
        origin=Vector((coords[i],y,h[j,i]+.03))
        blocked[j,i]=any(bvh.ray_cast(origin,towards_eye)[0] is not None for bvh in (obstacles,land))
np.savez_compressed(out/'terrain.npz',h=h,rock=rock,rate=samples,blocked=blocked,sha256=digest)
cam=scene.camera
target=Vector((-4.4+.93*1.97,-4.8+.93*.8,.75))
cam.location=target+towards_eye*52
cam.rotation_euler=(-towards_eye).to_track_quat('-Z','Y').to_euler()
cam.data.ortho_scale=2*.93*3.75*16/9
scene.render.resolution_x=1280
scene.render.resolution_y=720
scene.render.resolution_percentage=100
scene.cycles.samples=3
scene.render.filepath=str(out/'day1.png')
bpy.ops.render.render(write_still=True)
