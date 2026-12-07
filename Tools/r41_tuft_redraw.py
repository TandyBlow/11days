# -*- coding: utf-8 -*-
"""Redraw the meadow tuft sprites as soft watercolour blades.

Same 64x64 default textures as before (loaded via Sprite.Create at runtime).
Run with: python -I Tools/r41_tuft_redraw.py
"""
from __future__ import annotations

import math
import os
import shutil

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIR = os.path.join(ROOT, "Assets", "Resources", "R41Ground")
BACKUP = os.path.join(ROOT, "ArtSource", "R41Ground", "tufts_old")
SIZE = 64
SS = 4

PALETTE = [
    (74, 104, 58), (88, 118, 62), (64, 96, 54), (96, 122, 66),
    (110, 128, 72), (82, 112, 60), (70, 100, 58), (100, 118, 64),
]


def blade(d: ImageDraw.ImageDraw, bx: float, by: float, lean: float, height: float,
          width: float, color, rng: np.random.Generator) -> None:
    steps = 14
    pts = []
    for k in range(steps + 1):
        t = k / steps
        x = bx + lean * (t ** 1.35) + math.sin(t * math.pi) * lean * 0.12
        y = by - height * t
        pts.append((x, y))
    prev = None
    for k, (x, y) in enumerate(pts):
        t = k / steps
        w = max(0.7, width * (1.0 - t) ** 0.75)
        shade = 1.0 + 0.10 * t
        c = tuple(int(min(255, ch * shade)) for ch in color) + (int(235 - 40 * t),)
        if prev is not None:
            d.line([(prev[0] * SS, prev[1] * SS), (x * SS, y * SS)], fill=c, width=int(w * SS))
        prev = (x, y)
    # a couple of fine hairs near the tip
    for _ in range(2):
        t = rng.uniform(0.55, 0.85)
        idx = int(t * steps)
        x, y = pts[idx]
        d.line([(x * SS, y * SS), ((x + rng.uniform(-3, 3)) * SS, (y - rng.uniform(3, 6)) * SS)],
               fill=color + (150,), width=int(0.7 * SS))


def build(variant: int) -> Image.Image:
    rng = np.random.default_rng(700 + variant)
    img = Image.new("RGBA", (SIZE * SS, SIZE * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    blades = 6 + variant % 3
    for i in range(blades):
        bx = 32 + rng.uniform(-9, 9)
        by = 60 + rng.uniform(-1, 1)
        lean = rng.uniform(-10, 10)
        height = rng.uniform(22, 40)
        width = rng.uniform(1.6, 2.8)
        color = PALETTE[int(rng.integers(0, len(PALETTE)))]
        blade(d, bx, by, lean, height, width, color, rng)
    soft = img.filter(ImageFilter.GaussianBlur(0.9 * SS / 2))
    arr = np.asarray(soft).astype(np.float32)
    noise = rng.normal(0, 0.045, (arr.shape[0], arr.shape[1], 1)).astype(np.float32)
    arr[:, :, :3] = np.clip(arr[:, :, :3] * (1.0 + noise), 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA").resize((SIZE, SIZE), Image.LANCZOS)


def main() -> None:
    os.makedirs(BACKUP, exist_ok=True)
    for i in range(4):
        p = os.path.join(DIR, f"scatter_tuft_{i}.png")
        b = os.path.join(BACKUP, f"scatter_tuft_{i}.png")
        if os.path.exists(p) and not os.path.exists(b):
            shutil.copy2(p, b)
        build(i).save(p)
        print("redrew", os.path.basename(p))
    sheet = Image.new("RGB", (4 * 80 + 20, 100), (120, 160, 96))
    for i in range(4):
        im = Image.open(os.path.join(DIR, f"scatter_tuft_{i}.png"))
        sheet.paste(im, (10 + i * 80, 16), im)
    sheet.resize((720, 200), Image.LANCZOS).save(os.path.join(ROOT, "ArtSource", "R41Ground", "tufts_r41_preview.png"))
    print("preview ArtSource/R41Ground/tufts_r41_preview.png")


if __name__ == "__main__":
    main()
