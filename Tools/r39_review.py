# -*- coding: utf-8 -*-
"""Round 39 review assets: 8-building 3-way close-ups and the A/B/C/D experiment sheets."""
from __future__ import annotations

import os

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R39Review")
EXP = os.path.join(OUT, "experiment")
GRASS = (118, 146, 86)
OLD = {"Resident_01_final": "R38PilotOut", "Resident_02_final": "R38PilotOut",
       "Resident_04_final": "R38PilotOut", "Shop_4": "R38PilotOut"}
LABEL = {"Resident_01_final": "平房", "Resident_02_final": "高脚屋", "Resident_03_final": "石头房",
         "Resident_04_final": "塔楼", "Shop_1": "路边摊", "Shop_2": "小店", "Shop_4": "鱼店",
         "Tower": "瞭望塔"}
REJECTED = list(LABEL)


def comp(path, scale=2.0):
    im = Image.open(path).convert("RGBA")
    bg = Image.new("RGB", im.size, GRASS)
    bg.paste(im, (0, 0), im)
    if scale != 1.0:
        bg = bg.resize((int(bg.width * scale), int(bg.height * scale)), Image.LANCZOS)
    return bg


def sheet(items, out, crop=None):
    tiles = []
    for name, p in items:
        im = comp(p)
        if crop:
            im = im.crop(crop)
        t = Image.new("RGB", (im.width + 8, im.height + 20), (60, 70, 58))
        t.paste(im, (4, 18))
        ImageDraw.Draw(t).text((4, 3), name, fill=(255, 255, 255))
        tiles.append(t)
    W = sum(t.width for t in tiles); H = max(t.height for t in tiles)
    sh = Image.new("RGB", (W, H), (60, 70, 58)); x = 0
    for t in tiles:
        sh.paste(t, (x, 0)); x += t.width
    sh.save(out); print(out, sh.size)


def three_way():
    for n in REJECTED:
        old = os.path.join(ROOT, "ArtSource", OLD.get(n, "R38ExtOut"), n + ".png")
        new = os.path.join(ROOT, "ArtSource", "R39Final", n + ".png")
        src = os.path.join(ROOT, "Assets", "Sprites", n + ".png")
        sheet([("original", src), ("R38", old), ("R39 final", new)],
              os.path.join(OUT, "closeup_%s.png" % n))


def experiments():
    os.makedirs(EXP, exist_ok=True)
    base = os.path.join(ROOT, "ArtSource", "R39Out")
    inp = os.path.join(ROOT, "ArtSource", "R39Inpaint")
    sheet([("base", os.path.join(base, "Resident_02_final.png")),
           ("A whole", os.path.join(inp, "r39_hut_deck_A_s390201.png")),
           ("B local", os.path.join(inp, "r39_hut_deck_B_s390201.png")),
           ("C struct", os.path.join(inp, "r39_hut_deck_C_s390201.png")),
           ("D flux", os.path.join(inp, "r39_hut_deck_D_s390201.png"))],
          os.path.join(EXP, "hut_deck_ABCD.png"), crop=(700, 1050, 1660, 1808))
    sheet([("base", os.path.join(base, "Resident_03_final.png")),
           ("A whole", os.path.join(inp, "r39_stone_roof_A_s390201.png")),
           ("B local", os.path.join(inp, "r39_stone_roof_B_s390201.png")),
           ("C struct", os.path.join(inp, "r39_stone_roof_C_s390201.png")),
           ("D flux", os.path.join(inp, "r39_stone_roof_D_s390201.png"))],
          os.path.join(EXP, "stone_roof_ABCD.png"), crop=(240, 0, 1040, 840))
    sheet([("B d0.25", os.path.join(inp, "r39_hut_deck_B_d25_s390201.png")),
           ("B d0.45", os.path.join(inp, "r39_hut_deck_B_s390202.png")),
           ("B d0.55", os.path.join(inp, "r39_hut_deck_B_d55_s390201.png")),
           ("Cheyenne d0.45", os.path.join(inp, "r39_hut_deck_Bchey_s390201.png"))],
          os.path.join(EXP, "hut_denoise_model.png"), crop=(700, 1050, 1660, 1808))
    sheet([("base", os.path.join(base, "Resident_03_final.png")),
           ("inpaint 0.65", os.path.join(inp, "r39_stone_chimney_Bimp_d65_s390201.png")),
           ("inpaint 0.85", os.path.join(inp, "r39_stone_chimney_Bimp_d85_s390201.png"))],
          os.path.join(EXP, "stone_chimney_inpaint.png"), crop=(280, 0, 800, 380))
    sheet([("base", os.path.join(base, "Resident_04_final.png")),
           ("D s390301", os.path.join(inp, "r39_tower_stone_D_s390301.png")),
           ("D s390302", os.path.join(inp, "r39_tower_stone_D_s390302.png"))],
          os.path.join(EXP, "tower_stone_D.png"), crop=(120, 360, 1120, 1400))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    three_way()
    experiments()
