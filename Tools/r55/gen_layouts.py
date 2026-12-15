# -*- coding: utf-8 -*-
"""R55 plaza/fountain/props layouts: validated on the real grid rules."""
import sys, json, random
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r54"))
from gen_smoke import ROOT, corner_world, item, write_layout, validate, SIZES, VALID, GW, GH

OUT = ROOT / "_simshots/r55/layouts"
OUT.mkdir(parents=True, exist_ok=True)

R55_SIZES = {
    "Decoration_02": (8, 8), "r55_boardwalk_2x2": (2, 2),
    "r55_flowerbed_hydrangea_2x2": (2, 2), "r55_flowerbed_tulip_2x2": (2, 2), "r55_flowerbed_daisy_2x2": (2, 2),
    "r55_bush_a_1x1": (1, 1), "r55_bush_b_1x1": (1, 1), "r55_bush_c_1x1": (1, 1),
    "r55_bench_2x1": (2, 1), "r55_lamp_1x1": (1, 1),
    "r55_tree_pine_2x2": (2, 2), "r55_tree_orange_2x2": (2, 2),
    "r55_tree_broadleaf_2x2": (2, 2), "r55_tree_broadleaf_large_3x3": (3, 3),
    "r53_warp04_6x6": (6, 6), "r53_warp04_8x8": (8, 8),
}
SIZES.update(R55_SIZES)


def it(name, x, y, rot=0):
    d = item(name, x, y)
    d["rotation"] = rot
    return d


# 房屋画心（半宽, 顶高）用于像素级遮挡检查
HOUSE_ART = {
    "r54_blue_house_6x6": (0.86, 1.42), "r54_bakery_6x6": (0.86, 1.42),
    "r54_green_house_6x6": (0.87, 1.42), "r54_garden_house_8x8": (1.14, 1.94),
    "r53_warp04_6x6": (0.86, 1.42), "r53_warp04_8x8": (1.14, 1.94),
}
HOUSE_SPRITE = {
    "r54_blue_house_6x6": "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png",
    "r54_bakery_6x6": "Assets/Resources/R54/Sprites/r54_bakery_6x6.png",
    "r54_green_house_6x6": "Assets/Resources/R54/Sprites/r54_green_house_6x6.png",
    "r54_garden_house_8x8": "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png",
    "r53_warp04_6x6": "Assets/Resources/R53/Sprites/r53_warp04_6x6.png",
    "r53_warp04_8x8": "Assets/Resources/R53/Sprites/r53_warp04_8x8.png",
}
_ALPHA_CACHE = {}
_ROAD_ALPHA_CACHE = {}


def _alpha(path):
    if path not in _ALPHA_CACHE:
        from PIL import Image
        im = np.array(Image.open(ROOT / path).convert("RGBA"))[..., 3]
        if im.shape != (1200, 1200):
            c = np.zeros((1200, 1200), np.uint8)
            h, w = im.shape
            oy, ox = (1200 - h) // 2, (1200 - w) // 2
            c[oy:oy + h, ox:ox + w] = im
            im = c
        _ALPHA_CACHE[path] = im.astype(np.float32) / 255.0
    return _ALPHA_CACHE[path]


def _road_alpha(tiles, rx, ry, w=2):
    occ = set()
    for (tx, ty) in tiles:
        for dx in range(2):
            for dy in range(2):
                occ.add((tx + dx, ty + dy))
    mask = 0
    if (rx + 2, ry + 1) in occ: mask |= 1
    if (rx + 1, ry + 2) in occ: mask |= 2
    if (rx - 1, ry + 1) in occ: mask |= 4
    if (rx + 1, ry - 1) in occ: mask |= 8
    variant = (((rx * 73856093) ^ (ry * 19349663)) & 0x7fffffff) % 3
    key = (mask, variant)
    if key not in _ROAD_ALPHA_CACHE:
        from PIL import Image
        p = ROOT / "Assets/Resources/R54/Road" / f"road_{mask:02d}_{variant}.png"
        _ROAD_ALPHA_CACHE[key] = np.array(Image.open(p).convert("RGBA"))[..., 3].astype(np.float32) / 255.0
    return _ROAD_ALPHA_CACHE[key]


