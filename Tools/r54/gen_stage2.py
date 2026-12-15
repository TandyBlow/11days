# -*- coding: utf-8 -*-
"""R54 stage 2: full street/town layouts, tight closeups, raw compare, random legal towns."""
import sys, json, random
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
from gen_smoke import ROOT, corner_world, item, write_layout, add_shot, validate, SIZES, VALID, GW, GH

OUT = ROOT / "_simshots/r54/stage2"
LAY = OUT / "layouts"
FAR_CAM = (2.92, 0.69, 10.5)


def roads(tiles):
    return [item("Road_01", x, y) for x, y in sorted(set(tiles))]


def vroad(x, y0, y1):
    return {(x, y) for y in range(y0, y1 + 1, 2)}


def hroad(y, x0, x1):
    return {(x, y) for x in range(x0, x1 + 1, 2)}


def bld(name, x, y):
    return item(name, x, y)


def tree(size, x, y):
    return item({"s": "r54_tree_small_1x1", "m": "r54_tree_medium_2x2", "l": "r54_tree_large_3x3"}[size], x, y)


def fit_cam(items, pad=0.6, top=1.5):
    pts = []
    for it in items:
        w, h = SIZES[it["buildingName"]]
        x, y = it["gridX"], it["gridY"]
        for gx, gy in [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]:
            pts.append(corner_world(gx, gy))
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    cx = (min(xs) + max(xs)) / 2.0
    ylo, yhi = min(ys), max(ys) + top
    cy = (ylo + yhi) / 2.0
    spanx = max(xs) - min(xs) + 2 * pad
    spany = yhi - ylo + 2 * pad
    ortho = max(spany / 2.0, spanx * 9.0 / 32.0)
    return round(cx, 3), round(cy, 3), round(ortho, 3)


# ---------------- layouts ----------------
def lay_hero():
    r = vroad(40, 20, 74) | hroad(40, 42, 56) | hroad(42, 42, 56) | vroad(26, 26, 70)
    items = roads(r) + [
        bld("r54_blue_house_6x6", 42, 24),
        bld("r54_green_house_6x6", 42, 34),
        bld("r54_bakery_6x6", 42, 44),
        bld("r53_warp04_6x6", 42, 52),
        bld("r54_garden_house_8x8", 42, 60),
        bld("r54_green_house_6x6", 42, 68),
        bld("r54_garden_house_8x8", 48, 44),
        bld("r53_warp04_6x6", 28, 28),
        bld("r54_green_house_6x6", 28, 36),
        bld("r54_blue_house_6x6", 28, 44),
        bld("r53_warp04_6x6", 28, 52),
        bld("r54_green_house_6x6", 28, 60),
        bld("r54_blue_house_6x6", 28, 68),
        # west belt x34..39: small street trees + sparse medium
        tree("s", 36, 22), tree("s", 37, 28), tree("s", 36, 34), tree("s", 38, 38),
        tree("m", 34, 30), tree("s", 37, 46), tree("m", 35, 48), tree("s", 36, 52),
        tree("s", 38, 58), tree("m", 34, 58), tree("s", 37, 64), tree("s", 36, 70),
        # west of lane
        tree("l", 20, 34), tree("m", 22, 44), tree("l", 21, 52), tree("m", 22, 60),
        tree("l", 20, 68), tree("s", 24, 30), tree("s", 25, 42), tree("s", 24, 50),
        tree("s", 25, 64),
        # east row gaps
        tree("s", 43, 30), tree("s", 45, 32), tree("s", 44, 50), tree("s", 46, 51),
        tree("s", 43, 58), tree("s", 45, 59),
        # cross street south side east
        tree("m", 48, 34), tree("l", 52, 34), tree("m", 56, 36),
        # east backdrop
        tree("l", 49, 28), tree("m", 51, 32), tree("l", 50, 54), tree("m", 52, 58),
        tree("l", 50, 62), tree("m", 56, 46), tree("l", 57, 52), tree("s", 60, 42),
    ]
    return items



