from PIL import Image
import numpy as np
k = 566/406.0
src = Image.open('Assets/Sprites/Resident_02_final.png').convert('RGBA')
src = src.resize((round(src.width*k), round(src.height*k)), Image.LANCZOS)
off = (round(320-240*k), round(782.6-535*k))
def place(canvas, img, off):
    x0,y0=off; H,W=canvas.shape; h,w=img.shape
    sx0,sy0=max(0,-x0),max(0,-y0); dx0,dy0=max(0,x0),max(0,y0)
    w=min(w-sx0,W-dx0); h=min(h-sy0,H-dy0)
    canvas[dy0:dy0+h,dx0:dx0+w]=img[sy0:sy0+h,sx0:sx0+w]
sa=np.zeros((1000,640),bool); place(sa,np.asarray(src.getchannel('A'))>40,off)
v4=np.asarray(Image.open('ArtSource/R38Plane/r02_v4_raw.png').convert('RGBA'))[...,3]>40
out=np.full((1000,640,3),255,np.uint8)
out[sa]=[255,120,120]; out[v4]=[120,120,255]; out[sa&v4]=[170,60,170]
Image.fromarray(out).save('ArtSource/R38Plane/check/masks_v4_src.png')
for nm,m in [('src',sa),('v4',v4)]:
    ys,xs=np.where(m); print(nm,'bbox x',xs.min(),xs.max(),'y',ys.min(),ys.max())
print('row extents (src vs v4):')
for y in range(150,1000,50):
    r1=np.where(sa[y])[0]; r2=np.where(v4[y])[0]
    f=lambda r:(int(r.min()),int(r.max())) if len(r) else None
    print(y,f(r1),f(r2))
