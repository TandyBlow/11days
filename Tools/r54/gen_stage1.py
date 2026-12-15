# -*- coding: utf-8 -*-
"""R54 stage 1: asset closeups, raw-vs-corrected, tree variants, 16-state road showcase."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from gen_smoke import ROOT, corner_world, item, write_layout, add_shot, validate

OUT = ROOT / "_simshots/r54/stage1"
LAY = OUT / "layouts"


def road_col(x, y0, y1):
    return [item("Road_01", x, y) for y in range(y0, y1 + 1, 2)]


def road_row(y, x0, x1):
    return [item("Road_01", x, y) for x in range(x0, x1 + 1, 2)]


def show_center(x, y, n, extra=0.6):
    wx, wy = corner_world(x + n / 2.0, y + n / 2.0)
    return wx, wy + extra


def build_road_showcase():
    tiles = set()
    # cross + arms with corners and dead ends
    tiles |= {(40, 40), (38, 40), (42, 40), (40, 38), (40, 42)}
    tiles |= {(36, 40), (36, 38), (44, 40), (44, 42), (40, 44), (40, 46)}
    tiles |= {(40, 36), (38, 36), (38, 34)}
    # T junctions 7 / 11 / 13 / 14
    tiles |= {(30, 45), (32, 45), (28, 45), (30, 47)}
    tiles |= {(48, 45), (50, 45), (48, 47), (48, 43)}
    tiles |= {(30, 32), (32, 32), (28, 32), (30, 30)}
    tiles |= {(50, 32), (50, 34), (48, 32), (50, 30)}
    # isolated + straight dead ends already in leaves
    tiles |= {(58, 50)}
    # 2-wide boulevard (two adjacent rows)
    for x in range(34, 48, 2):
        tiles.add((x, 20)); tiles.add((x, 22))
    # plaza 4x3 tiles
    for y in (42, 44, 46):
        for x in (10, 12, 14, 16):
            tiles.add((x, y))
    # single dead ends for masks 1,2,4,8 explicit
    tiles |= {(22, 50), (24, 50)}   # (22,50) px=1... wait (24,50) mx connects, (22,50) px
    tiles |= {(22, 56), (22, 58)}   # vertical leaves
    masks = {}
    for (tx, ty) in tiles:
        m = 0
        if (tx + 2, ty) in tiles: m |= 1
        if (tx, ty + 2) in tiles: m |= 2
        if (tx - 2, ty) in tiles: m |= 4
        if (tx, ty - 2) in tiles: m |= 8
        masks[(tx, ty)] = m
    return tiles, masks


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    shots = []
    paths = {}

    # --- houses: corrected closeup + grid, raw same camera
    houses = [
        ("r54_blue_house_6x6", "r54_raw_blue_house_6x6", 6, 46, 44, 2.0),
        ("r54_green_house_6x6", "r54_raw_green_house_6x6", 6, 46, 44, 2.0),
        ("r54_garden_house_8x8", "r54_raw_garden_house_8x8", 8, 46, 42, 2.45),
        ("r54_bakery_6x6", "r54_raw_bakery_6x6", 6, 46, 44, 2.0),
    ]
    for tag, raw, n, x, y, ortho in houses:
        roads = road_col(44, y - 4, y + n + 1) if n == 6 else road_col(44, y - 2, y + 8)
        p = write_layout(LAY, f"single_{tag}", [item(tag, x, y)] + roads)
        pr = write_layout(LAY, f"single_raw_{tag}", [item(raw, x, y)] + roads)
        wx, wy = show_center(x, y, n, 0.55 if n == 6 else 0.85)
        add_shot(shots, f"single_{tag}", p, ortho, wx, wy, grid=True)
        add_shot(shots, f"single_raw_{tag}", pr, ortho, wx, wy, grid=False)
        paths[tag] = (p, pr, wx, wy, ortho)

    # --- R53 courtyard 6x6 / 8x8
    p6 = write_layout(LAY, "single_r53_6x6", [item("r53_warp04_6x6", 46, 44)] + road_col(44, 40, 50))
    p8 = write_layout(LAY, "single_r53_8x8", [item("r53_warp04_8x8", 46, 42)] + road_col(44, 40, 50))
    wx, wy = show_center(46, 44, 6, 0.55); add_shot(shots, "single_r53_6x6", p6, 2.0, wx, wy, grid=True)
    wx, wy = show_center(46, 42, 8, 0.85); add_shot(shots, "single_r53_8x8", p8, 2.45, wx, wy, grid=True)

    # --- trees closeups (single footprint, grid)
    trees = [
        ("r54_tree_small_1x1", 1, 45, 45, 1.15, 0.32),
        ("r54_tree_medium_2x2", 2, 45, 45, 1.55, 0.5),
        ("r54_tree_large_3x3", 3, 45, 45, 2.05, 0.65),
    ]
    for tag, n, x, y, ortho, extra in trees:
        p = write_layout(LAY, f"single_{tag}", [item(tag, x, y)])
        wx, wy = show_center(x, y, n, extra)
        add_shot(shots, f"single_{tag}", p, ortho, wx, wy, grid=True)

    # --- tree variants line-up (4 variants per size)
    v_items = []
    for i in range(4):
        v_items.append(item("r54_tree_small_1x1", 40 + i * 3, 64))
        v_items.append(item("r54_tree_medium_2x2", 40 + i * 4, 58))
        v_items.append(item("r54_tree_large_3x3", 40 + i * 5, 46))
    pv = write_layout(LAY, "tree_variants", v_items)
    wx, wy = corner_world(48.0, 61.0)
    add_shot(shots, "tree_variants", pv, 4.2, wx, wy + 0.55, grid=False)

    # --- road showcase 16 states
    tiles, masks = build_road_showcase()
    missing = sorted(set(range(16)) - set(masks.values()))
    print("road masks missing:", missing, "tiles:", len(tiles))
    items = [item("Road_01", x, y) for x, y in sorted(tiles)]
    pr = write_layout(LAY, "road_showcase", items)
    wx, wy = corner_world(38.0, 38.0)
    add_shot(shots, "road_showcase_normal", pr, 6.2, wx, wy + 0.6)
    add_shot(shots, "road_showcase_grid", pr, 6.2, wx, wy + 0.6, grid=True)
    add_shot(shots, "road_showcase_old", pr, 6.2, wx, wy + 0.6, oldRoad=True, delay=0.8)

    wx, wy = corner_world(40.0, 40.0)
    add_shot(shots, "road_close_cross", pr, 2.35, wx, wy + 0.12)
    add_shot(shots, "road_close_cross_old", pr, 2.35, wx, wy + 0.12, oldRoad=True, delay=0.8)
    wx, wy = corner_world(13.5, 45.0)
    add_shot(shots, "road_close_plaza", pr, 2.5, wx, wy + 0.1)
    add_shot(shots, "road_close_plaza_old", pr, 2.5, wx, wy + 0.1, oldRoad=True, delay=0.8)
    wx, wy = corner_world(40.0, 21.5)
    add_shot(shots, "road_close_wide", pr, 2.4, wx, wy + 0.1)
    add_shot(shots, "road_close_wide_old", pr, 2.4, wx, wy + 0.1, oldRoad=True, delay=0.8)
    wx, wy = corner_world(59.0, 51.0)
    add_shot(shots, "road_close_isolated", pr, 1.6, wx, wy + 0.05)
    add_shot(shots, "road_close_T", pr, 2.2, *corner_world(30.0, 45.5), grid=False, delay=0.5)

    plan = {"outDir": OUT.as_posix(), "shots": shots, "stopPlayWhenDone": True}
    (OUT / "shotplan.json").write_text(__import__("json").dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    print("stage1 shots", len(shots))


if __name__ == "__main__":
    main()