def lay_mixed():
    r = vroad(40, 20, 74)
    items = roads(r) + [
        bld("r54_blue_house_6x6", 42, 24),
        bld("r54_green_house_6x6", 42, 32),
        bld("r53_warp04_6x6", 42, 40),
        bld("r54_garden_house_8x8", 42, 48),
        bld("r53_warp04_8x8", 42, 58),
        bld("r54_bakery_6x6", 42, 68),
        tree("s", 44, 30), tree("s", 44, 38), tree("s", 44, 46), tree("s", 44, 56), tree("s", 44, 66),
        # west belt: sparse smalls + two mediums
        tree("s", 36, 26), tree("s", 37, 34), tree("m", 34, 30), tree("s", 36, 42),
        tree("s", 38, 48), tree("s", 37, 54), tree("m", 34, 58), tree("s", 36, 62),
        tree("s", 38, 70),
        # east backdrop
        tree("l", 51, 28), tree("m", 52, 38), tree("l", 51, 50), tree("m", 52, 60),
        tree("l", 51, 68), tree("s", 50, 44), tree("s", 50, 34), tree("s", 50, 56),
        tree("l", 56, 44), tree("m", 57, 52), tree("s", 55, 62),
    ]
    return items



def lay_dense():
    r = vroad(16, 34, 66) | hroad(38, 16, 48)
    cols = [18, 28, 38]
    rows = [40, 50, 60]
    kinds = [["r53_warp04_6x6", "r54_blue_house_6x6", "r54_green_house_6x6"],
             ["r54_green_house_6x6", "r53_warp04_6x6", "r54_blue_house_6x6"],
             ["r54_blue_house_6x6", "r54_green_house_6x6", "r53_warp04_6x6"]]
    items = roads(r)
    for j, y in enumerate(rows):
        for i, x in enumerate(cols):
            items.append(bld(kinds[j][i], x, y))
    trees = [
        ("s", 25, 47), ("s", 35, 47), ("s", 25, 57), ("s", 35, 57),
        ("s", 26, 44), ("s", 26, 52), ("s", 34, 46), ("s", 35, 52),
        ("s", 27, 60), ("s", 37, 42), ("s", 24, 54),
        ("s", 13, 40), ("m", 10, 44), ("s", 14, 46), ("s", 13, 50), ("m", 11, 54),
        ("s", 14, 58), ("s", 13, 62),
        ("l", 45, 42), ("m", 45, 50), ("s", 44, 46), ("m", 45, 58), ("s", 46, 62),
        ("l", 45, 64),
        ("m", 26, 32), ("l", 30, 30), ("m", 36, 32), ("s", 20, 32), ("s", 42, 32),
        ("l", 24, 68), ("m", 30, 70), ("l", 36, 68), ("s", 44, 68),
    ]
    items += [tree(s, x, y) for s, x, y in trees]
    return items



def lay_commercial():
    r = vroad(40, 26, 62) | hroad(44, 22, 58) | hroad(46, 22, 58)
    items = roads(r) + [
        bld("r54_bakery_6x6", 42, 48),
        bld("Commercial_06", 24, 48), bld("Commercial_04", 28, 48),
        bld("Commercial_03", 32, 48), bld("Commercial_01", 36, 48),
        bld("Commercial_02", 48, 48), bld("Commercial_05", 52, 48), bld("Commercial_06", 56, 48),
        bld("Commercial_02", 42, 40), bld("Commercial_04", 42, 34), bld("Commercial_05", 42, 28),
        bld("Commercial_03", 42, 54),
        tree("m", 26, 40), tree("l", 32, 38), tree("m", 36, 40), tree("s", 30, 42),
        tree("s", 22, 42), tree("s", 38, 42),
        tree("l", 34, 32), tree("m", 36, 30), tree("s", 44, 38),
        tree("m", 48, 40), tree("s", 52, 38), tree("l", 56, 40), tree("m", 50, 30),
        tree("s", 54, 32), tree("s", 58, 36),
        tree("m", 18, 50), tree("l", 19, 56), tree("s", 22, 48), tree("s", 23, 50),
        tree("m", 26, 56), tree("l", 31, 56), tree("s", 38, 56), tree("m", 48, 56),
        tree("s", 52, 56), tree("l", 61, 50), tree("m", 60, 44), tree("s", 62, 54),
        tree("s", 22, 60), tree("m", 26, 62), tree("l", 32, 60), tree("s", 36, 64),
    ]
    return items


