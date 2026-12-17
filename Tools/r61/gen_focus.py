# -*- coding: utf-8 -*-
"""R61 焦点测试布局与镜头：悬崖/海岸边、窄缝隙、树冠遮挡。"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r61"))
sys.path.insert(0, str(ROOT / "Tools/r60"))
import config as C
import gen_layouts_r61 as G

SIM = ROOT / "_simshots/r61"
LAY = SIM / "layouts"
PLANS = SIM / "plans"
W, H = 1920, 1080


def p(x):
    return str(x).replace("\\", "/")


def fit(items, up=1.0, margin=1.12):
    xs, ys = [], []
    for name, x0, y0, rot in items:
        w, h = G.size_of(name, rot)
        for gx, gy in ((x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)):
            wx, wy = C.cell_corner_world(gx, gy)
            xs.append(wx)
            ys.append(wy)
    xmin, xmax, ymin, ymax = min(xs), max(xs), min(ys), max(ys) + up
    cx = (xmin + xmax) * 0.5
    cy = (ymin + ymax) * 0.5
    ortho = max((xmax - xmin) * 0.5 / (16 / 9), (ymax - ymin) * 0.5) * margin
    return round(cx, 4), round(cy, 4), round(max(ortho, 0.6), 4)


def save(name, sc):
    G.save(name, sc)
    return json.loads((LAY / (name + ".json")).read_text(encoding="utf-8"))["buildings"]


def shot(name, layout, cam, grid=False, delay=0.7):
    s = {"name": name, "layout": p(LAY / layout) if layout else "", "camX": cam[0], "camY": cam[1],
         "ortho": cam[2], "progress": 0.25, "delay": delay, "scheme": "C", "endStyle": "round",
         "width": W, "height": H}
    if grid:
        s["grid"] = True
    return s


def main():
    shots = []
    # 1) 海岸/悬崖边：装饰贴着不可建格边界摆放
    coast = [
        ("r61_lemon_pot", 67, 49), ("r61_hydrangea_bush", 66, 51), ("r61_pot_plants", 66, 52),
        ("r61_wood_signpost", 67, 50), ("r61_fence_white", 68, 55), ("r61_fence_white", 68, 56),
        ("r61_street_lamp", 69, 57), ("r61_birdbath", 69, 58),
    ]
    sc = G.Scene()
    placed = []
    for name, x, y in coast:
        if sc.add(name, x, y):
            placed.append((name, x, y, 0))
        else:
            print("COAST FAIL", name, x, y)
    save("focus_coast", sc)
    cam = fit(placed, up=0.9, margin=1.1)
    shots.append(shot("focus_coast", "focus_coast.json", cam))
    shots.append(shot("focus_coast_grid", "", cam, grid=True))
    print("focus_coast", len(placed), cam)
    # 2) 窄缝隙：Town60 基底喷泉与道路之间 1 格宽巷道放 1×1 装饰
    base = json.loads((SIM / "shared/Town60/layout.json").read_text(encoding="utf-8"))["buildings"]
    sc = G.Scene(base)
    narrow = [
        ("r61_fence_white", 35, 52), ("r61_fence_white", 35, 53), ("r61_fence_white", 35, 54),
        ("r61_hydrangea_bush", 35, 55), ("r61_pot_plants", 35, 56), ("r61_wood_signpost", 35, 57),
        ("r61_street_lamp", 35, 58),
    ]
    placed = []
    for name, x, y in narrow:
        if sc.add(name, x, y):
            placed.append((name, x, y, 0))
        else:
            print("NARROW FAIL", name, x, y)
    save("focus_narrow", sc)
    cam = fit(placed, up=0.8, margin=1.15)
    shots.append(shot("focus_narrow", "focus_narrow.json", cam))
    shots.append(shot("focus_narrow_grid", "", cam, grid=True))
    print("focus_narrow", len(placed), cam)
    # 3) 树冠遮挡：R58 树木与 R61 装饰前后相邻
    items = [
        ("r58_tree_oak_3x3", 33, 54, 0), ("r58_tree_jacaranda_2x2", 29, 55, 0),
        ("r58_tree_maple_1x1", 31, 54, 0),
        ("r61_hydrangea_bush", 34, 57, 0), ("r61_street_lamp", 33, 58, 0),
        ("r61_pot_plants", 29, 57, 0), ("r61_wood_signpost", 30, 58, 0),
        ("r61_stone_wall", 35, 57, 0),
        ("r61_fence_white", 33, 53, 0), ("r61_fence_white", 34, 53, 0),
        ("r61_fence_white", 35, 53, 0), ("r61_hydrangea_bush", 34, 52, 0),
        ("r61_rose_arch", 32, 51, 0), ("r61_lemon_pot", 37, 55, 0),
    ]
    sc = G.Scene()
    placed = []
    for name, x, y, rot in items:
        if sc.add(name, x, y, rot):
            placed.append((name, x, y, rot))
        else:
            print("TREE FAIL", name, x, y)
    save("focus_tree_crown", sc)
    cam = fit(placed, up=1.3, margin=1.1)
    shots.append(shot("focus_tree_crown", "focus_tree_crown.json", cam))
    shots.append(shot("focus_tree_crown_grid", "", cam, grid=True))
    print("focus_tree_crown", len(placed), cam)
    d = {"outDir": p(SIM / "shots/focus"), "stopPlayWhenDone": True, "shots": shots}
    (PLANS / "plan_focus.json").write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
    print("plan_focus", len(shots))


if __name__ == "__main__":
    main()
