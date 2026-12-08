# -*- coding: utf-8 -*-
"""Batch base homography for the hand-painted building sprites.

Keeps every painted pixel; aligns the wall-bottom diamond to 2:1; records the
new pivot, visible-content bbox and bubble/collider values for the installer.
"""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R42Warp")
ISO = math.radians(26.565)
CORNERS = {
    "Resident_01_final": (20, 448, 263, 626, 502, 441),
    "Resident_02_final": (46, 424, 240, 535, 452, 436),
    "Resident_03_final": (50, 378, 298, 447, 500, 333),
    "Resident_05_final": (9, 288, 255, 437, 492, 287),
    "Resident_07_final": (18, 343, 269, 468, 513, 351),
    "Shop_1": (13, 360, 250, 460, 486, 358),
    "Shop_2": (7, 396, 252, 513, 497, 387),
    "Shop_3": (19.5, 370.75, 272, 497, 508, 379),
    "Shop_4": (39, 351, 263, 480, 474, 363),
    "Shop_5": (6, 309, 253, 446, 500, 309),
    "Shop_6": (18, 395, 233, 505, 448, 395),
}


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


def warp(im: Image.Image, corners):
    W, H = im.size
    lx, ly, fx, fy, rx, ry = corners
    L, F, R = (lx, ly), (fx, fy), (rx, ry)
    B = (lx + rx - fx, ly + ry - fy)
    cw, ch = 900, 1100
    cx, cy = cw / 2.0, ch - 150.0
    lf = math.hypot(lx - fx, ly - fy)
    rf = math.hypot(rx - fx, ry - fy)
    tF = (cx, cy)
    tL = (cx - math.cos(ISO) * lf, cy - math.sin(ISO) * lf)
    tR = (cx + math.cos(ISO) * rf, cy - math.sin(ISO) * rf)
    tB = (tL[0] + tR[0] - tF[0], tL[1] + tR[1] - tF[1])
    coef = inv(solve([L, F, R, B], [tL, tF, tR, tB]))
    warped = im.transform((cw, ch), Image.PERSPECTIVE, coef, Image.BICUBIC)
    bw_src = abs(rx - lx)
    bw_warp = abs(tR[0] - tL[0])
    s = bw_src / max(1.0, bw_warp)
    scaled = warped.resize((int(round(cw * s)), int(round(ch * s))), Image.LANCZOS)
    dx, dy = fx - cx * s, fy - cy * s
    minx, miny = min(0, int(math.floor(dx))), min(0, int(math.floor(dy)))
    maxx = max(W, int(math.ceil(dx + scaled.width)))
    maxy = max(H, int(math.ceil(dy + scaled.height)))
    out = Image.new("RGBA", (maxx - minx, maxy - miny), (0, 0, 0, 0))
    out.alpha_composite(scaled, (int(round(dx)) - minx, int(round(dy)) - miny))
    return out, (fx - minx, fy - miny), s


def ppu_of(name: str) -> float:
    meta = os.path.join(ROOT, "Assets", "Sprites", name + ".png.meta")
    for line in open(meta, encoding="utf-8"):
        if "spritePixelsToUnits:" in line:
            return float(line.split(":")[1].strip())
    return 100.0


def main():
    os.makedirs(OUT, exist_ok=True)
    manifest = {}
    for name, corners in CORNERS.items():
        src = os.path.join(ROOT, "Assets", "Sprites", name + ".png")
        im = Image.open(src).convert("RGBA")
        out, front, s = warp(im, corners)
        out.save(os.path.join(OUT, name + ".png"))
        a = np.asarray(out)
        m = a[..., 3] > 128
        ys, xs = np.nonzero(m)
        x0, x1, y0, y1 = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())
        ppu = ppu_of(name)
        W, H = out.size
        pivot_px = (front[0], H - front[1])
        content = {
            "canvas": [W, H],
            "pivot_px": [round(pivot_px[0], 2), round(pivot_px[1], 2)],
            "pivot_norm": [round(pivot_px[0] / W, 5), round(pivot_px[1] / H, 5)],
            "bbox": [x0, x1, y0, y1],
            "ppu": round(ppu, 4),
            "scale": round(s, 5),
            "collider_size": [round((x1 - x0 + 1) / ppu, 4), round((y1 - y0 + 1) / ppu, 4)],
            "collider_center": [
                round(((x0 + x1) / 2 - pivot_px[0]) / ppu, 4),
                round(((H - (y0 + y1) / 2) - pivot_px[1]) / ppu, 4),
            ],
            "bubble": [
                round(((x0 + x1) / 2 - pivot_px[0]) / ppu, 4),
                round(((H - y0) - pivot_px[1]) / ppu + 0.28, 4),
            ],
        }
        manifest[name] = content
        print(name, W, H, "pivot", content["pivot_norm"], "bbox", content["bbox"])
    with open(os.path.join(OUT, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print("manifest", os.path.join(OUT, "manifest.json"))


if __name__ == "__main__":
    main()
