# -*- coding: utf-8 -*-
"""Build 1:1 and 3x comparison panels from the four Unity R02 captures."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "ArtReview_R49C" / "raw" / "unity"
ITEMS = [
    ("original", "原版"),
    ("r49b", "R49B 草稿"),
    ("490423", "490423 结构稿"),
    ("490442", "490442 候选"),
]
TIGHT = (790, 280, 1130, 610)
WIDE = (620, 180, 1300, 840)
FONT = r"C:/Windows/Fonts/msyh.ttc"
BG = (244, 237, 224)
INK = (43, 38, 32)


def font(size):
    try:
        return ImageFont.truetype(FONT, size)
    except OSError:
        return ImageFont.load_default()


def panel(box, scale, name, title):
    crops = []
    for key, _ in ITEMS:
        im = Image.open(SRC / f"r02_unity_{key}.png").convert("RGB")
        c = im.crop(box)
        if scale != 1:
            c = c.resize((c.width * scale, c.height * scale), Image.LANCZOS)
        crops.append(c)
    w, h = crops[0].size
    gap, label_h, head_h = 10, 40, 56
    cols, rows = 2, 2
    out = Image.new("RGB", (cols * w + (cols + 1) * gap, head_h + rows * (h + label_h) + (rows + 1) * gap), BG)
    d = ImageDraw.Draw(out)
    d.text((gap, 12), title, fill=INK, font=font(28))
    for i, ((_, label), c) in enumerate(zip(ITEMS, crops)):
        col, row = i % cols, i // cols
        x = gap + col * (w + gap)
        y = head_h + gap + row * (h + label_h + gap)
        out.paste(c, (x, y))
        d.text((x + 8, y + h + 6), label, fill=INK, font=font(26))
        d.rectangle((x, y, x + w - 1, y + h - 1), outline=(150, 135, 115))
    out.save(SRC / name)
    print(name, out.size)


if __name__ == "__main__":
    panel(WIDE, 1, "r02_unity_context_1x.png", "Resident_02 · 1920×1080 游戏机位 · 1:1 局部（含相邻建筑）")
    panel(TIGHT, 3, "r02_unity_zoom_3x.png", "Resident_02 · 1920×1080 游戏机位 · 3× 放大")
