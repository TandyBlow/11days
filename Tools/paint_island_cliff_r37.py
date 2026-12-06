# -*- coding: utf-8 -*-
"""R37：在岛屿底图西北崖坡局部补岩壁纹理/植被过渡，并给 R36 岩石画底影。

只改 ROI 内的像素；轮廓、地形与 alpha 一律不动。
运行：D:/software/Anaconda/python.exe Tools/paint_island_cliff_r37.py
"""
from __future__ import annotations

import os
import shutil

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TARGET = os.path.join(ROOT, "Assets", "Resources", "IslandR21", "island_hand.png")
BACKUP = os.path.join(ROOT, "ArtSource", "Backup", "island_hand.pre_r37_cliff.png")

# ROI 覆盖西北崖坡与全部 7 块 R36 岩石（world x -6.5..-2, y 0..5.5 的映射区）
ROI = (427, 744, 540, 760)
FEATHER = 55

# R36 岩石世界坐标（与 IslandScenery.Rocks 尾部一致）
ROCKS = [(-1.55, 4.55), (-2.85, 3.10), (-3.62, 2.25), (-4.05, 1.15),
         (-4.85, -0.60), (-5.45, -1.35), (-6.05, -2.10)]
WORLD_ORIGIN = (-10.77, -11.16)  # 纹理左下角对应的世界坐标
PX_PER_UNIT = 100.0

rng = np.random.default_rng(20261206)

CREVICE = (104, 94, 78)
HIGHLIGHT = (236, 227, 210)
SHADOW = (58, 50, 40)
TUFT = (96, 132, 64)


def world_to_tex(x: float, y: float) -> tuple[float, float]:
    px = (x - WORLD_ORIGIN[0]) * PX_PER_UNIT
    py = (y - WORLD_ORIGIN[1]) * PX_PER_UNIT
    return px, 2370.0 - py


def roi_mask(w: int, h: int, alpha: np.ndarray) -> np.ndarray:
    m = np.zeros((h, w), np.float32)
    x, y, rw, rh = ROI
    m[y:y + rh, x:x + rw] = 1.0
    m = np.array(Image.fromarray((m * 255).astype(np.uint8)).filter(
        ImageFilter.GaussianBlur(FEATHER)), np.float32) / 255.0
    return m * (alpha > 200)


def rock_seed_mask(mask: np.ndarray, arr: np.ndarray) -> np.ndarray:
    rgb = arr[..., :3].astype(np.int32)
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    mean = rgb.mean(axis=2)
    rock = (mx - mn < 46) & (mean > 118) & (mean < 228)
    seed = (mask > 0.6) & rock
    return ndimage.binary_erosion(seed, iterations=6)


