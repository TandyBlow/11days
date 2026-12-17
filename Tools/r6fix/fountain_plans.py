# -*- coding: utf-8 -*-
"""生成 R6 喷泉取证的布局与运行计划（自由建造 lab / 正式 R3 / 重启重载）。"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import gridgeo

OUT = os.path.join(ROOT, "_r6verify", "r6fix_fountain")
W, H = 1920, 1080


def camera():
    xs, ys = [], []
    for gx, gy in [(24, 49), (37, 49), (37, 62), (24, 62)]:
        wx, wy = gridgeo.cell_corner_world(gx, gy)
        xs.append(wx)
        ys.append(wy)
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    w = max(xs) - min(xs)
    h = max(ys) - min(ys)
    ortho = max(h * 0.5, w * 0.5 * H / W) * 1.08
    return round(cx, 4), round(cy, 4), round(ortho, 4)


def base_layout(path):
    layout = {
        "version": 1,
        "buildings": [
            {"buildingName": "Decoration_02", "gridX": 27, "gridY": 52, "currentState": 3,
             "timer": 10.0, "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": 0}
        ],
    }
    with open(path, "w", encoding="utf-8") as f:
        json.dump(layout, f, ensure_ascii=False, indent=1)


def plan(name, out_sub, tag, **kw):
    cx, cy, ortho = camera()
    d = {"outDir": os.path.join(OUT, out_sub), "tag": tag, "camX": cx, "camY": cy, "ortho": ortho,
         "progress": 0.25, "width": W, "height": H, "quit": True}
    d.update(kw)
    p = os.path.join(OUT, name)
    with open(p, "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=1)
    return p


def main():
    os.makedirs(OUT, exist_ok=True)
    layout = os.path.join(OUT, "fountain_base_layout.json")
    base_layout(layout)
    p1 = plan("plan_lab.json", "lab", "lab", layout=layout, reloadOnly=False)
    saved = os.path.join(OUT, "save_lab", "freebuild_layout.json")
    p2 = plan("plan_lab_reload.json", "lab_reload", "lab_reload", layout=saved, reloadOnly=True)
    p3 = plan("plan_formal.json", "formal", "formal", prepareDay3=True, reloadOnly=False)
    p4 = plan("plan_formal_reload.json", "formal_reload", "formal_reload", loadSave=True, reloadOnly=True)
    cx, cy, ortho = camera()
    print(json.dumps({"out": OUT, "camera": [cx, cy, ortho], "plans": [p1, p2, p3, p4], "layout": layout}, ensure_ascii=False))


if __name__ == "__main__":
    main()
