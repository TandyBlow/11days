# -*- coding: utf-8 -*-
"""R61 布局生成：基于共用 Town60/Town100 样本手加装饰（仅新增 r61 条目），
并生成 32 款图鉴、四组场景、庭院/商业街/公园/私家庭院与栅栏石墙拼接测试布局。"""
import copy
import json
import math
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r60"))
import layoutlib as L
from zoning import get_zoning

SIM = ROOT / "_simshots/r61"
SHARED = SIM / "shared"
OUT = SIM / "layouts"
OUT.mkdir(parents=True, exist_ok=True)
Z = get_zoning()

R59_SIZES = {
    "r59_fisher_cottage": (3, 3), "r59_white_stone_cottage": (3, 3), "r59_flower_vine_cabin": (4, 4),
    "r59_shell_cottage": (4, 4), "r59_lemon_courtyard": (6, 6), "r59_sunflower_farmhouse": (6, 6),
    "r59_hydrangea_house": (5, 5), "r59_grape_courtyard": (6, 6), "r59_duplex_house": (6, 6),
    "r59_color_terrace": (6, 4), "r59_sea_breeze_apartment": (5, 5), "r59_corner_apartment": (5, 5),
    "r59_wisteria_villa": (7, 7), "r59_seaview_mansion": (8, 8), "r59_rose_manor": (8, 8),
    "r59_knight_manor": (8, 8),
}
L.SIZES.update(R59_SIZES)

R61 = {
    "r61_rose_arch": (2, 1), "r61_wisteria_trellis": (3, 2), "r61_hydrangea_bush": (1, 1),
    "r61_sunflower_bed": (2, 1), "r61_lavender_field": (2, 2), "r61_pot_plants": (1, 1),
    "r61_fence_white": (1, 1), "r61_lemon_pot": (1, 1), "r61_red_mailbox": (1, 1),
    "r61_wood_signpost": (1, 1), "r61_notice_board": (2, 1), "r61_drinking_fountain": (1, 1),
    "r61_bike_rack": (2, 1), "r61_street_lamp": (1, 1), "r61_news_kiosk": (2, 2),
    "r61_stone_wall": (1, 1), "r61_cafe_table": (2, 2), "r61_clothesline": (2, 1),
    "r61_picnic_mat": (2, 2), "r61_wooden_swing": (2, 2), "r61_kids_slide": (3, 2),
    "r61_seesaw": (2, 1), "r61_outdoor_easel": (1, 1), "r61_garden_rocker": (1, 1),
    "r61_octagon_gazebo": (3, 3), "r61_waterlily_pond": (3, 3), "r61_stone_well": (2, 2),
    "r61_angel_statue": (2, 2), "r61_sundial": (1, 1), "r61_windmill": (2, 2),
    "r61_birdbath": (1, 1), "r61_koi_pool": (3, 2),
}
# 焦点测试用 R58 树木尺寸（校验器只读尺寸）
R61.update({"r58_tree_cypress_1x1": (1, 1), "r58_tree_maple_1x1": (1, 1),
            "r58_tree_jacaranda_2x2": (2, 2), "r58_tree_lemon_2x2": (2, 2),
            "r58_tree_palm_2x2": (2, 2), "r58_tree_pink_2x2": (2, 2),
            "r58_tree_round_2x2": (2, 2), "r58_tree_oak_3x3": (3, 3)})
R59_SWAP = {"r59_color_terrace"}
TILE_TAGS = {"r61_fence_white", "r61_stone_wall"}

GARDEN = ["r61_rose_arch", "r61_wisteria_trellis", "r61_hydrangea_bush", "r61_sunflower_bed",
          "r61_lavender_field", "r61_pot_plants", "r61_fence_white", "r61_lemon_pot"]
STREET = ["r61_red_mailbox", "r61_wood_signpost", "r61_notice_board", "r61_drinking_fountain",
          "r61_bike_rack", "r61_street_lamp", "r61_news_kiosk", "r61_stone_wall"]