def lay_double_row():
    r = (hroad(32, 28, 48) | hroad(74, 28, 48) | vroad(30, 32, 74) |
         vroad(40, 32, 74) | vroad(42, 32, 74) | vroad(44, 32, 74) | vroad(46, 32, 74))
    items = roads(r) + [
        bld("r54_blue_house_6x6", 32, 34),
        bld("r54_garden_house_8x8", 32, 42),
        bld("r54_green_house_6x6", 32, 52),
        bld("r53_warp04_6x6", 32, 60),
        bld("r54_blue_house_6x6", 32, 68),
        bld("r54_blue_house_6x6", 48, 34),
        bld("r54_green_house_6x6", 48, 42),
        bld("r54_garden_house_8x8", 48, 50),
        bld("r53_warp04_6x6", 48, 60),
        bld("r54_blue_house_6x6", 48, 68),
        # gap trees (small)
        tree("s", 33, 40), tree("s", 35, 50), tree("s", 33, 58), tree("s", 35, 66),
        tree("s", 50, 40), tree("s", 50, 48), tree("s", 50, 58), tree("s", 51, 66),
        # west of lane: keep clear near lane, big trees further west
        tree("l", 21, 38), tree("m", 21, 48), tree("l", 20, 56), tree("m", 21, 66),
        tree("s", 25, 34), tree("s", 26, 44), tree("s", 25, 52), tree("s", 26, 62),
        tree("s", 25, 70), tree("s", 24, 30), tree("s", 24, 72),
        # east fringe
        tree("l", 57, 36), tree("m", 57, 46), tree("l", 58, 52), tree("m", 57, 64),
        tree("s", 56, 42), tree("s", 59, 58), tree("s", 58, 70),
        tree("m", 34, 28), tree("l", 40, 26), tree("m", 46, 28), tree("s", 30, 78),
        tree("m", 38, 78), tree("l", 44, 78),
    ]
    return items



def lay_trees_houses():
    r = vroad(40, 20, 66)
    items = roads(r) + [
        bld("r53_warp04_6x6", 42, 18),
        bld("r54_blue_house_6x6", 42, 26),
        bld("r54_green_house_6x6", 42, 34),
        bld("r54_blue_house_6x6", 42, 44),
        tree("l", 43, 41),
        bld("r54_green_house_6x6", 42, 52),
        bld("r53_warp04_6x6", 42, 60),
        tree("s", 44, 32), tree("s", 44, 50), tree("s", 45, 51),
        tree("s", 43, 58), tree("s", 45, 59),
        # east backdrop
        tree("m", 51, 28), tree("l", 50, 34), tree("l", 50, 44), tree("m", 50, 52),
        tree("l", 51, 58), tree("m", 49, 64), tree("s", 52, 48), tree("s", 50, 62),
        # west belt: small + sparse medium
        tree("s", 37, 24), tree("m", 34, 34), tree("s", 37, 48), tree("m", 34, 58),
        tree("s", 38, 64),
        # far west
        tree("m", 24, 36), tree("l", 23, 44), tree("m", 24, 52), tree("l", 23, 60),
        tree("s", 26, 24), tree("l", 34, 20),
    ]
    return items



