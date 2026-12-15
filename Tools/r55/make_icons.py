# -*- coding: utf-8 -*-
"""R55 menu icons: crop sprites to 256 square transparent PNGs."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image
from config import ROOT, RES, SPR, TREES, ICONS, FOUNTAIN
from common import tight_bbox, resize_rgba, save_rgba

MAP = {
    "r55_tree_pine_2x2": TREES / "r55_tree_pine_2x2.png",
    "r55_tree_orange_2x2": TREES / "r55_tree_orange_2x2.png",
    "r55_tree_broadleaf_2x2": TREES / "r55_tree_broadleaf_2x2_0.png",
    "r55_tree_broadleaf_large_3x3": TREES / "r55_tree_broadleaf_large_3x3_0.png",
    "r55_flowerbed_hydrangea_2x2": SPR / "r55_flowerbed_hydrangea_2x2.png",
    "r55_flowerbed_tulip_2x2": SPR / "r55_flowerbed_tulip_2x2.png",
    "r55_flowerbed_daisy_2x2": SPR / "r55_flowerbed_daisy_2x2.png",
    "r55_bush_a_1x1": SPR / "r55_bush_a_1x1.png",
    "r55_bush_b_1x1": SPR / "r55_bush_b_1x1.png",
    "r55_bush_c_1x1": SPR / "r55_bush_c_1x1.png",
    "r55_bench_2x1": SPR / "r55_bench_2x1.png",
    "r55_lamp_1x1": SPR / "r55_lamp_1x1.png",
}


def make_icon(src, dst, size=256):
    arr = np.asarray(Image.open(src).convert("RGBA"))
    x0, y0, x1, y1 = tight_bbox(arr, 16)
    pad = int(max(x1 - x0, y1 - y0) * 0.05)
    x0, y0 = max(0, x0 - pad), max(0, y0 - pad)
    x1, y1 = min(arr.shape[1], x1 + pad), min(arr.shape[0], y1 + pad)
    crop = arr[y0:y1, x0:x1]
    s = (size - 8) / float(max(crop.shape[0], crop.shape[1]))
    nw, nh = max(1, round(crop.shape[1] * s)), max(1, round(crop.shape[0] * s))
    rs = resize_rgba(crop, (nw, nh)).round().astype(np.uint8)
    out = np.zeros((size, size, 4), np.uint8)
    ox, oy = (size - nw) // 2, (size - nh) // 2
    out[oy:oy + nh, ox:ox + nw] = rs
    save_rgba(dst, out)


def main():
    ICONS.mkdir(parents=True, exist_ok=True)
    for name, src in MAP.items():
        make_icon(src, ICONS / f"{name}.png")
    fdst = RES / "TownIcons"
    make_icon(FOUNTAIN / "r55_fountain_base.png", fdst / "Decoration_02.png")
    print("icons", len(MAP) + 1)


if __name__ == "__main__":
    main()
