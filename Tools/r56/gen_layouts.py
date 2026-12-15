# -*- coding: utf-8 -*-
"""R56 commercial street layouts on the real grid rules (legal, unfiltered random seeds)."""
import sys, json, random
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r54"))
from gen_smoke import ROOT, corner_world, item, write_layout, validate, SIZES, VALID, GW, GH

OUT = ROOT / "_simshots/r56/layouts"
OUT.mkdir(parents=True, exist_ok=True)

R56_SIZES = {
    "r56_flower_shop": (5, 5), "r56_cafe": (4, 4), "r56_fish_shop": (4, 4),
    "r56_fruit_shop": (4, 4), "r56_grocery": (4, 4), "r56_bookstore": (4, 4),
    "Decoration_02": (8, 8), "r55_boardwalk_2x2": (2, 2),
    "r55_flowerbed_hydrangea_2x2": (2, 2), "r55_flowerbed_tulip_2x2": (2, 2), "r55_flowerbed_daisy_2x2": (2, 2),
    "r55_bush_a_1x1": (1, 1), "r55_bush_b_1x1": (1, 1), "r55_bush_c_1x1": (1, 1),
    "r55_bench_2x1": (2, 1), "r55_lamp_1x1": (1, 1),
    "r55_tree_pine_2x2": (2, 2), "r55_tree_orange_2x2": (2, 2),
    "r55_tree_broadleaf_2x2": (2, 2), "r55_tree_broadleaf_large_3x3": (3, 3),
}
SIZES.update(R56_SIZES)

SHOPS = ["r56_flower_shop", "r56_cafe", "r56_fish_shop", "r56_fruit_shop", "r56_grocery", "r56_bookstore"]
# entrance side of untouched art (True = right face / -y, False = left face / -x)
SRC_RIGHT = {"r56_flower_shop": True, "r56_cafe": False, "r56_fish_shop": False,
             "r56_fruit_shop": True, "r56_grocery": True, "r56_bookstore": True}
VARIANTS = 3


def it(name, x, y, rot=0):
    d = item(name, x, y)
    d["rotation"] = rot
    return d


def state_for(name, want_right, variant=0):
    """rotation int = orientation + 2*variant."""
    o = 0 if want_right == SRC_RIGHT[name] else 1
    return o + 2 * (variant % VARIANTS)


class Builder:
    def __init__(self):
        self.items = []
        self.occ = np.zeros((GH, GW), bool)
        self.errs = []
        self.roads = set()

    def free(self, x, y, w, h):
        if x < 0 or y < 0 or x + w > GW or y + h > GH:
            return False
        if not VALID[y:y + h, x:x + w].all():
            return False
        return not self.occ[y:y + h, x:x + w].any()

    def add(self, name, x, y, rot=0, quiet=False):
        if name == "Road_01" and (x, y) in self.roads:
            return True
        if name not in SIZES:
            self.errs.append("unknown " + name)
            return False
        w, h = SIZES[name]
        if not self.free(x, y, w, h):
            if not quiet:
                print("  ! skip", name, x, y)
            return False
        self.items.append(it(name, x, y, rot))
        self.occ[y:y + h, x:x + w] = True
        if name == "Road_01":
            self.roads.add((x, y))
        return True


def road_rows(b, x0, x1, ys):
    for y in ys:
        for x in range(x0, x1 + 1, 2):
            b.add("Road_01", x, y, quiet=False)


def road_cols(b, y0, y1, xs):
    for x in xs:
        for y in range(y0, y1 + 1, 2):
            b.add("Road_01", x, y, quiet=False)


