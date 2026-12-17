# -*- coding: utf-8 -*-
"""生成带道路的共用城镇样本 Town60 / Town100（先路网后建筑，可原版 059c719 重放）。"""
import json
import os
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "r58"))
import gridgeo as G
import town_common as T
from zoning import get_zoning

Z = get_zoning()
META = T.load_buildings()
ZONE = T.load_zone()

# ---------------- Town100 ----------------
T100_STREETS = [
    ("H0", 6, 47, 18, 19), ("H1", 0, 55, 36, 37), ("H2", 4, 61, 46, 47),
    ("Hmain", 6, 61, 50, 51), ("Hnorth", 6, 61, 60, 61), ("H4", 8, 71, 70, 71),
    ("H5", 36, 75, 80, 81), ("H6", 42, 77, 86, 87),
    ("Vwest", 0, 1, 18, 61), ("V0", 6, 7, 18, 51), ("V1", 14, 15, 28, 77), ("V2", 22, 23, 28, 75),
    ("V3", 36, 37, 28, 81), ("V4", 46, 47, 28, 87), ("V5", 54, 55, 28, 89),
    ("V6", 62, 63, 44, 91),
]

# (district, side, fixed, from, to, [(name, variant)])
T100_RUNS = [
    # 主街北侧（面南）
    ("主街_喷泉西", "S", 52, 6, 13, [("r60_dessert_house", 0), ("r60_shell_souvenir", 0)]),
    ("主街_喷泉西2", "S", 52, 16, 21, [("r60_seafood_restaurant", 0)]),
    ("主街_喷泉西角", "S", 52, 24, 26, [("r60_ice_cream", 0)]),
    ("主街_喷泉东", "S", 52, 38, 45, [("r60_tailor", 0), ("r60_clock_shop", 0)]),
    ("主街_喷泉东2", "S", 52, 48, 53, [("r60_carpenter", 0)]),
    ("主街_东段", "S", 52, 56, 61, [("r60_wine_bar", 0)]),
    # 北街北侧（面南）
    ("北街_西段", "S", 62, 6, 13, [("r56_flower_shop", 0), ("r60_barber", 0)]),
    ("北街_西二", "S", 62, 16, 21, [("r56_cafe", 0), ("r60_flower_cart", 0)]),
    ("北街_中段", "S", 62, 24, 35, [("r60_herbalist", 0), ("r60_pottery", 0), ("r60_flower_cart", 0)]),
    ("北街_中东", "S", 62, 38, 45, [("r56_grocery", 1), ("r56_bookstore", 0)]),
    ("北街_东二", "S", 62, 48, 53, [("r56_fruit_shop", 2), ("r60_fish_stall", 0)]),
    ("北街_东段", "S", 62, 56, 61, [("r56_cafe", 1), ("r60_vegetable_stall", 0)]),
    # 南巷摊位（H2 背巷，面南）
    ("南巷摊位", "S", 48, 8, 13, [("r60_lemonade_cart", 0), ("r60_fish_stall", 0)]),
    # 南街西端（H0）
    ("南街西端", "S", 20, 8, 13, [("r60_barber", 0), ("r60_ice_cream", 0)]),
    # H1 沿街商住
    ("南街二段_商铺", "S", 38, 24, 35, [("r60_dessert_house", 0), ("r60_tailor", 0), ("r60_shell_souvenir", 0)]),
    ("南街二段_商铺东", "S", 38, 38, 45, [("r56_fish_shop", 0), ("r60_instrument_shop", 0)]),
    # 住宅：S 面
    ("南街中段宅邸", "S", 20, 16, 47, [("r59_knight_manor", 0), ("r59_rose_manor", 0), ("r59_wisteria_villa", 0),
                                       ("r59_sunflower_farmhouse", 0), ("r59_fisher_cottage", 0)]),
    ("南街二段_联排", "S", 38, 8, 13, [("r59_color_terrace", 0)]),
    ("南街二段_绣球", "S", 38, 16, 21, [("r59_hydrangea_house", 0)]),
    ("南街二段_海风", "S", 38, 48, 53, [("r59_sea_breeze_apartment", 0)]),
    ("北巷_联排", "S", 72, 8, 13, [("r59_color_terrace", 1)]),
    ("北巷_绣球", "S", 72, 16, 21, [("r59_hydrangea_house", 0)]),
    ("北巷_中段", "S", 72, 24, 35, [("r59_lemon_courtyard", 0), ("r59_sunflower_farmhouse", 0)]),
    ("北巷_宅邸", "S", 72, 38, 45, [("r59_knight_manor", 0)]),
    ("北巷_东一", "S", 72, 48, 53, [("r59_duplex_house", 0)]),
    ("北巷_东二", "S", 72, 56, 61, [("r59_grape_courtyard", 0)]),
    ("北巷_东三", "S", 72, 64, 71, [("r59_flower_vine_cabin", 0), ("r59_shell_cottage", 0)]),
    ("上街_西段", "S", 82, 38, 45, [("r59_fisher_cottage", 0), ("r59_flower_vine_cabin", 0)]),
    ("上街_中段一", "S", 82, 48, 53, [("r59_color_terrace", 1)]),
    ("上街_中段二", "S", 82, 56, 61, [("r59_color_terrace", 0)]),
    ("上街_东段", "S", 82, 64, 75, [("r59_flower_vine_cabin", 1), ("r59_shell_cottage", 0), ("r59_flower_vine_cabin", 0)]),
    ("上街市集_一", "S", 88, 48, 53, [("r60_lemonade_cart", 0), ("r60_vegetable_stall", 0), ("r60_fish_stall", 0)]),
    ("上街市集_二", "S", 88, 56, 61, [("r60_flower_cart", 0), ("r60_flower_cart", 1), ("r60_fish_stall", 1)]),
    ("上街_东宅", "S", 88, 64, 77, [("r59_fisher_cottage", 0), ("r59_grape_courtyard", 0), ("r59_sea_breeze_apartment", 0)]),
    # 住宅：W 面（纵向街东侧）
    ("西边街_一", "W", 2, 20, 25, [("r59_color_terrace", 1)]),
    ("西边街_二", "W", 2, 28, 31, [("r59_flower_vine_cabin", 0)]),
    ("西边街_三", "W", 2, 32, 35, [("r59_white_stone_cottage", 0)]),
    ("西边街_四", "W", 2, 38, 41, [("r59_shell_cottage", 0)]),
    ("西边街_五", "W", 2, 42, 45, [("r59_flower_vine_cabin", 1)]),
    ("西边街_六", "W", 2, 52, 55, [("r59_shell_cottage", 1)]),
    ("西边街_七", "W", 2, 56, 59, [("r59_flower_vine_cabin", 0)]),
    ("西街_北段", "W", 16, 28, 35, [("r59_corner_apartment", 0), ("r59_fisher_cottage", 0)]),
    ("西街_商铺后", "W", 16, 43, 45, [("r59_fisher_cottage", 0)]),
    ("西街_北街后", "W", 16, 66, 69, [("r59_flower_vine_cabin", 1)]),
    ("西二街_北宅", "W", 24, 28, 35, [("r59_rose_manor", 0)]),
    ("西二街_商铺后", "W", 24, 42, 45, [("r59_shell_cottage", 0)]),
    ("西二街_喷泉角", "W", 24, 55, 59, [("r59_fisher_cottage", 0)]),
    ("西二街_北街后", "W", 24, 67, 69, [("r59_fisher_cottage", 0)]),
    ("中街_北段", "W", 38, 28, 33, [("r59_lemon_courtyard", 0)]),
    ("中街_商铺后", "W", 38, 42, 45, [("r59_shell_cottage", 0)]),
    ("中街_主街后", "W", 38, 56, 59, [("r59_flower_vine_cabin", 1)]),
    ("中街_北街后", "W", 38, 66, 69, [("r59_flower_vine_cabin", 0)]),
    ("东一街_北段", "W", 48, 28, 33, [("r59_grape_courtyard", 0)]),
    ("东一街_商铺后", "W", 48, 43, 45, [("r59_white_stone_cottage", 0)]),
    ("东一街_北街后", "W", 48, 66, 69, [("r59_shell_cottage", 0)]),
    ("东二街_北小", "W", 56, 31, 33, [("r59_fisher_cottage", 0)]),
    ("东二街_北四", "W", 56, 34, 37, [("r59_flower_vine_cabin", 0)]),
    ("东二街_北五", "W", 56, 38, 42, [("r59_sea_breeze_apartment", 0)]),
    ("东二街_北三", "W", 56, 43, 45, [("r59_fisher_cottage", 0)]),
    ("东二街_主街后", "W", 56, 57, 59, [("r59_white_stone_cottage", 0)]),
    ("东二街_北街后", "W", 56, 66, 69, [("r59_flower_vine_cabin", 0)]),
    ("东三街_四一", "W", 64, 44, 47, [("r59_shell_cottage", 0)]),
    ("东三街_三一", "W", 64, 48, 50, [("r59_white_stone_cottage", 0)]),
    ("东三街_三二", "W", 64, 51, 53, [("r59_fisher_cottage", 0)]),
    ("东三街_四二", "W", 64, 54, 57, [("r59_flower_vine_cabin", 0)]),
    ("东三街_四三", "W", 64, 58, 61, [("r59_shell_cottage", 0)]),
    ("东三街_五", "W", 64, 62, 66, [("r59_corner_apartment", 0)]),
    ("东三街_三三", "W", 64, 67, 69, [("r59_fisher_cottage", 0)]),
    ("南街背巷_一", "W", 8, 28, 31, [("r59_white_stone_cottage", 0)]),
    ("南街背巷_二", "W", 8, 32, 35, [("r59_flower_vine_cabin", 0)]),
]


