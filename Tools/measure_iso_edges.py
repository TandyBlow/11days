# -*- coding: utf-8 -*-
"""测量建筑贴图的边缘方向：输出接近 ±26.565°（水平结构轴）与 90°（竖直线）的占比。

用法：python Tools/measure_iso_edges.py [png...]
不带参数时测全部建筑贴图。
"""
from __future__ import annotations

import glob
import json
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ISO = 26.565  # 2:1 等距水平轴角度


def measure(path: str) -> dict:
    im = Image.open(path).convert("RGBA")
    a = np.asarray(im, dtype=np.float32)
    rgb, alpha = a[..., :3], a[..., 3]
    g = rgb.mean(axis=2)
    gx = np.zeros_like(g)
    gy = np.zeros_like(g)
    gx[:, 1:-1] = g[:, 2:] - g[:, :-2]
    gy[1:-1, :] = g[2:, :] - g[:-2, :]
    mag = np.sqrt(gx * gx + gy * gy)
    mask = (alpha > 180) & (mag > 40)
    # 梯度方向 ⟂ 边方向：换算成“边角”，iso 水平轴应落在 26.565/153.435
    ang = (np.degrees(np.arctan2(gy, gx)) - 90.0 + 180.0) % 180.0  # 0..180
    vals = ang[mask]
    weights = mag[mask]
    if vals.size == 0:
        return {"path": path, "empty": True}
    hist, edges = np.histogram(vals, bins=180, range=(0, 180), weights=weights)
    top = hist.argsort()[-6:][::-1]
    peaks = [{"angle": int(t) + 0.5, "weight": round(float(hist[t] / hist.sum()), 4)} for t in top]

    def band(center: float, tol: float) -> float:
        d = np.abs(vals - center)
        d = np.minimum(d, 180 - d)
        return float(weights[d <= tol].sum() / weights.sum())

    return {
        "path": os.path.relpath(path, ROOT),
        "horizontal_iso": round(band(ISO, 2.0) + band(180 - ISO, 2.0), 3),
        "horizontal_iso_5deg": round(band(ISO, 5.0) + band(180 - ISO, 5.0), 3),
        "vertical": round(band(90, 1.0), 3),
        "vertical_3deg": round(band(90, 3.0), 3),
        "peaks": peaks,
    }


def main() -> None:
    args = sys.argv[1:]
    if not args:
        args = sorted(glob.glob(os.path.join(ROOT, "Assets", "Sprites", "*.png")))
        args = [p for p in args if any(k in os.path.basename(p) for k in
                ("Resident_0", "Shop_", "Farmland_00", "Decoration_0", "Tower", "Road_01_final"))]
        args = [p for p in args if "_final" in p or "Shop_" in p or "Decoration" in p or "Tower" in p or "Road" in p]
    out = [measure(p) for p in args]
    print(json.dumps(out, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
