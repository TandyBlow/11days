# -*- coding: utf-8 -*-
"""R60 布局生成：图鉴、商业街、街角、工坊、集市三场景、2×2 空隙、混合街区、60 栋小镇、种子 5601-5620。"""
import json
import math
import random
from collections import Counter

import config as C
import layoutlib as L
from zoning import get_zoning

Z = get_zoning()
R60_SHOPS = L.R60_SHOPS
R60_STALLS = L.R60_STALL_TAGS
R56 = L.R56_SHOPS
H6 = ["r54_blue_house_6x6", "r54_green_house_6x6", "r54_bakery_6x6", "r53_warp04_6x6"]
H8 = ["r54_garden_house_8x8", "r53_warp04_8x8"]
R58_TREES = ["r58_tree_round_2x2", "r58_tree_lemon_2x2", "r58_tree_jacaranda_2x2",
             "r58_tree_cypress_1x1", "r58_tree_palm_2x2", "r58_tree_pink_2x2",
             "r58_tree_oak_3x3", "r58_tree_maple_1x1"]


def road_rows(b, y0s, x0, x1):
    for y in y0s:
        for x in range(x0, x1 + 1, 2):
            b.add_road(x, y)


def road_cols(b, xs, y0, y1):
    for x in xs:
        for y in range(y0, y1 + 1, 2):
            b.add_road(x, y)


def finish(b, name, extra_notes=""):
    data = {"version": 1, "buildings": b.items}
    a = L.audit(data, Z)
    L.save_layout(C.LAYOUTS / (name + ".json"), b.items)
    c = L.counts(data)
    return {"name": name, "counts": c, "violations": a["violationCount"], "badCells": a["badCellCount"],
            "violationSample": a["violations"][:4], "notes": extra_notes}


def lay_gallery(z):
    b = L.Builder(z)
    x = 20
    for t in R60_SHOPS[:6]:
        b.add(t, x, 26, L.state_r60(t, True))
        x += L.size_of(t)[0]
    x = 18
    for t in R60_SHOPS[6:]:
        b.add(t, x, 46, L.state_r60(t, True))
        x += L.size_of(t)[0]
    for i, t in enumerate(R60_STALLS):
        b.add(t, 22 + i * 3, 20, L.state_r60(t, i % 2 == 0))
    return b


def lay_street(z):
    b = L.Builder(z)
    road_rows(b, [44, 46], 12, 64)
    x = 12
    for t in R60_SHOPS:
        b.add(t, x, 48, L.state_r60(t, True))
        x += L.size_of(t)[0]
    return b


def lay_corner_shop(z):
    b = L.Builder(z)
    road_rows(b, [44, 46], 20, 40)
    road_cols(b, [42, 44], 44, 56)
    b.add("r60_dessert_house", 38, 48, L.state_r60("r60_dessert_house", True))
    return b


def lay_workshops(z):
    b = L.Builder(z)
    road_rows(b, [44, 46], 24, 56)
    b.add("r60_pottery", 30, 48, L.state_r60("r60_pottery", True))
    b.add("r60_carpenter", 36, 48, L.state_r60("r60_carpenter", True))
    return b


def lay_market(z):
    b = L.Builder(z)
    pos = [(32, 40), (36, 40), (32, 44), (36, 44)]
    for (x, y), t in zip(pos, R60_STALLS):
        b.add(t, x, y, L.state_r60(t, True))
    return b


def lay_stalls_corner(z):
    b = L.Builder(z)
    road_rows(b, [44, 46], 24, 44)
    road_cols(b, [46, 48], 44, 56)
    pos = [("r60_lemonade_cart", 34, 48, True), ("r60_flower_cart", 38, 48, True),
           ("r60_fish_stall", 44, 50, True), ("r60_vegetable_stall", 44, 54, True)]
    for t, x, y, right in pos:
        b.add(t, x, y, L.state_r60(t, right))
    return b