class Town:
    def __init__(self, streets):
        self.road, self.tiles = T.road_cells_from_strips(streets)
        old = ZONE["old_footprint"]
        self.old = {(old["x"] + dx, old["y"] + dy) for dx in range(old["w"]) for dy in range(old["h"])}
        self.occ = set(self.old)  # 旧 8x8 喷泉占地整体避让，保证原版重放不重叠
        self.items = []
        self.entries = []
        self.fails = []
        for x, y in self.tiles:
            self.items.append(T.make_item(T.ROAD_NAME, x, y, 0))
        self.items.insert(0, T.make_item(T.FOUNTAIN_NAME, 27, 52, 0))

    def free(self, name, x, y, state):
        m = META[name]
        w, h = T.size_for(m, state)
        if x < 0 or y < 0 or x + w > G.GRID_W or y + h > G.GRID_H:
            return False
        for dx in range(w):
            for dy in range(h):
                c = (x + dx, y + dy)
                if c in self.road or c in self.occ or not Z.cell_ok(*c):
                    return False
        return True

    def frontage(self, name, side, x, y, state):
        m = META[name]
        w, h = T.size_for(m, state)
        if side == "S":
            return [(x + dx, y - 1) for dx in range(w)]
        return [(x - 1, y + dy) for dy in range(h)]

    def try_add(self, district, name, side, x, y, variant=0):
        m = META[name]
        if m["variants"] <= variant:
            variant = 0
        st = T.state_for(m, side, variant)
        if T.side_of_state(m, st) != side:
            self.fails.append((district, name, side, x, y, "side_mismatch"))
            return False
        if not self.free(name, x, y, st):
            self.fails.append((district, name, side, x, y, "blocked"))
            return False
        fr = self.frontage(name, side, x, y, st)
        if not all(c in self.road for c in fr):
            self.fails.append((district, name, side, x, y, "frontage_not_road"))
            return False
        w, h = T.size_for(m, st)
        for dx in range(w):
            for dy in range(h):
                self.occ.add((x + dx, y + dy))
        self.items.append(T.make_item(name, x, y, st))
        self.entries.append({"district": district, "name": name, "x": x, "y": y, "state": st,
                             "side": side, "w": w, "h": h, "variant": variant})
        return True

    def fill_run(self, district, side, fixed, a0, a1, names):
        pos = a0
        for name, variant in names:
            m = META[name]
            st = T.state_for(m, side, variant)
            length = T.size_for(m, st)[0] if side == "S" else T.size_for(m, st)[1]
            if pos + length - 1 > a1:
                self.fails.append((district, name, side, fixed, pos, f"run_end(pos={pos},len={length},to={a1})"))
                continue
            if side == "S":
                ok = self.try_add(district, name, side, pos, fixed, variant)
            else:
                ok = self.try_add(district, name, side, fixed, pos, variant)
            if ok:
                pos += length


