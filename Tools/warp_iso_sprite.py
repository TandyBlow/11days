# -*- coding: utf-8 -*-
"""Non-destructive base homography: align a hand-painted sprite's base to 2:1,
keep the original canvas, pivot, scale and every painted pixel.

Usage: python Tools/warp_iso_sprite.py <sprite.png> <out.png> Lx Ly Fx Fy Rx Ry
Corners are the wall-bottom / deck corners in the source sprite (image pixels).
"""
from __future__ import annotations

import math
import sys

import numpy as np
from PIL import Image

ISO = math.radians(26.565)


def solve_perspective(src, dst):
    A, b = [], []
    for (x, y), (u, v) in zip(src, dst):
        A.append([x, y, 1, 0, 0, 0, -u * x, -u * y]); b.append(u)
        A.append([0, 0, 0, x, y, 1, -v * x, -v * y]); b.append(v)
    return np.linalg.solve(np.array(A, np.float64), np.array(b, np.float64))


def invert_perspective(c):
    H = np.array([[c[0], c[1], c[2]], [c[3], c[4], c[5]], [c[6], c[7], 1.0]])
    Hi = np.linalg.inv(H); Hi /= Hi[2, 2]
    return [Hi[0, 0], Hi[0, 1], Hi[0, 2], Hi[1, 0], Hi[1, 1], Hi[1, 2], Hi[2, 0], Hi[2, 1]]


def main():
    p = sys.argv[1:]
    src_path, out_path = p[0], p[1]
    lx, ly, fx, fy, rx, ry = map(float, p[2:8])
    im = Image.open(src_path).convert("RGBA")
    W, H = im.size
    L, F, R = (lx, ly), (fx, fy), (rx, ry)
    B = (lx + rx - fx, ly + ry - fy)

    # warp to a roomy canvas with the front vertex at a fixed point
    cw, ch = 900, 1100
    cx, cy = cw / 2.0, ch - 150.0
    lf = math.hypot(lx - fx, ly - fy)
    rf = math.hypot(rx - fx, ry - fy)
    tF = (cx, cy)
    tL = (cx - math.cos(ISO) * lf, cy - math.sin(ISO) * lf)
    tR = (cx + math.cos(ISO) * rf, cy - math.sin(ISO) * rf)
    tB = (tL[0] + tR[0] - tF[0], tL[1] + tR[1] - tF[1])
    coef = invert_perspective(solve_perspective([L, F, R, B], [tL, tF, tR, tB]))
    warped = im.transform((cw, ch), Image.PERSPECTIVE, coef, Image.BICUBIC)

    # match the source base width so the prefab footprint stays identical
    bw_src = abs(rx - lx)
    bw_warp = abs(tR[0] - tL[0])
    s = bw_src / max(1.0, bw_warp)
    sw, sh = int(round(cw * s)), int(round(ch * s))
    scaled = warped.resize((sw, sh), Image.LANCZOS)
    dx = fx - cx * s
    dy = fy - cy * s

    # paste into the original canvas; expand only if the art would be cut
    minx = min(0, int(math.floor(dx)))
    miny = min(0, int(math.floor(dy)))
    maxx = max(W, int(math.ceil(dx + sw)))
    maxy = max(H, int(math.ceil(dy + sh)))
    out = Image.new("RGBA", (maxx - minx, maxy - miny), (0, 0, 0, 0))
    out.alpha_composite(scaled, (int(round(dx)) - minx, int(round(dy)) - miny))
    print("source", im.size, "warped base", round(bw_warp, 1), "scale", round(s, 4),
          "canvas", out.size, "origin", (minx, miny), "front", (fx, fy))
    out.save(out_path)


if __name__ == "__main__":
    main()
