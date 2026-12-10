# -*- coding: utf-8 -*-
"""2x zoomed, gridded views of R4.1 crop regions for manual polygon tracing."""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
WORK = os.path.join(BASE, "r2_inputs", "_work")
FONT = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 26)
SRC = {"rockA": "crops/rockA_topright_3x.png", "rockB": "crops/rockB_west_bedding_3x.png"}
JOBS = [
    ("rockB", "Z1", 380, 560, 660, 850),
    ("rockB", "Z2", 600, 540, 780, 780),
    ("rockB", "Z3", 700, 130, 780, 340),
    ("rockA", "Z4", 440, 230, 660, 420),
    ("rockA", "Z5", 420, 470, 560, 740),
]
SCALE = 2


def main():
    os.makedirs(WORK, exist_ok=True)
    for name, tag, x0, y0, x1, y1 in JOBS:
        im = Image.open(os.path.join(BASE, SRC[name])).convert("RGB")
        im = im.crop((x0, y0, x1, y1))
        im = im.resize((im.width * SCALE, im.height * SCALE), Image.LANCZOS)
        d = ImageDraw.Draw(im, "RGBA")
        for x in range(x0 - x0 % 25, x1 + 1, 25):
            px = (x - x0) * SCALE
            if px > im.width - 2:
                continue
            major = x % 100 == 0
            d.line([(px, 0), (px, im.height)], fill=(0, 0, 0, 120 if major else 45), width=1)
            if major and px < im.width - 40:
                d.text((px + 2, 2), str(x), fill=(0, 0, 0, 255))
                d.text((px + 2, im.height - 14), str(x), fill=(0, 0, 0, 255))
        for y in range(y0 - y0 % 25, y1 + 1, 25):
            py = (y - y0) * SCALE
            if py > im.height - 2:
                continue
            major = y % 100 == 0
            d.line([(0, py), (im.width, py)], fill=(0, 0, 0, 120 if major else 45), width=1)
            if major and py < im.height - 14:
                d.text((2, py + 1), str(y), fill=(0, 0, 0, 255))
                d.text((im.width - 36, py + 1), str(y), fill=(0, 0, 0, 255))
        d.rectangle([0, im.height - 38, 120, im.height - 1], fill=(0, 0, 0, 220))
        d.text((6, im.height - 35), tag, font=FONT, fill=(255, 255, 0, 255))
        out = os.path.join(WORK, name + "_zoom_" + tag + ".png")
        im.save(out)
        print(out, im.size)


if __name__ == "__main__":
    main()
