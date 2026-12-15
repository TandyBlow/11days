# -*- coding: utf-8 -*-
"""Pack a processed 1254px reference variant into 1200x1200 R52 sprite contract (anchor 600,1150)."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
OUT = ROOT / "Assets/Resources/R53/Sprites"
PREV = WORK / "previews"
ANCHOR = (626.8552, 1156.1325)
WIDTH = 1168.9862
CANVAS = 1200
ANCHOR_OUT = (600.0, 1150.0)
EFFECTIVE_PPU = 500.0


def resize_rgba_premultiplied(im, size):
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    pm = Image.fromarray((rgb * al * 255.0 + 0.5).astype(np.uint8), "RGB").resize(size, Image.Resampling.LANCZOS)
    am = Image.fromarray((al[..., 0] * 255.0 + 0.5).astype(np.uint8), "L").resize(size, Image.Resampling.LANCZOS)
    pmf, alf = np.asarray(pm).astype(np.float32), np.asarray(am).astype(np.float32) / 255.0
    rgb_out = np.where(alf[..., None] > 1e-4, pmf / np.maximum(alf[..., None], 1e-4), 0.0)
    return Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), alf * 255.0]).round().astype(np.uint8), "RGBA")


def fit_sprite(im, cells, prefix, tag):
    target_w = cells * 0.2 * np.sqrt(2.0) * EFFECTIVE_PPU
    scale = target_w / WIDTH
    rs = resize_rgba_premultiplied(im, (max(1, round(im.width * scale)), max(1, round(im.height * scale))))
    ox = int(round(ANCHOR_OUT[0] - ANCHOR[0] * scale))
    oy = int(round(ANCHOR_OUT[1] - ANCHOR[1] * scale))
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.alpha_composite(rs, (ox, oy))
    name = f"{prefix}_{cells}x{cells}"
    canvas.save(OUT / (name + ".png"))
    bg = Image.new("RGBA", (CANVAS, CANVAS), (116, 154, 67, 255))
    Image.alpha_composite(bg, canvas).convert("RGB").crop((0, 250, 1200, 1200)).save(PREV / (name + ".jpg"), quality=90)
    a = np.asarray(canvas); al = a[..., 3]
    ys, xs = np.where(al > 8)
    print({"tag": name, "cells": cells, "scale": round(float(scale), 6),
           "bbox": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]})


def main():
    prefix = sys.argv[1]
    src = WORK / sys.argv[2]
    cells_list = [int(c) for c in sys.argv[3:]] or [4, 5, 6, 7, 8]
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True)
    im = Image.open(src).convert("RGBA")
    for c in cells_list:
        fit_sprite(im, c, prefix, f"{prefix}_{c}x{c}")


if __name__ == "__main__":
    main()