def lay_town20():
    r = (vroad(12, 28, 72) | vroad(26, 28, 72) | vroad(40, 28, 72) | vroad(54, 28, 72) | hroad(34, 12, 54))
    items = roads(r) + [
        bld("r54_blue_house_6x6", 14, 28),
        bld("r54_garden_house_8x8", 14, 36),
        bld("r53_warp04_6x6", 14, 44),
        bld("r54_green_house_6x6", 14, 60),
        bld("r54_blue_house_6x6", 14, 68),
        bld("r54_green_house_6x6", 28, 28),
        bld("r53_warp04_6x6", 28, 36),
        bld("r54_blue_house_6x6", 28, 44),
        bld("r53_warp04_8x8", 28, 52),
        bld("r54_blue_house_6x6", 28, 68),
        bld("r54_blue_house_6x6", 42, 28),
        bld("r54_green_house_6x6", 42, 36),
        bld("r53_warp04_6x6", 42, 44),
        bld("r54_garden_house_8x8", 42, 52),
        bld("r53_warp04_6x6", 42, 68),
        bld("r54_green_house_6x6", 56, 28),
        bld("r54_blue_house_6x6", 56, 36),
        bld("r53_warp04_6x6", 56, 44),
        bld("r54_garden_house_8x8", 56, 52),
        bld("r54_green_house_6x6", 56, 68),
        # pocket trees (row gaps)
        tree("l", 15, 53), tree("s", 18, 56),
        tree("l", 29, 61), tree("s", 32, 64),
        tree("l", 43, 61), tree("m", 46, 64),
        tree("l", 58, 61), tree("s", 57, 64),
        # small gap trees along rows
        tree("s", 16, 50), tree("s", 15, 58), tree("s", 16, 66),
        tree("s", 30, 42), tree("s", 29, 50),
        tree("s", 44, 42), tree("s", 57, 34), tree("s", 58, 42),
        # between rows: small mostly, sparse mediums far from streets
        tree("s", 22, 30), tree("m", 23, 42), tree("s", 24, 50), tree("m", 23, 58),
        tree("s", 24, 66), tree("s", 22, 70),
        tree("s", 36, 28), tree("m", 37, 40), tree("s", 38, 48), tree("m", 37, 56),
        tree("s", 36, 66), tree("s", 38, 70),
        tree("m", 51, 46), tree("s", 52, 54), tree("m", 51, 64),
        tree("s", 50, 70),
        # west edge
        tree("l", 5, 44), tree("m", 8, 38), tree("s", 9, 46), tree("l", 4, 56),
        tree("m", 8, 64), tree("s", 9, 70), tree("s", 10, 30),
        # east edge
        tree("m", 66, 44), tree("l", 65, 56), tree("s", 65, 36), tree("s", 66, 62),
        tree("m", 65, 70),
        # ends
        tree("m", 20, 76), tree("s", 34, 76), tree("m", 48, 78), tree("s", 58, 76),
    ]
    return items



