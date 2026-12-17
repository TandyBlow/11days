# -*- coding: utf-8 -*-
"""R61 装饰扩充：路径、32 款配置、网格与精灵常量。"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLOUD = Path("G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
ART_DIR = CLOUD / "R61_装饰原画"
SIM = ROOT / "_simshots/r61"
WORK = SIM / "_work"
OUT = WORK / "out"
PREV = SIM / "preview"
SRC_CLEAN = WORK / "clean"
for _d in (WORK, OUT, PREV, SRC_CLEAN):
    _d.mkdir(parents=True, exist_ok=True)

RES = ROOT / "Assets/Resources/R61"
SPR = RES / "Sprites"
ICONS = ROOT / "Assets/Resources/TownIcons"

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
GRID_ANGLE = 26.565051177
HALF_SLOPE = 0.5
HALF_CELL_PX = 70.710678  # 0.2*sqrt(2)/2 world / 0.002 world-per-px
PX_PER_CELL = HALF_CELL_PX * 2.0

GROUPS = {"garden": "花园", "street": "街道", "life": "生活", "courtyard": "庭院"}

# mode: w=按宽定标(pixels)，h=按高定标；edge: 是否做地面直边校正与拟合
# kind: normal / fence / wall / lamp / anim
ASSETS = {
    "01": {"tag": "r61_rose_arch", "short": "玫瑰拱门", "cells": (2, 1), "group": "garden", "mode": "h", "target": 320, "edge": True, "kind": "normal"},
    "02": {"tag": "r61_wisteria_trellis", "short": "紫藤花架", "cells": (3, 2), "group": "garden", "mode": "w", "target": 347, "edge": True, "kind": "normal"},
    "03": {"tag": "r61_hydrangea_bush", "short": "绣球花丛", "cells": (1, 1), "group": "garden", "mode": "w", "target": 230, "edge": False, "kind": "normal"},
    "04": {"tag": "r61_sunflower_bed", "short": "向日葵花圃", "cells": (2, 1), "group": "garden", "mode": "w", "target": 208, "edge": True, "edge_side": "R", "kind": "normal"},
    "05": {"tag": "r61_lavender_field", "short": "薰衣草花田", "cells": (2, 2), "group": "garden", "mode": "w", "target": 283, "edge": True, "kind": "normal"},
    "06": {"tag": "r61_pot_plants", "short": "陶盆植物组", "cells": (1, 1), "group": "garden", "mode": "w", "target": 200, "edge": False, "kind": "normal"},
    "07": {"tag": "r61_fence_white", "short": "攀藤白栅栏", "cells": (1, 1), "group": "garden", "mode": "tile", "target": 0, "edge": True, "kind": "fence"},
    "08": {"tag": "r61_lemon_pot", "short": "柠檬盆栽", "cells": (1, 1), "group": "garden", "mode": "h", "target": 230, "edge": False, "kind": "normal"},
    "09": {"tag": "r61_red_mailbox", "short": "红色邮筒", "cells": (1, 1), "group": "street", "mode": "h", "target": 180, "edge": False, "kind": "normal"},
    "10": {"tag": "r61_wood_signpost", "short": "木制路牌", "cells": (1, 1), "group": "street", "mode": "h", "target": 235, "edge": False, "kind": "normal"},
    "11": {"tag": "r61_notice_board", "short": "小镇公告栏", "cells": (2, 1), "group": "street", "mode": "w", "target": 205, "edge": True, "kind": "normal"},
    "12": {"tag": "r61_drinking_fountain", "short": "公共饮水台", "cells": (1, 1), "group": "street", "mode": "h", "target": 215, "edge": False, "kind": "normal"},
    "13": {"tag": "r61_bike_rack", "short": "自行车停放架", "cells": (2, 1), "group": "street", "mode": "w", "target": 205, "edge": True, "kind": "normal"},
    "14": {"tag": "r61_street_lamp", "short": "双头街灯", "cells": (1, 1), "group": "street", "mode": "h", "target": 480, "edge": False, "kind": "lamp"},
    "15": {"tag": "r61_news_kiosk", "short": "街角报刊亭", "cells": (2, 2), "group": "street", "mode": "h", "target": 340, "edge": True, "kind": "normal"},
    "16": {"tag": "r61_stone_wall", "short": "石砌矮墙", "cells": (1, 1), "group": "street", "mode": "tile", "target": 0, "edge": True, "kind": "wall"},
    "17": {"tag": "r61_cafe_table", "short": "户外咖啡桌", "cells": (2, 2), "group": "life", "mode": "w", "target": 255, "edge": True, "kind": "normal"},
    "18": {"tag": "r61_clothesline", "short": "晾衣绳", "cells": (2, 1), "group": "life", "mode": "w", "target": 215, "edge": True, "kind": "anim"},
    "19": {"tag": "r61_picnic_mat", "short": "野餐垫", "cells": (2, 2), "group": "life", "mode": "w", "target": 283, "edge": True, "kind": "normal"},
    "20": {"tag": "r61_wooden_swing", "short": "木制秋千", "cells": (2, 2), "group": "life", "mode": "w", "target": 300, "edge": True, "kind": "anim"},
    "21": {"tag": "r61_kids_slide", "short": "儿童滑梯", "cells": (3, 2), "group": "life", "mode": "w", "target": 320, "edge": True, "kind": "normal"},
    "22": {"tag": "r61_seesaw", "short": "跷跷板", "cells": (2, 1), "group": "life", "mode": "w", "target": 205, "edge": True, "kind": "normal"},
    "23": {"tag": "r61_outdoor_easel", "short": "露天画架", "cells": (1, 1), "group": "life", "mode": "h", "target": 235, "edge": False, "kind": "normal"},
    "24": {"tag": "r61_garden_rocker", "short": "花园摇椅", "cells": (1, 1), "group": "life", "mode": "h", "target": 205, "edge": False, "kind": "normal"},
    "25": {"tag": "r61_octagon_gazebo", "short": "八角凉亭", "cells": (3, 3), "group": "courtyard", "mode": "w", "target": 400, "edge": True, "kind": "normal"},
    "26": {"tag": "r61_waterlily_pond", "short": "睡莲池塘", "cells": (3, 3), "group": "courtyard", "mode": "w", "target": 415, "edge": True, "kind": "normal"},
    "27": {"tag": "r61_stone_well", "short": "石砌水井", "cells": (2, 2), "group": "courtyard", "mode": "h", "target": 300, "edge": False, "kind": "normal"},
    "28": {"tag": "r61_angel_statue", "short": "天使雕像", "cells": (2, 2), "group": "courtyard", "mode": "h", "target": 380, "edge": False, "kind": "normal"},
    "29": {"tag": "r61_sundial", "short": "日晷", "cells": (1, 1), "group": "courtyard", "mode": "h", "target": 155, "edge": False, "kind": "normal"},
    "30": {"tag": "r61_windmill", "short": "小型风车", "cells": (2, 2), "group": "courtyard", "mode": "h", "target": 420, "edge": True, "kind": "anim"},
    "31": {"tag": "r61_birdbath", "short": "花园鸟浴池", "cells": (1, 1), "group": "courtyard", "mode": "h", "target": 185, "edge": False, "kind": "normal"},
    "32": {"tag": "r61_koi_pool", "short": "锦鲤庭院水景", "cells": (3, 2), "group": "courtyard", "mode": "w", "target": 340, "edge": True, "kind": "anim"},
}

# 可 R 换轴（长方形，交换宽深并切 o1）的条目
for _k, _a in ASSETS.items():
    _a["swap"] = _a["cells"][0] != _a["cells"][1]


def src_path(key):
    a = ASSETS[key]
    for p in sorted(ART_DIR.glob(f"{key}_*.png")):
        return p
    raise FileNotFoundError(key)
