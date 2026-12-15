# -*- coding: utf-8 -*-
"""Measure wall-base / threshold / window / eave / ridge lines on the corrected (rigid) shop sprites.

Coordinates are packed sprite pixels (1200 canvas, anchor at 600,1150). Most endpoints come from
LSD segments in the source image mapped through the uniform pack transform; a few occluded
wall-base / ridge lines are marked 'manual' from the 50px inspection grid.
"""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from PIL import Image, ImageDraw, ImageFont
from config import SPR, PREV, SHOPS, GRID_ANGLE

# name, family (L = descends to the right / left-face family; R = ascends to right / right-face family), p0, p1, source
FEATURES = {
    "01": [
        ("ridge", "L", (552.0, 462.1), (722.3, 566.2), "lsd"),
        ("eave_left", "L", (372.2, 623.0), (558.9, 731.5), "lsd"),
        ("eave_right", "L", (757.6, 594.6), (919.8, 639.4), "lsd"),
        ("wall_base_left", "L", (270, 975), (385, 1028), "manual"),
        ("wall_base_right", "R", (770, 1035), (905, 965), "manual"),
        ("threshold", "L", (543.2, 951.6), (613.8, 992.0), "lsd"),
        ("window_frame", "R", (753.8, 810.3), (903.4, 740.3), "lsd"),
        ("window_sill", "R", (784.1, 930.8), (849.7, 897.4), "lsd"),
    ],
    "02": [
        ("ridge", "L", (510, 490), (790, 598), "manual"),
        ("eave_left", "L", (370.5, 637.7), (466.1, 674.8), "lsd"),
        ("eave_right", "L", (744.4, 614.5), (848.5, 655.9), "lsd"),
        ("wall_base_left", "L", (455, 965), (590, 1020), "manual"),
        ("wall_base_right", "R", (700, 1048), (870, 963), "manual"),
        ("threshold", "L", (363, 1002), (461, 1042), "manual"),
        ("window_frame", "R", (701.1, 809.4), (762.0, 779.5), "lsd"),
    ],
    "03": [
        ("ridge", "R", (582.7, 578.8), (726.6, 501.2), "lsd"),
        ("eave_left", "L", (332, 688), (617, 823), "manual"),
        ("eave_right", "R", (614, 840), (892, 710), "manual"),
        ("eave_beam_left", "L", (385.3, 717.8), (599.0, 788.2), "lsd"),
        ("wall_base_left", "L", (521.3, 939.8), (605.6, 971.7), "lsd"),
        ("wall_base_right", "R", (739.2, 1043.4), (851.1, 985.0), "lsd"),
        ("threshold", "L", (404.6, 1028.3), (460.6, 1062.6), "lsd"),
        ("window_frame", "R", (700.6, 969.4), (838.4, 905.6), "lsd"),
    ],
    "04": [
        ("ridge", "R", (616.2, 648.0), (676.1, 616.4), "lsd"),
        ("eave_left", "R", (329.9, 793.5), (400.0, 756.0), "lsd"),
        ("eave_right", "R", (649.9, 830.4), (870.4, 717.5), "lsd"),
        ("wall_base_left", "L", (390, 1028), (520, 1090), "manual"),
        ("wall_base_right", "R", (700, 1052), (870, 967), "manual"),
        ("threshold", "R", (665, 1018), (730, 985), "manual"),
        ("window_frame", "R", (708.2, 951.9), (764.4, 924.1), "lsd"),
    ],
    "05": [
        ("ridge", "R", (480, 600), (810, 450), "manual"),
        ("eave_left", "L", (345, 655), (595, 755), "manual"),
        ("eave_right", "R", (596.0, 755.0), (856.6, 617.4), "lsd"),
        ("wall_base_left", "L", (453.8, 1023.1), (534.4, 1064.0), "lsd"),
        ("wall_base_right", "R", (811.8, 1031.8), (877.4, 996.1), "lsd"),
        ("threshold", "R", (735, 1018), (795, 988), "manual"),
        ("window_frame", "R", (684.6, 724.4), (767.5, 681.9), "lsd"),
    ],
    "06": [
        ("ridge", "R", (541.9, 457.7), (716.9, 364.8), "lsd"),
        ("roof_rake_left", "R", (360.2, 607.9), (501.1, 489.7), "lsd"),
        ("eave_left", "L", (338.2, 768.2), (606.0, 863.1), "lsd"),
        ("eave_right", "R", (642.1, 673.3), (858.5, 557.1), "lsd"),
        ("wall_base_left", "L", (356, 997), (521, 1080), "manual"),
        ("wall_base_right", "R", (668.8, 1051.4), (742.9, 1014.7), "lsd"),
        ("threshold", "R", (668.8, 1051.4), (742.9, 1014.7), "lsd"),
        ("window_frame", "L", (666.1, 929.9), (739.6, 957.9), "lsd"),
    ],
}

LABELS = {
    "ridge": "屋脊", "roof_rake_left": "主屋顶左山墙", "eave_left": "左屋檐", "eave_right": "右屋檐",
    "eave_beam_left": "左檐梁", "wall_base_left": "左墙脚", "wall_base_right": "右墙脚",
    "threshold": "门槛", "window_frame": "窗框", "window_sill": "窗台",
}


def angle_of(family, p0, p1):
    dx = p1[0] - p0[0]
    dy = p1[1] - p0[1]
    mag = math.degrees(math.atan2(abs(dy), abs(dx)))
    return mag


def main():
    out = {}
    font = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", 16)
    for key, cfg in SHOPS.items():
        rows = []
        for name, fam, p0, p1, src in FEATURES[key]:
            mag = angle_of(fam, p0, p1)
            rows.append(dict(name=name, family=fam, p0=list(p0), p1=list(p1), source=src,
                             angle=round(mag, 3), deviation=round(mag - GRID_ANGLE, 3)))
        out[key] = rows
        im = Image.open(SPR / f"{cfg['tag']}_v0_o0.png").convert("RGBA")
        bg = Image.new("RGBA", im.size, (92, 124, 84, 255))
        comp = Image.alpha_composite(bg, im).convert("RGB")
        d = ImageDraw.Draw(comp)
        colors = {"ridge": (255, 60, 200), "roof_rake_left": (255, 140, 0), "eave_left": (0, 230, 100),
                  "eave_right": (0, 200, 255), "wall_base_left": (255, 220, 0), "wall_base_right": (255, 80, 40),
                  "threshold": (255, 255, 255), "window_frame": (120, 120, 255)}
        for i, r in enumerate(rows):
            col = colors.get(r["name"], (255, 255, 255))
            d.line([tuple(r["p0"]), tuple(r["p1"])], fill=col, width=3)
            d.text((r["p0"][0] + 4, r["p0"][1] - 18 - (i % 2) * 14), f"{r['name']} {r['angle']:.2f}", font=font, fill=col)
        bbox = im.getbbox()
        x0 = max(0, bbox[0] - 30); y0 = max(0, bbox[1] - 20); x1 = min(1200, bbox[2] + 30); y1 = min(1200, bbox[3] + 20)
        comp.crop((x0, y0, x1, y1)).resize(((x1 - x0) * 2, (y1 - y0) * 2), Image.Resampling.LANCZOS).save(
            PREV / f"{key}_features.jpg", quality=90)
    (PREV.parent / "out" / "features_meta.json").write_text(json.dumps(out, ensure_ascii=False, indent=2), encoding="utf-8")
    for k, rows in out.items():
        print(k, SHOPS[k]["short"], " ".join(f"{r['name']}={r['angle']:.2f}({r['deviation']:+.2f})" for r in rows))


if __name__ == "__main__":
    main()