def lay_town40():
    r = (vroad(6, 14, 74) | vroad(20, 12, 72) | vroad(34, 18, 80) | vroad(48, 24, 88) |
         vroad(62, 26, 90) | hroad(40, 6, 62))
    items = roads(r)
    occ = np.zeros((GH, GW), bool)
    for it in items:
        w, h = SIZES[it["buildingName"]]
        occ[it["gridY"]:it["gridY"] + h, it["gridX"]:it["gridX"] + w] = True
    rows = [
        (8, [18, 26, 34, 42, 50, 58, 66], ["r54_blue_house_6x6", "r54_green_house_6x6", "r53_warp04_6x6",
                                          "r54_bakery_6x6", "r54_blue_house_6x6", "r54_green_house_6x6", "r53_warp04_6x6"]),
        (22, [12, 18, 26, 34, 42, 50, 58, 66], ["r54_green_house_6x6", "r54_blue_house_6x6", "r54_garden_house_8x8",
                                                "r54_blue_house_6x6", "r53_warp04_6x6", "r54_bakery_6x6",
                                                "r54_blue_house_6x6", "r54_green_house_6x6"]),
        (36, [18, 26, 34, 42, 50, 58, 66, 74], ["r53_warp04_6x6", "r54_blue_house_6x6", "r54_green_house_6x6",
                                                "r53_warp04_8x8", "r54_blue_house_6x6", "r54_garden_house_8x8",
                                                "r53_warp04_6x6", "r54_blue_house_6x6"]),
        (50, [26, 34, 42, 50, 58, 66, 74, 82], ["r54_blue_house_6x6", "r53_warp04_6x6", "r54_green_house_6x6",
                                                "r54_blue_house_6x6", "r54_garden_house_8x8", "r53_warp04_6x6",
                                                "r54_green_house_6x6", "r54_blue_house_6x6"]),
        (64, [28, 42, 56, 64, 72, 80, 86], ["r54_blue_house_6x6", "r53_warp04_6x6", "r54_green_house_6x6",
                                            "r54_garden_house_8x8", "r54_blue_house_6x6", "r53_warp04_6x6",
                                            "r54_green_house_6x6"]),
    ]
    count = 0
    for x, ys, kinds in rows:
        for y, kind in zip(ys, kinds):
            w, h = SIZES[kind]
            if not VALID[y:y + h, x:x + w].all() or occ[y:y + h, x:x + w].any():
                print("town40 skip", kind, x, y)
                continue
            items.append(bld(kind, x, y))
            occ[y:y + h, x:x + w] = True
            count += 1

    def add_tree(s, x, y):
        w = {"s": 1, "m": 2, "l": 3}[s]
        if x < 0 or y < 0 or x + w > GW or y + w > GH:
            return False
        if not VALID[y:y + w, x:x + w].all() or occ[y:y + w, x:x + w].any():
            return False
        items.append(tree(s, x, y))
        occ[y:y + w, x:x + w] = True
        return True

    tree_spots = [
        # between rows
        (16, 24, "s"), (16, 34, "m"), (17, 48, "l"), (16, 60, "m"), (18, 68, "s"),
        (30, 30, "m"), (31, 46, "l"), (30, 58, "m"), (32, 68, "s"), (30, 76, "s"),
        (44, 34, "m"), (45, 50, "l"), (44, 62, "m"), (46, 72, "s"), (44, 82, "s"),
        (58, 36, "m"), (59, 54, "l"), (58, 66, "m"), (60, 78, "s"), (58, 84, "s"),
        # gaps along rows
        (10, 24, "s"), (11, 32, "s"), (10, 48, "s"), (11, 56, "s"), (10, 64, "s"), (11, 72, "s"),
        (24, 24, "s"), (25, 32, "s"), (24, 48, "s"), (25, 56, "s"), (24, 64, "s"), (25, 72, "s"),
        (38, 24, "s"), (39, 32, "s"), (38, 56, "s"), (39, 72, "s"),
        (52, 24, "s"), (52, 32, "s"), (53, 48, "s"), (52, 56, "s"), (53, 72, "s"), (52, 80, "s"),
        (66, 36, "s"), (67, 38, "s"), (66, 50, "s"), (67, 53, "s"), (66, 62, "s"), (67, 78, "s"),
        # west edge / south / north
        (3, 30, "m"), (3, 44, "l"), (3, 58, "m"), (3, 68, "s"), (4, 54, "s"), (4, 38, "s"),
        (4, 76, "s"), (2, 22, "s"),
        (70, 36, "s"), (70, 50, "m"), (70, 64, "m"), (70, 76, "s"), (70, 84, "s"), (68, 54, "s"),
        (10, 84, "m"), (16, 80, "s"), (24, 88, "m"), (32, 88, "s"), (42, 92, "m"), (50, 92, "s"),
        (58, 94, "m"), (54, 16, "m"), (44, 12, "s"), (36, 12, "m"), (28, 8, "s"), (48, 14, "s"),
    ]
    skipped = 0
    for x, y, s in tree_spots:
        if not add_tree(s, x, y):
            skipped += 1
    print("town_40 base buildings", count, "trees", len(tree_spots) - skipped, "skipped", skipped)
    return items


