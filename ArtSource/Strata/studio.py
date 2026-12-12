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
    o.modifiers.new('Chisel','DECIMATE').ratio=.62 if name=='Terrace' else .19
    if name=='Terrace':
        print('UP',max(m.polygons,key=lambda p:p.center.z).normal)
        m.polygons.foreach_set('use_smooth',np.ones(len(m.polygons),bool))
bpy.ops.mesh.primitive_plane_add(size=440)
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
sea.data.materials.append(mat('Sea',(.047,.207,.35)))
bpy.ops.object.camera_add()
cam=bpy.context.object
sc.camera=cam
cam.data.clip_end=550
cam.data.type='ORTHO'
sc.render.engine='CYCLES'
sc.view_settings.view_transform='Khronos PBR Neutral'
sc.cycles.samples=4
sc.cycles.max_bounces=2
sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Sky')
sc.world.use_nodes=True
sky=sc.world.node_tree.nodes.get('Background')
sky.inputs[0].default_value=(.58,.69,1,1)
sky.inputs[1].default_value=.75
bpy.ops.object.light_add(type='SUN')
sun=bpy.context.object
sun.rotation_euler=Vector((1,.84,-1.44)).to_track_quat('-Z','Y').to_euler()
sun.data.energy=3.12
sun.data.color=(1,.855,.616)
sun.data.angle=.32
def render(name,pos,scale,center=(0,0,0),width=1348,height=1167):
    cam.location=Vector(center)+Vector(pos).normalized()*62
    cam.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=scale
    sc.render.resolution_x=width
    sc.render.resolution_y=height
    sc.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
clay=mat('Clay',(.425,.421,.414))
for obj in sc.objects:
    if obj.type=='MESH' and obj!=sea: obj.data.materials.append(clay)
render('clay',(0,-.8285,.56),1348/32)
for obj in sc.objects:
    if obj.type=='MESH' and obj!=sea: obj.data.materials.clear()
grass=mat('Meadow',(.435,.469,.084))
sand=mat('Dune',(.94,.62,.26))
cliff=mat('Sandstone',(.695,.488,.362))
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
        select=(n[2::3]>.82)&(w>geo[name][:,2].max()*.89)&(v>-9)&(name not in ('East_Block','East_Ledge','North_Fin','East_Notch','West_Step','North_Talus'))
    m.polygons.foreach_set('material_index',select.astype('i'))
exec((out/'paint.py').read_text())
exec((out/'garden.py').read_text())
for name,match in [('01 Coast',lambda o:o.name in ('Terrace','Tide')),('02 Bedrock',lambda o:o.type=='MESH' and not o.name.startswith('Scrub_')),('03 Foliage',lambda o:o.type=='MESH'),('04 Lighting and camera',lambda o:True)]:
    group=bpy.data.collections.new(name)
    sc.collection.children.link(group)
    for obj in list(sc.collection.objects):
        if match(obj):
            group.objects.link(obj)
            sc.collection.objects.unlink(obj)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.region_3d.view_perspective='CAMERA'
            space.region_3d.view_distance=35
            space.overlay.show_overlays=False
            space.shading.color_type='MATERIAL'
            space.shading.show_cavity=True
render('colour',(0,-.8285,.56),1348/32)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Strata.blend'),compress=True)
render('west',(1,-.65,.43),21,(-9,2,2.8),900,610)