LIFE = ["r61_cafe_table", "r61_clothesline", "r61_picnic_mat", "r61_wooden_swing",
        "r61_kids_slide", "r61_seesaw", "r61_outdoor_easel", "r61_garden_rocker"]
COURT = ["r61_octagon_gazebo", "r61_waterlily_pond", "r61_stone_well", "r61_angel_statue",
         "r61_sundial", "r61_windmill", "r61_birdbath", "r61_koi_pool"]
ALL61 = GARDEN + STREET + LIFE + COURT


def size_of(name, rot=0):
    if name in R61:
        return R61[name]
    if name in L.SIZES:
        w, h = L.SIZES[name]
        if name in R59_SWAP and (rot & 1) == 1:
            return h, w
        return w, h
    return L.size_of(name)


def item(name, x, y, rot=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": 3, "timer": 10.0,
            "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": rot}


class Scene:
    def __init__(self, base_items=None):
        self.items = []
        self.occ = {}
        if base_items:
            for it in base_items:
                self._put(it)

    def _put(self, it):
        w, h = size_of(it["buildingName"], it.get("rotation", 0))
        self.items.append(it)
        for dx in range(w):
            for dy in range(h):
                self.occ[(it["gridX"] + dx, it["gridY"] + dy)] = it["buildingName"]

    def free(self, x, y, w, h, margin=0):
        if x < margin or y < margin or x + w > 100 - margin or y + h > 130 - margin:
            return False
        for dx in range(w):
            for dy in range(h):
                cx, cy = x + dx, y + dy
                if (cx, cy) in self.occ or not Z.cell_ok(cx, cy):
                    return False
        return True

    def add(self, name, x, y, rot=0):
        w, h = size_of(name, rot)
        if not self.free(x, y, w, h):
            return False
        self._put(item(name, x, y, rot))
        return True

    def road_cells(self):
        s = set()
        for it in self.items:
            if it["buildingName"] == "Road_01":
                for dx in range(2):
                    for dy in range(2):
                        s.add((it["gridX"] + dx, it["gridY"] + dy))
        return s

    def place_near(self, name, ax, ay, rot=0, max_r=60, road_adj=False, open_bonus=0.0):
        w, h = size_of(name, rot)
        roads = self.road_cells() if road_adj else None
        best = None
        for y in range(2, 130 - h - 2):
            for x in range(2, 100 - w - 2):
                if not self.free(x, y, w, h):
                    continue
                if road_adj:
                    ok = False
                    for dx in range(-1, w + 1):
                        for dy in (-1, h):
                            if (x + dx, y + dy) in roads or (dx in (0, w - 1) and (y + dy) in roads):
                                ok = True
                    if not ok:
                        for dy in range(h):
                            if (x - 1, y + dy) in roads or (x + w, y + dy) in roads:
                                ok = True
                    if not ok:
                        continue
                cx, cy = x + w * 0.5, y + h * 0.5
                d = abs(cx - ax) + abs(cy - ay)
                if d > max_r:
                    continue
                score = d - open_bonus * self._openness(x, y, w, h)
                if best is None or score < best[0]:
                    best = (score, x, y)
        if best is None:
            return None
        ok = self.add(name, best[1], best[2], rot)
        return (best[1], best[2]) if ok else None

    def _openness(self, x, y, w, h):
        n = 0
        for dx in range(-2, w + 2):
            for dy in range(-2, h + 2):
                cx, cy = x + dx, y + dy
                if 0 <= cx < 100 and 0 <= cy < 130 and (cx, cy) not in self.occ and Z.cell_ok(cx, cy):
                    n += 1
        return n

    def add_run(self, tag, cells, isolated_rot=0):
        cells = list(cells)
        for (x, y) in cells:
            mask = 0
            if (x + 1, y) in cells: mask |= 1
            if (x, y + 1) in cells: mask |= 2
            if (x - 1, y) in cells: mask |= 4
            if (x, y - 1) in cells: mask |= 8
            rot = isolated_rot if mask == 0 else 0
            if not self.add(tag, x, y, rot):
                return False
        return True


def load_base(town):
    return json.load(open(SHARED / town / "layout.json", encoding="utf-8-sig"))["buildings"]


