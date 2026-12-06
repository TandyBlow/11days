# -*- coding: utf-8 -*-
"""R38 rshop6 v2: fill enclosed transparent holes; opaque fill covering the AA rim."""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Assets/Sprites/Shop_6.png")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "rshop6_v2_src_fill.png")

EXCLUDE_BBOX = [(444, 458, 270, 345)]  # open-air gap between corner post and hanging sign

a = np.array(Image.open(SRC).convert("RGBA")).astype(np.float64)
al = a[..., 3]
rgb = a[..., :3]

zero = al == 0
lab, n = ndimage.label(zero, structure=np.ones((3, 3)))  # 8-conn: diagonal leaks = outside
border = set(lab[0].tolist()) | set(lab[-1].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
border.discard(0)
sizes = ndimage.sum(zero, lab, range(1, n + 1))

out = a.copy()
report = []
for i in range(1, n + 1):
    if i in border:
        continue
    hole = lab == i
    ys, xs = np.nonzero(hole)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    if any(x0 <= ex1 and x1 >= ex0 and y0 <= ey1 and y1 >= ey0
           for ex0, ex1, ey0, ey1 in EXCLUDE_BBOX):
        report.append((i, int(sizes[i - 1]), "SKIP open-air"))
        continue

    dist_hole = ndimage.distance_transform_edt(~hole)
    # fill mask: hole + partial-alpha rim (anti-aliased against old background)
    mask = hole | ((dist_hole <= 3.5) & (al > 0) & (al < 250))

    # plaster panels between windows: ring is all frame/shadow, use the visible panel tone
    if i in (5, 7):
        my = np.nonzero(mask)[0]
        t = ((np.arange(a.shape[0]) - my.min()) / max(1, my.max() - my.min()))[:, None]
        grad = np.array([110.0, 97.0, 91.0]) * (1 - t) + np.array([130.0, 115.0, 108.0]) * t
        sel = np.argwhere(mask)
        out[sel[:, 0], sel[:, 1], :3] = np.clip(grad[sel[:, 0]], 0, 255)
        out[sel[:, 0], sel[:, 1], 3] = 255
        report.append((i, int(sizes[i - 1]), "filled %d plaster panel" % int(mask.sum())))
        continue

    dist_mask = ndimage.distance_transform_edt(~mask)

    pad = 10
    sy = slice(max(0, y0 - pad), min(a.shape[0], y1 + pad + 1))
    sx = slice(max(0, x0 - pad), min(a.shape[1], x1 + pad + 1))
    mm = mask[sy, sx]
    src = (al[sy, sx] >= 250) & ~mm
    if src.sum() < 8:
        src = (al[sy, sx] >= 128) & ~mm
    if src.sum() < 8:
        src = (al[sy, sx] > 0) & ~mm
    dd = dist_mask[sy, sx]
    w = np.exp(-((dd[src] - 1.0) / 4.0) ** 2)
    col = np.average(rgb[sy, sx][src], axis=0, weights=w)

    img = np.zeros(mm.shape + (3,))
    img[:] = col
    img[src] = rgb[sy, sx][src]
    kw = (src | mm).astype(float)
    for _ in range(150):
        num = ndimage.gaussian_filter(img * kw[..., None], sigma=(1.6, 1.6, 0))
        den = ndimage.gaussian_filter(kw, sigma=1.6)
        ok = mm & (den > 1e-4)
        img[ok] = num[ok] / den[ok][:, None]

    out[sy, sx][mm, :3] = np.clip(img[mm], 0, 255)
    out[sy, sx][mm, 3] = 255
    report.append((i, int(sizes[i - 1]), "filled %d incl rim, rgb=%s bbox x[%d,%d] y[%d,%d]" % (
        int(mm.sum()), np.round(img[mm].mean(0)).astype(int).tolist(), x0, x1, y0, y1)))

for r in report:
    print(r)
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(OUT)
print("saved", OUT)