def lay_stalls_plaza(z):
    b = L.Builder(z)
    for y in (42, 44, 46):
        for x in (34, 36, 38, 40):
            b.add_road(x, y)
    b.add("r56_cafe", 36, 48, L.state_r56("r56_cafe", True, 0))
    b.add("r56_grocery", 30, 44, L.state_r56("r56_grocery", True, 0))
    b.add("r56_fish_shop", 42, 44, L.state_r56("r56_fish_shop", False, 0))
    b.add("r60_lemonade_cart", 34, 40, L.state_r60("r60_lemonade_cart", True))
    b.add("r60_flower_cart", 36, 40, L.state_r60("r60_flower_cart", True))
    b.add("r60_fish_stall", 38, 40, L.state_r60("r60_fish_stall", True))
    b.add("r60_vegetable_stall", 40, 40, L.state_r60("r60_vegetable_stall", True))
    return b


def lay_gap(z, with_stall):
    b = L.Builder(z)
    road_rows(b, [44, 46], 24, 40)
    road_cols(b, [42, 44], 44, 52)
    b.add("r60_dessert_house", 26, 48, L.state_r60("r60_dessert_house", True))
    b.add("r60_barber", 32, 48, L.state_r60("r60_barber", True))
    b.add("r60_wine_bar", 35, 48, L.state_r60("r60_wine_bar", True))
    if with_stall:
        b.add("r60_fish_stall", 30, 48, L.state_r60("r60_fish_stall", True))
    return b


def lay_mixed_block(z):
    b = L.Builder(z)
    road_rows(b, [40, 42], 10, 54)
    road_cols(b, [28, 30], 14, 38)
    road_cols(b, [28, 30], 44, 56)
    # 北侧沿街：R60 小铺 + R56 老铺
    b.add("r60_ice_cream", 12, 44, L.state_r60("r60_ice_cream", True))
    b.add("r60_barber", 15, 44, L.state_r60("r60_barber", True))
    b.add("r60_dessert_house", 18, 44, L.state_r60("r60_dessert_house", True))
    b.add("r60_clock_shop", 22, 44, L.state_r60("r60_clock_shop", True))
    b.add("r56_cafe", 32, 44, L.state_r56("r56_cafe", True, 0))
    b.add("r56_fish_shop", 36, 44, L.state_r56("r56_fish_shop", True, 1))
    b.add("r60_tailor", 40, 44, L.state_r60("r60_tailor", True))
    b.add("r60_herbalist", 44, 44, L.state_r60("r60_herbalist", True))
    b.add("r56_grocery", 49, 44, L.state_r56("r56_grocery", True, 2))
    # 南侧沿街（面向 +y：want_right=False）
    b.add("r60_shell_souvenir", 10, 36, L.state_r60("r60_shell_souvenir", False))
    b.add("r60_instrument_shop", 14, 36, L.state_r60("r60_instrument_shop", False))
    b.add("r56_bookstore", 18, 36, L.state_r56("r56_bookstore", False, 0))
    b.add("r60_pottery", 32, 35, L.state_r60("r60_pottery", False))
    b.add("r60_wine_bar", 38, 35, L.state_r60("r60_wine_bar", False))
    b.add("r60_carpenter", 44, 34, L.state_r60("r60_carpenter", False))
    # 住宅
    for i, x in enumerate([10, 16, 22, 32, 38, 44]):
        b.add(H6[i % len(H6)], x, 24, 0)
    for i, x in enumerate([18, 24]):
        b.add(H6[(i + 2) % len(H6)], x, 14, 0)
    # 后排小屋与两摊
    for i, (t, x, y) in enumerate([("r60_lemonade_cart", 34, 50), ("r60_flower_cart", 38, 50),
                                    ("r60_fish_stall", 40, 52), ("r60_vegetable_stall", 34, 54)]):
        b.add(t, x, y, L.state_r60(t, True))
    return b


