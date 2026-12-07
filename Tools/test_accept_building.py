# -*- coding: utf-8 -*-
"""accept_building 的负例测试：合成正确的等距盒体与四种缺陷，断言判定结果。

用法：python Tools/test_accept_building.py   （全部符合预期时退出码 0）
"""
from __future__ import annotations

import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import accept_building  # noqa: E402

OUT = os.path.join(accept_building.ROOT, "ArtSource", "R38Calib", "negtest")

W, H = 640, 600
BW = 566.0  # 4x4 底座屏宽
FRONT = (320.0, 599.0)
LEFT = (FRONT[0] - BW / 2, FRONT[1] - BW / 4)
RIGHT = (FRONT[0] + BW / 2, FRONT[1] - BW / 4)
BACK = (FRONT[0], FRONT[1] - BW / 2)
TOP_Z = 150.0


def box(slope_deg=26.565, vert_tilt_deg=0.0, crop=False, flat=False):
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    s = math.tan(math.radians(slope_deg)) if not flat else 0.0

    def ground(sign):
        # sign=-1 左边, +1 右边
        return (FRONT[0] + sign * BW / 2, FRONT[1] - abs(BW / 2) * s)

    gl = ground(-1)
    gr = ground(1)
    gb = (FRONT[0], FRONT[1] - BW * s)

    def lift(p):
        return (p[0], p[1] - TOP_Z)

    tl, tr, tb, tf = lift(gl), lift(gr), lift(gb), lift(FRONT)
    if vert_tilt_deg:
        k = math.tan(math.radians(vert_tilt_deg))
        gl, gr, gb, tl, tr, tb, tf = [((p[0] + (p[1] - FRONT[1]) * k), p[1]) for p in (gl, gr, gb, tl, tr, tb, tf)]
    d.polygon([tl, tb, tr, tf], fill=(160, 130, 100, 255), outline=(30, 20, 15, 255))
    d.polygon([gl, FRONT, tf, tl], fill=(120, 96, 76, 255), outline=(30, 20, 15, 255))
    d.polygon([FRONT, gr, tr, tf], fill=(78, 60, 48, 255), outline=(30, 20, 15, 255))
    if crop:
        # 偏心的底缘宽檐 = 锚点不正或底部被裁的典型形态
        d.rectangle([200, 585, 330, 599], fill=(94, 72, 58, 255), outline=(30, 20, 15, 255))
    return im


def black_fill():
    # 整合阶段把封闭透空填成不透明黑块：几何可以全对，但像素判罚
    im = box()
    d = ImageDraw.Draw(im)
    d.rectangle([260, 300, 380, 420], fill=(0, 0, 0, 255))
    return im


def side_bleed():
    im = box()
    d = ImageDraw.Draw(im)
    d.rectangle([0, 500, 20, 560], fill=(94, 72, 58, 255))
    return im


def main() -> None:
    os.makedirs(OUT, exist_ok=True)
    cases = [
        ("iso_box_correct", box(), True),
        ("iso_box_slope30", box(slope_deg=30.0), False),
        ("iso_box_vtilt3", box(vert_tilt_deg=3.0), False),
        ("iso_box_cropped", box(crop=True), False),
        ("iso_box_sidebleed", side_bleed(), False),
        ("iso_box_flatbase", box(flat=True), False),
        ("iso_box_blackfill", black_fill(), False),
    ]
    bad = 0
    for name, im, expect in cases:
        p = os.path.join(OUT, name + ".png")
        im.save(p)
        r = accept_building.accept(p, 4, 4)
        ok = r["pass"] == expect
        if not ok:
            bad += 1
        print("%-18s expect %-5s got %-5s %s  [crop %s line %s ground %s width %s]" % (
            name, expect, r["pass"], "ok" if ok else "MISMATCH",
            r["crop"]["crop_ok"], r["lines"]["line_ok"],
            r["grounding_ok"], r["width_state"]))
    print("%d/%d as expected" % (len(cases) - bad, len(cases)))
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
