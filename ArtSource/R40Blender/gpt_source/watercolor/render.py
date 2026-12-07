"""Watercolor material + compositor experiment. Blender 4.3.2."""
import bpy, math
from pathlib import Path
P=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(P.parent/'11days_npr/npr_final.blend'))
s=bpy.context.scene
vl=bpy.context.view_layer
s.render.image_settings.color_mode='RGBA'
s.render.film_transparent=True
s.cycles.seed=0
s.cycles.samples=24
# Use material AOV to control the bleed and pigment edge for each surface.
a=vl.aovs.add();a.name='WaterControl';a.type='VALUE'
def wire(n,l,k,v):
    if isinstance(v,(float,int,tuple,list)):n.inputs[k].default_value=v
    else:l.new(v,n.inputs[k])
def calc(n,l,op,a,b):
    t=n.new('ShaderNodeMath');t.operation=op;wire(t,l,0,a);wire(t,l,1,b);return t.outputs[0]
def mix(n,l,mode,f,a,b):
    t=n.new('ShaderNodeMixRGB');t.blend_type=mode
    for i,v in enumerate([f,a,b]):wire(t,l,i,v)
    return t.outputs[0]
def ramp(n,l,x,stops):
    t=n.new('ShaderNodeValToRGB');t.color_ramp.interpolation='EASE'
    r=t.color_ramp;r.elements.remove(r.elements[1]);r.elements[0].position=stops[0][0];r.elements[0].color=stops[0][1]
    for p,c in stops[1:]:r.elements.new(p).color=c
    l.new(x,t.inputs[0]);return t.outputs[0]
def noise(n,l,coord,scale,detail=2,rough=.64):
    t=n.new('ShaderNodeTexNoise');t.inputs['Scale'].default_value=scale;t.inputs['Detail'].default_value=detail;t.inputs['Roughness'].default_value=rough;l.new(coord,t.inputs['Vector']);return t.outputs['Fac']
def scalar_ramp(n,l,x,stops):
    return ramp(n,l,x,[(p,(v,v,v,1)) for p,v in stops])
# strength settings: wash, paper granulation, edge/bleed
settings={
 'plaster':(.52,.30,.85),'stone':(.35,.23,.72),'mortar':(.20,.20,.60),
 'wood':(.21,.22,.42),'teal':(.37,.22,.63),'clay':(.39,.27,.62),
 'glass':(.08,.05,.10),'dark opening':(.02,.05,.10),'iron':(.13,.09,.16)}
glass_base=None
for m in bpy.data.materials:
    if not m.get('NPR'):continue
    n=m.node_tree.nodes;l=m.node_tree.links
    em=next(t for t in n if t.bl_idname=='ShaderNodeEmission')
    if not em.inputs['Color'].is_linked:continue
    src=em.inputs['Color'].links[0].from_socket
    geo=next(t for t in n if t.bl_idname=='ShaderNodeNewGeometry')
    pos=geo.outputs['Position'];tc=n.new('ShaderNodeTexCoord')
    strength,grain,bleed=next((v for k,v in settings.items() if m.name.startswith(k)),(.25,.17,.4))
    # Keep independent nonuniform washes attached to surface, not just to the final image.
    broad=noise(n,l,pos,2.5,3.0,.76)
    mid=noise(n,l,pos,9.0,2.0,.70)
    wet=calc(n,l,'ADD',calc(n,l,'MULTIPLY',broad,.73),calc(n,l,'MULTIPLY',mid,.27))
    wash=scalar_ramp(n,l,wet,[(.20,.05),(.38,.12),(.51,.43),(.65,.85),(.80,1)])
    # Vary transmitted pigment density. Mix with lit paper, separately from shading.
    light=next(t.outputs[0] for t in n if t.bl_idname=='ShaderNodeValToRGB' and len(t.color_ramp.elements)==5)
    paper=mix(n,l,'MULTIPLY',1,(.94,.88,.76,1),light)
    density=calc(n,l,'MULTIPLY',wash,strength)
    c=mix(n,l,'MIX',density,src,paper)
    # Strong-pigment pool patches. Lower values in selected areas, not a dark outline.
    pool=scalar_ramp(n,l,wet,[(.18,.72),(.32,.81),(.48,.99),(.67,1)])
    c=mix(n,l,'MULTIPLY',.8*strength,c,pool)
    # Rough paper grain in image plane at two scales (paper is not part of the building geometry).
    q=noise(n,l,tc.outputs['Window'],420,2.1,.72)
    fine=noise(n,l,tc.outputs['Window'],930,1.5,.68)
    combined=calc(n,l,'ADD',calc(n,l,'MULTIPLY',q,.72),calc(n,l,'MULTIPLY',fine,.28))
    pits=scalar_ramp(n,l,combined,[(.16,.55),(.32,.72),(.49,.92),(.63,1)])
    c=mix(n,l,'MULTIPLY',grain,c,pits)
    # Local very fine 'dry brush' pigment absence.
    dry=scalar_ramp(n,l,combined,[(.12,0),(.58,0),(.74,1)])
    c=mix(n,l,'MIX',calc(n,l,'MULTIPLY',dry,.46*strength),c,paper)
    l.new(c,em.inputs['Color'])
    aov=n.new('ShaderNodeOutputAOV');aov.aov_name='WaterControl';aov.inputs['Value'].default_value=bleed
    m['watercolor_strength']=strength;m['paper_grain']=grain;m['bleed']=bleed