# 1. straight six-shop street (4-wide commercial paving = two road tile rows)
def lay_street_straight():
    b = Builder()
    road_rows(b, 28, 56, [44, 46])          # 4 cells wide: y44..47
    xs = [30, 35, 39, 43, 47, 51]
    for i, (nm, x) in enumerate(zip(SHOPS, xs)):
        assert b.add(nm, x, 48, state_for(nm, True, i))
    for x in (30, 38, 46):
        b.add("r55_lamp_1x1", x, 43)
    for nm, x, y in [("r55_tree_broadleaf_2x2", 24, 48), ("r55_tree_orange_2x2", 56, 48),
                     ("r55_tree_broadleaf_2x2", 28, 56), ("r55_tree_broadleaf_large_3x3", 52, 56),
                     ("r55_bench_2x1", 33, 56), ("r55_flowerbed_daisy_2x2", 40, 56)]:
        b.add(nm, x, y)
    return b.items


# 2. two parallel shop rows, each on its own 4-wide street
def lay_two_rows():
    b = Builder()
    road_rows(b, 34, 62, [30, 32])
    row_a = [(SHOPS[0], 36), (SHOPS[1], 41), (SHOPS[2], 45), (SHOPS[3], 49), (SHOPS[4], 53)]
    for i, (nm, x) in enumerate(row_a):
        assert b.add(nm, x, 34, state_for(nm, True, i))
    road_rows(b, 34, 62, [62, 64])
    row_b = [(SHOPS[5], 36), (SHOPS[4], 40), (SHOPS[3], 44), (SHOPS[2], 48), (SHOPS[1], 52)]
    for i, (nm, x) in enumerate(row_b):
        assert b.add(nm, x, 66, state_for(nm, True, i + 1))
    # green backyard between the rows
    for nm, x, y in [
        ("r55_tree_broadleaf_large_3x3", 40, 46), ("r55_tree_orange_2x2", 48, 44),
        ("r55_tree_broadleaf_2x2", 54, 48), ("r55_tree_pine_2x2", 32, 44),
        ("r55_flowerbed_hydrangea_2x2", 44, 52), ("r55_flowerbed_tulip_2x2", 38, 54),
        ("r55_bench_2x1", 50, 54), ("r55_lamp_1x1", 46, 48),
    ]:
        b.add(nm, x, y)
    for x in (36, 44, 52):
        b.add("r55_lamp_1x1", x, 29)
        b.add("r55_lamp_1x1", x, 61)
    return b.items


# 3. crossroads / corner shops
def lay_crossroads():
    b = Builder()
    road_rows(b, 28, 54, [48, 50])          # horizontal 4-wide y48..51, x28..55
    road_cols(b, 28, 60, [54])              # vertical 2-wide x54..55, y28..61
    north = [(SHOPS[0], 28, 0), (SHOPS[1], 33, 1), (SHOPS[2], 37, 2),
             (SHOPS[3], 41, 1), (SHOPS[4], 45, 2), (SHOPS[5], 49, 0)]
    for nm, x, v in north:
        assert b.add(nm, x, 52, state_for(nm, True, v)), (nm, x)
    east = [(SHOPS[1], 32, 1), (SHOPS[2], 36, 2), (SHOPS[5], 40, 0), (SHOPS[4], 44, 1), (SHOPS[3], 48, 2)]
    for nm, y, v in east:
        assert b.add(nm, 56, y, state_for(nm, False, v)), (nm, y)
    b.add("r55_bench_2x1", 24, 53, 0, quiet=True)
    b.add("r55_lamp_1x1", 26, 52, quiet=True)
    b.add("r55_tree_broadleaf_2x2", 20, 56, quiet=True)
    b.add("r55_tree_orange_2x2", 40, 56, quiet=True)
    b.add("r55_flowerbed_tulip_2x2", 44, 56, quiet=True)
    b.add("r55_lamp_1x1", 28, 47, quiet=True)
    b.add("r55_lamp_1x1", 53, 36, quiet=True)
    return b.items


