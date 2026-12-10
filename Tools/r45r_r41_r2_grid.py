# -*- coding: utf-8 -*-
"""Draw coordinate grids over the R4.1 3x crops for manual polygon tracing."""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
WORK = os.path.join(BASE, "r2_inputs", "_work")
CROPS = [("rockA", "crops/rockA_topright_3x.png"), ("rockB", "crops/rockB_west_bedding_3x.png")]
FONT = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 30)


def main():
    os.makedirs(WORK, exist_ok=True)
    for name, rel in CROPS:
        im = Image.open(os.path.join(BASE, rel)).convert("RGB")
        w, h = im.size
        d = ImageDraw.Draw(im, "RGBA")
        for x in range(0, w, 50):
            major = x % 100 == 0
            d.line([(x, 0), (x, h)], fill=(0, 0, 0, 110 if major else 40), width=1)
            if major:
                d.text((x + 2, 2), str(x), fill=(0, 0, 0, 255))
                d.text((x + 2, h - 12), str(x), fill=(0, 0, 0, 255))
        for y in range(0, h, 50):
            major = y % 100 == 0
            d.line([(0, y), (w, y)], fill=(0, 0, 0, 110 if major else 40), width=1)
            if major:
                d.text((2, y + 1), str(y), fill=(0, 0, 0, 255))
                d.text((w - 32, y + 1), str(y), fill=(0, 0, 0, 255))
        out = os.path.join(WORK, name + "_grid.png")
        d.rectangle([0, h - 44, 200, h - 1], fill=(0, 0, 0, 220))
        d.text((8, h - 40), name, font=FONT, fill=(255, 255, 0, 255))
        im.save(out)
        print(out, im.size)


if __name__ == "__main__":
    main()
