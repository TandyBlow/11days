# -*- coding: utf-8 -*-
"""Review sheets: game-scale line-ups and R38/R39 pairs on grass."""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R39Review")
GRASS = (118, 146, 86)
GAME_BASE = 163  # 4x4 footprint at 1080p, 144 px/world unit

NAMES = ["Resident_01_final", "Resident_02_final", "Resident_03_final", "Resident_04_final",
         "Resident_05_final", "Resident_07_final", "Shop_1", "Shop_2", "Shop_3", "Shop_4",
         "Shop_5", "Shop_6", "Farmland_00_final", "Tower"]
LABEL = {"Resident_01_final": "平房", "Resident_02_final": "高脚屋", "Resident_03_final": "石头房",
         "Resident_04_final": "塔楼", "Resident_05_final": "合院", "Resident_07_final": "大豪斯",
         "Shop_1": "路边摊", "Shop_2": "小店", "Shop_3": "中店", "Shop_4": "鱼店",
         "Shop_5": "陶罐店", "Shop_6": "大店", "Farmland_00_final": "农田", "Tower": "瞭望塔"}
OLD = {"Resident_01_final": "R38PilotOut", "Resident_02_final": "R38PilotOut",
       "Resident_04_final": "R38PilotOut", "Shop_4": "R38PilotOut"}


def load(path):
    return Image.open(path).convert("RGBA")


def base_width(im):
    a = np.array(im)[:, :, 3] > 128
    ys, xs = np.nonzero(a)
    y0 = ys.max() - int((ys.max() - ys.min()) * 0.28)
    best = 0
    for y in range(y0, ys.max() + 1):
        r = np.nonzero(a[y])[0]
        if len(r):
            best = max(best, r.max() - r.min() + 1)
    return max(1, best)


def scaled(im, base):
    s = GAME_BASE / base_width(im)
    return im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.LANCZOS)


def tile(im, label):
    im = scaled(im, base_width(im))
    pad = 18
    bg = Image.new("RGB", (im.width + pad * 2, im.height + pad * 2 + 22), GRASS)
    bg.paste(im, (pad, pad + 16), im)
    d = ImageDraw.Draw(bg)
    d.text((pad, 3), label, fill=(250, 250, 245))
    return bg


def lineup(path_of, out, title):
    tiles = [tile(load(path_of(n)), LABEL[n]) for n in NAMES]
    cols = 7
    cw = max(t.width for t in tiles) + 8
    ch = max(t.height for t in tiles) + 8
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (cw * cols, ch * rows + 30), (60, 70, 58))
    d = ImageDraw.Draw(sheet)
    d.text((10, 8), title, fill=(255, 255, 255))
    for i, t in enumerate(tiles):
        x = (i % cols) * cw + (cw - t.width) // 2
        y = 30 + (i // cols) * ch
        sheet.paste(t, (x, y))
    sheet.save(out)
    print(out, sheet.size)


def pairs(out):
    tiles = []
    for n in NAMES:
        old = os.path.join(ROOT, "ArtSource", OLD.get(n, "R38ExtOut"), n + ".png")
        new = os.path.join(ROOT, "ArtSource", "R39Final", n + ".png")
        a, b = tile(load(old), "R38"), tile(load(new), "R39")
        combo = Image.new("RGB", (a.width + b.width, a.height), GRASS)
        combo.paste(a, (0, 0)); combo.paste(b, (a.width, 0))
        d = ImageDraw.Draw(combo); d.text((4, 4), LABEL[n], fill=(255, 255, 255))
        tiles.append(combo)
    cols = 4
    cw = max(t.width for t in tiles) + 10
    ch = max(t.height for t in tiles) + 10
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (cw * cols, ch * rows), (60, 70, 58))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * cw, (i // cols) * ch))
    sheet.save(out)
    print(out, sheet.size)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    lineup(lambda n: os.path.join(ROOT, "ArtSource", "R39Final", n + ".png"),
           os.path.join(OUT, "all14_r39_gamesize.png"), "Round 39 final candidates - game scale")
    lineup(lambda n: os.path.join(ROOT, "ArtSource", OLD.get(n, "R38ExtOut"), n + ".png"),
           os.path.join(OUT, "all14_r38_gamesize.png"), "Round 38 candidates - game scale")
    pairs(os.path.join(OUT, "pairs_r38_r39_gamesize.png"))
