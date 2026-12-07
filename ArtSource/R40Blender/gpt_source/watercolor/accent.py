"""C10: an art-directed variant, using position-dependent brush marks."""
import bpy
from pathlib import Path
P=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(P/'watercolor.blend'))
s=bpy.context.scene
def wire(q,l,i,v):
    if isinstance(v,(tuple,list,float,int)):q.inputs[i].default_value=v
    else:l.new(v,q.inputs[i])
def mix(n,l,op,f,a,b):
    t=n.new('ShaderNodeMixRGB');t.blend_type=op
    for i,v in enumerate([f,a,b]):wire(t,l,i,v)
    return t.outputs[0]
def ramps(n,l,src,stops):
    t=n.new('ShaderNodeValToRGB');r=t.color_ramp;r.interpolation='EASE';r.elements.remove(r.elements[1]);r.elements[0].position=stops[0][0];r.elements[0].color=stops[0][1]
    for p,c in stops[1:]:r.elements.new(p).color=c
    l.new(src,t.inputs[0]);return t.outputs[0]
for m in bpy.data.materials:
    if not m.get('NPR'):continue
    n=m.node_tree.nodes;l=m.node_tree.links
    em=next(t for t in n if t.bl_idname=='ShaderNodeEmission')
    if not em.inputs['Color'].is_linked:continue
    src=em.inputs['Color'].links[0].from_socket
    g=next(t for t in n if t.bl_idname=='ShaderNodeNewGeometry')
    pos=g.outputs['Position']
    name=m.name
    # preserve geometry and brighten only selected patches.
    # all values are scene-linear RGB multipliers rather than an overlay tint.
    if name.startswith('clay'):
        scale=(1.3,2.1,2.0); low=(.67,.55,.61,1); high=(1.14,1.02,.82,1); strength=.68
        # Less uniform dark mortar outlines
        for t in n:
            if t.bl_idname=='ShaderNodeOutputAOV':t.inputs['Value'].default_value=.38
    elif name.startswith('plaster'):
        scale=(2.0,2.0,5.4);low=(.77,.73,.69,1);high=(1.09,1.05,1.0,1);strength=.68
    elif name.startswith(('stone','mortar')):
        scale=(3,3,5.5);low=(.70,.75,.81,1);high=(1.12,1.04,.91,1);strength=.47
    elif name.startswith('wood'):
        scale=(6,6,1.3);low=(.56,.51,.47,1);high=(1.09,1.03,.88,1);strength=.65
    elif name.startswith('teal'):
        scale=(9,9,2.1);low=(.45,.69,.72,1);high=(.90,1.13,1.02,1);strength=.7
    elif name=='glass':
        # reflected blue tones as soft bands, dark at top. Existing night emitter unaffected.
        scale=(3,3,7);low=(.44,.55,.7,1);high=(1.20,1.30,1.38,1);strength=.72
    else:continue
    v=n.new('ShaderNodeVectorMath');v.operation='MULTIPLY';l.new(pos,v.inputs[0]);v.inputs[1].default_value=scale
    q=n.new('ShaderNodeTexNoise');q.inputs['Scale'].default_value=3.4;q.inputs['Detail'].default_value=2.2;q.inputs['Roughness'].default_value=.62;q.inputs['Distortion'].default_value=.34;l.new(v.outputs[0],q.inputs['Vector'])
    variation=ramps(n,l,q.outputs['Fac'],[(.25,low),(.43,(.91,.91,.91,1)),(.56,(1,1,1,1)),(.73,high)])
    c=mix(n,l,'MULTIPLY',strength,src,variation)
    if name!='glass':
        # warmer roof, more chromatic timber/shutters, avoid uniform grey dilution.
        hs=n.new('ShaderNodeHueSaturation');hs.inputs['Saturation'].default_value=1.17 if name.startswith(('clay','teal','wood')) else 1.05;l.new(c,hs.inputs['Color']);c=hs.outputs[0]
        # Reinforce larger structural crevices (window frames and eaves).
        ao=n.new('ShaderNodeAmbientOcclusion');ao.inputs['Distance'].default_value=.38;ao.samples=12
        a=ramps(n,l,ao.outputs['AO'],[(0,(.24,.29,.38,1)),(.35,(.62,.68,.75,1)),(1,(1,1,1,1))])
        c=mix(n,l,'MULTIPLY',.46 if name.startswith('clay') else .58,c,a)
    l.new(c,em.inputs['Color'])
for t in list(s.node_tree.nodes):
    if t.bl_idname=='CompositorNodeOutputFile':s.node_tree.nodes.remove(t)
s.render.filepath=str(P/'C10_day.png')
bpy.ops.wm.save_as_mainfile(filepath=str(P/'watercolor_accent.blend'))
bpy.ops.render.render(write_still=True)
# night re-render with same silhouette
night=[(.060,.100,.205,1),(.095,.155,.27,1),(.22,.29,.42,1),(.32,.41,.57,1),(.36,.46,.62,1)]
for m in bpy.data.materials:
    if not m.get('NPR'):continue
    for t in m.node_tree.nodes:
        if t.bl_idname=='ShaderNodeValToRGB' and len(t.color_ramp.elements)==5 and abs(t.color_ramp.elements[1].position-.32)<1e-4 and abs(t.color_ramp.elements[2].position-.52)<1e-4:
            for e,c in zip(t.color_ramp.elements,night):e.color=c
g=bpy.data.materials['glass'];gn=g.node_tree.nodes;gl=g.node_tree.links;em=next(t for t in gn if t.bl_idname=='ShaderNodeEmission')
for link in list(em.inputs['Color'].links):gl.remove(link)
em.inputs['Color'].default_value=(.92,.46,.12,1)
s.render.filepath=str(P/'C10_night.png')
bpy.ops.render.render(write_still=True)
