# -*- coding: utf-8 -*-
"""R43 P3: compose building candidate sheets (C1 = existing R42/C9 pass)."""
from __future__ import annotations

import json
import os
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "R43Evidence"
R42 = ROOT / "ArtSource" / "R42Sprites"
SPR = ROOT / "Assets" / "Sprites"
FONT = r"C:\Windows\Fonts\msyh.ttc"

ROWS = [
    ("bungalow", "平房", "Resident_01_final.png"),
    ("hut", "高脚屋", "Resident_02_final.png"),
    ("shop", "鱼店", "Shop_4.png"),
    ("tower", "瞭望塔", "Tower.png"),
]


def font(size):
    return ImageFont.truetype(FONT, size) if os.path.exists(FONT) else ImageFont.load_default()


def fit(im, h):
    w = round(im.width * h / im.height)
    return im.resize((w, h), Image.LANCZOS)


def alpha_bottom(im):
    a = im.getchannel("A")
    bbox = a.getbbox()
    return bbox[3] if bbox else im.height


def c1_sheet():
    cell_w, cell_h, label_h, pad = 460, 620, 64, 18
    canvas = Image.new("RGB", (pad + 2 * (cell_w + pad), pad + 4 * (cell_h + label_h + pad)), (244, 239, 228))
    d = ImageDraw.Draw(canvas)
    f_title = font(30)
    f_small = font(19)
    headers = ["当前游戏精灵", "C1 现有 C9 合成（R42）"]
    for c, htxt in enumerate(headers):
        d.text((pad + c * (cell_w + pad) + 8, 8), htxt, font=f_title, fill=(40, 36, 30))
    for r, (key, cn, sprite_name) in enumerate(ROWS):
        y0 = pad + 40 + r * (cell_h + label_h + pad)
        cur = Image.open(SPR / sprite_name).convert("RGBA")
        c1p = R42 / key / "color.png"
        c1 = Image.open(c1p).convert("RGBA") if c1p.exists() else None
        for c, im in enumerate([cur, c1]):
            x0 = pad + c * (cell_w + pad)
            d.rectangle([x0, y0, x0 + cell_w, y0 + cell_h], fill=(250, 247, 240), outline=(210, 200, 185))
            if im is None:
                d.text((x0 + 12, y0 + 12), "missing", font=f_small, fill=(180, 40, 40))
                continue
            base = alpha_bottom(im)
            im2 = im.crop((0, 0, im.width, base))
            height = cell_h - 24
            im2 = fit(im2, height)
            if im2.width > cell_w - 20:
                im2 = fit(im2, round(height * (cell_w - 20) / im2.width))
            px = x0 + (cell_w - im2.width) // 2
            py = y0 + cell_h - 8 - im2.height
            canvas.paste(im2, (px, py), im2)
            d.text((x0 + 8, py + im2.height + 4), f"{sprite_name if c == 0 else key + '/color.png'}  {im.width}x{im.height}",
                   font=f_small, fill=(90, 84, 74))
        label = f"{cn}    {key}"
        d.text((pad + 8, y0 + cell_h + 8), label, font=f_title, fill=(40, 36, 30))
    OUT.mkdir(parents=True, exist_ok=True)
    canvas.save(OUT / "p3_c1_vs_current.png")
    print("wrote", OUT / "p3_c1_vs_current.png", canvas.size)


def load_candidate(key, which):
    if which == "current":
        return Image.open(SPR / dict((k, s) for k, _, s in ROWS)[key]).convert("RGBA")
    p = {"c1": R42 / key / "color.png", "c3": ROOT / "ArtSource" / "R43Buildings" / "c3" / f"{key}_game.png"}[which]
    return Image.open(p).convert("RGBA")


