# -*- coding: utf-8 -*-
"""R60 商铺与露天集市：路径、16 款资产配置、网格与精灵常量。"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MAIN_ROOT = Path(r"D:\others\TapTapGameJam\11days_2")
CLOUD = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
ART_DIR = CLOUD / "R60_商铺与摊位原画"
REVIEW_DIR = CLOUD / "R60_商铺与摊位评审"
SIM = ROOT / "_simshots/r60"
SRC = SIM / "src"
WORK = SIM / "_work"
OUT = WORK / "out"
PREV = SIM / "preview"
SHOTS = SIM / "shots"
LAYOUTS = SIM / "layouts"
EVAL = SIM / "eval"
for _d in (WORK, OUT, PREV, SHOTS, LAYOUTS, EVAL):
    _d.mkdir(parents=True, exist_ok=True)

RES = ROOT / "Assets/Resources/R60"
SPR = RES / "Sprites"
ICONS = ROOT / "Assets/Resources/TownIcons"
ZONING = ROOT / "Assets/Resources/R58/r58_zoning.json"

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
PAD = 160
GRID_ANGLE = 26.565051177
HALF_SLOPE = 0.5
HALF_CELL_PX = 70.710678  # 0.2 * sqrt(2) / 2 world / 0.002 world-per-px
PX_PER_CELL = HALF_CELL_PX * 2.0

# 网格（与 R58 config 一致，R60_goal 要求实机重新量测）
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

# 采用占地：候选见 candidate；矩形候选因原画地面为正方形而修订为正方形（保留长边）
ASSETS = {
    "01": {"tag": "r60_seafood_restaurant", "src": "01_海鲜餐厅.png", "short": "海鲜餐厅",
           "display": "海鲜餐厅 6×6", "kind": "shop", "candidate": (6, 5), "cells": (6, 6),
           "entrance": "right", "reason": "候选 6×5；原画露台地面左右外伸 615/615px（1.001），正方形；保留长边 6 → 6×6，不拉长主体/露台"},
    "02": {"tag": "r60_ice_cream", "src": "02_冰淇淋店.png", "short": "冰淇淋店",
           "display": "冰淇淋店 3×3", "kind": "shop", "candidate": (3, 3), "cells": (3, 3),
           "entrance": "left", "reason": "候选 3×3；小冰淇淋亭，门高与 3×3 小铺一致"},
    "03": {"tag": "r60_wine_bar", "src": "03_葡萄酒馆.png", "short": "葡萄酒馆",
           "display": "葡萄酒馆 5×5", "kind": "shop", "candidate": (5, 5), "cells": (5, 5),
           "entrance": "right", "reason": "候选 5×5；带酒桶与拱门的中大型酒馆"},
    "04": {"tag": "r60_dessert_house", "src": "04_甜品屋.png", "short": "甜品屋",
           "display": "甜品屋 4×4", "kind": "shop", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "right", "reason": "候选 4×4；标准沿街甜品屋，与 R56 4×4 商铺门高一致"},
    "05": {"tag": "r60_tailor", "src": "05_裁缝铺.png", "short": "裁缝铺",
           "display": "裁缝铺 4×4", "kind": "shop", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "right", "reason": "候选 4×4；单间临街铺面"},
    "06": {"tag": "r60_barber", "src": "06_理发店.png", "short": "理发店",
           "display": "理发店 3×3", "kind": "shop", "candidate": (3, 3), "cells": (3, 3),
           "entrance": "right", "reason": "候选 3×3；小理发亭，门高与 3×3 小铺一致"},
    "07": {"tag": "r60_herbalist", "src": "07_药草店.png", "short": "药草店",
           "display": "药草店 5×5", "kind": "shop", "candidate": (5, 4), "cells": (5, 5),
           "entrance": "right", "reason": "候选 5×4；原画地面左右 555/560px（0.992），正方形；保留长边 5 → 5×5"},
    "08": {"tag": "r60_clock_shop", "src": "08_钟表店.png", "short": "钟表店",
           "display": "钟表店 4×4", "kind": "shop", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "right", "reason": "候选 4×4；标准铺面，大钟与齿轮窗在刚性区"},
    "09": {"tag": "r60_pottery", "src": "09_陶器工坊.png", "short": "陶器工坊",
           "display": "陶器工坊 5×5", "kind": "shop", "candidate": (5, 5), "cells": (5, 5),
           "entrance": "right", "reason": "候选 5×5；圆窑+工坊，需 5×5 容纳侧院"},
    "10": {"tag": "r60_carpenter", "src": "10_木匠工坊.png", "short": "木匠工坊",
           "display": "木匠工坊 6×6", "kind": "shop", "candidate": (5, 6), "cells": (6, 6),
           "entrance": "right", "reason": "候选 5×6；原画地面 549/538px（1.020），正方形；保留长边 6 → 6×6"},
    "11": {"tag": "r60_instrument_shop", "src": "11_乐器店.png", "short": "乐器店",
           "display": "乐器店 4×4", "kind": "shop", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "right", "reason": "候选 4×4；标准沿街铺面"},
    "12": {"tag": "r60_shell_souvenir", "src": "12_贝壳纪念品店.png", "short": "贝壳纪念品店",
           "display": "贝壳纪念品店 4×4", "kind": "shop", "candidate": (4, 4), "cells": (4, 4),
           "entrance": "left", "reason": "候选 4×4；标准沿街铺面，入口在左面"},
    "13": {"tag": "r60_lemonade_cart", "src": "13_柠檬汽水车.png", "short": "柠檬汽水车",
           "display": "柠檬汽水车 2×2", "kind": "stall", "candidate": (2, 2), "cells": (2, 2),
           "entrance": "right", "reason": "候选 2×2；推车主体约 1.5 格宽，2×2 留出轮腿与外沿余量"},
    "14": {"tag": "r60_flower_cart", "src": "14_鲜花推车.png", "short": "鲜花推车",
           "display": "鲜花推车 2×2", "kind": "stall", "candidate": (2, 2), "cells": (2, 2),
           "entrance": "left", "reason": "候选 2×2；花车+地面花桶均在 2×2 内"},
    "15": {"tag": "r60_fish_stall", "src": "15_烤鱼摊.png", "short": "烤鱼摊",
           "display": "烤鱼摊 2×2", "kind": "stall", "candidate": (2, 2), "cells": (2, 2),
           "entrance": "right", "reason": "候选 2×2；摊棚与烤炉低于沿街商铺"},
    "16": {"tag": "r60_vegetable_stall", "src": "16_蔬菜摊.png", "short": "蔬菜摊",
           "display": "蔬菜摊 2×2", "kind": "stall", "candidate": (2, 2), "cells": (2, 2),
           "entrance": "right", "reason": "候选 2×2；两排菜筐与摊棚在 2×2 内"},
}
STALLS = [k for k, v in ASSETS.items() if v["kind"] == "stall"]
SHOPS = [k for k, v in ASSETS.items() if v["kind"] == "shop"]


def asset_list():
    return [ASSETS[k] for k in sorted(ASSETS)]


def size_of(name):
    for a in ASSETS.values():
        if a["tag"] == name:
            return a["cells"]
    return None
