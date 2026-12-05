# -*- coding: utf-8 -*-
"""Paint grass micro-detail into the island texture.

Reads the pristine backup (created on first run) and writes
Assets/Sprites/island_final_final.png. Re-running is stable.
Run with: python -I Tools/gen_island_detail.py
"""
from __future__ import annotations

import math
import os
import shutil

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TARGET = os.path.join(ROOT, "Assets", "Resources", "IslandR21", "island_hand.png")
BACKUP = os.path.join(ROOT, "ArtSource", "Backup", "island_hand.pre_ground_detail.png")

rng = np.random.default_rng(20261202)

LIGHT = [(150, 196, 104), (166, 208, 112), (138, 184, 96)]
DARK = [(92, 138, 62), (104, 152, 70), (82, 126, 58)]
FLOWER_COLORS = [(250, 246, 226), (248, 224, 120), (244, 186, 156), (232, 208, 246)]


def load_source() -> Image.Image:
    if not os.path.exists(BACKUP):
        shutil.copy2(TARGET, BACKUP)
        print("backup ->", BACKUP)
    return Image.open(BACKUP).convert("RGBA")


def grass_mask(arr: np.ndarray) -> np.ndarray:
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]
    mask = (a > 200) & (g > r + 8) & (g > b + 20) & (g > 110) & (r > 60)
    labels, count = ndimage.label(mask)
    if count > 1:
        sizes = ndimage.sum(mask, labels, range(1, count + 1))
        mask = labels == (int(np.argmax(sizes)) + 1)
    # keep details away from cliff/bush silhouette
    return ndimage.binary_erosion(mask, iterations=9)


def soft_mottle(w: int, h: int) -> np.ndarray:
    """Low-frequency brightness field in [0.94, 1.06]."""
    small = rng.random((max(2, h // 46), max(2, w // 46))).astype(np.float32)
    field = np.array(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC))
    return 0.94 + field.astype(np.float32) / 255.0 * 0.12


def pick_points(mask: np.ndarray, count: int) -> list[tuple[int, int]]:
    ys, xs = np.nonzero(mask)
    if len(xs) == 0:
        return []
    idx = rng.integers(0, len(xs), count)
    return list(zip(xs[idx].tolist(), ys[idx].tolist()))


def draw_blade(d: ImageDraw.ImageDraw, x: float, y: float, length: float, lean: float,
               color: tuple[int, int, int], width: int) -> None:
    tipx = x + lean
    tipy = y - length
    midx = x + lean * 0.35
    midy = y - length * 0.55
    d.line([(x, y), (midx, midy), (tipx, tipy)], fill=color + (185,), width=width, joint="curve")


def paint_tuft(d: ImageDraw.ImageDraw, x: int, y: int) -> None:
    blades = int(rng.integers(3, 6))
    for _ in range(blades):
        color = LIGHT[int(rng.integers(0, len(LIGHT)))] if rng.random() < 0.62 else DARK[int(rng.integers(0, len(DARK)))]
        draw_blade(d, x + rng.uniform(-4, 4), y + rng.uniform(-2, 2),
                   rng.uniform(7, 17), rng.uniform(-7, 7), color, int(rng.integers(2, 4)))


def paint_flower(d: ImageDraw.ImageDraw, x: int, y: int) -> None:
    color = FLOWER_COLORS[int(rng.integers(0, len(FLOWER_COLORS)))]
    petals = 5
    radius = rng.uniform(1.9, 2.9)
    for k in range(petals):
        a = k * math.tau / petals + rng.uniform(-0.2, 0.2)
        px = x + math.cos(a) * radius
        py = y + math.sin(a) * radius * 0.85
        d.ellipse([px - 2.4, py - 2.1, px + 2.4, py + 2.1], fill=color + (230,))
    d.ellipse([x - 1.5, y - 1.5, x + 1.5, y + 1.5], fill=(250, 214, 120, 245))


def paint_pebble(d: ImageDraw.ImageDraw, x: int, y: int) -> None:
    rx = rng.uniform(2.5, 5.5)
    ry = rx * rng.uniform(0.55, 0.8)
    tone = int(rng.integers(138, 172))
    d.ellipse([x - rx, y - ry, x + rx, y + ry], fill=(tone, tone - 8, tone - 24, 190))
    d.ellipse([x - rx * 0.5, y - ry * 0.55, x, y], fill=(tone + 26, tone + 20, tone + 4, 160))


def main() -> None:
    img = load_source()
    w, h = img.size
    arr = np.array(img)

    mask = grass_mask(arr)
    print("grass pixels:", int(mask.sum()))

    field = soft_mottle(w, h)
    rgb = arr[..., :3].astype(np.float32)
    rgb = np.clip(rgb * field[..., None], 0, 255)
    base = np.dstack([rgb.astype(np.uint8), arr[..., 3]])
    img = Image.fromarray(base, "RGBA")
    # 提清晰度、暖一点，避免草地发灰发糊
    img = img.filter(ImageFilter.UnsharpMask(radius=1.1, percent=140, threshold=2))
    from PIL import ImageEnhance
    img = ImageEnhance.Color(img).enhance(1.06)

    detail = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(detail)

    # broad soft patches first: worn / lusher grass
    for _ in range(50):
        x, y = pick_points(mask, 1)[0]
        rx = int(rng.uniform(30, 120))
        ry = int(rx * rng.uniform(0.35, 0.6))
        lighter = rng.random() < 0.5
        col = (176, 214, 120, 26) if lighter else (84, 128, 56, 22)
        d.ellipse([x - rx, y - ry, x + rx, y + ry], fill=col)

    tuft_count = int(mask.sum() / 950)
    for x, y in pick_points(mask, tuft_count):
        paint_tuft(d, x, y)

    for x, y in pick_points(mask, 60):
        paint_flower(d, x, y)

    for x, y in pick_points(mask, 36):
        paint_pebble(d, x, y)

    detail = detail.filter(ImageFilter.GaussianBlur(0.2))
    out = Image.alpha_composite(img, detail)
    out_arr = np.array(out)
    out_arr[~mask] = np.array(img)[~mask]
    Image.fromarray(out_arr, "RGBA").save(TARGET)
    print("wrote", TARGET, "tufts:", tuft_count)


if __name__ == "__main__":
    main()
