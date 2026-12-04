"""Warm palette pass for the island; no geometry, alpha, or painted detail changes."""
from __future__ import annotations

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "island_final_final.png"
OUT = ROOT / "ArtSource" / "Props" / "gen_r20" / "island_grade.png"
PREVIEW = ROOT / "_simshots"


def adjust(rgb, mul, add, contrast, sat):
    out = rgb * np.array(mul, np.float32) + np.array(add, np.float32)
    out = (out - 128.0) * contrast + 128.0
    lum = out @ np.array([0.299, 0.587, 0.114], np.float32)
    out = lum[..., None] + (out - lum[..., None]) * sat
    return np.clip(out, 0, 255)


def masks(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(2)
    mn = rgb.min(2)
    sat = (mx - mn) / np.maximum(mx, 1.0)
    water = (b > r + 18) & (b > g - 6)
    beach = (r > g + 8) & (g > b + 16) & (r > 160) & (sat > 0.10) & (sat < 0.48) & ~water
    grass = (g > r + 8) & (g > b + 20) & (g > 110) & (r > 60) & ~water
    lbl, n = ndimage.label(grass)
    if n:
        sizes = ndimage.sum(grass, lbl, range(1, n + 1))
        grass = lbl == (int(np.argmax(sizes)) + 1)
    grass = ndimage.binary_fill_holes(grass)
    land = ~water
    lbl, n = ndimage.label(land)
    if n:
        sizes = ndimage.sum(land, lbl, range(1, n + 1))
        land = lbl == (int(np.argmax(sizes)) + 1)
    plant = (g > r + 12) & (g > b + 12) & (sat > 0.22)
    rock = land & ~ndimage.binary_dilation(grass, iterations=7) & ~beach & (sat < 0.52) & (mx > 62) & ~plant
    rock = ndimage.binary_opening(rock, iterations=2)
    rock = ndimage.binary_erosion(rock, iterations=3)
    return grass, rock, beach, land, water


def feather(mask, radius=2.0):
    return np.asarray(Image.fromarray((mask * 255).astype(np.uint8), "L").filter(
        ImageFilter.GaussianBlur(radius)), np.float32) / 255.0


def main():
    src = Image.open(SRC).convert("RGBA")
    rgb = np.asarray(src, dtype=np.float32)[..., :3]
    alpha = np.asarray(src, dtype=np.uint8)[..., 3].copy()
    grass, rock, beach, land, water = masks(rgb)
    gsoft = feather(grass, 2.0)
    rsoft = feather(rock, 2.0)
    bsoft = feather(beach, 1.5)

    g = adjust(rgb, (1.015, 1.010, 0.975), (2, 1, -1), 1.02, 1.02)
    r = adjust(rgb, (1.050, 1.010, 0.940), (3, 1, -3), 1.03, 0.97)
    b = adjust(rgb, (1.020, 1.000, 0.970), (2, 1, 0), 1.01, 1.01)

    out = rgb * (1 - gsoft[..., None]) + g * gsoft[..., None]
    out = out * (1 - rsoft[..., None]) + r * rsoft[..., None]
    out = out * (1 - bsoft[..., None]) + b * bsoft[..., None]

    # moss at the grass/rock seam, preserving the painted rock detail
    dist = ndimage.distance_transform_edt(~grass)
    moss = np.clip(np.exp(-dist / 10.0) * (rsoft > 0.05), 0, 1)
    out = out * (1 - 0.10 * moss[..., None]) + np.array([100, 134, 76], np.float32) * (0.10 * moss[..., None])

    final = rgb.astype(np.uint8).copy()
    change = (gsoft > 0.01) | (rsoft > 0.01) | (bsoft > 0.01)
    final[change] = np.clip(out, 0, 255).astype(np.uint8)[change]
    res = Image.fromarray(np.dstack([final, alpha]), "RGBA")
    OUT.parent.mkdir(parents=True, exist_ok=True)
    res.save(OUT)

    # A/B preview at native crop + full thumbnail
    crop = (780, 780, 1980, 1455)
    before = Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA").crop(crop)
    after = res.crop(crop)
    pair = Image.new("RGB", (1200, 675 * 2 + 8), (24, 24, 24))
    pair.paste(before.convert("RGB"), (0, 0))
    pair.paste(after.convert("RGB"), (0, 683))
    pair.save(PREVIEW / "r20_island_grade_ab.jpg", quality=92)
    res.resize((1095, 948), Image.LANCZOS).save(PREVIEW / "r20_island_grade_full.png")
    print("saved", OUT, "changed", float(change.mean()),
          "grass", int(grass.sum()), "rock", int(rock.sum()), "beach", int(beach.sum()))


if __name__ == "__main__":
    main()
