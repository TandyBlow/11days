import bpy, math, json
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view
from pathlib import Path
P=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(P/'pilot.blend'))
s=bpy.context.scene
s.camera=bpy.data.objects['Camera_43']
atlas=bpy.data.images.load(str(P/'material_atlas.png'),check_existing=True)
atlas.pack()
categories={'plaster':(0,.5),'stone':(0,0),'teal':(.5,0),'teal pale':(.5,0)}
for m in bpy.data.materials:
    if m.name.startswith('clay'):categories[m.name]=(.5,.5)
for name,origin in categories.items():
    m=bpy.data.materials.get(name)
    if not m:continue
    n=m.node_tree.nodes;l=m.node_tree.links;b=n.get('Principled BSDF');b.inputs['Roughness'].default_value=.98
    t=n.new('ShaderNodeTexImage');t.image=atlas;t.interpolation='Linear';t.extension='EXTEND'
    uv=n.new('ShaderNodeUVMap');uv.uv_map='PainterAtlas';l.new(uv.outputs['UV'],t.inputs['Vector'])
    if name.startswith('clay'):
        mix=n.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=.20;mix.inputs[2].default_value=m.diffuse_color;l.new(t.outputs['Color'],mix.inputs[1]);l.new(mix.outputs[0],b.inputs['Base Color'])
    else:l.new(t.outputs['Color'],b.inputs['Base Color'])
for o in list(s.objects):
    if o.type!='MESH' or not o.data.materials:continue
    name=o.data.materials[0].name
    if name not in categories:continue
    uv=o.data.uv_layers.new(name='PainterAtlas');ox,oy=categories[name]
    for poly in o.data.polygons:
        no=o.matrix_world.to_3x3()@poly.normal
        axis=max(range(3),key=lambda q:abs(no[q]))
        for idx in poly.loop_indices:
            p=o.matrix_world@o.data.vertices[o.data.loops[idx].vertex_index].co
            if name.startswith('clay'):
                u=(p.x+2.5)/5;v=(p.y+2.5)/5
            elif axis==2:
                u=(p.x+2.5)/5;v=(p.y+2.5)/5
            elif axis==0:
                u=(p.y+2.5)/5;v=p.z/4.2
            else:
                u=(p.x+2.5)/5;v=p.z/4.2
            # avoid adjacent atlas quadrant
            uv.data[idx].uv=(ox+.009+.482*max(0,min(1,u)),oy+.009+.482*max(0,min(1,v)))
# add soft texture to timber with procedural noise, keep colour
for m in [bpy.data.materials.get('wood')]:
    n=m.node_tree.nodes;l=m.node_tree.links;b=n.get('Principled BSDF');coord=n.new('ShaderNodeTexCoord');mapping=n.new('ShaderNodeVectorMath');mapping.operation='MULTIPLY';mapping.inputs[1].default_value=(6,6,.65);l.new(coord.outputs['Object'],mapping.inputs[0]);noise=n.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=8;noise.inputs['Detail'].default_value=3;l.new(mapping.outputs['Vector'],noise.inputs['Vector']);r=n.new('ShaderNodeValToRGB');r.color_ramp.elements[0].color=(.18,.08,.035,1);r.color_ramp.elements[1].color=(.52,.31,.13,1);l.new(noise.outputs['Fac'],r.inputs[0]);l.new(r.outputs[0],b.inputs['Base Color'])
def light(n,loc,energy,color,size):
    bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=n;o.data.energy=energy;o.data.color=color;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,1.2))-o.location).to_track_quat('-Z','Y').to_euler();return o
key=light('warm key',(-4,-6,9),1800,(1,.88,.71),7)
fill=light('cool fill',(6,-1,7),1100,(.77,.88,1),7)
back=light('top fill',(-4,5,8),1100,(1,.96,.87),8)
s.world.use_nodes=True;s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.45,.52,.61,1);s.world.node_tree.nodes.get('Background').inputs[1].default_value=.5
s.render.engine='CYCLES';s.cycles.samples=64;s.cycles.use_denoising=False
s.render.film_transparent=True;s.render.image_settings.color_mode='RGBA';s.view_settings.view_transform='Standard';s.view_settings.look='None';s.view_settings.exposure=-.35
s.render.resolution_x=1200;s.render.resolution_y=1200
s.render.filepath=str(P/'C_texture_day.png')
bpy.ops.wm.save_as_mainfile(filepath=str(P/'pilot_textured.blend'))
bpy.ops.render.render(write_still=True)
# render night with same geometry and lit window panes
key.data.energy=260;key.data.color=(.49,.65,1);fill.data.energy=340;fill.data.color=(.42,.60,1);back.data.energy=220;back.data.color=(.50,.66,1)
s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.25,.37,.7,1);s.world.node_tree.nodes.get('Background').inputs[1].default_value=.24
b=bpy.data.materials['glass'].node_tree.nodes.get('Principled BSDF');b.inputs['Base Color'].default_value=(1,.55,.13,1);b.inputs['Emission Color'].default_value=(1,.46,.065,1);b.inputs['Emission Strength'].default_value=2.1
s.render.filepath=str(P/'C_texture_night.png');bpy.ops.render.render(write_still=True)
