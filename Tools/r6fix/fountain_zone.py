# -*- coding: utf-8 -*-
"""喷泉禁建区校准：拟合地面池沿椭圆 → 逐格分类（边界可建 / 内部禁建 / 外侧照旧）。"""
import hashlib
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.optimize import least_squares

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import gridgeo as G

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SPRITE = os.path.join(ROOT, "Assets", "Resources", "R55", "Fountain", "r55_fountain_base.png")
PREFAB = os.path.join(ROOT, "Assets", "Resources", "R55", "Prefabs", "r55_fountain_8x8.prefab")
OUT_JSON = os.path.join(HERE, "fountain_zone.json")
SIM = os.path.join(ROOT, "_simshots", "r6_fix", "fountain")

ANCHOR_GRID = (27, 52)
ANCHOR_WORLD = G.cell_corner_world(*ANCHOR_GRID)
ANCHOR_PX = (600.0, 1150.0)
PX_PER_WORLD = 500.0
ALPHA_SOLID = 128
TOUCH_TOL_PX = 1.0
OLD_FOOTPRINT = {"x": 27, "y": 52, "w": 8, "h": 8}

GRID_TO_PX = G.make_grid_to_px(ANCHOR_WORLD, ANCHOR_PX, PX_PER_WORLD)


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def fit_ground_rim(alpha, thresh=ALPHA_SOLID):
    """拟合贴地外沿（最下层石台底部轮廓）。"""
    a = alpha >= thresh
    h, w = a.shape
    pts = []
    for x in range(w):
        col = np.nonzero(a[:, x])[0]
        if len(col):
            pts.append((x + 0.5, float(col.max()) + 1.0))
    P = np.array(pts, float)
    # 只取下半轮廓（池沿可见段）
    P = P[P[:, 1] > 900]
    # 去掉竖直侧边（两端各 6 列）
    P = P[6:-6]

    def res(q):
        cx, cy, rx, ry = q
        return (np.sqrt(((P[:, 0] - cx) / rx) ** 2 + ((P[:, 1] - cy) / ry) ** 2) - 1.0) * rx

    r = least_squares(res, [600, 930, 395, 135],
                      bounds=([560, 880, 340, 110], [640, 960, 460, 190]),
                      loss="soft_l1", f_scale=1.0)
    cx, cy, rx, ry = [float(v) for v in r.x]
    d = res(r.x)
    return {
        "center_px": [round(cx, 2), round(cy, 2)],
        "rx_px": round(rx, 2),
        "ry_px": round(ry, 2),
        "fit_points": int(len(P)),
        "rms_px": round(float(np.sqrt(np.mean(d ** 2))), 2),
        "max_abs_px": round(float(np.abs(d).max()), 2),
    }


def classify_cells(rim, tol_px=TOUCH_TOL_PX, box=(24, 36, 49, 61)):
    cx, cy, rx, ry = rim["center_px"][0], rim["center_px"][1], rim["rx_px"], rim["ry_px"]
    poly = G.ellipse_polyline(cx, cy, rx, ry)
    boundary, interior, outside = [], [], []
    detail = {}
    for gx in range(box[0], box[1] + 1):
        for gy in range(box[2], box[3] + 1):
            q = G.cell_poly_px(GRID_TO_PX, gx, gy)
            hit, mind = G.cell_vs_rim(q, poly)
            inside = G.cell_inside_rim(q, cx, cy, rx, ry)
            if hit or (inside and mind <= tol_px):
                cls = "boundary"
                reason = "rim_cross" if hit else f"rim_touch_{mind:.1f}px"
                boundary.append((gx, gy))
            elif inside:
                cls = "interior"
                reason = f"inside_margin_{mind:.1f}px"
                interior.append((gx, gy))
            else:
                cls = "outside"
                reason = f"outside_{mind:.1f}px"
                outside.append((gx, gy))
            detail[(gx, gy)] = {"cls": cls, "min_dist_px": round(mind, 2), "reason": reason}
    return boundary, interior, outside, detail


def to_grid_xy(px, py):
    wx, wy = G.px_to_world(px, py, ANCHOR_WORLD, ANCHOR_PX, PX_PER_WORLD)
    gx, gy = G.world_to_grid(wx, wy)
    return round(gx, 3), round(gy, 3), round(wx, 4), round(wy, 4)


def build():
    img = Image.open(SPRITE).convert("RGBA")
    alpha = np.asarray(img)[..., 3]
    rim = fit_ground_rim(alpha)
    boundary, interior, outside, detail = classify_cells(rim)
    cx, cy = rim["center_px"]
    gcx, gcy, _, _ = to_grid_xy(cx, cy)
    zone = {
        "version": 1,
        "source": {
            "sprite": "Assets/Resources/R55/Fountain/r55_fountain_base.png",
            "sha256": sha256_file(SPRITE),
            "size": [img.size[0], img.size[1]],
            "prefab": "Assets/Resources/R55/Prefabs/r55_fountain_8x8.prefab",
            "prefab_sha256": sha256_file(PREFAB),
            "alpha_solid": ALPHA_SOLID,
        },
        "anchor": {
            "grid": list(ANCHOR_GRID),
            "world": [round(ANCHOR_WORLD[0], 7), round(ANCHOR_WORLD[1], 7)],
            "pixel": list(ANCHOR_PX),
            "px_per_world": PX_PER_WORLD,
        },
        "grid": {"w": G.GRID_W, "h": G.GRID_H, "cell": G.CELL, "origin": list(G.GRID_ORIGIN)},
        "rim": dict(rim, model="axis-aligned ellipse in sprite pixel space, fitted to ground-contact outline (bottom silhouette)"),
        "rim_center_grid": [gcx, gcy],
        "touch_tolerance_px": TOUCH_TOL_PX,
        "old_footprint": OLD_FOOTPRINT,
        "boundary_cells": [list(c) for c in sorted(boundary, key=lambda c: (c[1], c[0]))],
        "interior_cells": [list(c) for c in sorted(interior, key=lambda c: (c[1], c[0]))],
    }
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump(zone, f, ensure_ascii=False, indent=1)
    cells = []
    for (gx, gy), d in sorted(detail.items(), key=lambda kv: (kv[0][1], kv[0][0])):
        if d["cls"] == "outside":
            continue
        p = G.cell_center_world(gx + 0.5, gy + 0.5)
        cells.append({"x": gx, "y": gy, "cls": d["cls"], "min_dist_px": d["min_dist_px"],
                      "reason": d["reason"], "center_world": [round(p[0], 4), round(p[1], 4)]})
    os.makedirs(SIM, exist_ok=True)
    with open(os.path.join(SIM, "fountain_cells_review.json"), "w", encoding="utf-8") as f:
        json.dump({"boundary_count": len(boundary), "interior_count": len(interior), "cells": cells},
                  f, ensure_ascii=False, indent=1)
    print("rim", rim, "center_grid", gcx, gcy)
    print("boundary", len(boundary), "interior", len(interior))
    print("B", sorted(boundary, key=lambda c: (c[1], c[0])))
    print("I", sorted(interior, key=lambda c: (c[1], c[0])))
    return zone, detail


if __name__ == "__main__":
    build()
