# -*- coding: utf-8 -*-
"""R58 新样本：同种子 5601-5620 重新随机（新地形判定 + 新树种池，迎客松退出）、
多树种混排展示、紧贴岩边合法位测试。所有输出用 R58Zoning 同一判定复验。"""
import json
import math
import random
from collections import Counter

from config import GEN, REVISED, EVAL, GRID_W, GRID_H, cell_corner_world
from sizes import SIZES, R58_TREES, size_of, OLD_PINE
from zoning import get_zoning
from audit_layouts import audit_layout

SHOPS = ["r56_flower_shop", "r56_cafe", "r56_fish_shop", "r56_fruit_shop", "r56_grocery", "r56_bookstore"]
SRC_RIGHT = {"r56_flower_shop": True, "r56_cafe": False, "r56_fish_shop": False,
             "r56_fruit_shop": True, "r56_grocery": True, "r56_bookstore": True}
VARIANTS = 3
HOUSES = ["r54_blue_house_6x6", "r54_green_house_6x6", "r54_garden_house_8x8",
          "r54_bakery_6x6", "r53_warp04_6x6", "r53_warp04_8x8"]
NEW_TREES = list(R58_TREES.keys())
OLD_TREES = ["r55_tree_broadleaf_2x2", "r55_tree_orange_2x2", "r55_tree_broadleaf_large_3x3"]
PROP_POOL = NEW_TREES * 2 + OLD_TREES + ["r55_bush_a_1x1", "r55_bush_b_1x1", "r55_bush_c_1x1", "r55_lamp_1x1"]


def item(name, x, y, rot=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": 3, "timer": 10.0,
            "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": rot}


def state_for(name, want_right, variant=0):
    o = 0 if want_right == SRC_RIGHT[name] else 1
    return o + 2 * (variant % VARIANTS)


class Builder:
    def __init__(self, z=None):
        self.z = z or get_zoning()
        self.items = []
        self.occ = set()

    def free(self, x, y, w, h):
        if x < 0 or y < 0 or x + w > GRID_W or y + h > GRID_H:
            return False
        for dx in range(w):
            for dy in range(h):
                if (x + dx, y + dy) in self.occ or not self.z.cell_ok(x + dx, y + dy):
                    return False
        return True

    def add(self, name, x, y, rot=0, quiet=True):
        if name == "Road_01" and any(it["buildingName"] == "Road_01" and it["gridX"] == x and it["gridY"] == y for it in self.items):
            return True
        w, h = size_of(name)
        if not self.free(x, y, w, h):
            return False
        self.items.append(item(name, x, y, rot))
        for dx in range(w):
            for dy in range(h):
                self.occ.add((x + dx, y + dy))
        return True


def road_rows(b, x0, x1, ys):
    for y in ys:
        for x in range(x0, x1 + 1, 2):
            b.add("Road_01", x, y)


def road_cols(b, y0, y1, xs):
    for x in xs:
        for y in range(y0, y1 + 1, 2):
            b.add("Road_01", x, y)


def random_roads(b, rng):
    mode = rng.choice(["grid", "T", "L", "grid"])
    hy = rng.choice([36, 40, 44, 48, 52])
    hy2 = hy + rng.choice([18, 20, 22])
    hx0 = rng.choice([18, 22, 26])
    hx1 = rng.choice([52, 56, 60])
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


def lay_random(seed, z):
    rng = random.Random(seed)
    b = Builder(z)
    random_roads(b, rng)
    road_cells = []
    for it in b.items:
        if it["buildingName"] == "Road_01":
            for dx in range(2):
                for dy in range(2):
                    road_cells.append((it["gridX"] + dx, it["gridY"] + dy))
    pool = SHOPS * 3 + HOUSES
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
            x = rng.randint(8, 74 - w)
            y = rng.randint(8, 88 - h)
            if not b.free(x, y, w, h):
                continue
            rot = state_for(nm, rng.random() < 0.5, rng.randrange(VARIANTS)) if nm in SHOPS else 0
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
            rot = state_for(nm, want_right, rng.randrange(VARIANTS)) if nm in SHOPS else 0
        if b.add(nm, x, y, rot):
            placed += 1
            if is_free:
                free_placed += 1
    # 树木与装饰：新 8 种 + 现有树种（迎客松已退出随机池）
    for _ in range(rng.randint(10, 24)):
        nm = rng.choice(PROP_POOL)
        w, h = SIZES[nm]
        x = rng.randint(8, 74 - w)
        y = rng.randint(8, 86 - h)
        if b.free(x, y, w, h):
            b.add(nm, x, y, rng.randrange(VARIANTS) if nm.startswith("r55_tree") else 0)
    return b.items


