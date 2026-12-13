# -*- coding: utf-8 -*-
"""Build 1:1 and 3x R02 game-camera sheets for the alternative model samples."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "ArtReview_R49C" / "raw" / "unity"
ITEMS = [
    ("r02_unity_original.png", "原版"),
    ("r02_unity_r49b.png", "R49B"),
    ("r02_unity_490423.png", "490423"),
    ("r02_unity_490442.png", "490442"),
    ("r02_unity_flux2.png", "FLUX.2 Klein"),
    ("r02_unity_qwen2509.png", "Qwen 2509"),
]
BOX = (790, 280, 1130, 610)
FONT = r"C:/Windows/Fonts/msyh.ttc"
BG = (244, 237, 224)
INK = (43, 38, 32)


def font(size):
    return ImageFont.truetype(FONT, size)


def sheet(scale, name, title):
    crops = []
    for f, _ in ITEMS:
        im = Image.open(SRC / f).convert("RGB").crop(BOX)
        if scale != 1:
            im = im.resize((im.width * scale, im.height * scale), Image.LANCZOS)
        crops.append(im)
    w, h = crops[0].size
    cols, rows, gap, head, lab = 3, 2, 10, 54, 38
    out = Image.new("RGB", (cols * w + (cols + 1) * gap, head + rows * (h + lab) + (rows + 1) * gap), BG)
    d = ImageDraw.Draw(out)
    d.text((gap, 10), title, fill=INK, font=font(26))
    for i, ((_, label), im) in enumerate(zip(ITEMS, crops)):
        col, row = i % cols, i // cols
        x = gap + col * (w + gap)
        y = head + gap + row * (h + lab + gap)
        out.paste(im, (x, y))
        d.text((x + 6, y + h + 4), label, fill=INK, font=font(24))
        d.rectangle((x, y, x + w - 1, y + h - 1), outline=(150, 135, 115))
    out.save(SRC / name)
    print(name, out.size)


if __name__ == "__main__":
    sheet(1, "alt_models_1x.png", "Resident_02 · 1920×1080 游戏机位 · 1:1")
    sheet(3, "alt_models_3x.png", "Resident_02 · 1920×1080 游戏机位 · 3× 放大")
