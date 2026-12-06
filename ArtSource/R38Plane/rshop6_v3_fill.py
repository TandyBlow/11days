# -*- coding: utf-8 -*-
"""R38 rshop6 v3: 用邻近同材质纹理替换 v2 光滑补洞, 其余像素与 v2 逐字节一致."""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Assets/Sprites/Shop_6.png")
V2 = os.path.join(ROOT, "ArtSource/R38Plane/rshop6_v2_src_fill.png")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "rshop6_v3_src_fill.png")

EXCLUDE_BBOX = [(444, 458, 270, 345)]

# 洞口 id -> (采样矩形 x0,y0,x1,y1), 高频 sigma, 强度
SPECS = {
    5: ((317, 226, 332, 234), 6, 0.8),     # 窗间灰泥板
    7: ((264, 251, 276, 260), 6, 0.8),     # 转角窗间灰泥板
    14: ((344, 338, 378, 358), 10, 1.0),   # 洞口上方灰泥墙
    18: ((358, 389, 405, 407), 14, 1.0),   # 石铺路面条带
    25: ((358, 389, 405, 407), 14, 1.0),   # 石铺路面条带
}
FEATHER = 2.5


def mirror_tile(patch, h, w):
    ph, pw = patch.shape[:2]
    iy = np.arange(h) % (2 * ph)
    iy = np.where(iy < ph, iy, 2 * ph - 1 - iy)
    ix = np.arange(w) % (2 * pw)
    ix = np.where(ix < pw, ix, 2 * pw - 1 - ix)
    return patch[iy][:, ix]


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


orig = np.array(Image.open(SRC).convert("RGBA")).astype(np.float64)
v2 = np.array(Image.open(V2).convert("RGBA")).astype(np.float64)
al = orig[..., 3]

# 复算 v2 的补洞掩膜（与 rshop6_v2_fill.py 相同规则）
zero = al == 0
lab, n = ndimage.label(zero, structure=np.ones((3, 3)))
border = set(lab[0].tolist()) | set(lab[-1].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
border.discard(0)
masks = {}
for i in range(1, n + 1):
    if i in border:
        continue
    hole = lab == i
    ys, xs = np.nonzero(hole)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    if any(x0 <= ex1 and x1 >= ex0 and y0 <= ey1 and y1 >= ey0
           for ex0, ex1, ey0, ey1 in EXCLUDE_BBOX):
        continue
    dist_hole = ndimage.distance_transform_edt(~hole)
    masks[i] = hole | ((dist_hole <= 3.5) & (al > 0) & (al < 250))

any_mask = np.zeros_like(zero)
for m in masks.values():
    any_mask |= m

out = v2.copy()
for i, (rect, sigma, gain) in SPECS.items():
    mask = masks[i]
    sx0, sy0, sx1, sy1 = rect
    assert not any_mask[sy0:sy1 + 1, sx0:sx1 + 1].any(), "source overlaps fill %d" % i
    src = orig[sy0:sy1 + 1, sx0:sx1 + 1, :3]
    blur = ndimage.gaussian_filter(src, sigma=(sigma, sigma, 0), mode="reflect")
    ys, xs = np.nonzero(mask)
    y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
    m = mask[y0:y1 + 1, x0:x1 + 1]
    dist = ndimage.distance_transform_edt(m)
    w = smoothstep((dist - 1.0) / FEATHER) * m
    detail = mirror_tile(src - blur, m.shape[0], m.shape[1]) * gain
    out[y0:y1 + 1, x0:x1 + 1, :3][m] += detail[m] * w[m][:, None]
    print("label", i, "textured", int(m.sum()), "px sigma", sigma, "gain", gain)

out[..., :3] = np.clip(out[..., :3], 0, 255)
img = out.astype(np.uint8)
five = np.zeros_like(zero)
for i in SPECS:
    five |= masks[i]
assert (img[~five] == v2.astype(np.uint8)[~five]).all(), "non-fill pixels changed"
assert (img[..., 3] == v2.astype(np.uint8)[..., 3]).all(), "alpha changed"
Image.fromarray(img).save(OUT)
print("saved", OUT)
