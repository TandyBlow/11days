# -*- coding: utf-8 -*-
"""R57 validation layouts: 16 adjacency-mask gallery + large continuous road field, and layout metrics."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r54"))
from gen_smoke import ROOT, item, write_layout, validate, SIZES

OUT = ROOT / "_simshots/r57/layouts"
OUT.mkdir(parents=True, exist_ok=True)


def road(x, y):
    return item("Road_01", x, y, 0)


def mask_gallery():
    items = []
    for mask in range(16):
        cx = 16 + (mask % 4) * 12
        cy = 28 + (mask // 4) * 12
        items.append(road(cx, cy))
        if mask & 1:
            items.append(road(cx + 2, cy))
        if mask & 2:
            items.append(road(cx, cy + 2))
        if mask & 4:
            items.append(road(cx - 2, cy))
        if mask & 8:
            items.append(road(cx, cy - 2))
    return items


def road_field():
    items = []
    for j in range(6):
        for i in range(10):
            items.append(road(20 + i * 2, 36 + j * 2))
    return items


def main():
    layouts = {"r57_mask_gallery": mask_gallery(), "r57_road_field": road_field()}
    for name, items in layouts.items():
        errs = validate(name, items)
        if errs:
            print("ERRORS", name, errs[:5])
        write_layout(OUT, name, items)
        print(name, len(items))


if __name__ == "__main__":
    main()
