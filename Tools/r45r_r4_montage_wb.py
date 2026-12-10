# -*- coding: utf-8 -*-
"""R4 白模对照拼图：概念 / 概念机位白模 / 3/4 视 / 平面法线俯视。"""
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4")
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")


def load(p, h):
    im = Image.open(p).convert("RGB")
    return im.resize((int(im.width * h / im.height), h), Image.LANCZOS)


def main():
    h = 520
    row1 = [("concept", load(SRC, h)),
            ("whitebox concept camera", load(os.path.join(EVID, "whitebox_concept.png"), h))]
    row2 = [("back 3/4 (world -Z)", load(os.path.join(EVID, "whitebox_back.png"), h)),
            ("plan (water-normal ortho)", load(os.path.join(EVID, "whitebox_plan.png"), h))]
    gap = 12
    width = max(sum(im.width for _, im in row1), sum(im.width for _, im in row2)) + gap * 3
    height = 26 + h + 26 + h + gap
    canvas = Image.new("RGB", (width, height), (248, 248, 248))
    draw = ImageDraw.Draw(canvas)
    x = gap
    for label, im in row1:
        draw.text((x + 4, 6), label, fill=(20, 20, 20))
        canvas.paste(im, (x, 22))
        x += im.width + gap
    y = 22 + h + 24
    x = gap
    for label, im in row2:
        draw.text((x + 4, y - 18), label, fill=(20, 20, 20))
        canvas.paste(im, (x, y))
        x += im.width + gap
    out = os.path.join(EVID, "r4_whitebox_compare.png")
    canvas.save(out)
    print("wrote", out, canvas.size)


if __name__ == "__main__":
    main()
