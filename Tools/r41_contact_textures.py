# -*- coding: utf-8 -*-
"""Generate watercolor ground-contact decals for R41 from the AI ground tiles.

Outputs ArtSource/R41Ground/contact_*.png, path_stone.png and scatter_*.png.
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R41Ground")
OUT = SRC


def smoothstep(a, b, t):
    t = np.clip((t - a) / np.maximum(1e-6, b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise_field(w, h, cells, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((cells, cells)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8), "L").resize((w, h), Image.BICUBIC)
    return np.asarray(img).astype(np.float32) / 255.0


def patch_mask(w, h, seed, power=2.2, edge=0.86, feather=0.16, holes=0):
    n = noise_field(w, h, 9, seed)
    n2 = noise_field(w, h, 23, seed + 7)
    x = (np.arange(w)[None, :] + 0.5 - w * 0.5) / (w * 0.5)
    y = (np.arange(h)[:, None] + 0.5 - h * 0.5) / (h * 0.5)
    d = np.abs(x) + np.abs(y)
    rim = edge + (n - 0.5) * 0.22 + (n2 - 0.5) * 0.07
    a = 1.0 - smoothstep(rim - feather, rim, d)
    if holes:
        hn = noise_field(w, h, 17, seed + 31)
        a *= 1.0 - (hn > 0.80) * 0.55
    return np.clip(a, 0, 1)


def tinted(tile_path, factor, tint=(1, 1, 1)):
    im = Image.open(tile_path).convert("RGB").resize((512, 512), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32) / 255.0
    a *= factor
    a *= np.array(tint, dtype=np.float32)
    return np.clip(a, 0, 1)


def save_rgba(rgb, alpha, path):
    rgba = np.dstack([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)])
    Image.fromarray((rgba * 255).astype(np.uint8)).save(path)


def contact(name, tile, factor, tint, seed, power=2.2, edge=0.86, holes=0, moss=0.0):
    w, h = 512, 256
    rgb = tinted(os.path.join(SRC, tile), factor, tint)
    rgb = rgb[128:384, :, :]  # center crop
    alpha = patch_mask(w, h, seed, power, edge, 0.16, holes)
    if moss > 0:
        n = noise_field(w, h, 13, seed + 3)
        green = np.array([0.36, 0.42, 0.22], np.float32)
        m = (n * moss * alpha)[..., None]
        rgb = rgb * (1 - m) + green * m
    save_rgba(rgb, alpha, os.path.join(OUT, name))
    return rgb, alpha


def make_path(seed):
    w, h = 96, 192
    rgb = tinted(os.path.join(SRC, "stone_tile_raw.png"), 0.88)
    rgb = rgb[100:292, 200:296, :]
    rgb = np.asarray(Image.fromarray((rgb * 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)).astype(np.float32) / 255.0
    n = noise_field(w, h, 7, seed)
    x = np.abs((np.arange(w)[None, :] + 0.5 - w * 0.5) / (w * 0.5))
    y = np.abs((np.arange(h)[:, None] + 0.5 - h * 0.5) / (h * 0.5))
    edge = 0.72 + (n - 0.5) * 0.20
    a = 1 - smoothstep(edge - 0.10, edge, x)
    a *= 1 - smoothstep(0.94, 1.0, y)
    a *= smoothstep(0.0, 0.08, y)
    save_rgba(rgb, np.clip(a, 0, 1), os.path.join(OUT, "path_stone.png"))


def make_pebbles(seed):
    rng = random.Random(seed)
    tile = np.asarray(Image.open(os.path.join(SRC, "stone_tile_raw.png")).convert("RGB")).astype(np.float32) / 255
    for i in range(6):
        s = 32
        img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        cx, cy = s * 0.5 + rng.uniform(-2, 2), s * 0.5 + rng.uniform(-2, 2)
        rx, ry = rng.uniform(7, 11), rng.uniform(5, 8)
        crop = tile[rng.randint(0, 900):rng.randint(0, 900) + 40, rng.randint(0, 900):rng.randint(0, 900) + 40]
        if crop.shape[0] < 32 or crop.shape[1] < 32:
            crop = tile[:32, :32]
        crop = crop[:32, :32]
        mask = Image.new("L", (s, s), 0)
        md = ImageDraw.Draw(mask)
        md.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(1.0))
        px = np.asarray(img).astype(np.float32)
        px[..., :3] = crop * 0.85
        px[..., 3] = np.asarray(mask).astype(np.float32) * (rng.uniform(0.75, 0.95))
        Image.fromarray(np.clip(px, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, f"scatter_pebble_{i}.png"))


def make_tufts(seed):
    rng = random.Random(seed)
    palette = [(58, 88, 34), (76, 104, 40), (98, 120, 48), (128, 142, 60)]
    for k in range(4):
        s = 64
        img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        cx = s * 0.5 + rng.uniform(-4, 4)
        for b in range(5 + rng.randint(0, 3)):
            bx = cx + rng.uniform(-12, 12)
            length = rng.uniform(20, 42)
            lean = rng.uniform(-0.45, 0.45)
            col = rng.choice(palette)
            pts = []
            for i in range(9):
                t = i / 8
                pts.append((bx + math.sin(lean) * length * t * t, s - 4 - length * t))
            d.line(pts, fill=col + (rng.randint(150, 230),), width=2)
        img = img.filter(ImageFilter.GaussianBlur(0.4))
        img.save(os.path.join(OUT, f"scatter_tuft_{k}.png"))


def main():
    contact("contact_dirt.png", "dirt_tile_raw.png", 0.82, (1.0, 0.94, 0.86), 41, 2.1, 0.94, holes=1)
    contact("contact_stone.png", "stone_tile_raw.png", 0.86, (0.96, 0.96, 0.92), 47, 2.0, 0.96, moss=0.16)
    contact("contact_farm.png", "dirt_tile_raw.png", 0.60, (0.86, 0.78, 0.64), 53, 2.4, 0.96, holes=0)
    contact("contact_moss.png", "grass3_tile_raw.png", 0.82, (0.90, 0.96, 0.84), 59, 2.2, 0.86, holes=1)
    make_path(61)
    make_pebbles(67)
    make_tufts(71)
    print("contact textures done")


if __name__ == "__main__":
    main()
