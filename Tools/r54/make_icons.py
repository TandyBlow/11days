# -*- coding: utf-8 -*-
"""Generate 256x256 free-build menu icons for R54 assets (and road icon override)."""
from pathlib import Path
from PIL import Image
import numpy as np

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
ICONS = ROOT / "Assets/Resources/TownIcons"
ROAD_ICONS = ROOT / "Assets/Resources/R54/TownIcons"


def icon_from_sprite(src, dst, pad=10, size=256, max_side=236, min_side=0, bottom_pad=0):
    im = Image.open(src).convert("RGBA")
    a = np.array(im)
    ys, xs = np.where(a[..., 3] > 16)
    if len(xs) == 0:
        raise RuntimeError("empty sprite " + str(src))
    crop = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    w, h = crop.size
    scale = min(max_side / w, max_side / h)
    nw, nh = max(1, round(w * scale)), max(1, round(h * scale))
    if min_side and max(nw, nh) < min_side:
        s2 = min_side / max(nw, nh)
        nw, nh = round(nw * s2), round(nh * s2)
    rs = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ox = (size - nw) // 2
    oy = (size - nh) // 2 - bottom_pad if bottom_pad else (size - nh) // 2
    out.alpha_composite(rs, (max(0, ox), max(0, oy)))
    dst.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst)


def main():
    items = [
        ("Assets/Resources/R54/Sprites/r54_blue_house_6x6.png", ICONS / "r54_blue_house_6x6.png"),
        ("Assets/Resources/R54/Sprites/r54_green_house_6x6.png", ICONS / "r54_green_house_6x6.png"),
        ("Assets/Resources/R54/Sprites/r54_garden_house_8x8.png", ICONS / "r54_garden_house_8x8.png"),
        ("Assets/Resources/R54/Sprites/r54_bakery_6x6.png", ICONS / "r54_bakery_6x6.png"),
        ("Assets/Resources/R54/TreeSprites/r54_tree_small_0.png", ICONS / "r54_tree_small_1x1.png"),
        ("Assets/Resources/R54/TreeSprites/r54_tree_medium_0.png", ICONS / "r54_tree_medium_2x2.png"),
        ("Assets/Resources/R54/TreeSprites/r54_tree_large_0.png", ICONS / "r54_tree_large_3x3.png"),
        ("Assets/Resources/R53/Sprites/r53_warp04_6x6.png", ICONS / "r53_warp04_6x6.png"),
        ("Assets/Resources/R53/Sprites/r53_warp04_8x8.png", ICONS / "r53_warp04_8x8.png"),
        ("Assets/Resources/R54/Road/road_00_1.png", ROAD_ICONS / "Road_01.png"),
    ]
    for src, dst in items:
        icon_from_sprite(ROOT / src, dst)
        print(dst.name, Image.open(dst).size)


if __name__ == "__main__":
    main()
