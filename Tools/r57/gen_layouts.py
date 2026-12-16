# -*- coding: utf-8 -*-
"""R57 streetscape layouts: reuse R56 coordinates and extend with decorated / double-row / L T U / residential / route samples."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r56"))
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r54"))
import numpy as np
import gen_layouts as g56
from gen_smoke import ROOT, item, write_layout, validate, SIZES, GW, GH
from collections import Counter

OUT = ROOT / "_simshots/r57/layouts"
OUT.mkdir(parents=True, exist_ok=True)

SIZES.update({
    "r57_hedge_x_4x1": (4, 1), "r57_hedge_y_1x4": (1, 4),
    "r57_hedge_corner_2x2": (2, 2), "r57_planter_1x1": (1, 1),
    "r57r2_flower_shop": (5, 5), "r57r2_fish_shop": (4, 4),
    "r57r2_cafe": (4, 4), "r57r2_blue_house_6x6": (6, 6),
})

Builder = g56.Builder
SHOPS = g56.SHOPS
state_for = g56.state_for
road_rows = g56.road_rows
road_cols = g56.road_cols


def builder_from(items):
    b = Builder()
    for it in items:
        nm = it["buildingName"]
        x, y = it["gridX"], it["gridY"]
        w, h = SIZES.get(nm, (2, 2))
        b.items.append(dict(it))
        b.occ[y:y + h, x:x + w] = True
        if nm == "Road_01":
            b.roads.add((x, y))
    return b


def lay_straight_decorated():
    b = builder_from(g56.lay_street_straight())
    adds = [
        ("r57_hedge_corner_2x2", 29, 37), ("r57_hedge_x_4x1", 31, 37), ("r57_hedge_x_4x1", 35, 37),
        ("r57_hedge_y_1x4", 29, 39), ("r57_planter_1x1", 36, 41), ("r57_planter_1x1", 40, 42),
        ("r55_bench_2x1", 33, 41), ("r57_planter_1x1", 44, 41), ("r55_bench_2x1", 47, 42),
        ("r57_hedge_x_4x1", 50, 40), ("r57_planter_1x1", 55, 42),
        ("r55_lamp_1x1", 31, 43), ("r55_lamp_1x1", 52, 43),
    ]
    for nm, x, y in adds:
        if not b.add(nm, x, y, quiet=True):
            print("  skip decorated", nm, x, y)
    return b.items


def lay_single_row_shop():
    b = Builder()
    road_rows(b, 28, 56, [46])
    xs = [30, 35, 39, 43, 47, 51]
    for i, (nm, x) in enumerate(zip(SHOPS, xs)):
        assert b.add(nm, x, 48, state_for(nm, True, i)), (nm, x)
    for nm, x, y in [("r55_lamp_1x1", 30, 45), ("r55_lamp_1x1", 44, 45), ("r55_lamp_1x1", 56, 45),
                     ("r57_planter_1x1", 33, 45), ("r57_planter_1x1", 50, 45),
                     ("r55_tree_broadleaf_2x2", 24, 48), ("r55_tree_orange_2x2", 57, 48),
                     ("r55_bench_2x1", 37, 45)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_wide3_street():
    b = Builder()
    road_rows(b, 28, 56, [42, 44, 46])
    xs = [30, 35, 39, 43, 47, 51]
    for i, (nm, x) in enumerate(zip(SHOPS, xs)):
        assert b.add(nm, x, 48, state_for(nm, True, i % 3)), (nm, x)
    for nm, x in [("r54_blue_house_6x6", 30), ("r54_green_house_6x6", 38), ("r54_bakery_6x6", 48)]:
        assert b.add(nm, x, 36), (nm, x)
    for nm, x, y in [("r55_lamp_1x1", 36, 41), ("r55_lamp_1x1", 45, 41),
                     ("r57_planter_1x1", 57, 43), ("r57_planter_1x1", 25, 44)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_double_row_shared():
    b = Builder()
    road_rows(b, 30, 56, [46])
    north = [(SHOPS[0], 31), (SHOPS[1], 36), (SHOPS[2], 40), (SHOPS[3], 44), (SHOPS[4], 48), (SHOPS[5], 52)]
    for i, (nm, x) in enumerate(north):
        assert b.add(nm, x, 48, state_for(nm, True, i)), (nm, x)
    south = [(SHOPS[1], 31, 42), (SHOPS[2], 35, 42), (SHOPS[0], 39, 41), (SHOPS[3], 45, 42), (SHOPS[4], 49, 42), (SHOPS[5], 53, 42)]
    for i, (nm, x, y) in enumerate(south):
        assert b.add(nm, x, y, state_for(nm, False, i)), (nm, x, y)
    for nm, x, y in [("r55_lamp_1x1", 29, 45), ("r55_lamp_1x1", 58, 45)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_residential_lane():
    b = Builder()
    road_rows(b, 32, 56, [48])
    for nm, x, y in [("r54_blue_house_6x6", 33, 50), ("r54_green_house_6x6", 40, 50), ("r54_garden_house_8x8", 47, 50)]:
        assert b.add(nm, x, y), (nm, x, y)
    for nm, x, y in [("r54_blue_house_6x6", 34, 42), ("r54_bakery_6x6", 41, 42), ("r53_warp04_8x8", 48, 40)]:
        assert b.add(nm, x, y), (nm, x, y)
    for nm, x, y in [("r57_hedge_x_4x1", 28, 52), ("r57_hedge_x_4x1", 28, 42),
                     ("r57_planter_1x1", 29, 47), ("r57_planter_1x1", 59, 47),
                     ("r55_lamp_1x1", 47, 47), ("r55_lamp_1x1", 63, 46),
                     ("r55_tree_broadleaf_2x2", 58, 54), ("r55_tree_orange_2x2", 28, 58)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_street_L():
    b = Builder()
    road_rows(b, 28, 42, [46])
    road_cols(b, 48, 54, [42])
    for i, (nm, x) in enumerate([(SHOPS[0], 29), (SHOPS[1], 34), (SHOPS[2], 38)]):
        assert b.add(nm, x, 48, state_for(nm, True, i)), (nm, x)
    for i, (nm, y) in enumerate([(SHOPS[3], 50), (SHOPS[4], 54)]):
        assert b.add(nm, 44, y, state_for(nm, False, i + 1)), (nm, y)
    for nm, x, y in [("r54_green_house_6x6", 20, 48), ("r55_lamp_1x1", 27, 45),
                     ("r57_planter_1x1", 40, 44), ("r57_hedge_x_4x1", 30, 42),
                     ("r55_tree_broadleaf_2x2", 30, 38), ("r55_tree_orange_2x2", 44, 60)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_street_T():
    b = Builder()
    road_rows(b, 28, 48, [46])
    road_cols(b, 28, 44, [38])
    for i, (nm, x) in enumerate([(SHOPS[0], 29), (SHOPS[1], 34), (SHOPS[2], 39), (SHOPS[3], 43)]):
        assert b.add(nm, x, 48, state_for(nm, True, i)), (nm, x)
    for nm, x, y in [("r54_blue_house_6x6", 40, 30), ("r54_green_house_6x6", 32, 32),
                     ("r54_bakery_6x6", 40, 38), ("r54_garden_house_8x8", 30, 38)]:
        b.add(nm, x, y, quiet=True)
    for nm, x, y in [("r55_lamp_1x1", 37, 45), ("r55_lamp_1x1", 36, 46),
                     ("r57_planter_1x1", 41, 45), ("r57_hedge_y_1x4", 40, 26),
                     ("r55_tree_broadleaf_2x2", 36, 20), ("r55_tree_orange_2x2", 48, 40)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_street_U():
    b = Builder()
    road_rows(b, 28, 38, [40])
    road_cols(b, 42, 48, [38])
    road_rows(b, 28, 38, [48])
    assert b.add("r54_blue_house_6x6", 31, 42)
    for i, (nm, x) in enumerate([(SHOPS[1], 29), (SHOPS[2], 34)]):
        assert b.add(nm, x, 36, state_for(nm, True, i)), (nm, x)
    for i, (nm, x) in enumerate([(SHOPS[3], 29), (SHOPS[4], 34)]):
        assert b.add(nm, x, 50, state_for(nm, True, i + 1)), (nm, x)
    for i, (nm, y) in enumerate([(SHOPS[0], 43), (SHOPS[5], 48)]):
        assert b.add(nm, 40, y, state_for(nm, False, i)), (nm, y)
    for nm, x, y in [("r57_planter_1x1", 36, 46), ("r57_planter_1x1", 31, 47),
                     ("r55_lamp_1x1", 27, 41), ("r55_lamp_1x1", 27, 49),
                     ("r55_tree_broadleaf_2x2", 22, 44)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_mixed_block_decor():
    b = builder_from(g56.lay_mixed_block())
    for nm, x, y in [("r57_hedge_x_4x1", 34, 38), ("r57_hedge_x_4x1", 40, 38),
                     ("r57_planter_1x1", 30, 39), ("r57_planter_1x1", 48, 39),
                     ("r57_hedge_y_1x4", 58, 32), ("r57_planter_1x1", 59, 46),
                     ("r55_bench_2x1", 56, 50)]:
        if not b.add(nm, x, y, quiet=True):
            print("  skip mixed decor", nm, x, y)
    return b.items


def lay_route_street(route2=False):
    b = Builder()
    road_rows(b, 28, 56, [44, 46])
    if route2:
        names = ["r57r2_flower_shop", "r57r2_fish_shop", "r57r2_cafe", "r57r2_blue_house_6x6"]
        rots = [0, 0, 0, 0]
    else:
        names = ["r56_flower_shop", "r56_fish_shop", "r56_cafe", "r54_blue_house_6x6"]
        rots = [state_for("r56_flower_shop", True, 0), state_for("r56_fish_shop", True, 0), state_for("r56_cafe", True, 0), 0]
    xs = [30, 36, 41, 46]
    for nm, x, rot in zip(names, xs, rots):
        assert b.add(nm, x, 48, rot), (nm, x)
    for nm, x, y in [("r55_lamp_1x1", 29, 43), ("r55_lamp_1x1", 40, 43), ("r55_lamp_1x1", 52, 43),
                     ("r57_planter_1x1", 34, 44), ("r55_bench_2x1", 44, 42)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def main():
    layouts = {
        "street_straight_decorated": lay_straight_decorated(),
        "single_row_shop": lay_single_row_shop(),
        "wide3_street": lay_wide3_street(),
        "double_row_shared": lay_double_row_shared(),
        "residential_lane": lay_residential_lane(),
        "street_L": lay_street_L(),
        "street_T": lay_street_T(),
        "street_U": lay_street_U(),
        "mixed_block_decor": lay_mixed_block_decor(),
        "route1_street": lay_route_street(False),
        "route2_street": lay_route_street(True),
    }
    summary = {}
    for name, items in layouts.items():
        errs = validate(name, items)
        if errs:
            print("ERRORS", name, errs[:6])
        write_layout(OUT, name, items)
        c = Counter(i["buildingName"] for i in items)
        summary[name] = {"total": len(items), "roads": c["Road_01"], "shops": sum(v for k, v in c.items() if k.startswith("r56_")),
                         "houses": sum(v for k, v in c.items() if k.startswith("r54_") or k.startswith("r53_")),
                         "r57props": sum(v for k, v in c.items() if k.startswith("r57_"))}
        print(name, summary[name])
    (ROOT / "_simshots/r57/layouts_meta.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
