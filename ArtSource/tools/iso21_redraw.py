"""
把主画面的地面层从 45°（1:1 菱形）统一改成 2:1 等距。

当前采用方案 A：**岛保持原图不动**，只把玩法物件（道路/农田/喷泉/海洋之心）
改成 2:1。可建造区仍然是原来的地形多边形，逐格判断，不做大菱形。

  - 道路/农田：垂直压到 50%，底边轴心不变。
  - 喷泉/海洋之心的底盘原本是约 3:1 的椭圆，纵向拉伸 1.55/1.62 倍，
    让底盘在 2:1 投影下变成正圆。
  - 建筑、角色、树、岛、废墟都不动。

方案 B（连岛的水平面也重画成 2:1）保留在 `--with-island` 参数里，
默认不执行；它是完整的岛图重绘，不是当前版本的一部分。

源文件从 ArtSource/Backup/iso45_ground/ 读取，输出覆盖 Assets/Sprites/。
需要：pip install pillow scipy

用法：
  python ArtSource/tools/iso21_redraw.py                # 方案 A
  python ArtSource/tools/iso21_redraw.py --with-island  # 方案 B（会覆盖岛图）
"""

from __future__ import annotations

import json
import os
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import (
    binary_dilation,
    binary_opening,
    gaussian_filter,
    gaussian_filter1d,
    label,
)

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtSource" / "Backup" / "iso45_ground"
OUT = ROOT / "Assets" / "Sprites"
LIB = ROOT / "Library"

# 与 SampleScene / BuildManager 一致
ISLAND_NAME = "island_final_final"
ISLAND_POS = (2.92, 0.69)       # 旧场景里 island_draw_1 的位置
ISLAND_PPU = 100.0
BA_POINTS = [
    (-4.642558, -0.27623004), (2.667121, -5.6341844), (3.0356224, -4.915359),
    (3.9812987, -4.8063335), (4.3979597, -5.781546), (5.3852673, -5.1733932),
    (4.833789, -4.5464797), (5.4308195, -3.7429295), (6.5717854, -3.5351741),
    (6.9837403, -3.7506626), (10.206537, -0.84784496), (10.231228, -0.014625967),
    (10.944413, 0.7298026), (10.345474, 1.7835193), (9.824191, 2.5141764),
    (8.301079, 2.6445346), (7.87164, 3.365515), (6.827978, 4.381515),
    (6.019262, 5.629056), (5.2878585, 5.828361), (5.0110736, 6.592456),
    (4.483244, 6.6551847), (4.2951174, 7.171713), (3.848928, 7.2602367),
    (3.4798694, 6.8805165), (2.3698888, 6.439637), (1.1427749, 5.51094),
    (1.1785783, 4.5399985), (-0.85536754, 3.3366468), (-0.85505855, 2.7561622),
    (-2.1736789, 1.2979927), (-3.532464, 0.9013649), (-3.5475311, 0.41430086),
]

# 只做垂直缩放的地面贴图。农田/道路的精灵轴心在底边中心，压完宽高比正好 2:1。
FLAT_SPRITES = [
    "Road_01_final",
    "Farmland_00_final",
    "Farmland_02_final",
    "Farmland_03_final",
]

# 喷泉/海洋之心的底盘在原图里是约 3:1 的椭圆。它们不是方格地面，
# 单独按 1.5~1.6 倍纵向拉长，让底盘在 2:1 投影下变成正圆。
ROUND_DECOR = {
    "Decoration_02": 1.55,
    "Decoration_03": 1.62,
}


def backup_sources() -> None:
    SRC.mkdir(parents=True, exist_ok=True)
    for name in [ISLAND_NAME, *FLAT_SPRITES, *ROUND_DECOR, "Ruin"]:
        dst = SRC / f"{name}.png"
        if not dst.exists():
            shutil.copy2(OUT / f"{name}.png", dst)
            print(f"backup {name}")


