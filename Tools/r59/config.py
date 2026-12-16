# -*- coding: utf-8 -*-
"""R59 住宅扩充：路径、16 款资产配置、占地、网格与精灵常量。"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLOUD = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
ART_DIR = CLOUD / "R59_住宅原画"
GRID_JSON = ART_DIR / "R59_grid.json"
REVIEW_DIR = CLOUD / "R59_住宅评审"
SIM = ROOT / "_simshots/r59"
SRC = SIM / "src"
WORK = SIM / "_work"
OUT = WORK / "out"
PREV = SIM / "preview"
SHOTS = SIM / "shots"
LAYOUTS = SIM / "layouts"
EVAL = SIM / "eval"
for _d in (WORK, OUT, PREV, SHOTS, LAYOUTS, EVAL):
    _d.mkdir(parents=True, exist_ok=True)

RES = ROOT / "Assets/Resources/R59"
SPR = RES / "Sprites"
ICONS = ROOT / "Assets/Resources/TownIcons"
ZONING = ROOT / "Assets/Resources/R58/r58_zoning.json"

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
PAD = 160
GRID_ANGLE = 26.565051177
HALF_SLOPE = 0.5
HALF_CELL_PX = 70.710678
PX_PER_CELL = HALF_CELL_PX * 2.0

GRID_W, GRID_H = 100, 130
CELL = 0.2
GRID_ORIGIN = (-4.10, -12.422)
SQRT2 = 2.0 ** 0.5
GEN = SIM / "layouts_gen"
GEN.mkdir(parents=True, exist_ok=True)


def cell_corner_world(gx, gy):
    lx = GRID_ORIGIN[0] + CELL * gx
    ly = GRID_ORIGIN[1] + CELL * gy
    return (lx - ly) / SQRT2, (lx + ly) / SQRT2 * 0.5


def world_to_grid(wx, wy):
    lx = (wx + 2.0 * wy) / SQRT2
    ly = (2.0 * wy - wx) / SQRT2
    return (lx - GRID_ORIGIN[0]) / CELL, (ly - GRID_ORIGIN[1]) / CELL


# 候选占地来自 R59_goal；09/10 按原画地面边长比例修订（见 reason）
ASSETS = {
    "01": {"tag": "r59_fisher_cottage", "src": "01_渔夫小屋.png", "short": "渔夫小屋",
           "display": "渔夫小屋 3×3", "kind": "house", "candidate": (3, 3), "cells": (3, 3),
           "entrance": "right", "doors": [{"name": "正门", "x": 0.74, "y": 0.18}],
           "reason": "候选 3×3；原画地面左右 585/589px（0.99 正方形），3×3 与 R60 3×3 小铺门高一致"},
    "02": {"tag": "r59_white_stone_cottage", "src": "02_白石小屋.png", "short": "白石小屋",
           "display": "白石小屋 3×3", "kind": "house", "candidate": (3, 3), "cells": (3, 3),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.28, "y": 0.2}],
           "reason": "候选 3×3；原画地面左右 546/544px（1.00 正方形），3×3 小屋"},
    "03": {"tag": "r59_flower_vine_cabin", "src": "03_花藤木屋.png", "short": "花藤木屋",
           "display": "花藤木屋 4×4", "kind": "house", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "right", "doors": [{"name": "门廊正门", "x": 0.7, "y": 0.27}],
           "reason": "候选 4×4；原画地面左右 568/586px（0.97 正方形），带门廊与台阶"},
    "04": {"tag": "r59_shell_cottage", "src": "04_贝壳小屋.png", "short": "贝壳小屋",
           "display": "贝壳小屋 4×4", "kind": "house", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.24, "y": 0.22}],
           "reason": "候选 4×4；原画地面左右 595/590px（1.01 正方形），门高按 4×4 与 R60 4×4 商铺一致"},
    "05": {"tag": "r59_lemon_courtyard", "src": "05_柠檬庭院.png", "short": "柠檬庭院",
           "display": "柠檬庭院 6×6", "kind": "house", "candidate": (6, 6), "cells": (6, 6),
           "entrance": "right", "doors": [{"name": "正门", "x": 0.58, "y": 0.26}],
           "reason": "候选 6×6；原画地面左右 588/584px（1.01 正方形），庭院桌椅与柠檬树计入占地"},
    "06": {"tag": "r59_sunflower_farmhouse", "src": "06_向日葵农舍.png", "short": "向日葵农舍",
           "display": "向日葵农舍 6×6", "kind": "house", "candidate": (6, 6), "cells": (6, 6),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.3, "y": 0.18}],
           "reason": "候选 6×6；原画地面左右 551/563px（0.98 正方形），围栏菜园计入占地"},
    "07": {"tag": "r59_hydrangea_house", "src": "07_绣球花宅.png", "short": "绣球花宅",
           "display": "绣球花宅 5×5", "kind": "house", "candidate": (5, 5), "cells": (5, 5),
           "entrance": "right", "doors": [{"name": "正门", "x": 0.56, "y": 0.24}],
           "reason": "候选 5×5；原画地面左右 568/570px（1.00 正方形），花坛与台阶计入占地"},
    "08": {"tag": "r59_grape_courtyard", "src": "08_葡萄藤小院.png", "short": "葡萄藤小院",
           "display": "葡萄藤小院 6×6", "kind": "house", "candidate": (6, 6), "cells": (6, 6),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.56, "y": 0.21}],
           "reason": "候选 6×6；原画地面左右 575/573px（1.00 正方形），葡萄架与庭院桌椅计入占地"},
    "09": {"tag": "r59_duplex_house", "src": "09_双拼住宅.png", "short": "双拼住宅",
           "display": "双拼住宅 6×6", "kind": "house", "candidate": (6, 4), "cells": (6, 6),
           "entrance": "right", "doors": [{"name": "左户门", "x": 0.52, "y": 0.2}, {"name": "右户门", "x": 0.76, "y": 0.12}],
           "reason": "候选 6×4；原画地面左右 522/538px（0.97 正方形），按 R60 方形地面保留长边规则改为 6×6；双户两扇门均保留"},
    "10": {"tag": "r59_color_terrace", "src": "10_彩色联排屋.png", "short": "彩色联排屋",
           "display": "彩色联排屋 6×4", "kind": "house", "candidate": (8, 4), "cells": (6, 4),
           "entrance": "right", "doors": [{"name": "左户门", "x": 0.52, "y": 0.15}, {"name": "中户门", "x": 0.74, "y": 0.11}, {"name": "右户门", "x": 0.9, "y": 0.08}],
           "reason": "候选 8×4；原画地面左右 436/666px（1.53≈6:4），三户各 2 格宽×4 深；改 6×4 与门高/边长比例一致"},
    "11": {"tag": "r59_sea_breeze_apartment", "src": "11_海风公寓.png", "short": "海风公寓",
           "display": "海风公寓 5×5", "kind": "house", "candidate": (5, 5), "cells": (5, 5),
           "entrance": "right", "doors": [{"name": "正门", "x": 0.56, "y": 0.13}],
           "reason": "候选 5×5；原画地面左右 522/527px（0.99 正方形），三层公寓与阳台计入立面"},
    "12": {"tag": "r59_corner_apartment", "src": "12_转角公寓.png", "short": "转角公寓",
           "display": "转角公寓 5×5", "kind": "house", "candidate": (5, 5), "cells": (5, 5),
           "entrance": "left", "doors": [{"name": "转角正门", "x": 0.32, "y": 0.14}],
           "reason": "候选 5×5；原画地面左右 506/509px（1.00 正方形），保留弧形转角与花台"},
    "13": {"tag": "r59_wisteria_villa", "src": "13_紫藤别墅.png", "short": "紫藤别墅",
           "display": "紫藤别墅 7×7", "kind": "house", "candidate": (7, 7), "cells": (7, 7),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.55, "y": 0.12}],
           "reason": "候选 7×7；原画地面左右 576/567px（1.02 正方形），紫藤廊架与花园计入占地"},
    "14": {"tag": "r59_seaview_mansion", "src": "14_海景洋房.png", "short": "海景洋房",
           "display": "海景洋房 8×8", "kind": "house", "candidate": (8, 8), "cells": (8, 8),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.54, "y": 0.1}],
           "reason": "候选 8×8；原画地面左右 552/567px（0.97 正方形），双阳台洋房"},
    "15": {"tag": "r59_rose_manor", "src": "15_玫瑰庄园.png", "short": "玫瑰庄园",
           "display": "玫瑰庄园 8×8", "kind": "house", "candidate": (8, 8), "cells": (8, 8),
           "entrance": "left", "doors": [{"name": "正门", "x": 0.3, "y": 0.1}],
           "reason": "候选 8×8；原画地面左右 576/575px（1.00 正方形），保留双立面与小喷泉"},
    "16": {"tag": "r59_knight_manor", "src": "16_骑士宅邸.png", "short": "骑士宅邸",
           "display": "骑士宅邸 8×8", "kind": "house", "candidate": (8, 8), "cells": (8, 8),
           "entrance": "right", "doors": [{"name": "正门", "x": 0.52, "y": 0.09}],
           "reason": "候选 8×8；原画地面左右 566/563px（1.01 正方形），骑士塔楼宅邸"},
}
HOUSES = [k for k, v in ASSETS.items() if v["kind"] == "house"]


def asset_list():
    return [ASSETS[k] for k in sorted(ASSETS)]


def size_of(name):
    for a in ASSETS.values():
        if a["tag"] == name:
            return a["cells"]
    return None