# 4. mixed residential + shop block
def lay_mixed_block():
    b = Builder()
    road_rows(b, 28, 50, [40, 42])                          # commercial 4-wide y40..43
    # connector 2-wide lane to residential lane
    for x in range(52, 60, 2):
        b.add("Road_01", x, 40)
    road_cols(b, 28, 54, [60])                              # residential 2-wide x60..61
    for nm, x, v in [("r56_flower_shop", 30, 0), ("r56_cafe", 35, 1), ("r56_fish_shop", 39, 2), ("r56_fruit_shop", 43, 1)]:
        assert b.add(nm, x, 44, state_for(nm, True, v))
    for nm, x, y in [("r54_blue_house_6x6", 62, 30), ("r54_green_house_6x6", 62, 38),
                     ("r54_garden_house_8x8", 62, 46), ("r54_bakery_6x6", 30, 28)]:
        b.add(nm, x, y)
    for nm, x, y in [("r55_tree_broadleaf_2x2", 54, 44), ("r55_tree_orange_2x2", 54, 48),
                     ("r55_tree_pine_2x2", 24, 44), ("r55_tree_broadleaf_2x2", 30, 54),
                     ("r55_flowerbed_daisy_2x2", 46, 52), ("r55_bench_2x1", 52, 52),
                     ("r55_lamp_1x1", 44, 39), ("r55_lamp_1x1", 59, 38)]:
        b.add(nm, x, y)
    return b.items


# 5. commercial centre around the R55 fountain plaza
def lay_plaza_centre():
    b = Builder()
    road_rows(b, 28, 60, [40, 42])          # north street 4-wide y40..43, x28..61
    road_rows(b, 28, 60, [68, 70])          # south street 4-wide y68..71, x28..61
    road_cols(b, 44, 66, [58, 60])          # east street 4-wide x58..61, y44..67
    for nm, x, v in [("r56_cafe", 30, 1), ("r56_flower_shop", 35, 0), ("r56_bookstore", 40, 2),
                     ("r56_fish_shop", 45, 0), ("r56_fruit_shop", 49, 1)]:
        assert b.add(nm, x, 44, state_for(nm, True, v))
    for nm, x, v in [("r56_grocery", 32, 0), ("r56_bookstore", 36, 1), ("r56_cafe", 40, 2),
                     ("r56_flower_shop", 44, 1), ("r56_fruit_shop", 49, 2)]:
        assert b.add(nm, x, 72, state_for(nm, True, v))
    east = [("r56_fish_shop", 44, 1), ("r56_grocery", 48, 2), ("r56_bookstore", 52, 0),
            ("r56_cafe", 56, 1), ("r56_fruit_shop", 60, 2), ("r56_grocery", 64, 0)]
    for nm, y, v in east:
        assert b.add(nm, 62, y, state_for(nm, False, v)), (nm, y)
    # plaza core
    b.add("Decoration_02", 37, 50)
    cx, cy = 41, 54
    for nm, dx, dy, rot in [("r55_bench_2x1", -7, -3, 0), ("r55_bench_2x1", 5, 2, 1),
                            ("r55_lamp_1x1", -8, 2, 0), ("r55_lamp_1x1", 7, -4, 0),
                            ("r55_flowerbed_hydrangea_2x2", -1, -8, 0), ("r55_flowerbed_tulip_2x2", -1, 6, 0),
                            ("r55_bush_b_1x1", -4, -7, 0), ("r55_bush_c_1x1", 4, -7, 0)]:
        b.add(nm, cx + dx, cy + dy, rot, quiet=True)
    b.add("r55_tree_orange_2x2", 31, 58, quiet=True)
    b.add("r55_tree_broadleaf_2x2", 50, 58, quiet=True)
    return b.items


# 6. repeated identical shop row
def lay_repeat_row():
    b = Builder()
    road_rows(b, 28, 56, [44, 46])
    for i in range(6):
        assert b.add("r56_grocery", 30 + i * 4, 48, state_for("r56_grocery", True, i))
    for x in (30, 38, 46):
        b.add("r55_lamp_1x1", x, 55)
    return b.items


# 7/8. mixed towns 30 / 60 (deterministic road lattice + greedy placement along frontage)
HOUSES_ALL = ["r54_blue_house_6x6", "r54_green_house_6x6", "r54_garden_house_8x8",
              "r54_bakery_6x6", "r53_warp04_6x6", "r53_warp04_8x8"]


