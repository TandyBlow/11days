from pathlib import Path
import bpy
from mathutils import Vector
sc=bpy.context.scene
cam=sc.camera
sc.cycles.samples=2
sc.render.resolution_x=700
sc.render.resolution_y=700
for name,pos in [('plan',(0,0,1)),('reverse',(-.42,1,.58)),('north',(0,1,.04)),('south',(0,-1,.04)),('eastside',(1,0,.04)),('westside',(-1,0,.04))]:
    cam.location=Vector(pos).normalized()*64
    cam.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    if name=='plan': cam.rotation_euler=(0,0,0)
    sc.objects['Tide'].hide_render=name not in ('plan','reverse')
    cam.data.ortho_scale=52
    if name=='north':
        sc.render.resolution_y=270
        cam.location.z+=1.7
    elif name in ['south','eastside','westside']: cam.location.z+=1.7
    sc.render.filepath=str(Path(__file__).parent/(name+'.png'))
    bpy.ops.render.render(write_still=True)
sc.objects['Tide'].hide_render=False
sc.render.resolution_percentage=100
for name,pos,span,focus in [
    ('summit',(-.22,-1,.34),13,(2,14.8,3.7)),
    ('east',(-1,-.49,.48),18,(10,8,2.8)),
    ('strand',(.55,-1,.29),16,(-6,-14,1)),
    ('tip',(1,-.88,.4),9,(1,-20,1)),
    ('cap',(.35,-1,.56),9,(-8,8,4.2)),
    ('foot',(1,-.5,.19),9,(-7.8,4,1.35)),
    ('dusk',(.36,-1,.66),45,(0,0,1))]:
    if name=='dusk':
        sun=next(o for o in sc.objects if o.type=='LIGHT')
        sun.rotation_euler=Vector((-.8,-.63,-.55)).to_track_quat('-Z','Y').to_euler()
    cam.location=Vector(focus)+Vector(pos).normalized()*60
    cam.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=span
    sc.render.resolution_x=850
    sc.render.resolution_y=580 if name!='dusk' else 780
    sc.render.filepath=str(Path(__file__).parent/(name+'.png'))
    bpy.ops.render.render(write_still=True)
