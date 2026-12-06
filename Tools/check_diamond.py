# -*- coding: utf-8 -*-
"""基于标准地格菱形的底座检测：对底部被裁切/有楼梯触边的精灵也有效。

原理：前角应按构造位于画布底边中心（pivot 0.5,0），菱形下缘 y = vy - |x-vx|*0.5。
逐列取最下方不透明像素，剔除触底列（y>=H-2，楼梯/基座被裁）与偏离期望超过 60px 的列
（伸出菱形的前景部件），再对左右两半做中位斜率拟合，与 ±26.565° 比较。
用法：python Tools/check_diamond.py <png...>
"""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ISO = 26.565


def foreground(path):
    im = Image.open(path).convert("RGBA")
    a = np.asarray(im)
    alpha = a[..., 3]
    if int(alpha.max()) - int(alpha.min()) > 8:
        m = alpha > 128
    else:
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
        m = ndimage.binary_fill_holes(m)
    return m


def check(path):
    m = foreground(path)
    h, w = m.shape
    ys, xs = np.nonzero(m)
    vy = int(ys.max())
    row = np.nonzero(m[vy])[0]
    vx = int((row.min() + row.max()) / 2)
    left, right = [], []
    for x in range(max(0, vx - 250), min(w, vx + 250)):
        col = np.nonzero(m[:, x])[0]
        if len(col) == 0:
            continue
        y_act = int(col.max())
        if y_act >= h - 2:
            continue  # 触底列（楼梯/基座被裁）
        y_exp = vy - abs(x - vx) * 0.5
        if abs(y_act - y_exp) > 60:
            continue  # 伸出菱形的前景部件
        if x < vx - 20:
            left.append((x, y_act))
        elif x > vx + 20:
            right.append((x, y_act))
    def slope(pts):
        if len(pts) < 40:
            return None
        pts = sorted(pts)
        slope_win, win = [], 7
        for i in range(win, len(pts) - win):
            x1, y1 = pts[i - win]
            x2, y2 = pts[i + win]
            slope_win.append((y2 - y1) / (x2 - x1))
        s = float(np.median(slope_win))
        return math.degrees(math.atan(s)) % 180
    la = slope(left)
    ra = slope(right)
    try:
        rel = os.path.relpath(path, ROOT)
    except ValueError:
        rel = path
    return {
        "path": rel,
        "vertex": [vx, vy],
        "left_angle": None if la is None else round(la, 2),
        "right_angle": None if ra is None else round(ra, 2),
        "left_cols": len(left), "right_cols": len(right),
        "left_dev": None if la is None else round(abs(la % 180 - ISO), 2),
        "right_dev": None if ra is None else round(abs(ra - (180 - ISO)), 2),
    }


def main():
    paths = sys.argv[1:] or []
    for p in paths:
        r = check(p)
        print("%-46s L %-7s R %-7s cols %d/%d dev %s/%s" % (
            os.path.basename(p), r["left_angle"], r["right_angle"],
            r["left_cols"], r["right_cols"], r["left_dev"], r["right_dev"]))
        with open(os.path.join(ROOT, "ArtSource", "R38Calib", "diamond_" + os.path.splitext(os.path.basename(p))[0] + ".json"), "w", encoding="utf-8") as f:
            json.dump(r, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