def add_road_sets(b, rows, cols):
    for (y, x0, x1) in rows:
        for x in range(x0, x1 + 1, 2):
            for yy in ([y] if isinstance(y, tuple) else [y] if False else []):
                pass
    # rows entries: (tuple_of_y, x0, x1) or single y
    for y, x0, x1 in rows:
        ys = y if isinstance(y, tuple) else (y,)
        for yy in ys:
            for x in range(x0, x1 + 1, 2):
                b.add("Road_01", x, yy, quiet=True)
    for x, y0, y1 in cols:
        xs = x if isinstance(x, tuple) else (x,)
        for xx in xs:
            for y in range(y0, y1 + 1, 2):
                b.add("Road_01", xx, y, quiet=True)


def road_cell_set(b):
    rc = set()
    for itm in b.items:
        if itm["buildingName"] == "Road_01":
            x, y = itm["gridX"], itm["gridY"]
            for dx in range(2):
                for dy in range(2):
                    rc.add((x + dx, y + dy))
    return rc


def place_frontage(b, rc, shop_target, house_target, seed, shop_offset=0, house_kinds=None):
    rng = random.Random(seed)
    shop_pool = SHOPS + SHOPS
    rng.shuffle(shop_pool)
    hk = house_kinds if house_kinds else HOUSES_ALL
    house_pool = hk + hk
    rng.shuffle(house_pool)

    def candidates_for(nm, allow_back=False):
        w, h = SIZES[nm]
        out = []
        for (cx, cy) in rc:
            ys = cy + 1
            for x in range(cx - w + 1, cx + 1):
                if 0 <= x and x + w <= GW and 0 <= ys and ys + h <= GH:
                    out.append((x, ys, True))
            xs = cx + 1
            for y in range(cy - h + 1, cy + 1):
                if 0 <= xs and xs + w <= GW and 0 <= y and y + h <= GH:
                    out.append((xs, y, False))
            if allow_back:
                ys2 = cy - h
                if ys2 >= 0 and ys2 + h <= GH:
                    for x in range(cx - w + 1, cx + 1):
                        if 0 <= x and x + w <= GW:
                            out.append((x, ys2, True))
                xs2 = cx - w
                if xs2 >= 0 and xs2 + w <= GW:
                    for y in range(cy - h + 1, cy + 1):
                        if 0 <= y and y + h <= GH:
                            out.append((xs2, y, False))
        return out

    placed_shops = 0
    placed_houses = 0
    si = 0; hi = 0
    # interleave shops and houses, try multiple passes over shuffled candidate lists
    for pass_i in range(4):
        rng2 = random.Random(seed * 31 + pass_i)
        # shops
        while placed_shops < shop_target:
            nm = shop_pool[si % len(shop_pool)]
            cands = candidates_for(nm)
            rng2.shuffle(cands)
            done = False
            for (x, y, want_right) in cands:
                if b.free(x, y, *SIZES[nm]):
                    variant = rng2.randrange(VARIANTS)
                    rot = state_for(nm, want_right, variant)
                    if b.add(nm, x, y, rot, quiet=True):
                        placed_shops += 1; si += 1; done = True
                        break
            if not done:
                si += 1
                if si > len(shop_pool) * 3: break
        # houses
        while placed_houses < house_target:
            nm = house_pool[hi % len(house_pool)]
            cands = candidates_for(nm, allow_back=True)
            rng2.shuffle(cands)
            done = False
            for (x, y, _side) in cands:
                if b.free(x, y, *SIZES[nm]):
                    if b.add(nm, x, y, 0, quiet=True):
                        placed_houses += 1; hi += 1; done = True
                        break
            if not done:
                hi += 1
                if hi > len(house_pool) * 3: break
        if placed_shops >= shop_target and placed_houses >= house_target:
            break
    return placed_shops, placed_houses