def routes_sheet():
    cell_w, cell_h, label_h, pad = 420, 600, 58, 16
    cols = ["当前游戏精灵", "C1 现有 C9 合成", "C3 ControlNet + 投影"]
    canvas = Image.new("RGB", (pad + len(cols) * (cell_w + pad), pad + 4 * (cell_h + label_h + pad)), (244, 239, 228))
    d = ImageDraw.Draw(canvas)
    f_title = font(27)
    f_small = font(17)
    for c, htxt in enumerate(cols):
        d.text((pad + c * (cell_w + pad) + 8, 8), htxt, font=f_title, fill=(40, 36, 30))
    which = ["current", "c1", "c3"]
    for r, (key, cn, _) in enumerate(ROWS):
        y0 = pad + 36 + r * (cell_h + label_h + pad)
        for c, w in enumerate(which):
            x0 = pad + c * (cell_w + pad)
            d.rectangle([x0, y0, x0 + cell_w, y0 + cell_h], fill=(250, 247, 240), outline=(210, 200, 185))
            im = load_candidate(key, w)
            base = alpha_bottom(im)
            im2 = im.crop((0, 0, im.width, base))
            im2 = fit(im2, cell_h - 20)
            if im2.width > cell_w - 16:
                im2 = fit(im2, round((cell_h - 20) * (cell_w - 16) / im2.width))
            canvas.paste(im2, (x0 + (cell_w - im2.width) // 2, y0 + cell_h - 6 - im2.height), im2)
        d.text((pad + 8, y0 + cell_h + 6), f"{cn}  {key}", font=f_title, fill=(40, 36, 30))
    canvas.save(OUT / "p3_routes.png")
    print("wrote", OUT / "p3_routes.png", canvas.size)


def island_routes():
    shots = [
        ("P3_town_current_current", "current island + current sprites"),
        ("P3_town_current_c1", "current island + C1 sprites"),
        ("P3_town_a3_current", "A3 island + current sprites"),
        ("P3_town_a3_c1", "A3 island + C1 sprites"),
        ("P3_town_a3_c3", "A3 island + C3 sprites"),
        ("E2_final_build_day", "3D island B2 + 3D buildings"),
    ]
    cell = (640, 360)
    canvas = Image.new("RGB", (cell[0] * 3 + 16, (cell[1] + 24) * 2 + 16), (22, 22, 24))
    d = ImageDraw.Draw(canvas)
    f = font(20)
    for i, (name, label) in enumerate(shots):
        p = ROOT / "_simshots" / "r43" / (name + ".png")
        x, y = 4 + (i % 3) * (cell[0] + 4), 4 + (i // 3) * (cell[1] + 24)
        canvas.paste(Image.open(p).resize(cell, Image.LANCZOS), (x, y))
        d.text((x + 6, y + 2), label, font=f, fill=(255, 120, 120))
    canvas.save(OUT / "p3_island_routes.png")
    print("wrote", OUT / "p3_island_routes.png", canvas.size)


def c2_sheet():
    c2dir = ROOT / "ArtSource" / "R43Buildings" / "c2"
    shots = [
        ("bungalow_c2_feathery_6w20d.png", "attempt 1: Feathery, width 0.006, density 20"),
        ("bungalow_c2_fat_12w35d.png", "attempt 2: Fat (Loaded), width 0.012, density 35"),
    ]
    cell = (620, 728)
    canvas = Image.new("RGB", (cell[0] * 2 + 12, cell[1] + 26), (244, 239, 228))
    d = ImageDraw.Draw(canvas)
    f = font(18)
    for i, (name, label) in enumerate(shots):
        im = Image.open(c2dir / name).convert("RGBA")
        bg = Image.new("RGBA", im.size, (244, 239, 228, 255))
        bg.alpha_composite(im)
        canvas.paste(bg.convert("RGB").resize(cell, Image.LANCZOS), (4 + i * (cell[0] + 4), 22))
        d.text((4 + i * (cell[0] + 4) + 4, 2), label, font=f, fill=(40, 36, 30))
    canvas.save(OUT / "p3_c2_attempts.png")
    print("wrote", OUT / "p3_c2_attempts.png", canvas.size)


def main():
    c1_sheet()
    routes_sheet()
    island_routes()
    c2_sheet()


if __name__ == "__main__":
    main()
