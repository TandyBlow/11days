# -*- coding: utf-8 -*-
"""R57 streetscape paths and shared constants."""
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r57_work"
SRC_WORK = WORK / "src"
OUT = WORK / "out"
PREV = WORK / "previews"
CLOUD = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
SRC_CLOUD = CLOUD / "R57_道路与街景原画"
RES = ROOT / "Assets/Resources/R57"
ROAD_DIR = RES / "Road"
MASK_DIR = RES / "RoadMasks"
OV_DIR = RES / "Overlays"
OV_MASK_DIR = RES / "OverlayMasks"
DECOR_DIR = RES / "RoadDecor"
TEX_DIR = RES / "Textures"
SPR = RES / "Sprites"
ICONS = ROOT / "Assets/Resources/TownIcons"

SRC = {
    "concept": "00_商业街改造效果图.png",
    "road": "01_象牙白路面.png",
    "sidewalk": "02_人行道大板.png",
    "curb": "03_路沿石.png",
    "stones": "04_路端踏石.png",
    "hedge": "05_矮篱绣球.png",
    "planter": "06_石雕花箱.png",
    "flowers": "07_草边野花.png",
}

# road tile canvas (matches R54: PPU 200, 0.2 root scale, 1 px = 0.001 world)
W0, H0 = 566, 283
PAD = 72
W, H = W0 + 2 * PAD, H0 + 2 * PAD
CX, CY = PAD + W0 * 0.5, PAD + H0
PX_CELL = 141.421356
HY_CELL = 70.710678
VARIANTS = 3

# surface world tiling (grid cells per texture repeat)
ROAD_TILE_U, ROAD_TILE_V = 8.0, 8.0
SIDE_TILE_U, SIDE_TILE_V = 6.0, 6.0

# geometry (grid cells)
EDGE_INSET = 0.10
EDGE_WOBBLE = 0.014
CURB_W = 0.16
ROUND_K = 0.34
CHAMFER_CUT = 0.46
GRASS_BAND = 0.30
FRONT_H = 13.0
W_OUT = 0.16
SIDE_W = 0.95
