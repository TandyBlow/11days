# -*- coding: utf-8 -*-
"""模型侧足迹核验：按顶点共享平面世界坐标投影，核验 4×4 占地的菱形宽度。

用法：python Tools/verify_plan_footprint.py <plan.json> [--verts a,b,c] [--cells 4x4]
默认取含 ground 的顶点组；无则用顶点名含 gl/gr/gb/gf 的组；再不行取全部顶点。
输出：投影后的最左/最右 x 跨度（px，SCALE=500）与目标 (w+h)/2×141.5。
"""
from __future__ import annotations

import json
import sys

import numpy as np

RIGHT = np.array([0.7071, -0.7071, 0.0])
UP = np.array([-0.3536, -0.3536, 0.8656])
SCALE = 500.0


def main():
    path = sys.argv[1]
    cells = "4x4"
    verts_opt = None
    for a in sys.argv[2:]:
        if a.startswith("--cells="):
            cells = a.split("=", 1)[1]
        elif a.startswith("--verts="):
            verts_opt = a.split("=", 1)[1].split(",")
    w, h = map(int, cells.lower().split("x"))
    plan = json.load(open(path, encoding="utf-8"))
    vs = {v["name"]: np.array(v["world"], float) for v in plan["vertices"]}
    if verts_opt:
        chosen = {k: vs[k] for k in verts_opt if k in vs}
    else:
        chosen = {k: v for k, v in vs.items() if "ground" in k or k in ("gl", "gr", "gb", "gf")}
        if not chosen:
            chosen = vs
    xs = []
    for name, p in chosen.items():
        x = SCALE * float(np.dot(p, RIGHT))
        xs.append(x)
    span = max(xs) - min(xs)
    target = (w + h) / 2.0 * 141.421
    print("plan=%s verts=%s span=%.1f target=%.1f dev=%.1f ok=%s" % (
        path, ",".join(sorted(chosen)), span, target, span - target, abs(span - target) <= 20))


if __name__ == "__main__":
    main()
