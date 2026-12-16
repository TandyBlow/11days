# -*- coding: utf-8 -*-
"""R58 路径与共享常量（全部相对当前工作树）。"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MAIN_ROOT = Path(r"D:\others\TapTapGameJam\11days_2")
ART_DIR = Path(r"G:\我的云端硬盘\11days-review\TownWatercolor_20261215\R58_岛屿分区与树木")
REVIEW_DIR = ART_DIR.parent / "R58_岛屿与树木评审"
PLATE = ROOT / "Assets/Resources/IslandR52/island_r52_plate.png"
ZONING = ROOT / "Assets/Resources/R58/r58_zoning.json"
SIM = ROOT / "_simshots/r58"
INPUT = SIM / "input"
LAYOUTS = SIM / "layouts"
REVISED = SIM / "layouts_revised"
GEN = SIM / "layouts_gen"
PREVIEW = SIM / "preview"
SHOTS = SIM / "shots"
EVAL = SIM / "eval"
for _d in (LAYOUTS, REVISED, GEN, PREVIEW, SHOTS, EVAL):
    _d.mkdir(parents=True, exist_ok=True)

# 运行时岛屿底图：island_draw_1 在 (2.92, 0.69)，island_r52_plate 5476x4740，200 px/world
PLATE_CENTER = (2.92, 0.69)
PLATE_WORLD = (27.38, 23.70)
PLATE_PX = (5476, 4740)
SMALL_SCALE = 0.25  # 1369 x 1185, 50 px/world

# 网格：BuildManager gridWidth=100 gridHeight=130 cellSize=0.2 origin=(-4.10,-12.422,0)
GRID_W, GRID_H = 100, 130
CELL = 0.2
GRID_ORIGIN = (-4.10, -12.422)
SQRT2 = 2.0 ** 0.5

# 参考图 840x728 (R58_zones.json / R58.html) -> plate 像素仿射
REF_TO_PLATE = [
    [6.319806657763736, 0.058671831752540184, 77.1690001612695],
    [-0.05867183175254019, 6.319806657763735, 106.63409726391984],
]


def ref_to_world(rx, ry):
    a = REF_TO_PLATE
    px = a[0][0] * rx + a[0][1] * ry + a[0][2]
    py = a[1][0] * rx + a[1][1] * ry + a[1][2]
    return plate_to_world(px, py)


def plate_to_world(px, py):
    cx, cy = PLATE_CENTER
    ww, wh = PLATE_WORLD
    pw, ph = PLATE_PX
    return cx + ((px / pw) - 0.5) * ww, cy + (0.5 - (py / ph)) * wh


def world_to_plate(wx, wy):
    cx, cy = PLATE_CENTER
    ww, wh = PLATE_WORLD
    pw, ph = PLATE_PX
    return ((wx - cx) / ww + 0.5) * pw, (0.5 - (wy - cy) / wh) * ph


def world_to_small(wx, wy):
    px, py = world_to_plate(wx, wy)
    return px * SMALL_SCALE, py * SMALL_SCALE


def small_to_world(sx, sy):
    return plate_to_world(sx / SMALL_SCALE, sy / SMALL_SCALE)


def cell_corner_world(gx, gy):
    lx = GRID_ORIGIN[0] + CELL * gx
    ly = GRID_ORIGIN[1] + CELL * gy
    return (lx - ly) / SQRT2, (lx + ly) / SQRT2 * 0.5


def world_to_grid(wx, wy):
    lx = (wx + 2.0 * wy) / SQRT2
    ly = (2.0 * wy - wx) / SQRT2
    return (lx - GRID_ORIGIN[0]) / CELL, (ly - GRID_ORIGIN[1]) / CELL