def save(name, sc):
    p = OUT / (name + ".json")
    L.save_layout(p, sc.items)
    return p


def road_row_cells(sc, y0, x0, x1):
    return [(x, y0) for x in range(x0, x1 + 1)]


def decorate_town60():
    base = load_base("Town60")
    sc = Scene(base)
    log = {}
    # 主街/广场沿线街灯（双头街灯）与街道组
    for (ax, ay) in [(24, 50), (36, 50), (24, 61), (36, 61), (20, 40), (40, 40), (20, 70), (46, 70), (50, 56), (60, 44)]:
        r = sc.place_near("r61_street_lamp", ax, ay, road_adj=True, max_r=12)
        log.setdefault("r61_street_lamp", []).append(r)
    # 广场四角与主街：街道组其余
    for tag, ax, ay in [("r61_red_mailbox", 26, 61), ("r61_wood_signpost", 36, 50), ("r61_notice_board", 36, 60),
                        ("r61_drinking_fountain", 25, 50), ("r61_bike_rack", 36, 51), ("r61_news_kiosk", 35, 62),
                        ("r61_stone_wall", 24, 70)]:
        r = sc.place_near(tag, ax, ay, max_r=30)
        log.setdefault(tag, []).append(r)
    # 公园/草坪：花园组 + 生活组
    for tag, ax, ay in [("r61_rose_arch", 44, 56), ("r61_wisteria_trellis", 46, 56), ("r61_hydrangea_bush", 40, 56),
                        ("r61_sunflower_bed", 42, 53), ("r61_lavender_field", 44, 47), ("r61_pot_plants", 36, 53),
                        ("r61_lemon_pot", 24, 56), ("r61_birdbath", 46, 44)]:
        r = sc.place_near(tag, ax, ay, max_r=40, road_adj=False)
        log.setdefault(tag, []).append(r)
    for tag, ax, ay in [("r61_cafe_table", 26, 46), ("r61_clothesline", 14, 44), ("r61_picnic_mat", 40, 44),
                        ("r61_wooden_swing", 12, 34), ("r61_kids_slide", 44, 36), ("r61_seesaw", 46, 37),
                        ("r61_outdoor_easel", 36, 44), ("r61_garden_rocker", 15, 44)]:
        r = sc.place_near(tag, ax, ay, max_r=40)
        log.setdefault(tag, []).append(r)
    # 庭院组：大块留白区
    for tag, ax, ay in [("r61_octagon_gazebo", 44, 57), ("r61_waterlily_pond", 46, 47), ("r61_stone_well", 37, 53),
                        ("r61_angel_statue", 40, 57), ("r61_sundial", 45, 56), ("r61_windmill", 48, 56),
                        ("r61_koi_pool", 47, 52)]:
        r = sc.place_near(tag, ax, ay, max_r=45, open_bonus=0.05)
        log.setdefault(tag, []).append(r)
    # 栅栏围合小院（直角 + 直段 + 门口缺口），放在 (38,44) 附近找 8x7 空地
    fx = fy = None
    for y in range(44, 60):
        for x in range(36, 52):
            cells = [(x + i, y) for i in range(7)] + [(x, y + j) for j in range(1, 5)] + [(x + 6, y + j) for j in range(1, 5)] + [(x + i, y + 5) for i in range(0, 3)] + [(x + i, y + 5) for i in range(4, 7)]
            if all(sc.free(cx, cy, 1, 1) for cx, cy in cells):
                fx, fy = x, y
                break
        if fx is not None:
            break
    if fx is not None:
        cells_f = [(fx + i, fy) for i in range(7)] + [(fx, fy + j) for j in range(1, 5)] + [(fx + 6, fy + j) for j in range(1, 5)] + [(fx + i, fy + 5) for i in range(0, 3)] + [(fx + i, fy + 5) for i in range(4, 7)]
        ok = sc.add_run("r61_fence_white", cells_f)
        log["fence_run"] = {"origin": [fx, fy], "cells": len(cells_f), "ok": ok}
    # 石墙短段 + 十字
    wx, wy = None, None
    for y in range(44, 60):
        for x in range(36, 52):
            cells = [(x + i, y) for i in range(4)] + [(x + 6, y), (x + 7, y), (x + 6, y + 1), (x + 8, y), (x + 7, y - 1)]
            if all(sc.free(cx, cy, 1, 1) for cx, cy in cells):
                wx, wy = x, y
                break
        if wx is not None:
            break
    if wx is not None:
        cells_w = [(wx + i, wy) for i in range(4)] + [(wx + 6, wy), (wx + 7, wy), (wx + 6, wy + 1), (wx + 8, wy), (wx + 7, wy - 1)]
        ok = sc.add_run("r61_stone_wall", cells_w)
        log["wall_run"] = {"origin": [wx, wy], "cells": len(cells_w), "ok": ok}
    # 额外几盏街灯
    for (ax, ay) in [(12, 50), (52, 50), (56, 61), (12, 61), (30, 28), (50, 28)]:
        r = sc.place_near("r61_street_lamp", ax, ay, road_adj=True, max_r=10)
        log["r61_street_lamp"].append(r)
    save("town60_decor", sc)
    return sc, log