def lay_random(seed):
    rng = random.Random(seed)
    ns = rng.choice([2, 3])
    x0 = rng.randrange(12, 22, 2)
    xs = [x0 + 14 * i for i in range(ns)]
    y0 = rng.randrange(24, 34, 2)
    length = rng.choice([32, 38, 44, 48])
    if y0 + length > 78:
        length = 78 - y0
    tiles = set()
    for x in xs:
        tiles |= vroad(x, y0, y0 + length)
    tiles |= hroad(y0, xs[0], xs[-1] + 2)
    if rng.random() < 0.5:
        ty = y0 + rng.randrange(16, length - 4, 2)
        tiles |= hroad(ty, xs[0], xs[-1] + 2)
        # clear house slots that would sit on the second connector (handled by occupancy below)
    tiles = {t for t in tiles if 0 <= t[0] < GW - 2 and 0 <= t[1] < GH - 2 and VALID[t[1]:t[1] + 2, t[0]:t[0] + 2].all()}
    items = roads(tiles)
    occ = np.zeros((GH, GW), bool)
    for it in items:
        w, h = SIZES[it["buildingName"]]
        if it["gridY"] + h <= GH and it["gridX"] + w <= GW:
            occ[it["gridY"]:it["gridY"] + h, it["gridX"]:it["gridX"] + w] = True

    def free(x, y, w, h):
        if x < 0 or y < 0 or x + w > GW or y + h > GH:
            return False
        if not VALID[y:y + h, x:x + w].all():
            return False
        return not occ[y:y + h, x:x + w].any()

    kinds = (["r54_blue_house_6x6"] * 4 + ["r54_green_house_6x6"] * 4 + ["r53_warp04_6x6"] * 2 +
             ["r54_garden_house_8x8"] * 2 + ["r53_warp04_8x8"] * 2 + ["r54_bakery_6x6"] * 2)
    rng.shuffle(kinds)
    ki = 0
    placed = 0
    for x in xs:
        y = y0 + 2
        while y + 6 <= y0 + length:
            if ki >= len(kinds):
                break
            kind = kinds[ki]
            w, h = SIZES[kind]
            if rng.random() < 0.9 and y + h <= y0 + length and free(x + 2, y, w, h):
                items.append(item(kind, x + 2, y))
                occ[y:y + h, x + 2:x + 2 + w] = True
                placed += 1
                ki += 1
                y += h + (2 if rng.random() < 0.65 else 3)
            else:
                y += 3
    nt = rng.randint(16, 24)
    road_cells = set()
    for (tx, ty) in tiles:
        for yy in range(ty, ty + 2):
            for xx in range(tx, tx + 2):
                road_cells.add((xx, yy))
    for _ in range(nt):
        s = rng.choice(["s", "s", "m", "m", "l"])
        w = h = {"s": 1, "m": 2, "l": 3}[s]
        for _ in range(220):
            x = rng.randint(4, 68 - w); y = rng.randint(14, 84 - h)
            if not free(x, y, w, h):
                continue
            adj_west = any((x + w, yy) in road_cells for yy in range(y, y + h))
            if adj_west and rng.random() < 0.85:
                continue
            items.append(tree(s, x, y))
            occ[y:y + h, x:x + w] = True
            break
    return items