def lay_town30():
    b = Builder()
    add_road_sets(b,
        rows=[((44, 46), 14, 66), ((22,), 14, 46), ((60,), 14, 60), ((34,), 14, 48)],
        cols=[((34,), 24, 42), ((56,), 24, 58), ((14,), 24, 60), ((66,), 26, 58), ((42,), 46, 58)])
    rc = road_cell_set(b)
    ps, ph = place_frontage(b, rc, 12, 18, 5630)
    print("  town30 placed", ps, ph)
    rng = random.Random(5631)
    for _ in range(300):
        nm = rng.choice(["r55_tree_broadleaf_2x2", "r55_tree_orange_2x2", "r55_tree_pine_2x2"])
        x = rng.randint(10, 66); y = rng.randint(10, 70)
        if b.free(x, y, 2, 2):
            b.add(nm, x, y, quiet=True)
    for nm, x, y in [("r55_lamp_1x1", 30, 43), ("r55_lamp_1x1", 44, 43), ("r55_lamp_1x1", 24, 21),
                     ("r55_bench_2x1", 46, 52), ("r55_flowerbed_daisy_2x2", 28, 54)]:
        b.add(nm, x, y, quiet=True)
    return b.items


def lay_town60():
    b = Builder()
    add_road_sets(b,
        rows=[((40, 42), 12, 66), ((62, 64), 12, 68), ((22,), 12, 46), ((78,), 34, 72), ((52,), 12, 66),
              ((34,), 14, 66), ((72,), 34, 72), ((86,), 50, 76), ((12,), 24, 40)],
        cols=[((14,), 24, 86), ((28,), 44, 60), ((50,), 24, 60), ((66,), 24, 62), ((76,), 56, 86),
              ((44,), 12, 32), ((36,), 12, 32), ((8,), 24, 70)])
    rc = road_cell_set(b)
    ps, ph = place_frontage(b, rc, 26, 34, 5660, house_kinds=["r54_blue_house_6x6", "r54_green_house_6x6", "r54_bakery_6x6", "r53_warp04_6x6"])
    print("  town60 placed", ps, ph)
    rng = random.Random(5661)
    n = 0
    for _ in range(400):
        nm = rng.choice(["r55_tree_broadleaf_2x2", "r55_tree_orange_2x2", "r55_tree_pine_2x2",
                         "r55_bush_a_1x1", "r55_bush_b_1x1"])
        w, h = SIZES[nm]
        x = rng.randint(8, 78 - w); y = rng.randint(8, 90 - h)
        if b.free(x, y, w, h):
            b.add(nm, x, y, quiet=True); n += 1
            if n >= 34: break
    return b.items


# 9. galleries
def lay_gallery_orientations():
    b = Builder()
    # two rows: orientation 0 vs 1 (variant 0)
    for row, orient in enumerate([0, 1]):
        x = 24; y = 42 + row * 16
        for nm in SHOPS:
            w, h = SIZES[nm]
            # orientation 0 = source art (orientation bit 0), 1 = mirrored
            # entrance side not relevant without roads; force orientation bit directly
            rot = orient + 0
            assert b.add(nm, x, y, rot), (nm, x, y)
            x += w + 2
    return b.items


def lay_gallery_variants():
    b = Builder()
    # variants 1 and 2, orientation 0
    for row, variant in enumerate([1, 2]):
        x = 24; y = 42 + row * 16
        for nm in SHOPS:
            w, h = SIZES[nm]
            rot = 0 + 2 * variant
            assert b.add(nm, x, y, rot), (nm, x, y)
            x += w + 2
    return b.items


# 10. single shop layouts
def lay_single(name):
    b = Builder()
    w, h = SIZES[name]
    x, y = 44, 52
    assert b.free(x, y, w, h)
    b.add(name, x, y, 0)
    return b.items


