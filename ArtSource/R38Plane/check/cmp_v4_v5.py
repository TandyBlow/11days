from PIL import Image
import numpy as np
paper = np.array([245,238,225])
v4 = np.asarray(Image.open('ArtSource/R38Plane/r02_v4_raw.png').convert('RGBA'))[...,3] > 40
v5im = np.asarray(Image.open('ArtSource/R38Plane/r02_v5.png').convert('RGB')).astype(int)
v5 = np.abs(v5im-paper).sum(axis=2) > 30
out = np.full((1000,640,3),255,np.uint8)
out[v4] = [255,120,120]
out[v5] = [120,120,255]
out[v4&v5] = [170,60,170]
Image.fromarray(out).save('ArtSource/R38Plane/check/masks_v4v5.png')
for nm,m in [('v4',v4),('v5',v5)]:
    ys,xs=np.where(m)
    print(nm,'bbox x',xs.min(),xs.max(),'y',ys.min(),ys.max(),'w',xs.max()-xs.min(),'h',ys.max()-ys.min())
# widths at selected rows
for y in [250,350,450,550,650,750,850,950]:
    r4=np.where(v4[y])[0]; r5=np.where(v5[y])[0]
    f=lambda r: (r.min(),r.max()) if len(r) else None
    print(y, 'v4',f(r4),'v5',f(r5))
