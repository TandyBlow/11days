# -*- coding: utf-8 -*-
"""Watercolour meadow flowers: a white daisy, buttercups and violet clover dots.

Default textures (loaded as Sprite at runtime like the tufts).
Run with: python -I Tools/r41_meadow_flowers.py
"""
from __future__ import annotations

import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "R41Ground")
SIZE = 64
SS = 4
rng = np.random.default_rng(5150)


def blank() -> Image.Image:
    return Image.new("RGBA", (SIZE * SS, SIZE * SS), (0, 0, 0, 0))


def flower_blob(d: ImageDraw.ImageDraw, cx: float, cy: float, r: float, color, a: int) -> None:
    jx = rng.uniform(-0.08, 0.08) * r
    jy = rng.uniform(-0.08, 0.08) * r
    d.ellipse([(cx - r + jx) * SS, (cy - r + jy) * SS, (cx + r + jx) * SS, (cy + r + jy) * SS], fill=color + (a,))


def daisy() -> Image.Image:
    img = blank()
    d = ImageDraw.Draw(img)
    cx, cy = 32, 30
    petals = 6
    for i in range(petals):
        ang = i / petals * math.tau + rng.uniform(-0.15, 0.15)
        px = cx + math.cos(ang) * 9.5
        py = cy + math.sin(ang) * 9.5
        tone = (240, 237, 225) if i % 2 == 0 else (233, 229, 214)
        flower_blob(d, px, py, 6.4, tone, 235)
    flower_blob(d, cx, cy, 4.6, (226, 196, 118), 245)
    flower_blob(d, cx - 0.6, cy - 0.6, 2.2, (236, 210, 138), 200)
    # stem
    d.line([(cx * SS, (cy + 6) * SS), ((cx + 1.5) * SS, (cy + 22) * SS)], fill=(96, 132, 74, 220), width=int(1.6 * SS))
    return img


def buttercups() -> Image.Image:
    img = blank()
    d = ImageDraw.Draw(img)
    spots = [(24, 34), (36, 24), (42, 38)]
    for i, (cx, cy) in enumerate(spots):
        for k in range(4):
            ang = k / 4 * math.tau + i
            flower_blob(d, cx + math.cos(ang) * 2.6, cy + math.sin(ang) * 2.6, 2.6, (233, 202, 112), 225)
        flower_blob(d, cx, cy, 1.5, (214, 168, 66), 220)
    d.line([(24 * SS, 36 * SS), (25 * SS, 50 * SS)], fill=(96, 132, 74, 200), width=int(1.4 * SS))
    d.line([(36 * SS, 26 * SS), (37 * SS, 48 * SS)], fill=(96, 132, 74, 200), width=int(1.4 * SS))
    return img


def clover() -> Image.Image:
    img = blank()
    d = ImageDraw.Draw(img)
    spots = [(22, 30), (30, 40), (40, 32), (34, 22)]
    for i, (cx, cy) in enumerate(spots):
        tone = (176, 156, 204) if i % 2 == 0 else (190, 172, 214)
        flower_blob(d, cx, cy, 3.0, tone, 210)
        flower_blob(d, cx, cy, 1.2, (146, 120, 176), 190)
    for cx, cy in spots:
        d.line([(cx * SS, (cy + 2) * SS), (cx * SS, (cy + 12) * SS)], fill=(100, 138, 80, 180), width=int(1.2 * SS))
    return img


def finish(img: Image.Image, seed: int) -> Image.Image:
    soft = img.filter(ImageFilter.GaussianBlur(0.7 * SS))
    arr = np.asarray(soft).astype(np.float32)
    # watercolour granulation on the pigment
    noise = rng.normal(0, 0.05, (arr.shape[0], arr.shape[1], 1)).astype(np.float32)
    arr[:, :, :3] = np.clip(arr[:, :, :3] * (1.0 + noise), 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA").resize((SIZE, SIZE), Image.LANCZOS)


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, img, seed in (("flower_0", daisy(), 1), ("flower_1", buttercups(), 2), ("flower_2", clover(), 3)):
        finish(img, seed).save(os.path.join(OUT_DIR, name + ".png"))
        print("wrote", name)
    # contact sheet on grass for a quick look
    sheet = Image.new("RGB", (320, 110), (120, 156, 96))
    for i in range(3):
        im = Image.open(os.path.join(OUT_DIR, f"flower_{i}.png"))
        sheet.paste(im, (16 + i * 100, 20), im)
    sheet.save(os.path.join(ROOT, "ArtSource", "R41Ground", "flowers_preview.png"))
    print("preview ArtSource/R41Ground/flowers_preview.png")


if __name__ == "__main__":
    main()
