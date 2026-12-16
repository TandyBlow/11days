# -*- coding: utf-8 -*-
"""Compose R58 review comparison sheets from runtime shots."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import SIM, MAIN_ROOT

SH = SIM / "shots"
OUT = SH / "compare"
OUT.mkdir(parents=True, exist_ok=True)
FONT = "C:/Windows/Fonts/msyhbd.ttc"


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def labeled(path, w, h, text, bar=44):
    im = Image.open(path).convert("RGB").resize((w, h), Image.LANCZOS)
    out = Image.new("RGB", (w, h + bar), (22, 28, 36))
    out.paste(im, (0, 0))
    d = ImageDraw.Draw(out)
    d.text((14, h + 8), text, font=font(24), fill=(238, 244, 250))
    return out


def grid_row(items, path, w=960, h=540, quality=90):
    tiles = [labeled(p, w, h, t) for p, t in items]
    sheet = Image.new("RGB", (w * len(tiles), tiles[0].height), (22, 28, 36))
    for i, t in enumerate(tiles):
        sheet.paste(t, (i * w, 0))
    sheet.save(path, quality=quality)
    return sheet


def main():
    r57 = SIM / "repro_r57"
    vis = SH / "visual"
    seeds = SH / "seeds"
    old_town = r57 / "town60_r57_original.png"
    old_east = r57 / "east_r57_close.png"
    if old_town.exists() and (vis / "home_r58_town60_rev.png").exists():
        grid_row([(old_town, "R57 原版：60 栋混合小镇（旧中心点边界，东崖/边缘越界）"),
                  (vis / "home_r58_town60_rev.png", "R58 修正边界 + 迎客松原位替换为圆冠阔叶树"),
                  (vis / "home_r58_multitree.png", "R58 多树种混搭（八种新树）")],
                 OUT / "home_triple.jpg", quality=88)
        grid_row([(old_town, "R57 原版 town60"), (vis / "home_r58_town60_rev.png", "R58 修正后 town60")],
                 OUT / "town60_old_new.jpg")
        grid_row([(r57 / "town60_r57_original_grid.png", "R57 原版 town60 + 网格叠加（黄线=旧可建边界）"),
                  (vis / "home_r58_town60_rev_grid.png", "R58 修正后 town60 + 网格叠加（绿线=flat_grass 可建边界）")],
                 OUT / "town60_old_new_grid.jpg")
    if old_east.exists() and (vis / "east_r58_fixed.png").exists():
        grid_row([(old_east, "R57 原版：东岸红顶铺/道路越到崖岩"), (vis / "east_r58_fixed.png", "R58：同机位东岸修正后")],
                 OUT / "east_old_new.jpg")
        grid_row([(r57 / "east_r57_close_grid.png", "R57 原版东岸 + 网格"), (vis / "east_r58_fixed_grid.png", "R58 东岸 + 新边界")],
                 OUT / "east_old_new_grid.jpg")
    # seeds old vs new
    for i in range(5601, 5621):
        old = MAIN_ROOT / "_simshots/r57/final" / f"random_{i}.png"
        new = seeds / f"r58_random_{i}.png"
        if old.exists() and new.exists():
            grid_row([(old, f"R57 原版 random_{i}"), (new, f"R58 修正布局 random_{i}")],
                     OUT / f"seed_{i}_old_new.jpg", w=800, h=450, quality=86)
    # individual 1920 jpgs for the page
    for name in ["home_r58_town60_rev", "home_r58_multitree", "east_r58_fixed", "east_r58_snug_close",
                 "trees_r58_cluster", "trees_r58_cypress_maple", "trees_r58_oak_pink_palm", "town60_rev_dusk"]:
        p = vis / (name + ".png")
        if p.exists():
            Image.open(p).convert("RGB").resize((1600, 900), Image.LANCZOS).save(OUT / (name + ".jpg"), quality=88)
    for extra in ["home_r58_town60_rev_grid", "home_r58_multitree_grid", "east_r58_fixed_grid", "east_r58_snug_close_grid", "trees_r58_cluster_grid"]:
        p = vis / (extra + ".png")
        if p.exists():
            Image.open(p).convert("RGB").resize((1600, 900), Image.LANCZOS).save(OUT / (extra + ".jpg"), quality=88)
    print("compare written", len(list(OUT.glob("*.jpg"))))


if __name__ == "__main__":
    main()