R55_SPRITE = {
    "r55_bench_2x1": "Assets/Resources/R55/Sprites/r55_bench_2x1.png",
    "r55_lamp_1x1": "Assets/Resources/R55/Sprites/r55_lamp_1x1.png",
    "r55_bush_a_1x1": "Assets/Resources/R55/Sprites/r55_bush_a_1x1.png",
    "r55_bush_b_1x1": "Assets/Resources/R55/Sprites/r55_bush_b_1x1.png",
    "r55_bush_c_1x1": "Assets/Resources/R55/Sprites/r55_bush_c_1x1.png",
    "r55_flowerbed_hydrangea_2x2": "Assets/Resources/R55/Sprites/r55_flowerbed_hydrangea_2x2.png",
    "r55_flowerbed_tulip_2x2": "Assets/Resources/R55/Sprites/r55_flowerbed_tulip_2x2.png",
    "r55_flowerbed_daisy_2x2": "Assets/Resources/R55/Sprites/r55_flowerbed_daisy_2x2.png",
    "r55_tree_pine_2x2": "Assets/Resources/R55/TreeSprites/r55_tree_pine_2x2.png",
    "r55_tree_orange_2x2": "Assets/Resources/R55/TreeSprites/r55_tree_orange_2x2.png",
}
for _r in range(4):
    R55_SPRITE[f"r55_tree_broadleaf_2x2_{_r}"] = f"Assets/Resources/R55/TreeSprites/r55_tree_broadleaf_2x2_{_r}.png"
    R55_SPRITE[f"r55_tree_broadleaf_large_3x3_{_r}"] = f"Assets/Resources/R55/TreeSprites/r55_tree_broadleaf_large_3x3_{_r}.png"