def resize_y(name: str, factor: float) -> None:
    src = Image.open(SRC / f"{name}.png").convert("RGBA")
    out = src.resize((src.width, max(1, round(src.height * factor))), Image.LANCZOS)
    out.save(OUT / f"{name}.png")
    print(f"{name}: {src.width}x{src.height} -> {out.width}x{out.height} (x{factor})")


def squash_y(name: str) -> None:
    resize_y(name, 0.5)


def _hsv(rgb: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    rgb = rgb.astype(np.float32) / 255.0
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    df = mx - mn + 1e-9
    sat = df / np.maximum(mx, 1e-9)
    val = mx
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]
    h = np.zeros_like(mx)
    m = mx == r
    h[m] = (60 * ((g - b) / df) % 360)[m]
    m = mx == g
    h[m] = (60 * ((b - r) / df) + 120)[m]
    m = mx == b
    h[m] = (60 * ((r - g) / df) + 240)[m]
    return h, sat, val


def _world_to_old_pixel(x: float, y: float, w: int, h: int) -> tuple[float, float]:
    """旧岛图：中心轴心、PPU100、位置 ISLAND_POS。"""
    left = ISLAND_POS[0] - w / (2 * ISLAND_PPU)
    top = ISLAND_POS[1] + h / (2 * ISLAND_PPU)
    return (x - left) * ISLAND_PPU, (top - y) * ISLAND_PPU


