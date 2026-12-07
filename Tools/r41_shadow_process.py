# -*- coding: utf-8 -*-
"""Turn a two-render Blender shadow pair into a Unity ground-shadow sprite.

A = building casts shadows, B = no shadow. alpha = (B - A) / gain.
Outputs <name>_cast.png (white RGB, alpha = shadow) and <name>_cast.json in
paint-texture pixel space (1200x1200).
"""
import json
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "R41Ground")
PAINT = os.path.join(ROOT, "Assets", "Resources", "R40Npr")


def paint_bbox(name, threshold=0.9):
    a = np.asarray(Image.open(os.path.join(PAINT, name + "_paint.png")).convert("RGBA"))[..., 3]
    ys, xs = np.where(a > threshold * 255)
    return int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())


def main():
    args = sys.argv[1:]
    name, a_path, b_path, ortho, res, gain = args[0], args[1], args[2], float(args[3]), int(args[4]), float(args[5])
    A = np.asarray(Image.open(a_path).convert("RGB"), dtype=np.float32) / 255.0
    B = np.asarray(Image.open(b_path).convert("RGB"), dtype=np.float32) / 255.0
    d = np.clip((B - A).mean(2) / gain, 0, 1)
    d = np.clip((d - 0.04) / 0.6, 0, 1)
    ys, xs = np.where(d > 0.05)
    if len(xs) == 0:
        raise SystemExit("no shadow pixels")
    pad = 8
    x0, y0 = max(0, int(xs.min()) - pad), max(0, int(ys.min()) - pad)
    x1, y1 = min(d.shape[1] - 1, int(xs.max()) + pad), min(d.shape[0] - 1, int(ys.max()) + pad)
    crop = d[y0:y1 + 1, x0:x1 + 1]
    rgba = np.ones((crop.shape[0], crop.shape[1], 4), np.float32)
    rgba[..., 3] = crop
    Image.fromarray((rgba * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + "_cast.png"))

    # map the render pixels into the 1200x1200 paint space (same camera center)
    scale = 1200.0 / res * ortho / 8.0
    paint = [600 + (v - res * 0.5) * scale for v in (x0, y0, x1, y1)]
    px0, py0, px1, py1 = paint_bbox(name)
    pivot_x = (px0 + px1) * 0.5
    pivot_y = py1
    shift_x = res * 0.5 + (pivot_x - 600) / scale - x0
    shift_y = res * 0.5 + (pivot_y - 600) / scale - y0
    meta = {
        "paint": [px0, py0, px1, py1],
        "shadow": [round(v, 2) for v in paint],
        "pivot": [round(pivot_x, 2), round(pivot_y, 2)],
        "pivotPx": [round(shift_x, 2), round(shift_y, 2)],
        "size": [int(crop.shape[1]), int(crop.shape[0])],
    }
    with open(os.path.join(OUT, name + "_cast.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1)
    print("CAST", name, meta)


if __name__ == "__main__":
    main()
