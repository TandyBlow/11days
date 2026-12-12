from pathlib import Path
import bpy, numpy as np
from mathutils import Vector
out=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
geo=np.load(out/'solids.npz')
for name in geo.files:
    if name.endswith('_tri'): continue
    m=bpy.data.meshes.new(name)
    m.from_pydata(geo[name].tolist(),[],geo[name+'_tri'].tolist())
    m.update()
    o=bpy.data.objects.new(name,m)
    sc.collection.objects.link(o)
    o.modifiers.new('Chisel','DECIMATE').ratio=.14
    if name=='Terrace':
        print('UP',max(m.polygons,key=lambda p:p.center.z).normal)
        m.polygons.foreach_set('use_smooth',np.ones(len(m.polygons),bool))
bpy.ops.mesh.primitive_plane_add(size=140)
sea=bpy.context.object
sea.name='Tide'
def mat(name,c):
    m=bpy.data.materials.new(name)
    m.diffuse_color=(*c,1)
    m.use_nodes=True
    node=m.node_tree.nodes.get('Principled BSDF')
    node.inputs['Base Color'].default_value=(*c,1)
    node.inputs['Roughness'].default_value=.88
    return m
sea.data.materials.append(mat('Sea',(.08,.19,.25)))
bpy.ops.object.camera_add()
cam=bpy.context.object
sc.camera=cam
cam.data.type='ORTHO'
sc.render.engine='CYCLES'
sc.cycles.samples=3
sc.cycles.max_bounces=2
sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Sky')
sc.world.color=(.52,.58,.67)
bpy.ops.object.light_add(type='SUN')
sun=bpy.context.object
sun.rotation_euler=Vector((1,.75,-1.2)).to_track_quat('-Z','Y').to_euler()
sun.data.energy=3.5
sun.data.angle=.32
def render(name,pos,scale,center=(0,0,0),width=1348,height=1167):
    cam.location=Vector(center)+Vector(pos).normalized()*62
    cam.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=scale
    sc.render.resolution_x=width
    sc.render.resolution_y=height
    sc.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
render('clay',(0,-.8285,.56),1348/32)
grass=mat('Meadow',(.39,.45,.074))
sand=mat('Dune',(.94,.62,.26))
cliff=mat('Sandstone',(.54,.349,.235))
cap=mat('Heather',(.255,.328,.042))
for name in geo.files:
    if name.endswith('_tri'): continue
    m=bpy.data.meshes[name]
    land=name=='Terrace'
    m.materials.append(grass if land else cliff)
    m.materials.append(sand if land else cap)
    u,v,w=geo[name][geo[name+'_tri']].mean(axis=1).T
    n=np.empty(3*len(m.polygons),'f')
    m.polygons.foreach_get('normal',n)
    if land:
        select=(w<.56+.05*np.sin(u*4+v*2))&(v<(-.95*u-15))
    else:
        select=(n[2::3]>.68)&(w>geo[name][:,2].max()*.79)&(v>-9)&(name not in ('East_Block','East_Ledge','North_Fin','East_Notch','West_Step','North_Talus'))
    m.polygons.foreach_set('material_index',select.astype('i'))
render('colour',(0,-.8285,.56),1348/32)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Strata.blend'),compress=True)
render('west',(1,-.65,.43),21,(-9,2,2.8),900,610)
