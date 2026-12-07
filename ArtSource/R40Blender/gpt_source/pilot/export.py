import bpy,json
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view
from pathlib import Path
P=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(P/'pilot_textured.blend'))
s=bpy.context.scene
s.camera=bpy.data.objects['Camera_43']
def uv(p):
    a=world_to_camera_view(s,s.camera,Vector(p));return [round(a.x,6),round(1-a.y,6)]
data={'camera':{'azimuth':45,'elevation':43,'type':'ORTHO','resolution':[1200,1200]},'positions_uv_top_left':{'smoke':uv((.75,.98,4.025)), 'flag_mount_start':uv((-1.82,-2.1,2.08)), 'flag_mount_end':uv((-1.82,-2.65,2.08)), 'ground_pivot':uv((0,0,0))},'windows':[{'name':o.name,'center_uv':uv(o.location)}for o in s.objects if o.name.startswith('dark glass')]}
(P/'anchors.json').write_text(json.dumps(data,indent=2))
for m in bpy.data.materials:m.diffuse_color=(1,1,1,1) if m.name=='glass' else (0,0,0,1)
s.render.engine='BLENDER_WORKBENCH';sh=s.display.shading;sh.light='FLAT';sh.color_type='MATERIAL';sh.show_shadows=False;sh.show_cavity=False;sh.show_specular_highlight=False;sh.background_type='WORLD';s.world.color=(0,0,0);s.render.film_transparent=True;s.render.image_settings.color_mode='RGBA';s.view_settings.view_transform='Standard';s.view_settings.exposure=0;s.render.filepath=str(P/'window_mask.png');bpy.ops.render.render(write_still=True)