def decorate_town100():
    base = load_base("Town100")
    sc = Scene(base)
    log = {}
    for (ax, ay) in [(24, 50), (36, 50), (24, 61), (36, 61), (20, 40), (40, 40), (55, 60), (60, 40), (50, 70), (20, 70), (60, 80), (14, 60)]:
        r = sc.place_near("r61_street_lamp", ax, ay, road_adj=True, max_r=14)
        log.setdefault("r61_street_lamp", []).append(r)
    picks = [("r61_red_mailbox", 26, 61), ("r61_wood_signpost", 36, 50), ("r61_notice_board", 36, 60),
             ("r61_drinking_fountain", 25, 50), ("r61_bike_rack", 36, 51), ("r61_news_kiosk", 35, 62),
             ("r61_stone_wall", 24, 70), ("r61_rose_arch", 44, 56), ("r61_wisteria_trellis", 46, 56),
             ("r61_hydrangea_bush", 40, 56), ("r61_sunflower_bed", 42, 53), ("r61_lavender_field", 44, 47),
             ("r61_pot_plants", 36, 53), ("r61_lemon_pot", 24, 56), ("r61_birdbath", 46, 44),
             ("r61_cafe_table", 26, 46), ("r61_clothesline", 14, 44), ("r61_picnic_mat", 40, 44),
             ("r61_wooden_swing", 12, 34), ("r61_kids_slide", 44, 36), ("r61_seesaw", 46, 37),
             ("r61_outdoor_easel", 36, 44), ("r61_garden_rocker", 15, 44), ("r61_octagon_gazebo", 44, 57),
             ("r61_waterlily_pond", 46, 47), ("r61_stone_well", 37, 53), ("r61_angel_statue", 40, 57),
             ("r61_sundial", 45, 56), ("r61_windmill", 48, 56), ("r61_koi_pool", 47, 52)]
    for tag, ax, ay in picks:
        r = sc.place_near(tag, ax, ay, max_r=50, open_bonus=0.04 if tag in COURT else 0.0)
        log.setdefault(tag, []).append(r)
    # 短栅栏段
    for (fx, fy, n) in [(40, 44, 5), (56, 47, 4)]:
        cells = [(fx + i, fy) for i in range(n)]
        if all(sc.free(cx, cy, 1, 1) for cx, cy in cells):
            sc.add_run("r61_fence_white", cells)
            log.setdefault("fence_runs", []).append([fx, fy, n])
    save("town100_decor", sc)
    return sc, log


