import json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
ROOT='.'
plan=json.load(open('ArtSource/R38Plane/r02_plan_v2.json',encoding='utf-8'))
im=Image.open('Assets/Sprites/Resident_02_final.png').convert('RGBA')
mask=Image.new('L', im.size, 255)
d=ImageDraw.Draw(mask)
for pl in plan['planes']:
    d.polygon([tuple(q) for q in pl['src_corners']], fill=0)
for poly in plan.get('residual_exclude_polys',[]):
    d.polygon([tuple(q) for q in poly], fill=0)
mask=mask.filter(ImageFilter.MinFilter(11))
res=im.copy()
res.putalpha(Image.composite(im.getchannel('A'), Image.new('L',im.size,0), mask))
bg=Image.new('RGBA', im.size, (60,60,60,255))
bg.alpha_composite(res)
bg.convert('RGB').save('ArtSource/R38Plane/check/residual_only.png')
print('saved')
