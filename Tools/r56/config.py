# -*- coding: utf-8 -*-
"""R56 commercial street: paths, per-shop authoring config and grid constants."""
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r56_work"
SRC = WORK / "src"
OUT = WORK / "out"
PREV = WORK / "previews"
CLOUD = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
SRC_CLOUD = CLOUD / "R56_商业街原画"
RES = ROOT / "Assets/Resources/R56"
SPR = RES / "Sprites"
ICONS = ROOT / "Assets/Resources/TownIcons"

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
GRID_ANGLE = 26.565051177
HALF_SLOPE = 0.5
PX_PER_CELL = 0.2 * (2 ** 0.5) * 500.0  # 141.421 px per square-footprint cell side
HALF_CELL_PX = PX_PER_CELL / 2.0       # 70.7107 px per grid cell along one base edge
PAD = 160

# offset: vertical distance from fitted outer slab edge up to rigid building boundary
# base_band: bottom strip pinned to the fitted edge; house_dy: rigid building shift (px)
SHOPS = {
    "01": {
        "src": "01_花店.png", "tag": "r56_flower_shop", "display": "花店", "short": "花店",
        "entrance": "right", "cells": (5, 5), "candidates": [(4, 4), (5, 5), (6, 6), (6, 5)],
        "offset": 175.0, "base_band": 28.0, "house_dy": 25.0,
    },
    "02": {
        "src": "02_咖啡馆.png", "tag": "r56_cafe", "display": "咖啡馆", "short": "咖啡馆",
        "entrance": "left", "cells": (4, 4), "candidates": [(4, 4), (5, 5), (5, 4)],
        "offset": 100.0, "base_band": 24.0, "house_dy": 10.0,
    },
    "03": {
        "src": "03_鱼店.png", "tag": "r56_fish_shop", "display": "鱼店", "short": "鱼店",
        "entrance": "left", "cells": (4, 4), "candidates": [(3, 3), (4, 4), (4, 3), (5, 4)],
        "offset": 200.0, "base_band": 30.0, "house_dy": 24.0,
    },
    "04": {
        "src": "04_水果店.png", "tag": "r56_fruit_shop", "display": "水果店", "short": "水果店",
        "entrance": "right", "cells": (4, 4), "candidates": [(4, 4), (5, 5), (5, 4)],
        "offset": 135.0, "base_band": 26.0, "house_dy": 1.0,
    },
    "05": {
        "src": "05_杂货铺.png", "tag": "r56_grocery", "display": "杂货铺", "short": "杂货铺",
        "entrance": "right", "cells": (4, 4), "candidates": [(4, 4), (5, 5), (5, 4)],
        "offset": 95.0, "base_band": 26.0, "house_dy": 15.0,
    },
    "06": {
        "src": "06_书店.png", "tag": "r56_bookstore", "display": "书店", "short": "书店",
        "entrance": "right", "cells": (4, 4), "candidates": [(4, 4), (5, 5), (5, 4)],
        "offset": 145.0, "base_band": 30.0, "house_dy": 17.0,
    },
}

VARIANTS = 3

# face-on hanging signs restored (un-mirrored interior) for orientation 1: (cx, cy, rx, ry) in packed sprite px
SIGN_FACES = {
    "01": (710.0, 880.0, 36.0, 28.0),
    "02": (359.0, 767.0, 26.0, 32.0),
}

# localized HSV edits per variant; variant 0 is the untouched source art
VARIANT_SPECS = {
    "01": [
        {"name": "蓝紫花系", "edits": [
            {"box": (250, 430, 960, 1160), "hue": 335, "tol": 38, "shift": -65, "sat_min": 0.18},
            {"box": (250, 760, 620, 1100), "hue": 50, "tol": 14, "shift": -30, "sat_min": 0.38, "sat_scale": 0.82},
        ]},
        {"name": "暖红花系", "edits": [
            {"box": (250, 430, 960, 1160), "hue": 335, "tol": 38, "shift": 28, "sat_min": 0.18},
            {"box": (250, 760, 620, 1100), "hue": 50, "tol": 14, "shift": -42, "sat_min": 0.38},
        ]},
    ],
    "02": [
        {"name": "青绿条纹", "edits": [
            {"box": (320, 640, 640, 860), "hue": 3, "tol": 16, "shift": 160, "sat_min": 0.32},
            {"box": (300, 800, 900, 1150), "hue": 3, "tol": 16, "shift": 160, "sat_min": 0.32},
        ]},
        {"name": "靛蓝条纹", "edits": [
            {"box": (320, 640, 640, 860), "hue": 3, "tol": 16, "shift": -140, "sat_min": 0.32},
            {"box": (300, 800, 900, 1150), "hue": 3, "tol": 16, "shift": -140, "sat_min": 0.32},
        ]},
    ],
    "03": [
        {"name": "翡翠暖帘", "edits": [
            {"box": (300, 820, 620, 1120), "hue": 205, "tol": 36, "shift": -55, "sat_min": 0.18},
            {"box": (680, 950, 900, 1120), "hue": 205, "tol": 36, "shift": -55, "sat_min": 0.18},
        ]},
        {"name": "茜色暖帘", "edits": [
            {"box": (300, 820, 620, 1120), "hue": 205, "tol": 36, "shift": 120, "sat_min": 0.18, "sat_scale": 0.85},
            {"box": (680, 950, 900, 1120), "hue": 205, "tol": 36, "shift": 120, "sat_min": 0.18, "sat_scale": 0.85},
        ]},
    ],
    "04": [
        {"name": "青绿条纹", "edits": [
            {"poly": [(330, 855), (378, 790), (585, 845), (590, 948), (330, 890)], "feather": 5,
             "hue": 34, "tol": 11, "shift": 78, "sat_min": 0.34, "sat_scale": 0.88,
             "exclude": [(493, 778, 26), (523, 770, 26), (493, 823, 26)]},
        ]},
        {"name": "莓红条纹", "edits": [
            {"poly": [(330, 855), (378, 790), (585, 845), (590, 948), (330, 890)], "feather": 5,
             "hue": 34, "tol": 11, "shift": -32, "sat_min": 0.34, "sat_scale": 0.88,
             "exclude": [(493, 778, 26), (523, 770, 26), (493, 823, 26)]},
        ]},
    ],
    "05": [
        {"name": "赤陶窗板", "edits": [
            {"box": (300, 450, 900, 1010), "hue": 168, "tol": 34, "shift": -148, "sat_min": 0.18, "sat_scale": 1.35, "val_scale": 0.9},
        ]},
        {"name": "橄榄窗板", "edits": [
            {"box": (300, 450, 900, 1010), "hue": 168, "tol": 34, "shift": -124, "sat_min": 0.18, "sat_scale": 1.4, "val_scale": 0.97},
        ]},
    ],
    "06": [
        {"name": "玫瑰紫藤", "edits": [
            {"box": (300, 320, 900, 1050), "hue": 285, "tol": 48, "shift": 52, "sat_min": 0.14, "sat_scale": 0.9},
        ]},
        {"name": "天蓝紫藤", "edits": [
            {"box": (300, 320, 900, 1050), "hue": 285, "tol": 48, "shift": -55, "sat_min": 0.14, "sat_scale": 0.9},
        ]},
    ],
}
