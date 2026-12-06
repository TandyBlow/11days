# -*- coding: utf-8 -*-
"""开敞底层建筑（高脚屋）的接地检查：用支柱脚点而非轮廓包络。

取前景连通块中底部位于 vy-70 以内的簇，取每簇的最低点作为脚；
与标准地格四角（前 vx,vy；右 vx+283,vy-141.5；左 vx-283,vy-141.5；后 vx,vy-283）比对。
用法：python Tools/check_feet.py <png>
"""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def foreground(path):
    im = Image.open(path).convert("RGBA")
    a = np.asarray(im)
    alpha = a[..., 3]
    if int(alpha.max()) - int(alpha.min()) > 8:
        return alpha > 128
    rgb = a[..., :3].astype(np.int32)
    c = np.concatenate([rgb[:10, :10].reshape(-1, 3), rgb[:10, -10:].reshape(-1, 3),
                        rgb[-10:, :10].reshape(-1, 3), rgb[-10:, -10:].reshape(-1, 3)])
    paper = c.mean(axis=0)
    near = np.abs(rgb - paper).sum(axis=2) < 60
    lab, _ = ndimage.label(near)
    border = set(lab[0].tolist()) | set(lab[-1].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
    border.discard(0)
    m = ~np.isin(lab, list(border))
    lab2, n2 = ndimage.label(m)
    if n2 > 1:
        sizes = ndimage.sum(m, lab2, range(1, n2 + 1))
        m = lab2 == (int(np.argmax(sizes)) + 1)
    return ndimage.binary_fill_holes(m)


def main():
    path = sys.argv[1]
    m = foreground(path)
    h, w = m.shape
    ys, xs = np.nonzero(m)
    vy = int(ys.max()); row = np.nonzero(m[vy])[0]
    vx = int((row.min() + row.max()) / 2)
    lab, n = ndimage.label(m)
    feet = []
    for i in range(1, n + 1):
        ys_i, xs_i = np.nonzero(lab == i)
        ymax = int(ys_i.max())
        if ymax >= vy - 70:
            x_at = xs_i[ys_i == ymax]
            feet.append((int(x_at.mean()), ymax))
    feet.sort(key=lambda p: p[0])
    print("canvas", w, "x", h, "| ground vertex", (vx, vy))
    corners = {"front": (vx, vy), "right": (vx + 283, vy - 141), "left": (vx - 283, vy - 141), "back": (vx, vy - 283)}
    for fx, fy in feet:
        best = min(corners.items(), key=lambda kv: abs(kv[1][0] - fx) + abs(kv[1][1] - fy))
        dx = fx - best[1][0]; dy = fy - best[1][1]
        print("foot", (fx, fy), "nearest", best[0], "offset", (dx, dy))
    print("corners expected", corners)


if __name__ == "__main__":
    main()
