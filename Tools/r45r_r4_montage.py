# -*- coding: utf-8 -*-
"""R4 小样对照拼图。"""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4")
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")


def load(p, h):
    im = Image.open(p).convert("RGB")
    return im.resize((int(im.width * h / im.height), h), Image.LANCZOS)


def main():
    h1, h2 = 420, 300
    cols = [
        ("concept", load(SRC, h1)),
        ("A heightfield", load(os.path.join(EVID, "sample_A_concept.png"), h1)),
        ("B masses", load(os.path.join(EVID, "sample_B_concept.png"), h1)),
        ("C hybrid", load(os.path.join(EVID, "sample_C_concept.png"), h1)),
    ]
    tops = [
        (None, Image.new("RGB", (cols[0][1].width, h2), (250, 250, 250))),
        ("A top", load(os.path.join(EVID, "sample_A_top.png"), h2)),
        ("B top", load(os.path.join(EVID, "sample_B_top.png"), h2)),
        ("C top", load(os.path.join(EVID, "sample_C_top.png"), h2)),
    ]
    gap = 12
    width = sum(c[1].width for c in cols) + gap * (len(cols) + 1)
    height = 34 + h1 + 30 + h2 + gap * 2
    canvas = Image.new("RGB", (width, height), (248, 248, 248))
    draw = ImageDraw.Draw(canvas)
    x = gap
    for label, im in cols:
        draw.text((x + 4, 8), label, fill=(20, 20, 20))
        canvas.paste(im, (x, 30))
        x += im.width + gap
    y = 30 + h1 + 26
    x = gap
    for label, im in tops:
        if label:
            draw.text((x + 4, y - 20), label, fill=(20, 20, 20))
        canvas.paste(im, (x, y))
        x += im.width + gap
    out = os.path.join(EVID, "r4_sample_compare.png")
    canvas.save(out)
    print("wrote", out, canvas.size)


if __name__ == "__main__":
    main()
