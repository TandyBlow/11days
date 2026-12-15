# -*- coding: utf-8 -*-
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r55_work"
SRC = WORK / "src"
OUT = WORK / "out"
PREV = WORK / "previews"
CLOUD = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
SRC_CLOUD = CLOUD / "R55_喷泉与广场原画"

RES = ROOT / "Assets/Resources/R55"
SPR = RES / "Sprites"
FOUNTAIN = RES / "Fountain"
FXDIR = RES / "FountainFx"
PLAZA = RES / "Plaza"
TREES = RES / "TreeSprites"
ICONS = ROOT / "Assets/Resources/TownIcons"

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
PX_PER_CELL = 0.2 * (2 ** 0.5) * 500.0

SRC_FILES = {
    "fountain_ref": "01_珍珠喷泉_水效参考.png",
    "fountain_base": "02_珍珠喷泉_静水底图.png",
    "garden": "03_花坛与灌木_三列两行.png",
    "props": "04_长椅与路灯.png",
    "trees": "05_海岛树木双款.png",
    "plaza": "06_广场贝壳圆形铺装.png",
}
