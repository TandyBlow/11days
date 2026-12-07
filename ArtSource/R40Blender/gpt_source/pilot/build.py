import bpy, math, random
from mathutils import Vector
from pathlib import Path
P=Path(__file__).parent
random.seed(1223)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
def mat(n,c):
    m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);m.use_nodes=True;b=m.node_tree.nodes.get('Principled BSDF');b.inputs['Base Color'].default_value=(*c,1);b.inputs['Roughness'].default_value=.86;return m
plaster=mat('plaster',(.78,.63,.43));stone=mat('stone',(.68,.62,.49));mortar=mat('mortar',(.50,.45,.35));wood=mat('wood',(.35,.20,.105));teal=mat('teal',(.22,.42,.40));teal2=mat('teal pale',(.26,.47,.44));glass=mat('glass',(.12,.17,.20));dark=mat('dark opening',(.07,.055,.047));iron=mat('iron',(.23,.20,.16))
tiles=[mat('clay%02d'%i,c) for i,c in enumerate([(.59,.25,.13),(.66,.30,.17),(.70,.34,.18),(.56,.24,.15),(.63,.30,.20),(.74,.37,.20)])]
def box(n,loc,dim,m,bevel=.018,rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=n;o.dimensions=dim;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if rot:o.rotation_euler=rot
    o.data.materials.append(m)
    if bevel:
        b=o.modifiers.new('soft edges','BEVEL');b.width=bevel;b.segments=2
        o.modifiers.new('weighted normals','WEIGHTED_NORMAL')
    return o
def cylinder(n,loc,r,depth,m,rot=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=r,depth=depth,location=loc);o=bpy.context.object;o.name=n;o.data.materials.append(m)
    if rot:o.rotation_euler=rot
    return o
def mesh(n,verts,faces,m):
    me=bpy.data.meshes.new(n);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(n,me);bpy.context.collection.objects.link(o);me.materials.append(m);return o
# 4.2 x 4.0 world footprint, 2 x 1.18 floors
box('ground slab',(0,0,.065),(4.8,4.6,.13),mortar)
# paving border with independent rectangular stones
for i in range(12):
    for j in range(11):
        if i not in (0,11) and j not in (0,10):continue
        x=-2.2+i*.4;y=-2.09+j*.418
        box('paving stone',(x,y,.14),(.388,.406,.10),stone,.012)
box('two floors',(0,0,1.36),(4.2,4.0,2.36),plaster,.025)
for z in [.24,1.35,2.53]:
    box('stone band',(0,0,z),(4.30,4.10,.12),stone,.012)
# visible corner stone blocks
for a,b in [(1,-1),(-1,-1),(1,1)]:
    for k in range(8):
        box('corner stone',(a*2.09,b*1.99,.35+k*.28),(.28,.28,.24),stone,.018)
# roof gable, ridge along Y
eave=2.57;half=2.34;rise=1.18;ridge=eave+rise;length=4.48
verts=[(-half,-length/2,eave),(half,-length/2,eave),(0,-length/2,ridge),(-half,length/2,eave),(half,length/2,eave),(0,length/2,ridge)]
mesh('triangular gables',verts,[(0,2,1),(3,4,5),(0,3,5,2),(1,2,5,4),(0,1,4,3)],plaster)
angle=math.atan2(rise,half);sl=math.hypot(half,rise)
# geometric tiles; short overlap in uphill direction
for sign in [-1,1]:
    rot=(0,sign*angle,0)
    for row in range(9):
        d=(row+.5)*sl/9
        x=sign*d*math.cos(angle);z=ridge-d*math.sin(angle)+.055
        for col in range(12):
            y=-length/2+(col+.5)*length/12
            box('terracotta tile',(x,y,z), (sl/9+.035,length/12-.012,.10),random.choice(tiles),.024,rot)
    # downsloping verge beam on each gable end
    for y in [-length/2-.025,length/2+.025]:
        box('gable verge',(sign*half/2,y,eave+rise/2-.028),(sl+.08,.13,.15),wood,.025,rot)
    box('eave fascia',(sign*half,0,eave-.05),(.14,length+.08,.18),wood,.018)
for j in range(12):
    cylinder('ridge cap',(0,-length/2+(j+.5)*length/12,ridge+.07),.105,length/12+.014,tiles[1],(math.pi/2,0,0))
# open chimney with black interior floor, walls, ring crown
cx,cy=.75,.98;bottom=3.12;top=4.01;outer=.60;thick=.12
for z in [3.23,3.49,3.75]:
    for sx in [-1,1]:
        box('chimney side',(cx+sx*(outer-thick)/2,cy,z),(thick,outer,.25),stone,.015)
    for sy in [-1,1]:
        box('chimney end',(cx,cy+sy*(outer-thick)/2,z),(outer-2*thick,thick,.25),stone,.015)
box('chimney cavity',(cx,cy,3.69),(.35,.35,.025),dark,0)
for sx in [-1,1]:box('rim',(cx+sx*.285,cy,3.96),(.17,.72,.13),stone,.018)
for sy in [-1,1]:box('rim',(cx,cy+sy*.285,3.96),(.42,.17,.13),stone,.018)
# detail windows on front and right face using local face coordinates
def elem(face,u,z,dep,dim,m,name):
    w,d,h=dim
    if face=='front':return box(name,(u,-2.0-dep,z),(w,d,h),m,.009)
    return box(name,(2.1+dep,u,z),(d,w,h),m,.009)
def window(face,u,z):
    elem(face,u,z,.035,(.70,.075,.70),wood,'window outer frame')
    elem(face,u,z,.080,(.555,.026,.555),glass,'dark glass')
    elem(face,u,z,.105,(.045,.035,.57),wood,'vertical mullion')
    elem(face,u,z,.105,(.57,.035,.048),wood,'horizontal mullion')
    elem(face,u,z-.37,.095,(.83,.20,.10),stone,'window sill')
    for sx in [-1,1]:
        elem(face,u+sx*.48,z,.07,(.23,.10,.67),teal,'shutter')
        for sz in [-1,1]:elem(face,u+sx*.48,z+sz*.265,.129,(.23,.035,.05),teal2,'shutter brace')
        elem(face,u+sx*.48,z,.135,(.022,.022,.60),teal2,'shutter seam')
for face in ['front','right']:
    for z in [.82,1.96]:
        for u in [-1.03,1.03]:
            if face=='front' and z==.82 and u==1.03:continue
            window(face,u,z)
# door with boards, edge frame, iron ring
elem('front',1.03,.74,.055,(.87,.10,1.14),wood,'door frame')
for k in range(5):
    elem('front',1.03+(k-2)*.143,.72,.12,(.137,.055,1.02),wood,'door plank')
elem('front',1.03,.29,.165,(.84,.07,.08),iron,'door hinge strap')
cylinder('knob',(1.30,-2.18,.78),.044,.065,iron,(math.pi/2,0,0))
for k in range(2):
    box('front step',(1.03,-2.13-k*.19,.145+(1-k)*.075),(1.03,.20,.10+(1-k)*.08),stone,.013)
# secured flag bracket; separate fabric attachment to be exported later
elem('front',-1.82,1.94,.08,(.15,.09,.37),wood,'flag wall bracket')
cylinder('flag pole',(-1.82,-2.33,2.08),.039,.67,wood,(math.pi/2,0,0))
cylinder('flag finial',(-1.82,-2.68,2.08),.068,.075,wood,(math.pi/2,0,0))
br=box('flag diagonal support',(-1.82,-2.20,1.94),(.07,.07,.40),iron,.005,(-math.radians(43),0,0))
# camera
s=bpy.context.scene
target=Vector((0,0,1.82))
for elev in [43,30]:
    camd=Vector((1,-1,math.sqrt(2)*math.tan(math.radians(elev)))).normalized()
    bpy.ops.object.camera_add(location=target+camd*14);cam=bpy.context.object;cam.name=f'Camera_{elev}';cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=8.45
s.camera=bpy.data.objects['Camera_43'];s.render.engine='BLENDER_WORKBENCH';s.display.shading.light='STUDIO';s.display.shading.color_type='MATERIAL';s.display.shading.show_shadows=True;s.display.shading.show_cavity=True;s.display.shading.cavity_type='BOTH';s.display.shading.background_type='WORLD';s.world.color=(.92,.90,.86);s.render.resolution_x=1200;s.render.resolution_y=1200;s.render.resolution_percentage=100
for elev in [43,30]:
    s.camera=bpy.data.objects[f'Camera_{elev}'];s.render.filepath=str(P/f'guide_{elev}.png');bpy.ops.render.render(write_still=True)
s.camera=bpy.data.objects['Camera_43'];bpy.ops.wm.save_as_mainfile(filepath=str(P/'pilot.blend'))