# compositor: all operations before final alpha restoration
s.use_nodes=True
nt=s.node_tree;n=nt.nodes;l=nt.links;n.clear()
def node(k,label):q=n.new(k);q.label=label;return q
def ccalc(op,a,b):
    q=node('CompositorNodeMath',op);q.operation=op;wire(q,l,0,a);wire(q,l,1,b);return q.outputs[0]
def cmix(mode,f,a,b,label):
    q=node('CompositorNodeMixRGB',label);q.blend_type=mode;q.use_clamp=False
    for i,v in enumerate([f,a,b]):wire(q,l,i,v)
    return q.outputs[0]
def blur(img,r):
    q=node('CompositorNodeBlur',f'{r}px diffusion');q.filter_type='GAUSS';q.size_x=r;q.size_y=r;l.new(img,q.inputs['Image']);return q.outputs[0]
def convert(img,mapping):
    q=node('CompositorNodePremulKey',mapping);q.mapping=mapping;l.new(img,q.inputs['Image']);return q.outputs[0]
r=node('CompositorNodeRLayers','Raw shader')
raw=r.outputs['Image'];alpha=r.outputs['Alpha']
ctrl=r.outputs['WaterControl']
base=convert(raw,'PREMUL_TO_STRAIGHT')
# Gaussian blur uses premultiplied RGB followed by division by blurred alpha.
wet=convert(blur(raw,3),'PREMUL_TO_STRAIGHT')
mixed=cmix('MIX',ccalc('MULTIPLY',ctrl,.62),base,wet,'Local wet-in-wet')
# Darker side of a transition: if blurred pigment colour is lighter, darken local pigment.
around=convert(blur(raw,7),'PREMUL_TO_STRAIGHT')
delta=cmix('SUBTRACT',1,around,base,'Gradient on dark side')
lum=node('CompositorNodeRGBToBW','Edge energy');l.new(delta,lum.inputs[0])
positive=ccalc('MAXIMUM',lum.outputs[0],0.0)
mult=ccalc('MINIMUM',ccalc('MULTIPLY',positive,3.8),.36)
weight=ccalc('MULTIPLY',mult,ctrl)
pooled=cmix('MULTIPLY',weight,mixed,(.32,.38,.43,1),'Pigment pooling')
# separate outputs; preserve source alpha and premultiply RGB once.
def preserve(c):
    q=node('CompositorNodeSetAlpha','Original silhouette');q.mode='REPLACE_ALPHA';l.new(c,q.inputs[0]);l.new(alpha,q.inputs[1]);return convert(q.outputs[0],'STRAIGHT_TO_PREMUL')
wetout=preserve(mixed);fullout=preserve(pooled)
out=node('CompositorNodeComposite','C9 final');l.new(fullout,out.inputs[0])
def fileout(img,name):
    q=node('CompositorNodeOutputFile',name);q.base_path=str(P);q.format.file_format='PNG';q.format.color_mode='RGBA';q.file_slots[0].path=name+'_';l.new(img,q.inputs[0]);return q
rawfile=fileout(raw,'C7_surface')
wetfile=fileout(wetout,'C8_bleed')
# Arrange compositor nodes for inspection, roughly in creation order; no overlap
for i,t in enumerate(n):t.location=((i%6)*220,-(i//6)*235)
s.render.filepath=str(P/'C9_day.png')
bpy.ops.wm.save_as_mainfile(filepath=str(P/'watercolor.blend'))
bpy.ops.render.render(write_still=True)
for f in [rawfile,wetfile]:n.remove(f)
# same geometry, same alpha, night ramp and glowing window
night=[(.060,.100,.205,1),(.095,.155,.27,1),(.22,.29,.42,1),(.32,.41,.57,1),(.36,.46,.62,1)]
# identify original light ramps by checking stops; new scalar ramps may also have 5
for m in bpy.data.materials:
    if not m.get('NPR'):continue
    for t in m.node_tree.nodes:
        if t.bl_idname=='ShaderNodeValToRGB' and len(t.color_ramp.elements)==5 and abs(t.color_ramp.elements[1].position-.32)<1e-4 and abs(t.color_ramp.elements[2].position-.52)<1e-4:
            for e,c in zip(t.color_ramp.elements,night):e.color=c
g=bpy.data.materials['glass'];gn=g.node_tree.nodes;gl=g.node_tree.links;em=next(t for t in gn if t.bl_idname=='ShaderNodeEmission')
for link in list(em.inputs['Color'].links):gl.remove(link)
em.inputs['Color'].default_value=(.92,.46,.12,1)
s.render.filepath=str(P/'C9_night.png')
bpy.ops.render.render(write_still=True)