def lay_town(z):
    b = L.Builder(z)
    road_rows(b, [20, 22], 10, 46)
    road_rows(b, [40, 42], 8, 66)
    road_rows(b, [64, 66], 8, 66)
    road_cols(b, [28, 30], 14, 38)
    road_cols(b, [28, 30], 44, 62)
    road_cols(b, [28, 30], 68, 70)
    road_cols(b, [54, 56], 14, 38)
    road_cols(b, [54, 56], 44, 62)
    road_cols(b, [54, 56], 68, 70)
    plan = [("r60_seafood_restaurant", 10, 44), ("r60_ice_cream", 16, 44), ("r60_wine_bar", 19, 44),
            ("r60_dessert_house", 24, 44), ("r60_tailor", 32, 44), ("r60_barber", 36, 44),
            ("r60_herbalist", 39, 44), ("r60_clock_shop", 44, 44), ("r60_instrument_shop", 48, 44),
            ("r60_pottery", 58, 44), ("r60_shell_souvenir", 63, 44)]
    for nm, x, y in plan:
        b.add(nm, x, y, L.state_r60(nm, True))
    b.add("r60_carpenter", 58, 58, L.state_r60("r60_carpenter", False))
    r56 = [("r56_flower_shop", 10, 59, False), ("r56_cafe", 15, 60, False),
           ("r56_fish_shop", 19, 60, False), ("r56_fruit_shop", 23, 60, False),
           ("r56_grocery", 20, 36, False), ("r56_bookstore", 46, 36, False)]
    for i, (nm, x, y, right) in enumerate(r56):
        b.add(nm, x, y, L.state_r56(nm, right, i % 3))
    for i, nm in enumerate(R60_STALLS):
        b.add(nm, 12 + i * 3, 51, L.state_r60(nm, i % 2 == 0))
    slots = [(x, 14) for x in (18, 24)]
    for y in (24, 34):
        for x in (10, 16, 22, 32, 38, 44):
            slots.append((x, y))
    for x in (10, 16, 22, 32, 38, 44):
        slots.append((x, 58))
    for x in (10, 16, 22, 32, 38, 44, 58, 64):
        slots.append((x, 68))
    for x in (30, 36, 42, 48, 54, 60):
        slots.append((x, 74))
    hi = 0
    for x, y in slots:
        if len([it for it in b.items if L.classify(it["buildingName"]) == "houses"]) >= 38:
            break
        if b.add(H6[hi % len(H6)], x, y, 0):
            hi += 1
    road_cells = b.road_cells()
    cands = []
    if len([it for it in b.items if L.classify(it["buildingName"]) == "houses"]) < 38:
        for x in range(4, C.GRID_W - 6):
            for y in range(10, C.GRID_H - 6):
                if not b.free(x, y, 6, 6):
                    continue
                d = min(abs(x + 3 - rx) + abs(y + 3 - ry) for rx, ry in road_cells)
                cands.append((d, -(x + y), x, y))
        cands.sort()
        for d, _, x, y in cands:
            if len([it for it in b.items if L.classify(it["buildingName"]) == "houses"]) >= 38:
                break
            if b.add(H6[hi % len(H6)], x, y, 0):
                hi += 1
    # 补种 R58 新树，不占建筑数
    tree_cands = []
    for x in range(4, C.GRID_W - 3):
        for y in range(10, C.GRID_H - 3):
            if b.free(x, y, 2, 2):
                d = min(abs(x + 1 - rx) + abs(y + 1 - ry) for rx, ry in road_cells)
                if 2 <= d <= 12:
                    tree_cands.append((d, x, y))
    tree_cands.sort()
    placed_trees = 0
    used = []
    for d, x, y in tree_cands:
        t = R58_TREES[placed_trees % len(R58_TREES)]
        w, h = L.size_of(t)
        if b.free(x, y, w, h) and all(math.hypot(x - ux, y - uy) > 5 for ux, uy in used):
            if b.add(t, x, y, 0):
                used.append((x, y))
                placed_trees += 1
                if placed_trees >= 28:
                    break
    return b


def random_roads(b, rng):
    mode = rng.choice(["grid", "T", "L", "grid"])
    hy = rng.choice([36, 40, 44, 48, 52])
    hy2 = hy + rng.choice([18, 20, 22])
    hx0 = rng.choice([18, 22, 26])
    hx1 = rng.choice([52, 56, 60])
    road_rows(b, [hy, hy + 2] if rng.random() < 0.6 else [hy], hx0, hx1)
    if mode in ("grid", "T") and hy2 < 72:
        road_rows(b, [hy2, hy2 + 2] if rng.random() < 0.5 else [hy2], hx0, hx1)
    vx = rng.choice([34, 40, 46, 52, 58])
    vy0 = max(14, hy - rng.choice([10, 12, 14]))
    vy1 = min(80, (hy2 if mode in ("grid", "T") and hy2 < 72 else hy) + 4)
    road_cols(b, [vx, vx + 2] if rng.random() < 0.5 else [vx], vy0, vy1)
    return hy, vx