def paint_crevices(d: ImageDraw.ImageDraw, mask: np.ndarray, arr: np.ndarray) -> None:
    seed = rock_seed_mask(mask, arr)
    ys, xs = np.nonzero(seed)
    if len(xs) == 0:
        return
    for _ in range(110):
        i = rng.integers(0, len(xs))
        x, y = int(xs[i]), int(ys[i])
        length = int(rng.uniform(10, 40))
        ang = rng.uniform(-0.6, -0.1) + (0, np.pi)[rng.random() < 0.5]
        pts = [(x, y)]
        for _s in range(3):
            x += int(np.cos(ang) * length / 3) + int(rng.uniform(-3, 3))
            y += int(np.sin(ang) * length / 3) + int(rng.uniform(-2, 2))
            pts.append((x, y))
        a = int(rng.uniform(52, 92))
        col = (CREVICE if rng.random() < 0.6 else HIGHLIGHT) + (a,)
        d.line(pts, fill=col, width=int(rng.uniform(2, 3)), joint="curve")
    for _ in range(60):
        i = rng.integers(0, len(xs))
        x, y = int(xs[i]), int(ys[i])
        r = int(rng.uniform(2, 5))
        a = int(rng.uniform(46, 78))
        d.ellipse([x - r, y - r // 2, x + r, y + r // 2],
                  fill=(HIGHLIGHT if rng.random() < 0.5 else CREVICE) + (a,))
    # 石面碎块：暗底 + 亮顶，补“石细节”
    for _ in range(16):
        i = rng.integers(0, len(xs))
        x, y = int(xs[i]), int(ys[i])
        rw = int(rng.uniform(6, 18))
        rh = int(rw * rng.uniform(0.45, 0.7))
        d.ellipse([x - rw, y - rh + 3, x + rw, y + rh + 3], fill=(94, 84, 68, 70))
        d.ellipse([x - rw, y - rh, x + rw, y + rh], fill=(206, 196, 176, 90))
        d.ellipse([x - rw + 2, y - rh + 2, x + rw - 2, y - rh // 2], fill=(238, 230, 214, 70))


def paint_boundary_shrubs(d: ImageDraw.ImageDraw, seed: np.ndarray, arr: np.ndarray) -> None:
    rgb = arr[..., :3].astype(np.int32)
    green = (rgb[..., 1] > rgb[..., 0] + 8) & (rgb[..., 1] > rgb[..., 2] + 20)
    near_green = ndimage.binary_dilation(green, iterations=22)
    edge = seed & near_green
    ys, xs = np.nonzero(edge)
    if len(xs) == 0:
        return
    for _ in range(46):
        i = rng.integers(0, len(xs))
        x, y = int(xs[i]), int(ys[i])
        for _k in range(3):
            dx, dy = int(rng.uniform(-5, 5)), int(rng.uniform(-10, 0))
            d.line([(x + dx, y + dy), (x + dx + int(rng.uniform(-2, 2)), y + dy - int(rng.uniform(4, 10)))],
                   fill=TUFT + (int(rng.uniform(90, 140)),), width=2)


def paint_transition(d: ImageDraw.ImageDraw, mask: np.ndarray, arr: np.ndarray) -> None:
    # 崖坡上沿：补草簇，过渡到绿色崖顶；下沿：补卵石
    x0, y0, rw, rh = ROI
    for _ in range(70):
        x = int(rng.uniform(x0 + 30, x0 + rw - 30))
        y = int(rng.uniform(y0 + 20, y0 + rh * 0.45))
        r, g, b, a = arr[y, x]
        if a < 200 or not (g > r and g > b):
            continue
        for _ in range(4):
            dx, dy = int(rng.uniform(-6, 6)), int(rng.uniform(-14, 0))
            d.line([(x + dx, y + dy), (x + dx + int(rng.uniform(-3, 3)), y + dy - int(rng.uniform(5, 12)))],
                   fill=TUFT + (int(rng.uniform(110, 170)),), width=2)
    for _ in range(26):
        x = int(rng.uniform(x0 + 30, x0 + rw - 30))
        y = int(rng.uniform(y0 + rh * 0.55, y0 + rh - 20))
        r = int(rng.uniform(2, 5))
        d.ellipse([x - r, y - r // 2, x + r, y + r // 2],
                  fill=(150, 140, 122, int(rng.uniform(50, 90))))


def paint_rock_footing(img: Image.Image, w: int, h: int, arr: np.ndarray) -> Image.Image:
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for (wx, wy) in ROCKS:
        px, py_top = world_to_tex(wx, wy)
        cx, cy = int(px), int(py_top + 2)
        r, g, b, a = arr[cy, cx]
        if a < 200 or b > r + 8:
            continue  # 水面/透明处不画底影
        rx = int(rng.uniform(17, 23))
        ry = int(rx * 0.36)
        d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=SHADOW + (150,))
        d.ellipse([cx - int(rx * 1.7), cy - int(ry * 1.7), cx + int(rx * 1.7), cy + int(ry * 1.7)], fill=SHADOW + (58,))
    layer = layer.filter(ImageFilter.GaussianBlur(5))
    return Image.alpha_composite(img, layer)


def main() -> None:
    if not os.path.exists(BACKUP):
        shutil.copy2(TARGET, BACKUP)
        print("backup ->", BACKUP)
    base = Image.open(BACKUP if os.path.exists(BACKUP) else TARGET).convert("RGBA")
    w, h = base.size
    assert (w, h) == (2738, 2370), f"unexpected size {w}x{h}"
    arr = np.array(base)
    alpha0 = arr[..., 3].copy()
    bbox0 = base.getchannel("A").getbbox()

    mask = roi_mask(w, h, alpha0)
    print("mask px:", int((mask > 0.5).sum()))

    detail = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(detail)
    paint_crevices(d, mask, arr)
    paint_boundary_shrubs(d, rock_seed_mask(mask, arr), arr)
    paint_transition(d, mask, arr)
    detail = detail.filter(ImageFilter.GaussianBlur(0.6))
    out = Image.alpha_composite(base, detail)
    out = paint_rock_footing(out, w, h, arr)

    out_np = np.array(out).copy()
    keep = mask > 0.02
    out_np[~keep] = arr[~keep]
    out_np[..., 3] = alpha0
    assert np.array_equal(out_np[..., 3], alpha0), "alpha changed"
    out = Image.fromarray(out_np, "RGBA")
    assert out.getchannel("A").getbbox() == bbox0, "alpha bbox changed"
    diff_outside = np.abs(out_np[~keep].astype(int) - arr[~keep].astype(int)).sum()
    print("diff outside mask:", diff_outside)
    out.save(TARGET)
    print("wrote", TARGET, "roi", ROI)


if __name__ == "__main__":
    main()
