# -*- coding: utf-8 -*-
"""逐平面单应性校正：每个墙面单独变换到标准等距四边形，保留原始纹理后拼合。

平面定义：src 四点（原图）→ dst 四点（目标画布）。
用法：python Tools/plane_warp.py <sprite> <out> <plane.json>
plane.json: [{"name":..., "src": [[x,y]*4], "dst": [[x,y]*4]}]
"""
from __future__ import annotations

import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def solve(src, dst):
    A, b = [], []
    for (x, y), (u, v) in zip(src, dst):
        A.append([x, y, 1, 0, 0, 0, -u * x, -u * y]); b.append(u)
        A.append([0, 0, 0, x, y, 1, -v * x, -v * y]); b.append(v)
    return np.linalg.solve(np.array(A, np.float64), np.array(b, np.float64))


def inv(c):
    H = np.array([[c[0], c[1], c[2]], [c[3], c[4], c[5]], [c[6], c[7], 1.0]])
    Hi = np.linalg.inv(H); Hi /= Hi[2, 2]
    return [Hi[0, 0], Hi[0, 1], Hi[0, 2], Hi[1, 0], Hi[1, 1], Hi[1, 2], Hi[2, 0], Hi[2, 1]]


def fill_holes(canvas: Image.Image) -> Image.Image:
    """用最近邻不透明像素填充建筑轮廓内的透明缺口（小缺口补绘）。"""
    from scipy import ndimage
    from skimage.morphology import convex_hull_image
    arr = np.asarray(canvas).copy()
    alpha = arr[..., 3]
    opaque = alpha > 8
    if not opaque.any():
        return canvas
    hull = convex_hull_image(opaque)
    holes = hull & ~opaque
    if holes.any():
        ind = ndimage.distance_transform_edt(~opaque, return_distances=False, return_indices=True)
        filled = arr[ind[0], ind[1]]
        arr[holes] = filled[holes]
        print("holes filled:", int(holes.sum()))
    return Image.fromarray(arr, "RGBA")


def main():
    sprite, out_path, spec_path = sys.argv[1:4]
    im = Image.open(sprite).convert("RGBA")
    planes = json.load(open(spec_path, encoding="utf-8"))
    W = max(max(p["dst"][i][0] for i in range(4)) for p in planes)
    H = max(max(p["dst"][i][1] for i in range(4)) for p in planes)
    canvas = Image.new("RGBA", (int(W) + 4, int(H) + 4), (0, 0, 0, 0))
    for p in planes:
        coef = inv(solve(p["src"], p["dst"]))
        warped = im.transform(canvas.size, Image.PERSPECTIVE, coef, Image.BICUBIC)
        mask = Image.new("L", canvas.size, 0)
        ImageDraw.Draw(mask).polygon([tuple(q) for q in p["dst"]], fill=255)
        mask = mask.filter(ImageFilter.MaxFilter(5))  # 边缘外扩 2px，盖住拼缝
        warped.putalpha(Image.composite(warped.getchannel("A"), Image.new("L", canvas.size, 0), mask))
        canvas.alpha_composite(warped)
        print("plane", p.get("name", "?"), "ok")
    canvas = fill_holes(canvas)
    canvas.save(out_path)
    print("saved", out_path, canvas.size)


if __name__ == "__main__":
    main()