def lay_random(seed, z):
    rng = random.Random(seed)
    b = L.Builder(z)
    random_roads(b, rng)
    road_cells = []
    for it in b.items:
        if it["buildingName"] == "Road_01":
            for dx in range(2):
                for dy in range(2):
                    road_cells.append((it["gridX"] + dx, it["gridY"] + dy))
    pool = R60_SHOPS * 3 + R60_STALLS + R56 * 2 + H6 * 3 + H8[:1]
    target = rng.randint(22, 32)
    free_quota = max(2, target // 5)
    free_placed = 0
    placed_names = []
    attempts = 0
    for _ in range(4000):
        if len(placed_names) >= target:
            break
        attempts += 1
        nm = rng.choice(pool)
        w, h = L.size_of(nm)
        is_free = free_placed < free_quota and rng.random() < 0.35
        if is_free:
            x = rng.randint(6, 76 - w)
            y = rng.randint(10, 88 - h)
            if not b.free(x, y, w, h):
                continue
            rot = 0
            if nm in R60_SHOPS or nm in R60_STALLS:
                rot = L.state_r60(nm, rng.random() < 0.5)
            elif nm in R56:
                rot = L.state_r56(nm, rng.random() < 0.5, rng.randrange(3))
        else:
            rx, ry = rng.choice(road_cells)
            if rng.random() < 0.5:
                x = rx + rng.randint(-w + 1, 0)
                y = ry + 1
                want_right = True
            else:
                x = rx + 1
                y = ry + rng.randint(-h + 1, 0)
                want_right = False
            if not b.free(x, y, w, h):
                continue
            rot = 0
            if nm in R60_SHOPS or nm in R60_STALLS:
                rot = L.state_r60(nm, want_right)
            elif nm in R56:
                rot = L.state_r56(nm, want_right, rng.randrange(3))
        if b.add(nm, x, y, rot):
            placed_names.append(nm)
            if is_free:
                free_placed += 1
    tree_pool = R58_TREES * 2 + ["r55_tree_orange_2x2", "r55_tree_broadleaf_2x2", "r55_bush_a_1x1", "r55_bush_b_1x1", "r55_bush_c_1x1"]
    for _ in range(rng.randint(10, 22)):
        nm = rng.choice(tree_pool)
        w, h = L.size_of(nm)
        x = rng.randint(6, 76 - w)
        y = rng.randint(10, 84 - h)
        if b.free(x, y, w, h):
            b.add(nm, x, y, rng.randrange(3) if nm.startswith("r55_tree") or nm.startswith("r55_bush") else 0)
    return b, {"seed": seed, "attempts": attempts, "placed": len(placed_names), "freePlaced": free_placed}


def main():
    out = {}
    for name, fn in [
        ("gallery_16", lay_gallery),
        ("street_straight_r60", lay_street),
        ("corner_shop_r60", lay_corner_shop),
        ("workshops_r60", lay_workshops),
        ("market_4stalls", lay_market),
        ("stalls_corner", lay_stalls_corner),
        ("stalls_plaza", lay_stalls_plaza),
        ("gap_before", lambda z: lay_gap(z, False)),
        ("gap_after", lambda z: lay_gap(z, True)),
        ("mixed_block", lay_mixed_block),
        ("town_60_buildings", lay_town),
    ]:
        b = fn(Z)
        r = finish(b, name)
        out[name] = r
        print(f"{name:20s} counts={r['counts']} vio={r['violations']} bad={r['badCells']} {r['violationSample']}")
    seeds = {}
    for i in range(20):
        seed = 5601 + i
        b, meta = lay_random(seed, Z)
        r = finish(b, f"random_{seed}")
        r["meta"] = meta
        out[f"random_{seed}"] = r
        seeds[f"random_{seed}"] = {"counts": r["counts"], "violations": r["violations"], "meta": meta}
        print(f"random_{seed} counts={r['counts']} vio={r['violations']} bad={r['badCells']}")
    for key in sorted(C.ASSETS):
        a = C.ASSETS[key]
        tag = a["tag"]
        sb = L.Builder(Z)
        ok = sb.add(tag, 36, 44, L.state_r60(tag, True))
        r = finish(sb, f"single_{key}_{tag}", "单项同尺度图鉴")
        out[f"single_{key}"] = r
        if not ok:
            print("single fail", tag)
    (C.EVAL / "layout_summary.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
