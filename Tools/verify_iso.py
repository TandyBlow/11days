# -*- coding: utf-8 -*-
"""Round 38 验收器（包络斜率法）：逐栋测底座两轴与竖直边。

- 底座：逐列最低点构成下包络；以最低点为界分左右两半，各取中位斜率 → 角度
- 合格：左右角度分别与 26.565°/153.435° 偏差 ≤ 2°
- 竖直：全轮廓凸包中与 90° 偏差 ≤ 1° 且长度 > 40 的边存在
用法：python Tools/verify_iso.py [png...]  默认全部建筑精灵
"""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.spatial import ConvexHull

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R38Verify")
ISO = 26.565
ISO2 = 180 - ISO

BUILDING_SPRITES = [
    "Resident_01_final", "Resident_02_final", "Resident_03_final", "Resident_04_final",
    "Resident_05_final", "Resident_07_final",
    "Shop_1", "Shop_2", "Shop_3", "Shop_4", "Shop_5", "Shop_6",
    "Farmland_00_final", "Tower",
]
DEFAULT = [os.path.join(ROOT, "Assets", "Sprites", n + ".png") for n in BUILDING_SPRITES]


def foreground_mask(a: np.ndarray) -> np.ndarray:
    alpha = a[..., 3]
    if int(alpha.max()) - int(alpha.min()) > 8:
        return alpha > 160
    rgb = a[..., :3].astype(np.int32)
    corners = np.concatenate([rgb[:10, :10].reshape(-1, 3), rgb[:10, -10:].reshape(-1, 3),
                              rgb[-10:, :10].reshape(-1, 3), rgb[-10:, -10:].reshape(-1, 3)])
    paper = corners.mean(axis=0)
    dist = np.abs(rgb - paper).sum(axis=2)
    lab, _ = ndimage.label(dist < 60)
    border = set(lab[0, :].tolist()) | set(lab[-1, :].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
    border.discard(0)
    fg = ~np.isin(lab, list(border))
    lab2, n2 = ndimage.label(fg)
    if n2 > 1:
        sizes = ndimage.sum(fg, lab2, range(1, n2 + 1))
        fg = lab2 == (int(np.argmax(sizes)) + 1)
    return ndimage.binary_fill_holes(fg)


def base_slopes(mask: np.ndarray) -> dict:
    h, w = mask.shape
    ys, xs = np.nonzero(mask)
    x0, x1 = int(xs.min()), int(xs.max())
    env = np.full(w, np.nan)
    for x in range(x0, x1 + 1):
        col = np.nonzero(mask[:, x])[0]
        if len(col):
            env[x] = col.max()
    vy = np.nanmax(env)
    vx = int(np.nanargmax(env))
    win = 5
    left, right = [], []
    for x in range(x0 + win, vx - win):
        if np.isnan(env[x - win]) or np.isnan(env[x + win]):
            continue
        left.append((env[x + win] - env[x - win]) / (2.0 * win))
    for x in range(vx + win, x1 - win + 1):
        if np.isnan(env[x - win]) or np.isnan(env[x + win]):
            continue
        right.append((env[x + win] - env[x - win]) / (2.0 * win))
    la = math.degrees(math.atan(float(np.median(left)))) if left else None
    ra = math.degrees(math.atan(float(np.median(right)))) if right else None
    return {"left_angle": None if la is None else round(la, 2),
            "right_angle": None if ra is None else round(ra % 180.0, 2),
            "vertex": (vx, int(vy))}


def vertical_edges(mask: np.ndarray, min_len: float = 40.0) -> int:
    ys, xs = np.nonzero(mask)
    pts = np.column_stack([xs, ys]).astype(float)
    hull = ConvexHull(pts)
    hv = pts[hull.vertices]
    n = len(hv)
    count = 0
    for i in range(n):
        p, q = hv[i], hv[(i + 1) % n]
        dx, dy = q[0] - p[0], q[1] - p[1]
        L = float(np.hypot(dx, dy))
        if L < min_len:
            continue
        ang = math.degrees(math.atan2(dy, dx)) % 180.0
        d = min(abs(ang - 90), 180 - abs(ang - 90))
        if d <= 1.0:
            count += 1
    return count


def dev(angle, target):
    d = abs(angle - target)
    return min(d, 180 - d)


def analyze(path: str) -> dict:
    im = Image.open(path).convert("RGBA")
    mask = foreground_mask(np.asarray(im))
    if mask.sum() < 50:
        return {"path": os.path.relpath(path, ROOT), "error": "empty"}
    bs = base_slopes(mask)
    vt = 0 if "Farmland" in path else (25 if "Tower" in path else 40)
    va = vertical_edges(mask, vt) if vt > 0 else None
    la, ra = bs["left_angle"], bs["right_angle"]
    ok_l = la is not None and dev(la % 180, ISO) <= 2.0
    ok_r = ra is not None and dev(ra, ISO2) <= 2.0
    # 平铺地块（农田）不要求竖直边；塔楼等允许更短的竖直边
    flat_type = "Farmland" in path
    v_required = 0 if flat_type else (25 if "Tower" in path else 40)
    return {
        "path": os.path.relpath(path, ROOT),
        "left_angle": la,
        "right_angle": ra,
        "left_pass": ok_l,
        "right_pass": ok_r,
        "vertical_edges": va,
        "vertical_pass": va is None or va > 0,
        "pass": bool(ok_l and ok_r and (va is None or va > 0)),
    }


def annotate(path: str, out_path: str) -> None:
    im = Image.open(path).convert("RGBA")
    bg = Image.new("RGBA", im.size, (245, 238, 225, 255))
    bg.alpha_composite(im)
    d = ImageDraw.Draw(bg)
    w, h = im.size
    cx, cy = w / 2, h * 0.62
    for sign in (1, -1):
        dx, dy = 1.0, sign * math.tan(math.radians(ISO))
        L = w * 0.9
        d.line([(cx - dx * L, cy - dy * L), (cx + dx * L, cy + dy * L)], fill=(240, 60, 60, 200), width=2)
    d.line([(cx, 0), (cx, h)], fill=(60, 120, 240, 160), width=2)
    bg.convert("RGB").save(out_path)


def main() -> None:
    args = sys.argv[1:] or DEFAULT
    os.makedirs(OUT, exist_ok=True)
    rows = []
    for p in args:
        if not os.path.exists(p):
            continue
        r = analyze(p)
        rows.append(r)
        if "error" not in r:
            name = os.path.splitext(os.path.basename(p))[0]
            annotate(p, os.path.join(OUT, name + "_iso_annot.png"))
    print(json.dumps(rows, ensure_ascii=False, indent=1))
    with open(os.path.join(OUT, "report.json"), "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