# ---------------- Town60 ----------------
T60_STREETS = [
    ("H0", 8, 49, 28, 29), ("H1", 8, 67, 40, 41), ("Hmain", 8, 65, 50, 51),
    ("Hnorth", 8, 69, 60, 61), ("H4", 8, 63, 70, 71),
    ("V0", 8, 9, 28, 71), ("V1", 20, 21, 28, 71), ("V2", 36, 37, 28, 71), ("V3", 48, 49, 28, 71),
]

T60_RUNS = [
    ("主街_西段", "S", 52, 10, 19, [("r60_seafood_restaurant", 0), ("r60_tailor", 0)]),
    ("主街_喷泉西", "S", 52, 22, 26, [("r60_wine_bar", 0)]),
    ("主街_喷泉东", "S", 52, 38, 47, [("r60_clock_shop", 0), ("r60_carpenter", 0)]),
    ("主街_东段", "S", 52, 50, 57, [("r60_herbalist", 0), ("r60_ice_cream", 0)]),
    ("北街_西段", "S", 62, 10, 19, [("r56_flower_shop", 0), ("r60_barber", 0), ("r60_flower_cart", 0)]),
    ("北街_中段", "S", 62, 22, 35, [("r60_pottery", 0), ("r60_instrument_shop", 0), ("r56_bookstore", 0)]),
    ("北街_中东", "S", 62, 38, 47, [("r56_grocery", 0), ("r56_fruit_shop", 1), ("r60_fish_stall", 0)]),
    ("北街_东段", "S", 62, 50, 69, [("r56_fish_shop", 0), ("r60_shell_souvenir", 0),
                                     ("r59_sunflower_farmhouse", 0), ("r59_lemon_courtyard", 0)]),
    ("主街_东二", "S", 52, 58, 65, [("r59_rose_manor", 0)]),
    ("二街_东段", "S", 42, 58, 67, [("r59_grape_courtyard", 0), ("r59_flower_vine_cabin", 0)]),
    ("后街_东宅", "S", 72, 56, 63, [("r59_seaview_mansion", 0)]),
    ("南街_西", "S", 30, 10, 19, [("r59_wisteria_villa", 0), ("r59_fisher_cottage", 0)]),
    ("南街_中", "S", 30, 22, 35, [("r59_knight_manor", 0), ("r59_duplex_house", 0)]),
    ("南街_东", "S", 30, 38, 47, [("r59_lemon_courtyard", 0), ("r59_shell_cottage", 0)]),
    ("二街_西", "S", 42, 10, 19, [("r59_sunflower_farmhouse", 0), ("r59_flower_vine_cabin", 0)]),
    ("二街_中", "S", 42, 22, 35, [("r59_hydrangea_house", 0), ("r59_sea_breeze_apartment", 0), ("r59_white_stone_cottage", 0)]),
    ("二街_东", "S", 42, 38, 47, [("r59_color_terrace", 0), ("r59_shell_cottage", 0)]),
    ("后街_西小", "S", 72, 8, 10, [("r59_fisher_cottage", 0)]),
    ("后街_四", "S", 72, 14, 17, [("r59_flower_vine_cabin", 0)]),
    ("后街_三一", "S", 72, 18, 20, [("r59_white_stone_cottage", 0)]),
    ("后街_五", "S", 72, 23, 27, [("r59_corner_apartment", 0)]),
    ("后街_宅一", "S", 72, 28, 35, [("r59_seaview_mansion", 0)]),
    ("后街_中西", "S", 72, 38, 45, [("r59_grape_courtyard", 0)]),
    ("后街_宅二", "S", 72, 48, 55, [("r59_rose_manor", 0)]),
    ("二街_东宅", "S", 42, 50, 57, [("r59_knight_manor", 0)]),
    ("东三街_北宅", "W", 50, 30, 37, [("r59_duplex_house", 0)]),
    ("东三街_南四", "W", 50, 36, 39, [("r59_flower_vine_cabin", 0)]),
    ("后街_摊位一", "S", 72, 11, 12, [("r60_vegetable_stall", 0)]),
    ("后街_摊位二", "S", 72, 21, 22, [("r60_flower_cart", 0)]),
    ("后街_摊位三", "S", 72, 36, 37, [("r60_fish_stall", 0)]),
    ("东三街_主街后", "W", 50, 57, 59, [("r59_fisher_cottage", 0)]),
    ("东三街_北街后", "W", 50, 66, 69, [("r59_flower_vine_cabin", 0)]),
    ("西二街_三", "W", 22, 47, 49, [("r59_fisher_cottage", 0)]),
    ("西二街_主街后", "W", 22, 57, 59, [("r59_white_stone_cottage", 0)]),
    ("西二街_北街后", "W", 22, 67, 69, [("r59_fisher_cottage", 0)]),
    ("西街_北街后", "W", 10, 67, 69, [("r59_white_stone_cottage", 0)]),
    ("中街_南", "W", 38, 36, 39, [("r59_flower_vine_cabin", 0)]),
    ("中街_二街后", "W", 38, 46, 49, [("r59_shell_cottage", 0)]),
    ("中街_主街后", "W", 38, 56, 59, [("r59_flower_vine_cabin", 0)]),
    ("中街_北街后", "W", 38, 66, 69, [("r59_shell_cottage", 0)]),
]


def build_town100():
    t = Town(T100_STREETS)
    for district, side, fixed, a0, a1, names in T100_RUNS:
        t.fill_run(district, side, fixed, a0, a1, names)
    return t


def build_town60():
    t = Town(T60_STREETS)
    for district, side, fixed, a0, a1, names in T60_RUNS:
        t.fill_run(district, side, fixed, a0, a1, names)
    return t


if __name__ == "__main__":
    t = build_town100()
    print("items", len(t.items), "fails", len(t.fails))
    for f in t.fails:
        print("FAIL", f)
    res = T.validate(t.items, ZONE, META, Z)
    c = Counter((e["name"], e["side"]) for e in t.entries)
    print("placed entries", len(t.entries))
