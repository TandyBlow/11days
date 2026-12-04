"""Round 20 palette pass for roads, tree and fountain. Alpha never changes."""
from __future__ import annotations

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "Props" / "gen_r20" / "env"
PREVIEW = ROOT / "_simshots"


def grade(img: Image.Image, mul, add, contrast, saturation=1.0, sharpen=0.0, veg_keep=False):
    rgba = img.convert("RGBA")
    a = np.asarray(rgba, dtype=np.float32)
    rgb = a[..., :3].copy()
    alpha = a[..., 3].copy()
    if veg_keep:
        r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
        veg = (g > r + 10) & (g > b + 10) & (g > 70)
    rgb = rgb * np.array(mul, np.float32) + np.array(add, np.float32)
    rgb = (rgb - 128.0) * contrast + 128.0
    lum = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
    rgb = lum[..., None] + (rgb - lum[..., None]) * saturation
    rgb = np.clip(rgb, 0, 255)
    if veg_keep:
        rgb[veg] = a[..., :3][veg]
    out = np.dstack([rgb, alpha]).astype(np.uint8)
    res = Image.fromarray(out, "RGBA")
    if sharpen > 0:
        blur = res.filter(ImageFilter.GaussianBlur(1.1))
        res = Image.blend(res, blur, -sharpen)
        # keep alpha byte-identical
        x = np.asarray(res, dtype=np.uint8).copy()
        x[..., 3] = alpha.astype(np.uint8)
        res = Image.fromarray(x, "RGBA")
    return res


def contact(before, after, path):
    pair = Image.new("RGB", (before.width * 2 + 16, before.height + 24), (28, 28, 28))
    pair.paste(before.convert("RGB"), (0, 24))
    pair.paste(after.convert("RGB"), (before.width + 16, 24))
    d = ImageDraw.Draw(pair)
    d.text((8, 6), "before", fill=(230, 225, 210))
    d.text((before.width + 24, 6), "after", fill=(230, 225, 210))
    pair.save(path, quality=92)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    # roads: warm stone, leave the painted grass fringe green
    tiles = []
    for i in range(16):
        p = ROOT / "Assets" / "Resources" / "Ground" / "Road" / f"road_{i:02d}.png"
        before = Image.open(p).convert("RGBA")
        after = grade(before, (1.10, 1.045, 0.94), (3, 1, -3), 1.05, 1.02, 0.18, True)
        after.save(OUT / f"road_{i:02d}.png")
        tiles.append((before, after))
    before, after = tiles[7]
    contact(before, after, PREVIEW / "r20_road_ab.png")
    fallback = ROOT / "Assets" / "Sprites" / "Road_01_final.png"
    fb = grade(Image.open(fallback).convert("RGBA"), (1.10, 1.045, 0.94), (3, 1, -3), 1.05, 1.02, 0.18, True)
    fb.save(OUT / "Road_01_final.png")
    sheet = Image.new("RGB", (283 * 4 + 24, 142 * 4 + 24), (28, 28, 28))
    for i, (_, im) in enumerate(tiles):
        sheet.paste(im.convert("RGB"), (4 + (i % 4) * 287, 4 + (i // 4) * 146))
    sheet.save(PREVIEW / "r20_roads_after_sheet.png")

    # tree: lift the canopy toward the island, keep the painted alpha edges
    p = ROOT / "Assets" / "Sprites" / "Decoration_01.png"
    before = Image.open(p).convert("RGBA")
    after = grade(before, (1.035, 1.02, 0.97), (2, 1, 0), 1.035, 1.02, 0.14)
    after.save(OUT / "Decoration_01.png")
    contact(before, after, PREVIEW / "r20_tree_ab.png")

    # fountain: warm cream stone + slightly deeper crevices
    p = ROOT / "Assets" / "Sprites" / "Decoration_02.png"
    before = Image.open(p).convert("RGBA")
    after = grade(before, (1.015, 1.0, 0.97), (2, 1, -1), 1.06, 1.0, 0.18)
    after.save(OUT / "Decoration_02.png")
    contact(before, after, PREVIEW / "r20_fountain_ab.png")

    print("wrote", OUT)


if __name__ == "__main__":
    main()
