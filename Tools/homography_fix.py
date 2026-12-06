# -*- coding: utf-8 -*-
"""原素材投影校正：以建筑底座四角为对应点，单应性变换整幅素材（保留原始画工）。

- 源四角：在原始贴图上量取左右前角；后角由菱形关系推算（left + right - front）
- 目标四角：标准 2:1 等距菱形，底宽 566px，底角在画布底边中心
用法：python Tools/homography_fix.py <sprite.png> <out.png> Lx Ly Fx Fy Rx Ry
"""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE_W = 566.0
BASE_H = 283.0


def solve_perspective(src, dst):
    A = []
    b = []
    for (x, y), (u, v) in zip(src, dst):
        A.append([x, y, 1, 0, 0, 0, -u * x, -u * y])
        b.append(u)
        A.append([0, 0, 0, x, y, 1, -v * x, -v * y])
        b.append(v)
    sol = np.linalg.solve(np.array(A, np.float64), np.array(b, np.float64))
    return sol  # a b c d e f g h


def invert_perspective(c):
    H = np.array([[c[0], c[1], c[2]], [c[3], c[4], c[5]], [c[6], c[7], 1.0]])
    Hi = np.linalg.inv(H)
    Hi = Hi / Hi[2, 2]
    return [Hi[0, 0], Hi[0, 1], Hi[0, 2], Hi[1, 0], Hi[1, 1], Hi[1, 2], Hi[2, 0], Hi[2, 1]]


def main():
    p = sys.argv[1:]
    src_path, out_path = p[0], p[1]
    lx, ly, fx, fy, rx, ry = map(float, p[2:8])
    im = Image.open(src_path).convert("RGBA")
    w, h = im.size
    L = (lx, ly)
    F = (fx, fy)
    R = (rx, ry)
    B = (lx + rx - fx, ly + ry - fy)  # 后角由菱形关系推算

    # 保边长的目标菱形：仅把两条底边旋到 ±26.565°，不改变建筑尺度
    import math
    canvas_w, canvas_h = 900, 1100
    cx = canvas_w / 2.0
    base_y = canvas_h - 150.0  # 留出台阶/基座的下方余量
    lf = math.hypot(lx - fx, ly - fy)
    rf = math.hypot(rx - fx, ry - fy)
    c = math.cos(math.radians(26.565))
    s_ = math.sin(math.radians(26.565))
    tF = (cx, base_y)
    tL = (cx - c * lf, base_y - s_ * lf)
    tR = (cx + c * rf, base_y - s_ * rf)
    tB = (tL[0] + tR[0] - tF[0], tL[1] + tR[1] - tF[1])

    coef = invert_perspective(solve_perspective([L, F, R, B], [tL, tF, tR, tB]))
    warped = im.transform((canvas_w, canvas_h), Image.PERSPECTIVE, coef, Image.BICUBIC)
    warped.save(out_path)
    print("saved", out_path, warped.size)


if __name__ == "__main__":
    main()
