import json, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
plan=json.load(open(sys.argv[1],encoding='utf-8'))
im=Image.open('Assets/Sprites/Resident_02_final.png').convert('RGBA')
mask=Image.new('L', im.size, 255); d=ImageDraw.Draw(mask)
for pl in plan['planes']: d.polygon([tuple(q) for q in pl['src_corners']], fill=0)
for poly in plan.get('residual_exclude_polys',[]): d.polygon([tuple(q) for q in poly], fill=0)
mask=mask.filter(ImageFilter.MinFilter(11))
res=Image.new('RGBA', im.size, (0,0,0,0))
res.paste(im, (0,0), Image.composite(im.getchannel('A'), Image.new('L',im.size,0), mask))
# assembly image
asm=Image.open(sys.argv[2]).convert('RGBA')
bg=Image.new('RGBA', asm.size, (245,238,225,255)); bg.alpha_composite(asm)
# residual overlay translated same as assembler: source dl -> dst dl
verts={v['name']:np.array(v['world'],float) for v in plan['vertices']}
import numpy as np
RIGHT=np.array([0.7071,-0.7071,0.0]); UP=np.array([-0.3536,-0.3536,0.8656]); SCALE=500.0
base=verts.get('gf',np.array([0.4,0.4,0.0]))
def project(p):
    return np.array([SCALE*float(np.dot(p,RIGHT)), -SCALE*(float(np.dot(p,UP))-float(np.dot(base,UP)))])
W,H=plan['canvas']; ox,oy=W/2.0,H-1.0
ref=[pl for pl in plan['planes'] if pl['name']==plan.get('residual_ref','deck')][0]
src0=np.array(ref['src_corners'][0],float)
dst0=project(verts[ref['vertex_names'][0]])+np.array([ox,oy])
s=float(plan.get('residual_scale',1.0))
pos=(int(round(dst0[0]-src0[0]*s)),int(round(dst0[1]-src0[1]*s)))
tint=Image.new('RGBA', im.size, (255,0,0,0))
a=res.getchannel('A').point(lambda v: 110 if v>40 else 0)
tint.putalpha(a)
bg.alpha_composite(res.resize((round(im.width*s),round(im.height*s)), Image.LANCZOS), pos)
red=Image.new('RGBA',(round(im.width*s),round(im.height*s)),(255,0,0,0)); red.putalpha(tint.getchannel('A').resize(red.size, Image.NEAREST))
bg.alpha_composite(red, pos)
out=sys.argv[3]
bg.convert('RGB').save(out); print('saved',out,'pos',pos,'s',s)