def redraw_island() -> dict:
    src = Image.open(SRC / f"{ISLAND_NAME}.png").convert("RGB")
    W, H = src.size
    arr = np.array(src).astype(np.float32)

    # --- 可建造区（与场景里的 MyBuildableArea 一致）---
    ba = Image.new("L", (W, H), 0)
    pts = [_world_to_old_pixel(x, y, W, H) for x, y in BA_POINTS]
    ImageDraw.Draw(ba).polygon(pts, fill=255)
    ba_np = np.array(ba) > 128
    # 外扩多一点，别把可建造区边缘的草皮/沙滩交界当成岩壁，
    # 否则这条窄草皮会跟着岩壁一起下移，在沙滩上拖出竖条纹。
    outside_ba = ~binary_dilation(ba_np, iterations=60)

    h, sat, val = _hsv(arr)
    # 蓝背景 + 水面（要压）
    blue = (h > 175) & (h < 270) & (sat > 0.10)
    # 沙滩（要压）
    sand = (h >= 25) & (h <= 60) & (sat > 0.18) & (sat < 0.55) & (val > 0.55)
    foreground = np.abs(arr - np.array([131, 141, 227])).sum(axis=2) > 12

    relief = foreground & outside_ba & ~blue & ~sand
    relief = binary_opening(relief, structure=np.ones((3, 3)))

    lab, n = label(relief, structure=np.ones((3, 3)))
    sizes = np.bincount(lab.ravel())
    # 只保留整圈岩壁/树丛。底部的小石头、沙滩轮廓留在已经压平的地面里，
    # 否则它们会被拉成很高的柱子，还会把沙滩戳穿。
    keep = [i for i in range(1, n + 1) if sizes[i] >= 200_000]
    if not keep:
        raise RuntimeError("没找到岩壁连通块，检查 relief 阈值")

    # --- 每个连通块：底部轮廓平滑后整体下移 ---
    comps = []
    for ci in keep:
        m = lab == ci
        ys, xs = np.nonzero(m)
        x0, x1 = xs.min(), xs.max()
        base = np.full(x1 - x0 + 1, np.nan)
        for x in range(x0, x1 + 1):
            yy = np.nonzero(m[:, x])[0]
            if len(yy):
                base[x - x0] = yy.max()
        good = ~np.isnan(base)
        base = np.interp(np.arange(len(base)), np.nonzero(good)[0], base[good])
        sigma = 45 if (x1 - x0) > 500 else 20
        base_s = gaussian_filter1d(base, sigma=sigma, mode="nearest")
        comps.append((ci, x0, x1, base_s))

    # 下移量 = -0.5 * 岩壁底部。地面像素仍是 y*0.5。
    new_min, new_max = 1e9, -1e9
    for ci, x0, x1, bs in comps:
        ys, xs = np.nonzero(lab == ci)
        dy = -0.5 * bs[xs - x0]
        new_min = min(new_min, float((ys + dy).min()))
        new_max = max(new_max, float((ys + dy).max()))
    new_max = max(new_max, 0.5 * (H - 1))

    pad_top, pad_bottom = 20, 20
    offset = -new_min + pad_top
    new_h = int(np.ceil(new_max + offset)) + pad_bottom

    # --- 先铺压平的地面，再把岩壁按原高度贴回去 ---
    ground = src.resize((W, H // 2), Image.LANCZOS)
    canvas = Image.new("RGB", (W, new_h), (131, 141, 227))
    canvas.paste(ground, (0, int(round(offset))))
    canvas_np = np.array(canvas).astype(np.float32)

    alpha = np.clip(gaussian_filter(relief.astype(np.float32), sigma=1.2) * 1.2, 0, 1)
    overlay = np.zeros((new_h, W, 3), np.float32)
    overlay_a = np.zeros((new_h, W), np.float32)
    # 后面的先画，前面的后画
    for ci, x0, x1, bs in sorted(comps, key=lambda c: np.median(c[3])):
        ys, xs = np.nonzero(lab == ci)
        dy = -0.5 * bs[xs - x0]
        dest = np.round(ys + dy + offset).astype(int)
        valid = (dest >= 0) & (dest < new_h)
        overlay[dest[valid], xs[valid]] = arr[ys[valid], xs[valid]]
        overlay_a[dest[valid], xs[valid]] = alpha[ys[valid], xs[valid]]

    out = canvas_np * (1 - overlay_a[..., None]) + overlay * overlay_a[..., None]
    out = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))
    out.save(OUT / f"{ISLAND_NAME}.png")

    # 岛图换了高度，轴心仍在正中；为了让“地面 y*0.5”和场景里的格子对齐，
    # 位置要按新的图高重新算。
    pos_y = 0.5 * ISLAND_POS[1] + (H / 4 - new_h / 2 + offset) / ISLAND_PPU

    # 旧碰撞盒的世界范围也乘 0.5。碰撞盒挂在会移动的岛精灵上，中心要跟着挪。
    old_size_y = 14.76
    old_center_world_y = ISLAND_POS[1]
    world_center_y = 0.5 * old_center_world_y
    collider_size_y = old_size_y * 0.5
    collider_center_y = world_center_y - pos_y

    report = {
        "island_size_px": [W, new_h],
        "offset_px": offset,
        "sprite_pos_y": round(pos_y, 6),
        "collider_size_y": collider_size_y,
        "collider_center_y": round(collider_center_y, 6),
        "components": [{"id": int(c[0]), "px": int(sizes[c[0]])} for c in comps],
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))

    # 预览：红框是压平后的可建造区
    prev = out.convert("RGBA")
    d = ImageDraw.Draw(prev)
    ba_pts = [
        (_world_to_old_pixel(x, y, W, H)[0], 0.5 * _world_to_old_pixel(x, y, W, H)[1] + offset)
        for x, y in BA_POINTS
    ]
    d.line(ba_pts + [ba_pts[0]], fill=(255, 0, 0), width=5)
    prev.thumbnail((1200, 1200), Image.LANCZOS)
    prev.convert("RGB").save(LIB / "_iso21_island_preview.png")
    (LIB / "_iso21_report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    return report


def main() -> None:
    backup_sources()
    for name in FLAT_SPRITES:
        squash_y(name)
    for name, factor in ROUND_DECOR.items():
        resize_y(name, factor)
    # 废墟只在结局出现，底部也是等距菱形；先保持原样，避免把残墙压成薄片。
    # squash_y("Ruin")
    if "--with-island" in sys.argv:
        redraw_island()
    else:
        print("island_final_final.png left untouched (方案 A)")


if __name__ == "__main__":
    main()
