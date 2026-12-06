from PIL import Image
import numpy as np

k = 566/406.0
src = Image.open('Assets/Sprites/Resident_02_final.png').convert('RGBA')
src = src.resize((round(src.width*k), round(src.height*k)), Image.LANCZOS)
off = (round(320-240*k), round(782.6-535*k))
paper = np.array([245,238,225])

def place(canvas, img, off, fill=False):
    x0, y0 = off
    W, H = canvas.shape[1], canvas.shape[0]
    w, h = img.shape[1], img.shape[0]
    sx0, sy0 = max(0, -x0), max(0, -y0)
    dx0, dy0 = max(0, x0), max(0, y0)
    w = min(w - sx0, W - dx0); h = min(h - sy0, H - dy0)
    canvas[dy0:dy0+h, dx0:dx0+w] = img[sy0:sy0+h, sx0:sx0+w]

sa = np.zeros((1000,640), bool)
a = np.asarray(src.getchannel('A')) > 40
place(sa, a, off)
for name in ['v4','v5']:
    flat = Image.open(f'ArtSource/R38Plane/r02_{name}.png').convert('RGB')
    rgb = np.asarray(flat).astype(int)
    m = np.abs(rgb-paper).sum(axis=2) > 30
    out = np.full((1000,640,3), 255, np.uint8)
    out[sa] = [255,120,120]
    out[m] = [120,120,255]
    out[sa & m] = [170,60,170]
    Image.fromarray(out).save(f'ArtSource/R38Plane/check/masks_{name}.png')
    ys, xs = np.where(sa); print(name, 'src bbox x', xs.min(), xs.max(), 'y', ys.min(), ys.max())
    ys, xs = np.where(m);  print(name, 'asm bbox x', xs.min(), xs.max(), 'y', ys.min(), ys.max())
    # compare top of silhouette at several x, and left/right at several y
    for x in range(200, 620, 40):
        ys1 = np.where(sa[:, x])[0]; ys2 = np.where(m[:, x])[0]
        if len(ys1) and len(ys2):
            print(f'  x={x}: src top {ys1.min():4d}  asm top {ys2.min():4d}   d={ys2.min()-ys1.min():+4d}')
