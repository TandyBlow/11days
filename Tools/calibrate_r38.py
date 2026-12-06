# -*- coding: utf-8 -*-
"""Round 38 校准器：从精灵推导底座菱形与落位参数。

输出每栋：
- 底角顶点 (vx, vy) 与画布中心偏移、底边余量（应为 0，pivot 0.5/0）
- 底座菱形宽（2:1，边缘斜率 0.5，迭代估计）
- 需要的缩放（目标 566px）与接触影足迹宽
- 与地块菱形（0.8 世界单位 → 566px）的偏差
用法：python Tools/calibrate_r38.py [png...]
"""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R38Calib")
TARGET_BASE = 566.0

BUILDINGS = [
    "Resident_01_final", "Resident_02_final", "Resident_03_final", "Resident_04_final",
    "Resident_05_final", "Resident_07_final",
    "Shop_1", "Shop_2", "Shop_3", "Shop_4", "Shop_5", "Shop_6",
    "Farmland_00_final", "Tower",
]


def foreground(path: str) -> np.ndarray:
    a = np.asarray(Image.open(path).convert("RGBA"))
    alpha = a[..., 3]
    if int(alpha.max()) - int(alpha.min()) > 8:
        m = alpha > 160
    else:
        rgb = a[..., :3].astype(np.int32)
        corners = np.concatenate([rgb[:10, :10].reshape(-1, 3), rgb[:10, -10:].reshape(-1, 3),
                                  rgb[-10:, :10].reshape(-1, 3), rgb[-10:, -10:].reshape(-1, 3)])
        paper = corners.mean(axis=0)
        lab, _ = ndimage.label(np.abs(rgb - paper).sum(axis=2) < 60)
        border = set(lab[0].tolist()) | set(lab[-1].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
        border.discard(0)
        m = ~np.isin(lab, list(border))
        lab2, n2 = ndimage.label(m)
        if n2 > 1:
            sizes = ndimage.sum(m, lab2, range(1, n2 + 1))
            m = lab2 == (int(np.argmax(sizes)) + 1)
    return ndimage.binary_fill_holes(m)


def width_at(mask: np.ndarray, y: int) -> int:
    row = np.nonzero(mask[y])[0]
    return int(row.max() - row.min() + 1) if len(row) else 0


def calibrate(path: str) -> dict:
    mask = foreground(path)
    h, w = mask.shape
    ys, xs = np.nonzero(mask)
    if len(xs) < 50:
        return {"path": os.path.relpath(path, ROOT), "error": "empty"}
    x0, x1 = int(xs.min()), int(xs.max())
    env = np.full(w, -1)
    for x in range(x0, x1 + 1):
        col = np.nonzero(mask[:, x])[0]
        if len(col):
            env[x] = col.max()
    vy = int(env.max())
    vx = int(np.argmax(env))
    # 底部菱形宽：自底带最大宽起步，按 y=vy-bw/4 处宽度做阻尼定点迭代
    band_max = 0
    for y in range(max(0, vy - int(0.3 * (vy - int(ys.min())))), vy + 1):
        band_max = max(band_max, width_at(mask, y))
    bw = float(band_max)
    for _ in range(12):
        y_c = max(0, int(vy - 0.25 * bw))
        w_at = float(width_at(mask, y_c))
        if w_at <= 0:
            break
        bw = 0.5 * bw + 0.5 * w_at
    base_w = int(round(bw))
    try:
        rel = os.path.relpath(path, ROOT)
    except ValueError:
        rel = path
    return {
        "path": rel,
        "canvas": [w, h],
        "vertex": [vx, vy],
        "center_offset_x": vx - w // 2,
        "bottom_margin": h - 1 - vy,
        "base_width": base_w,
        "scale_to_target": round(TARGET_BASE / max(1, base_w), 3),
        "width_deficit": round(base_w - TARGET_BASE, 1),
        "footprint_matches": abs(base_w - TARGET_BASE) <= 20,
    }


def main() -> None:
    args = sys.argv[1:] or [os.path.join(ROOT, "Assets", "Sprites", n + ".png") for n in BUILDINGS]
    rows = [calibrate(p) for p in args if os.path.exists(p)]
    print(json.dumps(rows, ensure_ascii=False, indent=1))
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, "calibration.json"), "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
