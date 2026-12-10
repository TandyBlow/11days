import os

import numpy as np
from PIL import Image

BASE = r"D:\others\TapTapGameJam\11days_2\ArtSource\R45Evidence\R4.1"
SRC = os.path.join(BASE, "r2_inputs")
DST = os.path.join(BASE, "r2_triposr", "inputs_prep")
os.makedirs(DST, exist_ok=True)

PHOTOS = {
    "rockA": os.path.join("photos", "rockA_ref_45406670.jpg"),
    "rockB": os.path.join("photos", "rockB_ref_60349554.jpg"),
}


def save_foreground(src, dst, ratio=0.85):
    rgba = np.asarray(Image.open(src).convert("RGBA"))
    alpha = rgba[..., 3]
    ys, xs = np.where(alpha > 0)
    fg = rgba[ys.min() : ys.max() + 1, xs.min() : xs.max() + 1]
    h, w = fg.shape[:2]
    side = max(h, w)
    sq = np.zeros((side, side, 4), np.uint8)
    oy, ox = (side - h) // 2, (side - w) // 2
    sq[oy : oy + h, ox : ox + w] = fg
    new = int(round(side / ratio))
    canvas = np.zeros((new, new, 4), np.uint8)
    off = (new - side) // 2
    canvas[off : off + side, off : off + side] = sq
    Image.fromarray(canvas, "RGBA").save(dst)
    print("%s fg=%dx%d canvas=%dx%d" % (os.path.basename(dst), w, h, new, new), flush=True)


def save_square(src, dst):
    im = Image.open(src).convert("RGB")
    w, h = im.size
    side = max(w, h)
    canvas = Image.new("RGB", (side, side), (255, 255, 255))
    canvas.paste(im, ((side - w) // 2, (side - h) // 2))
    canvas.save(dst)
    print("%s %dx%d canvas=%dx%d" % (os.path.basename(dst), w, h, side, side), flush=True)


for sample in ("rockA", "rockB"):
    save_foreground(
        os.path.join(SRC, sample + "_cutout.png"),
        os.path.join(DST, sample + "_cutout.png"),
    )
    save_square(
        os.path.join(SRC, sample + "_repaint.png"),
        os.path.join(DST, sample + "_repaint.png"),
    )
    save_square(
        os.path.join(SRC, PHOTOS[sample]),
        os.path.join(DST, sample + "_photo.png"),
    )
