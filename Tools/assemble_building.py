# -*- coding: utf-8 -*-
"""整栋拼合：逐平面校正 + 残余部件平移（保持原画），用于高脚屋等复杂结构。

原理：局部校正保持边长（比例 1:1），未被平面覆盖的部件（桩/梯/栏杆/吊灯）
只需按"前角对应"平移即可与校正后的墙面/屋顶对齐。
用法：python Tools/assemble_building.py <sprite> <spec.json> <out.png> <front_src_x> <front_src_y> <front_dst_x> <front_dst_y>
"""
from __future__ import annotations

import json
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, ".")
from Tools.plane_warp import inv, solve  # noqa: E402


def main():
    sprite, spec_path, out_path = sys.argv[1:4]
    fx_s, fy_s, fx_d, fy_d = map(float, sys.argv[4:8])
    im = Image.open(sprite).convert("RGBA")
    planes = json.load(open(spec_path, encoding="utf-8"))
    W = int(max(max(q[0] for q in p["dst"]) for p in planes)) + 8
    H = int(max(max(q[1] for q in p["dst"]) for p in planes)) + 8
    assembled = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cover = Image.new("L", (W, H), 0)

    # 残余部件：源图去掉平面源区域（外扩 6px）
    src_mask = Image.new("L", im.size, 255)
    sd = ImageDraw.Draw(src_mask)
    for p in planes:
        if p.get("residual_exclude", True):
            sd.polygon([tuple(q) for q in p["src"]], fill=0)
    src_mask = src_mask.filter(ImageFilter_Max(13))
    residual = im.copy()
    residual.putalpha(Image.composite(im.getchannel("A"), Image.new("L", im.size, 0), src_mask))

    ox, oy = int(round(fx_d - fx_s)), int(round(fy_d - fy_s))
    canvas = Image.new("RGBA", (W + abs(ox) + 40, H + abs(oy) + 200), (0, 0, 0, 0))
    shift_x = max(0, -ox) + 20
    shift_y = max(0, -oy) + 20
    canvas.alpha_composite(residual, (shift_x + ox, shift_y + oy))
    for p in planes:
        coef = inv(solve(p["src"], p["dst"]))
        warped = im.transform((W, H), Image.PERSPECTIVE, coef, Image.BICUBIC)
        mask = Image.new("L", (W, H), 0)
        ImageDraw.Draw(mask).polygon([tuple(q) for q in p["dst"]], fill=255)
        mask = mask.filter(ImageFilter_Max(5))
        warped.putalpha(Image.composite(warped.getchannel("A"), Image.new("L", (W, H), 0), mask))
        canvas.alpha_composite(warped, (shift_x, shift_y))
    canvas.save(out_path)
    print("assembled", out_path, canvas.size)


def ImageFilter_Max(size):
    from PIL import ImageFilter
    return ImageFilter.MaxFilter(size)


if __name__ == "__main__":
    main()
