# -*- coding: utf-8 -*-
"""Generate shore foam + water glints aligned with island_final_final.

Outputs Assets/Resources/Ground/Water/water_waves.png and water_glints.png
at half resolution (1369x1185); import at half the island PPU.
Run with: python -I Tools/gen_water_overlay.py
"""
from __future__ import annotations

import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ISLAND = os.path.join(ROOT, "Assets", "Sprites", "island_final_final.png")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Ground", "Water")
os.makedirs(OUT_DIR, exist_ok=True)

rng = np.random.default_rng(2211)


def low_freq(w: int, h: int, cell: int) -> np.ndarray:
    small = rng.random((max(2, h // cell), max(2, w // cell))).astype(np.float32)
    return np.array(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)).astype(np.float32) / 255.0


def main() -> None:
    img = Image.open(ISLAND).convert("RGBA")
    arr = np.array(img).astype(int)
    w, h = img.size
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]
    water = (b > r + 18) & (g > r + 8) & (b > 170)
    dist = ndimage.distance_transform_edt(water)

    # ---- waves: soft dashed bands that follow the coast ----
    yy, xx = np.mgrid[0:h, 0:w]
    phase = low_freq(w, h, 150) * 6.0
    dash = (np.sin(xx * 0.045 + yy * 0.028 + phase) * 0.5
            + np.sin(xx * 0.016 - yy * 0.037 + phase * 1.7) * 0.5)
    dash = np.clip(dash, 0, 1) ** 1.6

    waves = np.zeros((h, w), np.float32)
    for center, width, strength in ((6, 4.5, 1.0), (17, 6.0, 0.75), (31, 8.0, 0.5), (48, 11.0, 0.32)):
        band = np.exp(-((dist - center) / width) ** 2)
        waves += band * strength
    waves = np.clip(waves * dash * 1.4, 0, 1)
    waves *= np.clip(1.0 - dist / 520.0, 0, 1)   # 远处淡出，避免整片水都在动
    waves_img = Image.fromarray((waves * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(2.2))
    waves_rgba = Image.new("RGBA", (w, h), (236, 248, 255, 0))
    waves_rgba.putalpha(waves_img.point(lambda v: int(v * 0.72)))
    waves_rgba = waves_rgba.resize((w // 2, h // 2), Image.LANCZOS)
    waves_rgba.save(os.path.join(OUT_DIR, "water_waves.png"))

    # ---- glints: sparse speckles, denser near the beach ----
    glint = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(glint)
    near = np.nonzero(water & (dist > 10) & (dist < 260))
    far = np.nonzero(water & (dist >= 260))
    picks = list(rng.integers(0, len(near[0]), 950)) + list(rng.integers(0, len(far[0]), 150))
    coords = list(zip(near[1], near[0])) + list(zip(far[1], far[0]))
    for i in picks:
        x, y = int(coords[i][0]), int(coords[i][1])
        sx = rng.uniform(1.0, 2.8)
        sy = sx * rng.uniform(0.25, 0.5)
        a = int(rng.uniform(45, 120))
        d.ellipse([x - sx, y - sy, x + sx, y + sy], fill=(255, 250, 232, a))
    glint = glint.filter(ImageFilter.GaussianBlur(0.6)).resize((w // 2, h // 2), Image.LANCZOS)
    glint.save(os.path.join(OUT_DIR, "water_glints.png"))
    print("wrote waves + glints", waves_rgba.size)


if __name__ == "__main__":
    main()
