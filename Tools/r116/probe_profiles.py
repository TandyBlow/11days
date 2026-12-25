# -*- coding: utf-8 -*-
"""Print vertical color/gradient profiles across the building base for annotation calibration."""
import sys, json
from pathlib import Path
import numpy as np, cv2
from PIL import Image
ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
p = ROOT / "_r116" / "input" / "D" / "apartment.png"
a = np.array(Image.open(p).convert("RGBA"))
print("size", a.shape)
for x in (250, 300, 360, 450, 520, 580):
    ys = np.arange(600, 900)
    row = a[ys, x]
    op = row[:, 3] >= 128
    if not op.any():
        print("x", x, "empty"); continue
    y0 = ys[op].min(); y1 = ys[op].max()
    # print every 10 px rgb
    s = []
    for y in range(y0, y1 + 1, 8):
        r, g, b, al = a[y, x]
        if al >= 128:
            s.append("%d:%02x%02x%02x" % (y, r, g, b))
    print("x=%d opaque y=%d..%d" % (x, y0, y1))
    print("  " + " ".join(s))
