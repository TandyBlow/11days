# -*- coding: utf-8 -*-
"""Named defect masks in R39Out coordinates; masks are clipped to opaque pixels."""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R39Masks")

# base asset: {mask name: [polygon, ...]}
TARGETS = {
    "Resident_02_final": {
        "deck": [[(400, 596), (610, 580), (800, 646), (795, 706), (700, 766),
                  (690, 903), (725, 903), (735, 762), (650, 788), (560, 760), (470, 700), (405, 660)]],
        "stilt": [[(672, 742), (740, 742), (745, 903), (674, 903)]],
    },
    "Resident_03_final": {
        "roof": [[(170, 292), (238, 96), (300, 96), (450, 22), (640, 330), (596, 430),
                  (500, 520), (380, 500), (270, 432), (180, 360)]],
        "chimney": [[(188, 18), (262, 8), (278, 118), (250, 146), (204, 138)],
                    [(296, 42), (346, 30), (354, 124), (308, 134)]],
    },
}


def build(name: str, mask_name: str) -> str:
    base = Image.open(os.path.join(ROOT, "ArtSource", "R39Out", name + ".png")).convert("RGBA")
    alpha = np.array(base.getchannel("A"))
    m = Image.new("L", base.size, 0)
    d = ImageDraw.Draw(m)
    for poly in TARGETS[name][mask_name]:
        d.polygon(poly, fill=255)
    arr = np.array(m)
    arr[alpha < 200] = 0  # never repaint transparent pixels
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, "%s__%s.png" % (name, mask_name))
    Image.fromarray(arr, "L").save(out)
    prev = Image.new("RGB", base.size, (120, 150, 90))
    bg = np.array(prev)
    a = alpha[..., None].astype(np.float32) / 255
    bg = (np.array(base)[:, :, :3] * a + bg * (1 - a)).astype(np.uint8)
    bg[arr > 128] = (bg[arr > 128] * 0.5 + np.array([255, 40, 40]) * 0.5).astype(np.uint8)
    Image.fromarray(bg).save(os.path.join(OUT, "%s__%s_preview.png" % (name, mask_name)))
    print("mask", out, "px", int((arr > 128).sum()))
    return out


if __name__ == "__main__":
    if len(sys.argv) > 2:
        build(sys.argv[1], sys.argv[2])
    else:
        for n, ms in TARGETS.items():
            for mn in ms:
                build(n, mn)