def group_scene(group, tags, anchors):
    base = load_base("Town60")
    sc = Scene(base)
    placed = {}
    for i, tag in enumerate(tags):
        ax, ay = anchors[i % len(anchors)]
        r = sc.place_near(tag, ax, ay, max_r=45, open_bonus=0.05)
        placed.setdefault(tag, []).append(r)
    # 每种再补一件
    for i, tag in enumerate(tags):
        ax, ay = anchors[(i * 2 + 1) % len(anchors)]
        r = sc.place_near(tag, ax + 3, ay + 2, max_r=45, open_bonus=0.03)
        placed[tag].append(r)
    if "r61_fence_white" in tags or "r61_stone_wall" in tags:
        tag = "r61_fence_white" if "r61_fence_white" in tags else "r61_stone_wall"
        x0, y0 = anchors[0]
        for y in range(y0, y0 + 14):
            found = False
            for x in range(x0, x0 + 14):
                cells = [(x + i, y) for i in range(5)] + [(x + 4, y + 1), (x + 4, y + 2), (x + 3, y + 2)]
                if all(sc.free(cx, cy, 1, 1) for cx, cy in cells):
                    sc.add_run(tag, cells)
                    placed.setdefault(tag + "_run", []).append([x, y])
                    found = True
                    break
            if found:
                break
    save("group_" + group, sc)
    return placed


def special_scenes():
    out = {}
    # 私家庭院：围栏 + 拱门缺口 + 花园组
    sc = Scene(load_base("Town60"))
    placed = {}
    arch = sc.place_near("r61_rose_arch", 42, 46, max_r=20)
    placed["r61_rose_arch"] = arch
    for tag, dx, dy in [("r61_wisteria_trellis", 5, -2), ("r61_hydrangea_bush", -1, 3), ("r61_sunflower_bed", 5, 4),
                        ("r61_lavender_field", 0, 8), ("r61_pot_plants", -2, 1), ("r61_lemon_pot", 6, 1),
                        ("r61_stone_well", 3, 6), ("r61_birdbath", 2, 2), ("r61_garden_rocker", -2, 6)]:
        placed[tag] = sc.place_near(tag, 42 + dx, 46 + dy, max_r=16, open_bonus=0.06)
    if arch is not None:
        # 拱门两侧栅栏段：拱门 2x1 占 (ax..ax+1, ay)；沿 +x 方向两边延伸留 1 格缺口
        ax, ay = arch
        left = [(ax - 1, ay), (ax - 2, ay), (ax - 3, ay)]
        right = [(ax + 2, ay), (ax + 3, ay), (ax + 4, ay)]
        if all(sc.free(x, y, 1, 1) for x, y in left + right):
            sc.add_run("r61_fence_white", left)
            sc.add_run("r61_fence_white", right)
            placed["fence_sides"] = [left, right]
    save("scene_private_garden", sc)
    out["scene_private_garden"] = placed

    # 住宅庭院：庭院组 + 围栏
    sc = Scene(load_base("Town60"))
    placed = {}
    for tag, ax, ay in [("r61_octagon_gazebo", 44, 46), ("r61_waterlily_pond", 48, 52), ("r61_stone_well", 40, 50),
                        ("r61_angel_statue", 42, 54), ("r61_sundial", 46, 54), ("r61_windmill", 50, 46),
                        ("r61_koi_pool", 44, 42), ("r61_birdbath", 39, 44), ("r61_cafe_table", 41, 48),
                        ("r61_garden_rocker", 45, 50)]:
        placed[tag] = sc.place_near(tag, ax, ay, max_r=30, open_bonus=0.06)
    # 石墙围角
    for y in range(44, 60):
        ok = False
        for x in range(38, 54):
            cells = [(x + i, y) for i in range(5)] + [(x, y + j) for j in range(1, 4)]
            if all(sc.free(cx, cy, 1, 1) for cx, cy in cells):
                sc.add_run("r61_stone_wall", cells)
                placed["stone_wall_corner"] = [x, y]
                ok = True
                break
        if ok:
            break
    save("scene_courtyard_house", sc)
    out["scene_courtyard_house"] = placed

    # 商业街：街道组沿主街 + 咖啡桌
    sc = Scene(load_base("Town60"))
    placed = {}
    for (ax, ay) in [(24, 50), (32, 50), (40, 50), (48, 50), (24, 61), (36, 61), (48, 61), (14, 60)]:
        placed.setdefault("r61_street_lamp", []).append(sc.place_near("r61_street_lamp", ax, ay, road_adj=True, max_r=10))
    for tag, ax, ay in [("r61_red_mailbox", 26, 50), ("r61_wood_signpost", 30, 50), ("r61_notice_board", 34, 50),
                        ("r61_drinking_fountain", 38, 50), ("r61_bike_rack", 42, 50), ("r61_news_kiosk", 46, 61),
                        ("r61_cafe_table", 25, 61), ("r61_cafe_table", 30, 61), ("r61_cafe_table", 34, 50),
                        ("r61_picnic_mat", 40, 61), ("r61_stone_wall", 52, 50)]:
        placed.setdefault(tag, []).append(sc.place_near(tag, ax, ay, max_r=16, road_adj=False))
    save("scene_commercial_street", sc)
    out["scene_commercial_street"] = placed

    # 公园：花园组 + 生活组
    sc = Scene(load_base("Town60"))
    placed = {}
    for tag, ax, ay in [("r61_rose_arch", 42, 46), ("r61_wisteria_trellis", 46, 46), ("r61_hydrangea_bush", 39, 45),
                        ("r61_sunflower_bed", 43, 43), ("r61_lavender_field", 47, 43), ("r61_pot_plants", 39, 48),
                        ("r61_lemon_pot", 49, 47), ("r61_birdbath", 44, 48), ("r61_picnic_mat", 41, 49),
                        ("r61_kids_slide", 46, 49), ("r61_seesaw", 44, 51), ("r61_wooden_swing", 40, 51),
                        ("r61_clothesline", 49, 50), ("r61_outdoor_easel", 42, 42), ("r61_garden_rocker", 48, 44),
                        ("r61_cafe_table", 45, 45)]:
        placed[tag] = sc.place_near(tag, ax, ay, max_r=24, open_bonus=0.07)
    save("scene_park", sc)
    out["scene_park"] = placed
    return out