# 11. tree occlusion regression: trees in front of shops
def lay_occlusion():
    b = Builder()
    road_rows(b, 28, 48, [44, 46])
    assert b.add("r56_fruit_shop", 30, 48, state_for("r56_fruit_shop", True, 0))
    assert b.add("r56_bookstore", 34, 48, state_for("r56_bookstore", True, 1))
    assert b.add("r56_grocery", 38, 48, state_for("r56_grocery", True, 2))
    for nm, x, y in [("r55_tree_broadleaf_large_3x3", 33, 48), ("r55_tree_orange_2x2", 35, 49),
                     ("r55_tree_broadleaf_2x2", 41, 49), ("r55_tree_pine_2x2", 45, 49)]:
        b.add(nm, x, y, quiet=False)
    return b.items


def lay_occlusion_r56():
    b = Builder()
    for nm, x in [("r56_fruit_shop", 30), ("r56_bookstore", 35), ("r56_grocery", 40)]:
        assert b.add(nm, x, 52, state_for(nm, True, 0))
    for nm, x, y in [("r55_tree_broadleaf_large_3x3", 30, 48),
                     ("r55_tree_orange_2x2", 35, 49), ("r55_tree_broadleaf_2x2", 40, 49)]:
        assert b.add(nm, x, y)
    return b.items


# R54-scale reference: R54 houses/bakery next to R56 shops on one street
def lay_scale_reference():
    b = Builder()
    road_rows(b, 16, 58, [44, 46])
    items = [
        ("r54_blue_house_6x6", 18, 48, 0), ("r54_green_house_6x6", 25, 48, 0),
        ("r54_bakery_6x6", 32, 48, 0),
        ("r56_flower_shop", 39, 48, 0), ("r56_cafe", 45, 48, state_for("r56_cafe", True, 0)),
        ("r56_fish_shop", 50, 48, state_for("r56_fish_shop", True, 2)),
        ("r56_fruit_shop", 55, 48, state_for("r56_fruit_shop", True, 1)),
    ]
    for nm, x, y, rot in items:
        assert b.add(nm, x, y, rot), (nm, x, y)
    # south side: book / grocery + R54 houses for cross-check
    for nm, x, y, rot in [
        ("r53_warp04_6x6", 20, 38, 0), ("r54_bakery_6x6", 28, 38, 0),
        ("r56_bookstore", 36, 40, state_for("r56_bookstore", True, 0)),
        ("r56_grocery", 42, 40, state_for("r56_grocery", True, 1)),
    ]:
        assert b.add(nm, x, y, rot), (nm, x, y)
    return b.items


# 12. random legal layouts (unfiltered)
def random_roads(b, rng):
    # 1-2 horizontal streets (4-wide or 2-wide) and 1-2 vertical streets
    for _ in range(rng.choice([2, 3])):
        pass
    mode = rng.choice(["grid", "T", "L", "grid"])
    hy = rng.choice([36, 40, 44, 48, 52])
    hy2 = hy + rng.choice([18, 20, 22])
    hx0 = rng.choice([18, 22, 26]); hx1 = rng.choice([52, 56, 60])
    wide_h = rng.random() < 0.6
    road_rows(b, hx0, hx1, [hy, hy + 2] if wide_h else [hy])
    if mode in ("grid", "T") and hy2 < 72:
        road_rows(b, hx0, hx1, [hy2, hy2 + 2] if rng.random() < 0.5 else [hy2])
    vx = rng.choice([34, 40, 46, 52, 58])
    vy0 = max(14, hy - rng.choice([10, 12, 14]))
    vy1 = min(80, (hy2 if mode in ("grid", "T") and hy2 < 72 else hy) + 4)
    wide_v = rng.random() < 0.5
    road_cols(b, vy0, vy1, [vx, vx + 2] if wide_v else [vx])
    return hy, vx