def make_multi_tree_mix(z):
    """修订后的 60 栋小镇 + 补种缺少的新树种，得到 8 种新树同屏混排。"""
    rev = json.loads((REVISED / "town60_mixed_rev.json").read_text(encoding="utf-8"))["buildings"]
    b = Builder(z)
    b.items = [dict(it) for it in rev]
    for it in b.items:
        w, h = size_of(it["buildingName"])
        for dx in range(w):
            for dy in range(h):
                b.occ.add((it["gridX"] + dx, it["gridY"] + dy))
    have = Counter(it["buildingName"] for it in b.items)
    missing = [nm for nm in NEW_TREES if have.get(nm, 0) == 0 and nm != "r58_tree_round_2x2"]
    added = []
    def try_place(nm, count, near=(4.2, 1.6)):
        w, h = size_of(nm)
        placed = 0
        cands = []
        for x in range(4, GRID_W - w):
            for y in range(4, GRID_H - h):
                if not b.free(x, y, w, h):
                    continue
                cx, cy = cell_corner_world(x + w * 0.5, y + h * 0.5)
                d = math.hypot(cx - near[0], cy - near[1])
                cands.append((d, x, y))
        cands.sort()
        chosen = []
        for d, x, y in cands:
            if placed >= count:
                break
            cx, cy = cell_corner_world(x + w * 0.5, y + h * 0.5)
            if any(math.hypot(cx - ox, cy - oy) < 0.9 for ox, oy in chosen):
                continue
            if b.add(nm, x, y, 0):
                placed += 1
                chosen.append((cx, cy))
                added.append((nm, x, y))
        return placed
    for nm in missing:
        try_place(nm, 2)
    # 已有圆冠阔叶（含旧松位）与橙子/阔叶保持原位；再补一株橡树与两株红枫/柏树靠近中心便于镜头辨认
    for nm, cnt in [("r58_tree_oak_3x3", 1), ("r58_tree_maple_1x1", 2), ("r58_tree_cypress_1x1", 2), ("r58_tree_round_2x2", 1)]:
        try_place(nm, cnt)
    return b.items, added