def add_shape_near(sc, tag, shape, ax, ay, radius=30):
    for r in range(0, radius):
        for yy in range(ay - r, ay + r + 1):
            for xx in range(ax - r, ax + r + 1):
                if max(abs(xx - ax), abs(yy - ay)) != r:
                    continue
                cells = [(xx + dx, yy + dy) for dx, dy in shape]
                if all(sc.free(cx, cy, 1, 1) for cx, cy in cells) and len(set(cells)) == len(cells):
                    if sc.add_run(tag, cells):
                        return cells
    return None


SHAPES = {
    "isolated_x": [(0, 0)],
    "isolated_y": [(0, 0)],
    "end_px": [(0, 0), (1, 0)],
    "end_py": [(0, 0), (0, 1)],
    "straight_x": [(0, 0), (1, 0), (2, 0)],
    "straight_y": [(0, 0), (0, 1), (0, 2)],
    "m3": [(0, 0), (1, 0), (0, 1)],
    "m6": [(0, 0), (-1, 0), (0, 1)],
    "m9": [(0, 0), (1, 0), (0, -1)],
    "m12": [(0, 0), (-1, 0), (0, -1)],
    "m7": [(0, 0), (1, 0), (-1, 0), (0, 1)],
    "m11": [(0, 0), (1, 0), (0, 1), (0, -1)],
    "m13": [(0, 0), (1, 0), (-1, 0), (0, -1)],
    "m14": [(0, 0), (-1, 0), (0, 1), (0, -1)],
    "m15": [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)],
    "gap_a": [(0, 0), (1, 0)],
    "gap_b": [(3, 0), (4, 0)],
}
ORDER = ["isolated_x", "isolated_y", "end_px", "end_py", "straight_x", "straight_y",
         "m3", "m6", "m9", "m12", "m7", "m11", "m13", "m14", "m15", "gap_a", "gap_b"]