def sprite_hides_road(name, x, y, road_tiles, thresh):
    if name in HOUSE_SPRITE:
        path = HOUSE_SPRITE[name]
    elif name in R55_SPRITE:
        path = R55_SPRITE[name]
    elif name == "r55_tree_broadleaf_2x2":
        v = (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % 4
        path = R55_SPRITE[f"r55_tree_broadleaf_2x2_{v}"]
    elif name == "r55_tree_broadleaf_large_3x3":
        v = (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % 4
        path = R55_SPRITE[f"r55_tree_broadleaf_large_3x3_{v}"]
    else:
        return False
    alpha = _alpha(path)
    root = corner_world(x, y)
    sx = x + y
    for (rx, ry) in road_tiles:
        if sx > rx + ry:
            continue
        rr = corner_world(rx, ry)
        if abs(rr[0] - root[0]) >= 1.2:
            continue
        if root[1] - 0.05 > rr[1] + 0.36 or root[1] + 2.3 < rr[1] - 0.08:
            continue
        ra = _road_alpha(road_tiles, rx, ry)
        tot = 0
        cov = 0
        for ux in np.linspace(rr[0] - 0.33, rr[0] + 0.33, 12):
            for uy in np.linspace(rr[1] - 0.05, rr[1] + 0.33, 9):
                u = (ux - (rr[0] - 0.355)) / 0.71
                v = (uy - (rr[1] - 0.072)) / 0.427
                px = int(np.clip(u * 710, 0, 709))
                py = int(np.clip((1 - v) * 427, 0, 426))
                if ra[py, px] < 0.25:
                    continue
                tot += 1
                cxp = 600 + (ux - root[0]) * 500
                cyp = 1150 - (uy - root[1]) * 500
                if 0 <= cxp < 1200 and 0 <= cyp < 1200 and alpha[int(cyp), int(cxp)] > 0.5:
                    cov += 1
        if tot > 0 and cov / tot > thresh:
            return True
    return False


def hides_road(name, x, y, road_tiles):
    art = HOUSE_ART.get(name)
    if not art:
        thresh = 0.22 if name.startswith("r55_tree") else 0.42
        return sprite_hides_road(name, x, y, road_tiles, thresh)
    ax, ay = art
    alpha = _alpha(HOUSE_SPRITE[name])
    root = corner_world(x, y)
    sx = x + y
    for (rx, ry) in road_tiles:
        if sx > rx + ry:
            continue
        rr = corner_world(rx, ry)
        if abs(rr[0] - root[0]) >= ax + 0.36:
            continue
        if root[1] - 0.05 > rr[1] + 0.36 or root[1] + ay < rr[1] - 0.08:
            continue
        ra = _road_alpha(road_tiles, rx, ry)
        tot = 0
        cov = 0
        for ux in np.linspace(root[0] if False else rr[0] - 0.33, rr[0] + 0.33, 12):
            for uy in np.linspace(rr[1] - 0.05, rr[1] + 0.33, 9):
                u = (ux - (rr[0] - 0.355)) / 0.71
                v = (uy - (rr[1] - 0.072)) / 0.427
                px = int(np.clip(u * 710, 0, 709))
                py = int(np.clip((1 - v) * 427, 0, 426))
                if ra[py, px] < 0.25:
                    continue
                tot += 1
                cxp = 600 + (ux - root[0]) * 500
                cyp = 1150 - (uy - root[1]) * 500
                if 0 <= cxp < 1200 and 0 <= cyp < 1200 and alpha[int(cyp), int(cxp)] > 0.5:
                    cov += 1
        if tot > 0 and cov / tot > 0.70:
            return True
    return False


class Builder:
    def __init__(self):
        self.items = []
        self.occ = np.zeros((GH, GW), bool)
        self.road_tiles = set()

    def free(self, x, y, w, h, pad=0):
        if x - pad < 0 or y - pad < 0 or x + w + pad > GW or y + h + pad > GH:
            return False
        if not VALID[y:y + h, x:x + w].all():
            return False
        return not self.occ[y:y + h, x:x + w].any()

    def add(self, name, x, y, rot=0, pad=0, quiet=False):
        w, h = SIZES[name]
        if not self.free(x, y, w, h, pad):
            if not quiet:
                print("  ! conflict/skip", name, x, y)
            return False
        if name in ("Road_01", "r55_boardwalk_2x2"):
            self.road_tiles.add((x, y))
        elif hides_road(name, x, y, self.road_tiles):
            if not quiet:
                print("  ! hides road", name, x, y)
            return False
        self.items.append(it(name, x, y, rot))
        self.occ[y:y + h, x:x + w] = True
        return True

    def add_tree(self, name, x, y, quiet=False):
        return self.add(name, x, y, quiet=quiet)


def road_tiles(b, tiles):
    for x, y in sorted(set(tiles)):
        b.add("Road_01", x, y, quiet=False)


def plaza_core(b, fx=36, fy=51, prop_set="full"):
    b.add("Decoration_02", fx, fy)
    cx, cy = fx + 4, fy + 4
    # ring props (valid inside elliptical paving)
    lamps = [(8, 0), (-9, -1), (1, -8), (0, 8), (5, 6), (-6, -7), (-6, 6), (5, -7)]
    beds = [("r55_flowerbed_hydrangea_2x2", 5, -6), ("r55_flowerbed_tulip_2x2", -7, -6),
            ("r55_flowerbed_daisy_2x2", 5, 4), ("r55_flowerbed_hydrangea_2x2", -7, 4)]
    if prop_set == "lite":
        lamps = lamps[:4]
        beds = beds[:2]
    benches = [("r55_bench_2x1", 6, -3, 0), ("r55_bench_2x1", 6, 2, 1),
               ("r55_bench_2x1", -7, -3, 1), ("r55_bench_2x1", -7, 2, 0),
               ("r55_bench_2x1", -1, -6, 0), ("r55_bench_2x1", -1, 6, 1)]
    if prop_set == "lite":
        benches = benches[:4]
    bushes = [("r55_bush_a_1x1", 4, 6), ("r55_bush_b_1x1", 3, -8), ("r55_bush_c_1x1", -3, -8),
              ("r55_bush_a_1x1", -4, 8), ("r55_bush_b_1x1", 8, 2), ("r55_bush_c_1x1", -8, -2),
              ("r55_bush_a_1x1", -3, -9)]
    if prop_set == "lite":
        bushes = bushes[:4]
    for dx, dy in lamps:
        b.add("r55_lamp_1x1", cx + dx, cy + dy)
    for nm, dx, dy in beds:
        b.add(nm, cx + dx, cy + dy)
    for nm, dx, dy, rot in benches:
        b.add(nm, cx + dx, cy + dy, rot)
    for nm, dx, dy in bushes:
        b.add(nm, cx + dx, cy + dy)


def plaza_arms(fx=36, fy=51):
    t = set()
    for x in range(fx - 16, fx - 8 + 1, 2):
        t.add((x, fy + 3))  # 20..28, y54
    for x in range(fx + 14, fx + 22 + 1, 2):
        t.add((x, fy + 3))  # 50..58, y54
    for y in range(fy - 18, fy - 4 + 1, 2):
        t.add((fx + 2, y))  # 38, y33..47
    for y in range(fy + 12, fy + 26 + 1, 2):
        t.add((fx + 2, y))  # 38, y63..77
    return t


# ---------------- 1. plaza_combo ----------------
def lay_plaza_combo():
    b = Builder()
    road_tiles(b, plaza_arms())
    plaza_core(b)
    houses = [
        ("r54_bakery_6x6", 21, 56), ("r54_blue_house_6x6", 27, 56),
        ("r54_garden_house_8x8", 51, 56), ("r54_green_house_6x6", 58, 48),
        ("r54_blue_house_6x6", 40, 34), ("r54_green_house_6x6", 40, 40),
        ("r54_garden_house_8x8", 40, 66), ("r54_green_house_6x6", 40, 74),
    ]
    for nm, x, y in houses:
        b.add(nm, x, y)
    trees = [
        ("r55_tree_pine_2x2", 17, 46), ("r55_tree_pine_2x2", 17, 64),
        ("r55_tree_orange_2x2", 27, 43), ("r55_tree_orange_2x2", 52, 44),
        ("r55_tree_orange_2x2", 52, 64), ("r55_tree_broadleaf_2x2", 28, 68),
        ("r55_tree_broadleaf_2x2", 44, 64), ("r55_tree_broadleaf_2x2", 64, 52),
        ("r55_tree_broadleaf_2x2", 16, 40), ("r55_tree_broadleaf_2x2", 30, 40),
        ("r55_tree_pine_2x2", 61, 46), ("r55_tree_broadleaf_2x2", 46, 30),
        ("r55_tree_orange_2x2", 19, 36), ("r55_tree_broadleaf_large_3x3", 61, 38),
        ("r55_tree_broadleaf_2x2", 56, 70), ("r55_tree_pine_2x2", 24, 72),
    ]
    for nm, x, y in trees:
        b.add_tree(nm, x, y)
    return b.items


# ---------------- 2. coast_promenade ----------------
def lay_coast():
    b = Builder()
    road_tiles(b, {(x, 48) for x in range(44, 64 + 1, 2)})
    for y in range(44, 54 + 1, 2):
        b.add("r55_boardwalk_2x2", 66, y)
    b.add("r54_garden_house_8x8", 44, 50)
    b.add("r54_green_house_6x6", 52, 50)
    b.add("r54_bakery_6x6", 60, 54)
    # rest area below road near boardwalk (kept clear of road band)
    b.add("r55_bench_2x1", 60, 43, 0)
    b.add("r55_bench_2x1", 62, 40, 1)
    b.add("r55_bench_2x1", 56, 41, 1)
    b.add("r55_lamp_1x1", 63, 44); b.add("r55_lamp_1x1", 58, 43)
    b.add("r55_lamp_1x1", 54, 42); b.add("r55_lamp_1x1", 52, 40)
    b.add("r55_flowerbed_hydrangea_2x2", 58, 38)
    b.add("r55_flowerbed_tulip_2x2", 50, 38)
    b.add("r55_flowerbed_daisy_2x2", 54, 39)
    for nm, x, y in [("r55_bush_a_1x1", 61, 41), ("r55_bush_b_1x1", 61, 43), ("r55_bush_c_1x1", 59, 44),
                     ("r55_bush_a_1x1", 53, 41), ("r55_bush_b_1x1", 57, 38), ("r55_bush_c_1x1", 65, 40)]:
        b.add(nm, x, y)
    for nm, x, y in [
        ("r55_tree_pine_2x2", 66, 56), ("r55_tree_pine_2x2", 66, 40), ("r55_tree_pine_2x2", 44, 40),
        ("r55_tree_pine_2x2", 40, 38), ("r55_tree_broadleaf_large_3x3", 38, 56),
        ("r55_tree_orange_2x2", 46, 38), ("r55_tree_orange_2x2", 56, 36),
        ("r55_tree_broadleaf_2x2", 38, 48), ("r55_tree_broadleaf_2x2", 52, 38),
        ("r55_tree_broadleaf_2x2", 36, 44),
    ]:
        b.add_tree(nm, x, y)
    return b.items


# ---------------- 3. residential_garden ----------------
def lay_garden():
    b = Builder()
    t = {(40, y) for y in range(24, 46 + 1, 2)}
    t |= {(x, 36) for x in range(24, 38 + 1, 2)}
    road_tiles(b, t)
    for nm, x, y in [
        ("r54_blue_house_6x6", 42, 26), ("r54_green_house_6x6", 42, 34), ("r54_garden_house_8x8", 42, 42),
        ("r54_blue_house_6x6", 34, 47),
    ]:
        b.add(nm, x, y)
    # garden west of the lane
    b.add("r55_flowerbed_hydrangea_2x2", 18, 38)
    b.add("r55_flowerbed_tulip_2x2", 20, 38)
    b.add("r55_flowerbed_daisy_2x2", 24, 40)
    b.add("r55_bench_2x1", 28, 38, 0)
    b.add("r55_bench_2x1", 22, 42, 1)
    b.add("r55_lamp_1x1", 25, 38); b.add("r55_lamp_1x1", 31, 38)
    b.add("r55_lamp_1x1", 21, 36); b.add("r55_lamp_1x1", 27, 42)
    for nm, x, y in [("r55_bush_a_1x1", 21, 40), ("r55_bush_b_1x1", 23, 38), ("r55_bush_c_1x1", 25, 42),
                     ("r55_bush_a_1x1", 30, 38), ("r55_bush_b_1x1", 30, 34), ("r55_bush_c_1x1", 19, 36),
                     ("r55_bush_a_1x1", 27, 38), ("r55_bush_b_1x1", 23, 44)]:
        b.add(nm, x, y)
    for nm, x, y in [
        ("r55_tree_broadleaf_large_3x3", 16, 35),
        ("r55_tree_orange_2x2", 19, 44), ("r55_tree_orange_2x2", 26, 28),
        ("r55_tree_broadleaf_2x2", 14, 44), ("r55_tree_broadleaf_2x2", 20, 26),
        ("r55_tree_pine_2x2", 24, 46), ("r55_tree_pine_2x2", 28, 44),
        ("r55_tree_broadleaf_2x2", 16, 50), ("r55_tree_pine_2x2", 12, 42),
    ]:
        b.add_tree(nm, x, y)
    return b.items


# ---------------- shared road networks for towns ----------------
def town20_roads():
    t = plaza_arms()
    t |= {(10, y) for y in range(18, 76 + 1, 2)}          # col 10 (R54 pitch 14)
    t |= {(24, y) for y in range(16, 78 + 1, 2)}          # col 24
    t |= {(38, y) for y in list(range(22, 48 + 1, 2)) + list(range(64, 82 + 1, 2))}
    t |= {(52, y) for y in range(26, 84 + 1, 2)}          # col 52
    t |= {(x, 22) for x in range(10, 24 + 1, 2)}          # cross street
    t |= {(x, 72) for x in range(10, 24 + 1, 2)}
    t |= {(x, 34) for x in range(52, 60 + 1, 2)}          # east stub
    t = {p for p in t if 0 <= p[0] < GW - 2 and 0 <= p[1] < GH - 2 and VALID[p[1]:p[1] + 2, p[0]:p[0] + 2].all()}
    return t


def _add_tiles(t, cand):
    oc = set()
    for tx, ty in t:
        for dx in range(2):
            for dy in range(2):
                oc.add((tx + dx, ty + dy))
    for tx, ty in cand:
        cs = {(tx + dx, ty + dy) for dx in range(2) for dy in range(2)}
        if cs & oc:
            continue
        t.add((tx, ty)); oc |= cs


def town40_roads():
    # 双排屋：路列间距 18（左排 +x 对齐街道，右排背靠背）
    t = plaza_arms()
    cand = []
    for col, y0, y1 in [(6, 12, 74), (24, 12, 77), (42, 16, 86), (60, 26, 90)]:
        ys = range(y0, y1 + 1, 2)
        if col == 42:
            ys = [y for y in ys if y <= 48 or y >= 60]  # 避开喷泉 8x8 用地
        cand += [(col, y) for y in ys]
    for y, x0, x1 in [(22, 6, 24), (72, 6, 24), (38, 24, 42), (80, 24, 42), (32, 42, 52), (84, 50, 60)]:
        cand += [(x, y) for x in range(x0, x1 + 1, 2)]
    _add_tiles(t, cand)
    t = {p for p in t if 0 <= p[0] < GW - 2 and 0 <= p[1] < GH - 2 and VALID[p[1]:p[1] + 2, p[0]:p[0] + 2].all()}
    return t


def auto_houses(b, tiles, target, seed, center, min_ring=10.9):
    rng = random.Random(seed)
    kinds = ["r54_blue_house_6x6", "r54_green_house_6x6", "r53_warp04_6x6", "r54_bakery_6x6",
             "r54_blue_house_6x6", "r54_green_house_6x6", "r54_garden_house_8x8", "r53_warp04_8x8"]
    road_cells = set()
    for (tx, ty) in tiles:
        for yy in range(ty, ty + 2):
            for xx in range(tx, tx + 2):
                road_cells.add((xx, yy))

    def touches_road(x, y, w, h):
        for xx in range(x - 1, x + w + 1):
            for yy in range(y - 1, y + h + 1):
                if (xx in (x - 1, x + w) or yy in (y - 1, y + h)) and (xx, yy) in road_cells:
                    return True
        return False

    # 确定性排布：沿每条街的高侧 (+x / +y) 取锚点，成排布置
    anchors = set()
    for (tx, ty) in tiles:
        anchors.add((tx + 2, ty))
        anchors.add((tx, ty + 2))
        anchors.add((tx + 8, ty))
        anchors.add((tx, ty + 8))
    placed = []
    ki = 0
    rects = []
    for (x, y) in sorted(anchors):
        if len(placed) >= target:
            break
        for t in range(len(kinds)):
            kind = kinds[(ki + t) % len(kinds)]
            w, h = SIZES[kind]
            if x + w > GW or y + h > GH:
                continue
            if not VALID[y:y + h, x:x + w].all():
                continue
            ok = True
            for xx in range(x, x + w):
                for yy in range(y, y + h):
                    dx = (xx + 0.5) - center[0]; dy = (yy + 0.5) - center[1]
                    if dx * dx + dy * dy < min_ring * min_ring:
                        ok = False; break
                if not ok:
                    break
            if not ok:
                continue
            if not b.free(x, y, w, h, pad=0):
                continue
            gap = False
            for (px, py, pw, ph) in rects:
                if x < px + pw and x + w > px and y - 2 < py + ph and y + h + 2 > py:
                    gap = True; break
            if gap:
                continue
            if hides_road(kind, x, y, b.road_tiles):
                continue
            b.add(kind, x, y, quiet=True)
            placed.append((kind, x, y))
            rects.append((x, y, w, h))
            ki = (ki + t + 1) % len(kinds)
            break
    print("  auto_houses placed", len(placed), "of", target)
    return placed


def auto_greenery(b, count, seed, center, avoid_ring=10.8):
    rng = random.Random(seed)
    placed = 0
    tries = 0
    kinds = ["r55_tree_broadleaf_2x2", "r55_tree_orange_2x2", "r55_tree_pine_2x2", "r55_tree_broadleaf_2x2"]
    while placed < count and tries < 20000:
        tries += 1
        nm = rng.choice(kinds) if rng.random() < 0.75 else rng.choice(["r55_bush_a_1x1", "r55_bush_b_1x1", "r55_bush_c_1x1"])
        w, h = SIZES[nm]
        x = rng.randint(4, 76 - w); y = rng.randint(12, 88 - h)
        if not b.free(x, y, w, h, pad=0):
            continue
        dx = (x + w / 2) - center[0]; dy = (y + h / 2) - center[1]
        if dx * dx + dy * dy < avoid_ring * avoid_ring:
            continue
        if b.add(nm, x, y, quiet=True):
            placed += 1
    return placed


def lay_town20():
    b = Builder()
    tiles = town20_roads()
    road_tiles(b, tiles)
    plaza_core(b, prop_set="full")
    placed = auto_houses(b, tiles, 20, 551, (40, 55))
    print("town20 houses", len(placed))
    n = auto_greenery(b, 30, 552, (40, 55))
    print("town20 greenery", n)
    return b.items


def lay_town40():
    b = Builder()
    tiles = town40_roads()
    road_tiles(b, tiles)
    plaza_core(b, prop_set="full")
    placed = auto_houses(b, tiles, 40, 561, (40, 55))
    print("town40 houses", len(placed))
    n = auto_greenery(b, 40, 562, (40, 55))
    print("town40 greenery", n)
    return b.items


# ---------------- 5. occlusion lab ----------------
def lay_occlusion():
    b = Builder()
    road_tiles(b, {(x, 50) for x in range(42, 54 + 1, 2)})
    b.add("r54_blue_house_6x6", 44, 54)
    b.add("r54_green_house_6x6", 52, 54)
    b.add("r54_bakery_6x6", 36, 54)
    # trees in front (lower grid x+y sum) overlapping house facades
    for nm, x, y in [
        ("r55_tree_broadleaf_2x2", 45, 52), ("r55_tree_broadleaf_2x2", 53, 52),
        ("r55_tree_orange_2x2", 41, 52), ("r55_tree_pine_2x2", 49, 52),
        ("r55_tree_broadleaf_large_3x3", 58, 53),
    ]:
        b.add_tree(nm, x, y)
    return b.items


def main():
    layouts = {
        "plaza_combo": lay_plaza_combo(),
        "coast_promenade": lay_coast(),
        "residential_garden": lay_garden(),
        "town_20": lay_town20(),
        "town_40": lay_town40(),
        "occlusion_lab": lay_occlusion(),
    }
    for name, items in layouts.items():
        errs = validate(name, items)
        if errs:
            print("ERRORS", name, errs[:8])
        write_layout(OUT, name, items)
        from collections import Counter
        c = Counter(i["buildingName"] for i in items)
        nb = sum(v for k, v in c.items() if k not in ("Road_01", "r55_boardwalk_2x2") and not k.startswith("r55_tree") and not k.startswith("r55_bush") and k not in ("r55_lamp_1x1", "r55_bench_2x1") and not k.startswith("r55_flowerbed"))
        nr = c["Road_01"] + c["r55_boardwalk_2x2"]
        print(f"{name}: buildings={nb} roads={nr} props={sum(1 for i in items if i['buildingName'].startswith('r55_') and not i['buildingName'].startswith('r55_tree'))} trees={sum(v for k,v in c.items() if k.startswith('r55_tree'))} total={len(items)}")


if __name__ == "__main__":
    main()