# ---------------- plans ----------------
def main():
    OUT.mkdir(parents=True, exist_ok=True)
    LAY.mkdir(parents=True, exist_ok=True)
    layouts = {
        "hero_street": lay_hero(),
        "mixed_street": lay_mixed(),
        "dense_3x3": lay_dense(),
        "corner_commercial": lay_commercial(),
        "double_row_plaza": lay_double_row(),
        "trees_houses": lay_trees_houses(),
        "town_20": lay_town20(),
        "town_40": lay_town40(),
    }
    for i in range(1, 13):
        layouts[f"random_{i:02d}"] = lay_random(5400 + i * 37)
    paths = {}
    for name, items in layouts.items():
        paths[name] = write_layout(LAY, name, items)
        nb = sum(1 for it in items if it["buildingName"] != "Road_01" and not it["buildingName"].startswith("r54_tree"))
        nt = sum(1 for it in items if it["buildingName"].startswith("r54_tree"))
        nr = sum(1 for it in items if it["buildingName"] == "Road_01")
        print(f"{name}: buildings={nb} trees={nt} roads={nr} total={len(items)}")

    S1 = ROOT / "_simshots/r54/stage1/layouts"
    plans = {}

    shots = []
    houses = [
        ("blue", "single_r54_blue_house_6x6", "single_raw_r54_blue_house_6x6", 6, 46, 44, 1.38),
        ("green", "single_r54_green_house_6x6", "single_raw_r54_green_house_6x6", 6, 46, 44, 1.38),
        ("garden", "single_r54_garden_house_8x8", "single_raw_r54_garden_house_8x8", 8, 46, 42, 1.78),
        ("bakery", "single_r54_bakery_6x6", "single_raw_r54_bakery_6x6", 6, 46, 44, 1.38),
    ]
    for tag, fix, raw, n, x, y, ortho in houses:
        cx, cy = corner_world(x + n / 2.0, y + n / 2.0)
        cy += 0.40 if n == 6 else 0.52
        p = (S1 / (fix + ".json")).as_posix()
        pr = (S1 / (raw + ".json")).as_posix()
        add_shot(shots, f"close_{tag}", p, ortho, cx, cy, grid=True)
        add_shot(shots, f"close_{tag}_raw", pr, ortho, cx, cy, grid=False)
    for tag, p, ortho in [("r53_6x6", "single_r53_6x6", 1.38), ("r53_8x8", "single_r53_8x8", 1.78)]:
        n = 6 if "6x6" in tag else 8
        x, y = (46, 44) if n == 6 else (46, 42)
        cx, cy = corner_world(x + n / 2.0, y + n / 2.0)
        cy += 0.40 if n == 6 else 0.52
        add_shot(shots, f"close_{tag}", (S1 / (p + ".json")).as_posix(), ortho, cx, cy, grid=True)
    tree_files = {"small": "single_r54_tree_small_1x1.json", "medium": "single_r54_tree_medium_2x2.json", "large": "single_r54_tree_large_3x3.json"}
    for tag, ortho, hgt in [("small", 0.95, 0.95), ("medium", 1.40, 1.50), ("large", 1.95, 2.15)]:
        rw = corner_world(45, 45)
        add_shot(shots, f"close_tree_{tag}", (S1 / tree_files[tag]).as_posix(), ortho, rw[0], rw[1] + hgt * 0.42, grid=True)
    p = paths["mixed_street"]
    cx, cy, o = fit_cam(layouts["mixed_street"], pad=0.55, top=1.6)
    add_shot(shots, "mixed_normal", p, o, cx, cy)
    add_shot(shots, "mixed_normal_oldroad", p, o, cx, cy, oldRoad=True, delay=0.8)
    add_shot(shots, "mixed_close", p, 2.5, corner_world(44, 44)[0], corner_world(44, 44)[1] + 0.55)
    add_shot(shots, "mixed_close_oldroad", p, 2.5, corner_world(44, 44)[0], corner_world(44, 44)[1] + 0.55, oldRoad=True, delay=0.8)
    add_shot(shots, "mixed_gridview", p, 2.5, corner_world(44, 44)[0], corner_world(44, 44)[1] + 0.55, grid=True)
    add_shot(shots, "mixed_far", p, FAR_CAM[2], FAR_CAM[0], FAR_CAM[1])
    plans["a_closeups"] = shots

    shots = []
    for name in ["dense_3x3", "corner_commercial", "double_row_plaza", "trees_houses"]:
        its = layouts[name]
        p = paths[name]
        cx, cy, o = fit_cam(its, pad=0.55, top=1.6)
        add_shot(shots, f"{name}_normal", p, o, cx, cy)
        add_shot(shots, f"{name}_far", p, FAR_CAM[2], FAR_CAM[0], FAR_CAM[1])
    add_shot(shots, "dense_3x3_grid", paths["dense_3x3"], 2.7, corner_world(31, 52)[0], corner_world(31, 52)[1] + 0.75, grid=True)
    add_shot(shots, "corner_commercial_grid", paths["corner_commercial"], 2.9, corner_world(42, 48)[0], corner_world(42, 48)[1] + 0.55, grid=True)
    add_shot(shots, "double_row_plaza_grid", paths["double_row_plaza"], 2.9, corner_world(42, 50)[0], corner_world(42, 50)[1] + 0.75, grid=True)
    add_shot(shots, "dense_close", paths["dense_3x3"], 2.7, corner_world(31, 50)[0], corner_world(31, 50)[1] + 0.75)
    add_shot(shots, "commercial_close", paths["corner_commercial"], 2.9, corner_world(42, 48)[0], corner_world(42, 48)[1] + 0.55)
    add_shot(shots, "double_close", paths["double_row_plaza"], 2.9, corner_world(42, 50)[0], corner_world(42, 50)[1] + 0.75)
    add_shot(shots, "trees_close", paths["trees_houses"], 2.35, corner_world(44, 44)[0], corner_world(44, 44)[1] + 0.55)
    add_shot(shots, "trees_close_grid", paths["trees_houses"], 2.35, corner_world(44, 44)[0], corner_world(44, 44)[1] + 0.55, grid=True)
    plans["b_streets"] = shots

    shots = []
    for name in ["hero_street", "town_20", "town_40"]:
        its = layouts[name]
        p = paths[name]
        cx, cy, o = fit_cam(its, pad=0.5, top=1.8)
        add_shot(shots, f"{name}_normal", p, o, cx, cy)
        add_shot(shots, f"{name}_far", p, FAR_CAM[2], FAR_CAM[0], FAR_CAM[1])
    add_shot(shots, "hero_street_grid", paths["hero_street"], 3.0, corner_world(44, 46)[0], corner_world(44, 46)[1] + 0.6, grid=True)
    add_shot(shots, "town_20_grid", paths["town_20"], 3.0, corner_world(38, 48)[0], corner_world(38, 48)[1] + 0.65, grid=True)
    add_shot(shots, "town_40_grid", paths["town_40"], 3.0, corner_world(36, 50)[0], corner_world(36, 50)[1] + 0.65, grid=True)
    add_shot(shots, "hero_close", paths["hero_street"], 2.5, corner_world(44, 46)[0], corner_world(44, 46)[1] + 0.55)
    add_shot(shots, "hero_close_tree", paths["hero_street"], 2.0, corner_world(47, 46)[0], corner_world(47, 46)[1] + 0.75)
    add_shot(shots, "town20_close", paths["town_20"], 2.6, corner_world(45, 46)[0], corner_world(45, 46)[1] + 0.75)
    add_shot(shots, "town40_close", paths["town_40"], 2.6, corner_world(44, 46)[0], corner_world(44, 46)[1] + 0.75)
    add_shot(shots, "hero_island", paths["hero_street"], 10.5, 2.92, 0.69)
    add_shot(shots, "town40_island", paths["town_40"], 10.5, 2.92, 0.69)
    plans["c_town"] = shots

    shots = []
    for i in range(1, 13):
        name = f"random_{i:02d}"
        its = layouts[name]
        p = paths[name]
        cx, cy, o = fit_cam(its, pad=0.6, top=1.7)
        add_shot(shots, name, p, o, cx, cy)
    for i in (1, 6):
        add_shot(shots, f"random_{i:02d}_far", paths[f"random_{i:02d}"], FAR_CAM[2], FAR_CAM[0], FAR_CAM[1])
    plans["r_random"] = shots

    for key, shots in plans.items():
        plan = {"outDir": OUT.as_posix(), "shots": shots, "stopPlayWhenDone": True}
        (OUT / f"plan_{key}.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
        print("plan", key, len(shots))


if __name__ == "__main__":
    main()