def build_splice():
    sc = Scene()
    tags = ["r61_fence_white", "r61_stone_wall"]
    anchors = [(14, 26), (26, 46)]
    placed = {}
    for ti, tag in enumerate(tags):
        ax, ay = anchors[ti]
        placed[tag] = {}
        for i, name in enumerate(ORDER):
            rot = 1 if name == "isolated_y" else 0
            gx = ax + (i % 6) * 7
            gy = ay + (i // 6) * 7
            cells = [(gx + dx, gy + dy) for dx, dy in SHAPES[name]]
            if "isolated" in name:
                ok = sc.add(tag, gx, gy, rot)
                placed[tag][name] = [(gx, gy)] if ok else None
            else:
                placed[tag][name] = add_shape_near(sc, tag, SHAPES[name], gx, gy, radius=12)
    # 门口缺口 + 拱门 + 街灯
    ax, ay = 14, 70
    arch = sc.place_near("r61_rose_arch", ax, ay, max_r=10)
    if arch is not None:
        ax, ay = arch
        sc.add_run("r61_fence_white", [(ax - 1, ay), (ax - 2, ay), (ax + 2, ay), (ax + 3, ay)])
        placed["arch_gap"] = [arch, [(ax - 1, ay), (ax - 2, ay), (ax + 2, ay), (ax + 3, ay)]]
    placed["lamp"] = sc.place_near("r61_street_lamp", ax + 7, ay, max_r=8)
    save("splice_fence_wall", sc)
    cover = {}
    for tag in tags:
        rots = dict(((it["gridX"], it["gridY"]), it["rotation"]) for it in sc.items if it["buildingName"] == tag)
        cells = set(rots.keys())
        seen = set()
        for (x, y) in cells:
            m = 0
            if (x + 1, y) in cells: m |= 1
            if (x, y + 1) in cells: m |= 2
            if (x - 1, y) in cells: m |= 4
            if (x, y - 1) in cells: m |= 8
            seen.add("m0_y" if (m == 0 and rots.get((x, y), 0) == 1) else "m%d" % m)
        # 隔 1 格的两段不互连：检查 gap_a 右端 mask=4，gap_b 左端 mask=1
        ga = placed[tag].get("gap_a"); gb = placed[tag].get("gap_b")
        gap_ok = bool(ga and gb and ga[1][0] + 1 + 1 < gb[0][0])
        cover[tag] = {"sprites": sorted(seen), "count": len(seen), "shapes": placed[tag], "gap_ok": gap_ok}
    return cover


def build_gallery():
    sc = Scene()
    rows = [("garden", GARDEN, 24), ("street", STREET, 40), ("life", LIFE, 56), ("courtyard", COURT, 72)]
    coords = {}
    for gname, tags, y in rows:
        x = 12
        for tag in tags:
            w, h = R61[tag]
            r = sc.place_near(tag, x + w * 0.5, y + h * 0.5, rot=0, max_r=10)
            if r is None:
                r = sc.place_near(tag, x + w * 0.5, y + h * 0.5, rot=0, max_r=80)
            coords[tag] = {"x": r[0], "y": r[1], "w": w, "h": h} if r else None
            x += max(w, 2) + 5
    save("gallery_32", sc)
    return coords


def main():
    for town in ("Town60", "Town100"):
        b = load_base(town)
        L.save_layout(OUT / ("town%s_base.json" % town[4:]), b)
    sc60, log60 = decorate_town60()
    sc100, log100 = decorate_town100()
    groups = {
        "garden": group_scene("garden", GARDEN, [(44, 46), (42, 56), (46, 52)]),
        "street": group_scene("street", STREET, [(26, 50), (36, 60), (40, 50)]),
        "life": group_scene("life", LIFE, [(36, 44), (14, 44), (44, 36)]),
        "courtyard": group_scene("courtyard", COURT, [(44, 52), (46, 46), (42, 56)]),
    }
    specials = special_scenes()
    cover = build_splice()
    coords = build_gallery()
    summary = {
        "town60_base": len(load_base("Town60")), "town60_decor": len(sc60.items), "town60_log": log60,
        "town100_base": len(load_base("Town100")), "town100_decor": len(sc100.items), "town100_log": log100,
        "groups": groups, "specials": specials, "splice_cover": cover, "gallery": coords,
    }
    (SIM / "layouts_gen_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print("town60", len(load_base("Town60")), "->", len(sc60.items), "town100", len(load_base("Town100")), "->", len(sc100.items))
    print("splice cover", cover)


if __name__ == "__main__":
    main()
