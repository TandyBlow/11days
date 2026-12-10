# -*- coding: utf-8 -*-
"""Build R4.1 r2 TripoSR inputs: polygon matte cutout + repaint mask.

Reads <name>_polygon.json next to the outputs, writes cutout PNGs,
repaint mask PNG, and a debug overlay into _work/.
"""
import json
import os

from PIL import Image, ImageChops, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
OUT = os.path.join(BASE, "r2_inputs")
WORK = os.path.join(OUT, "_work")
SCALE = 2


def filled(size, polys):
    w, h = size
    im = Image.new("L", (w * SCALE, h * SCALE), 0)
    d = ImageDraw.Draw(im)
    for p in polys:
        d.polygon([(x * SCALE, y * SCALE) for x, y in p], fill=255)
    return im.resize((w, h), Image.LANCZOS)


def bands(size, polylines, width):
    w, h = size
    im = Image.new("L", (w * SCALE, h * SCALE), 0)
    d = ImageDraw.Draw(im)
    for line in polylines:
        d.line([(x * SCALE, y * SCALE) for x, y in line], fill=255,
               width=int(width * SCALE), joint="curve")
    return im.resize((w, h), Image.LANCZOS)


def main():
    os.makedirs(WORK, exist_ok=True)
    for name in ("rockA", "rockB"):
        with open(os.path.join(OUT, name + "_polygon.json"), encoding="utf-8") as f:
            j = json.load(f)
        crop = Image.open(os.path.join(ROOT, j["crop"])).convert("RGB")
        w, h = crop.size
        assert [w, h] == j["canvas"], (name, crop.size)

        matte = filled((w, h), j["target_polygons"])
        cut = crop.copy()
        cut.putalpha(matte)
        cut.save(os.path.join(OUT, name + "_cutout.png"))
        wbg = Image.new("RGB", (w, h), (255, 255, 255))
        wbg.paste(crop, mask=matte)
        wbg.save(os.path.join(OUT, name + "_cutout_wbg.png"))

        mask = bands((w, h), j["repaint_contact_segments"], j["repaint_band_px"])
        if j["repaint_clump_polygons"]:
            mask = ImageChops.lighter(mask, filled((w, h), j["repaint_clump_polygons"]))
        mask = ImageChops.subtract(mask, matte)
        mask.convert("RGB").save(os.path.join(OUT, name + "_repaint_mask.png"))

        tint = Image.blend(crop, Image.new("RGB", (w, h), (0, 255, 0)), 0.45)
        ov = Image.composite(tint, crop, mask)
        d = ImageDraw.Draw(ov, "RGBA")
        for p in j["target_polygons"]:
            d.polygon([tuple(q) for q in p], outline=(255, 0, 0, 255), width=2)
        ov.save(os.path.join(WORK, name + "_overlay.png"))

        a = matte.point(lambda v: 1 if v > 127 else 0)
        m = mask.point(lambda v: 1 if v > 127 else 0)
        print("%s: canvas %dx%d matte %.1f%% mask %.1f%%" % (
            name, w, h, 100.0 * sum(a.getdata()) / (w * h), 100.0 * sum(m.getdata()) / (w * h)))


if __name__ == "__main__":
    main()