def make_edge_snug(z):
    """紧贴岩边/岸边仍合法的位置：1x1、2x2、3x3、4x4、6x6 与一段路。"""
    b = Builder(z)
    def is_perimeter(x, y):
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < GRID_W and 0 <= ny < GRID_H and not z.cell_ok(nx, ny):
                return True
        return False
    # 1x1 沿边一圈取分散点
    per = []
    for x in range(GRID_W):
        for y in range(GRID_H):
            if z.cell_ok(x, y) and is_perimeter(x, y):
                wx, wy = cell_corner_world(x, y)
                per.append((wx, wy, x, y))
    picked = []
    for wx, wy, x, y in sorted(per):
        if all(math.hypot(wx - px, wy - py) > 1.6 for px, py, *_ in picked):
            picked.append((wx, wy, x, y))
    small_items = ["r58_tree_maple_1x1", "r58_tree_cypress_1x1", "r57_planter_1x1", "r55_lamp_1x1"]
    for i, (wx, wy, x, y) in enumerate(picked):
        if i % 2 == 0:
            b.add(small_items[(i // 2) % len(small_items)], x, y)
    # 大的贴边放置：找最贴近边界的合法起点（中心格离非可建格最近）
    def snug_start(w, h, want_side):
        best = []
        for x in range(0, GRID_W - w + 1):
            for y in range(0, GRID_H - h + 1):
                if not b.free(x, y, w, h):
                    continue
                if not any(z.cell_ok(x + dx, y + dy) for dx in (0, w - 1) for dy in (0, h - 1)):
                    continue
                # 至少一格与不可建格共边
                touch = False
                for dx in range(w):
                    for dy in range(h):
                        if is_perimeter(x + dx, y + dy):
                            touch = True
                if not touch:
                    continue
                wx, wy = cell_corner_world(x + w * 0.5, y + h * 0.5)
                if want_side == "e" and not (wx > 7.5 and -1.2 < wy < 1.6):
                    continue
                if want_side == "n" and not (wy > 3.2):
                    continue
                if want_side == "w" and not (wx < 0.2):
                    continue
                if want_side == "s" and not (wy < -1.2):
                    continue
                best.append((math.hypot(wx - 4.0, wy - 1.2), x, y))
        best.sort()
        return best
    for nm, side in [("r56_cafe", "e"), ("r54_blue_house_6x6", "n"), ("r56_bookstore", "w"), ("r54_green_house_6x6", "s")]:
        w, h = SIZES[nm]
        cands = snug_start(w, h, side)
        if cands:
            _, x, y = cands[0]
            b.add(nm, x, y, 0)
    for nm, side in [("r58_tree_oak_3x3", "e"), ("r58_tree_palm_2x2", "n"), ("r58_tree_pink_2x2", "w"),
                     ("r58_tree_lemon_2x2", "s"), ("r58_tree_round_2x2", "e"), ("r58_tree_jacaranda_2x2", "n")]:
        w, h = SIZES[nm]
        cands = snug_start(w, h, side)
        if cands:
            _, x, y = cands[0]
            b.add(nm, x, y, 0)
    return b.items


def main():
    z = get_zoning()
    summary = {}
    for i in range(20):
        seed = 5601 + i
        items = lay_random(seed, z)
        name = f"random_{seed}"
        r = audit_layout(z, name, {"buildings": items})
        c = Counter(it["buildingName"] for it in items)
        news = sum(v for k, v in c.items() if k.startswith("r58_tree"))
        summary[name] = {"seed": seed, "total": len(items), "r58Trees": news, "oldPine": c.get(OLD_PINE, 0),
                         "violations": r["violationCount"], "badCells": r["badCellCount"],
                         "species": {k: v for k, v in c.items() if k.startswith("r58_tree")},
                         "roads": c.get("Road_01", 0)}
        (GEN / (name + ".json")).write_text(json.dumps({"version": 1, "buildings": items}, ensure_ascii=False, indent=1), encoding="utf-8")
        print(f"{name}: total={len(items):3d} r58Trees={news:2d} pine={c.get(OLD_PINE,0)} vio={r['violationCount']} bad={r['badCellCount']}")
    mix, added = make_multi_tree_mix(z)
    (GEN / "r58_multi_tree_mix.json").write_text(json.dumps({"version": 1, "buildings": mix}, ensure_ascii=False, indent=1), encoding="utf-8")
    r = audit_layout(z, "r58_multi_tree_mix", {"buildings": mix})
    c = Counter(it["buildingName"] for it in mix)
    summary["r58_multi_tree_mix"] = {"total": len(mix), "added": added, "violations": r["violationCount"],
                                     "species": {k: v for k, v in c.items() if k.startswith("r58_tree") or k == OLD_PINE or k.startswith("r55_tree")}}
    print("multi_tree_mix: total", len(mix), "added", len(added), "vio", r["violationCount"], "species", summary["r58_multi_tree_mix"]["species"])
    snug = make_edge_snug(z)
    (GEN / "r58_edge_snug.json").write_text(json.dumps({"version": 1, "buildings": snug}, ensure_ascii=False, indent=1), encoding="utf-8")
    r = audit_layout(z, "r58_edge_snug", {"buildings": snug})
    summary["r58_edge_snug"] = {"total": len(snug), "violations": r["violationCount"], "names": sorted(set(it["buildingName"] for it in snug))}
    print("edge_snug: total", len(snug), "vio", r["violationCount"], "items", Counter(it["buildingName"] for it in snug))
    (EVAL / "r58_gen_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
