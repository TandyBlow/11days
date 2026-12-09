# -*- coding: utf-8 -*-
"""R45-R R0 标注渲染：网格、区域遮罩、轮廓线、特征点。

用法：
  python Tools/r45r_masks.py grid
  python Tools/r45r_masks.py overlay
  python Tools/r45r_masks.py crop x0 y0 x1 y1 name.png
"""
from __future__ import annotations

import json
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
ANA = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis")
REGIONS = os.path.join(ANA, "regions.json")

FILL = {
    "coast": (0, 200, 255, 60),
    "cliff": (255, 140, 0, 70),
    "slope": (255, 220, 0, 60),
    "flat": (80, 255, 120, 60),
    "beach": (255, 230, 140, 80),
    "rock": (200, 80, 255, 80),
    "veg": (30, 140, 60, 70),
}
OUTLINE = {
    "coast": (0, 200, 255, 255),
    "cliff": (255, 140, 0, 255),
    "slope": (255, 220, 0, 255),
    "flat": (80, 255, 120, 255),
    "beach": (255, 230, 140, 255),
    "rock": (200, 80, 255, 255),
    "veg": (30, 140, 60, 255),
}


def grid():
    im = Image.open(SRC).convert("RGB")
    d = ImageDraw.Draw(im, "RGBA")
    w, h = im.size
    for x in range(0, w, 100):
        d.line([(x, 0), (x, h)], fill=(255, 0, 0, 70), width=1)
    for y in range(0, h, 100):
        d.line([(0, y), (w, y)], fill=(255, 0, 0, 70), width=1)
    for x in range(0, w, 200):
        d.text((x + 3, 4), str(x), fill=(255, 255, 0, 255))
        d.text((x + 3, h - 16), str(x), fill=(255, 255, 0, 255))
    for y in range(0, h, 200):
        d.text((4, y + 2), str(y), fill=(255, 255, 0, 255))
        d.text((w - 44, y + 2), str(y), fill=(255, 255, 0, 255))
    out = os.path.join(ANA, "grid.png")
    im.save(out)
    print(out)


def overlay():
    with open(REGIONS, encoding="utf-8") as f:
        data = json.load(f)
    im = Image.open(SRC).convert("RGBA")
    lay = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(lay)
    stats = {}
    for r in data.get("regions", []):
        pts = [tuple(p) for p in r["points"]]
        kind = r["type"]
        d.polygon(pts, fill=FILL[kind], outline=OUTLINE[kind])
        m = Image.new("L", im.size, 0)
        ImageDraw.Draw(m).polygon(pts, fill=255)
        m.save(os.path.join(ANA, "masks", r["id"] + ".png"))
        area = m.histogram()[255]
        stats[r["id"]] = {"pixels": area, "pct": round(area * 100.0 / (im.size[0] * im.size[1]), 2)}
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        d.text((cx, cy), r["id"], fill=(0, 0, 0, 255))
    for ln in data.get("lines", []):
        d.line([tuple(p) for p in ln["points"]], fill=(255, 0, 0, 255), width=4)
    for pt in data.get("points", []):
        x, y, rr = pt["x"], pt["y"], pt.get("r", 8)
        d.ellipse([x - rr, y - rr, x + rr, y + rr], outline=(0, 0, 255, 255), width=3)
        d.text((x + rr + 2, y - rr), pt["id"], fill=(0, 0, 255, 255))
    out_im = Image.alpha_composite(im, lay)
    out = os.path.join(ANA, "overlay.png")
    out_im.convert("RGB").save(out)
    with open(os.path.join(ANA, "stats.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, indent=2, ensure_ascii=False)
    print(out)


def crop(x0, y0, x1, y1, name):
    im = Image.open(SRC).convert("RGB")
    im.crop((x0, y0, x1, y1)).save(os.path.join(ANA, name))
    print(os.path.join(ANA, name))


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "grid"
    if mode == "grid":
        grid()
    elif mode == "overlay":
        overlay()
    elif mode == "crop":
        crop(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), sys.argv[6])
    else:
        raise SystemExit("grid|overlay|crop x0 y0 x1 y1 name")


if __name__ == "__main__":
    main()