def lay_random(seed):
    rng = random.Random(seed)
    b = Builder()
    hy, vx = random_roads(b, rng)
    road_cells = []
    for itm in b.items:
        if itm["buildingName"] == "Road_01":
            x, y = itm["gridX"], itm["gridY"]
            for dx in range(2):
                for dy in range(2):
                    road_cells.append((x + dx, y + dy))
    pool = SHOPS * 3 + ["r54_blue_house_6x6", "r54_green_house_6x6", "r54_garden_house_8x8",
                        "r54_bakery_6x6", "r53_warp04_6x6", "r53_warp04_8x8"]
    target = rng.randint(18, 28)
    free_quota = max(1, target // 7)
    free_placed = 0
    placed = 0
    for _ in range(3000):
        if placed >= target:
            break
        nm = rng.choice(pool)
        w, h = SIZES[nm]
        is_free = free_placed < free_quota and rng.random() < 0.35
        if is_free:
            # free placement without road (explicitly legal in free build)
            x = rng.randint(8, 74 - w); y = rng.randint(8, 88 - h)
            if not b.free(x, y, w, h):
                continue
            if nm in SHOPS:
                want_right = rng.random() < 0.5
                rot = state_for(nm, want_right, rng.randrange(VARIANTS))
            else:
                rot = 0
        else:
            rx, ry = rng.choice(road_cells)
            if rng.random() < 0.5:
                # north of an east-west road: road sits on the shop's visible right (S) edge
                x = rx + rng.randint(-w + 1, 0)
                y = ry + 1
                want_right = True
            else:
                # east of a north-south road: road sits on the shop's visible left (W) edge
                x = rx + 1
                y = ry + rng.randint(-h + 1, 0)
                want_right = False
            if not b.free(x, y, w, h):
                continue
            rot = state_for(nm, want_right, rng.randrange(VARIANTS)) if nm in SHOPS else 0
        if b.add(nm, x, y, rot, quiet=True):
            placed += 1
            if is_free:
                free_placed += 1
    # props / trees
    for _ in range(rng.randint(8, 22)):
        nm = rng.choice(["r55_tree_broadleaf_2x2", "r55_tree_orange_2x2", "r55_tree_pine_2x2",
                         "r55_bush_a_1x1", "r55_bush_b_1x1", "r55_bush_c_1x1", "r55_lamp_1x1"])
        w, h = SIZES[nm]
        x = rng.randint(8, 74 - w); y = rng.randint(8, 86 - h)
        if b.free(x, y, w, h):
            b.add(nm, x, y, quiet=True)
    return b.items


def main():
    layouts = {
        "street_straight": lay_street_straight(),
        "street_two_rows": lay_two_rows(),
        "street_crossroads": lay_crossroads(),
        "mixed_block": lay_mixed_block(),
        "plaza_commercial": lay_plaza_centre(),
        "repeat_row": lay_repeat_row(),
        "town30_mixed": lay_town30(),
        "town60_mixed": lay_town60(),
        "gallery_orientations": lay_gallery_orientations(),
        "gallery_variants": lay_gallery_variants(),
        "occlusion_lab": lay_occlusion(),
        "occlusion_r56": lay_occlusion_r56(),
        "scale_reference": lay_scale_reference(),
    }
    for nm in SHOPS:
        layouts["single_" + nm] = lay_single(nm)
    seeds = {}
    for i in range(20):
        seed = 5601 + i
        items = lay_random(seed)
        layouts[f"random_{seed}"] = items
        seeds[f"random_{seed}"] = seed
    summary = {}
    for name, items in layouts.items():
        errs = validate(name, items)
        if errs:
            print("ERRORS", name, errs[:6])
        write_layout(OUT, name, items)
        from collections import Counter
        c = Counter(i["buildingName"] for i in items)
        shops = sum(v for k, v in c.items() if k.startswith("r56_"))
        roads = c["Road_01"]
        houses = sum(v for k, v in c.items() if k.startswith("r54_") or k.startswith("r53_"))
        summary[name] = {"shops": shops, "roads": roads, "houses": houses, "trees": sum(v for k, v in c.items() if "tree" in k), "total": len(items), "seed": seeds.get(name)}
        print(f"{name}: shops={shops} roads={roads} houses={houses} total={len(items)}")
    (ROOT / "_simshots/r56/layouts_meta.json").write_text(json.dumps({"seeds": seeds, "summary": summary}, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
