# -*- coding: utf-8 -*-
"""结构色块 → 水彩后处理（不依赖生成模型，几何零风险）。

步骤：轻模糊软化平涂 → 亮度冷暖偏移 → 双尺度纸纹/颜料颗粒 →
低频颜料沉积 → 纸色提亮 → 5px 接触线。
用法：python Tools/watercolorify.py [name...]
输出：ArtSource/R38WC/<name>.png 与对照图 watercolor_compare.png
"""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STRUCT = os.path.join(ROOT, "ArtSource", "R38Struct")
OUT = os.path.join(ROOT, "ArtSource", "R38WC")
PAPER = (245, 238, 225)


def mask_of(name: str) -> np.ndarray:
    return np.asarray(Image.open(os.path.join(STRUCT, name + "_sil.png")).convert("L")) > 128


def watercolor(im: Image.Image) -> Image.Image:
    arr = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb = Image.fromarray(arr[..., :3].astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    a = arr[..., 3] / 255.0
    rgb_arr = np.asarray(rgb).astype(np.float32)
    h, w = rgb_arr.shape[:2]
    rng = np.random.default_rng(20261206)

    lum = rgb_arr.mean(axis=2) / 255.0
    # 亮度冷暖：暗部偏蓝灰、亮部偏纸暖
    cool = np.array([-6.0, -2.0, 4.0], np.float32)
    warm = np.array([6.0, 3.0, -4.0], np.float32)
    shift = cool[None, None, :] * (1.0 - lum[..., None]) + warm[None, None, :] * lum[..., None]
    rgb_arr = rgb_arr + shift

    # 纸纹（细）+ 颗粒（中频）
    fine = rng.normal(0, 1, (h, w)).astype(np.float32)
    fine = np.asarray(Image.fromarray(np.clip((fine * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)), np.float32) / 255.0
    gran_small = (rng.random((max(2, h // 6), max(2, w // 6))) * 255).astype(np.uint8)
    gran = np.asarray(Image.fromarray(gran_small).resize((w, h), Image.BICUBIC), np.float32) / 255.0
    tex = 1.0 + (fine - 0.5) * 0.16 + (gran - 0.5) * 0.10

    # 低频颜料沉积
    dep_small = (rng.random((max(2, h // 20), max(2, w // 20))) * 255).astype(np.uint8)
    dep = np.asarray(Image.fromarray(dep_small).resize((w, h), Image.BICUBIC), np.float32) / 255.0
    tex = tex * (1.0 + (dep - 0.5) * 0.16)

    rgb_arr = np.clip(rgb_arr * tex[..., None], 0, 255)
    # 纸色提亮
    rgb_arr = rgb_arr * (1.0 - 0.05) + np.array(PAPER, np.float32)[None, None, :] * 0.05

    out = np.dstack([rgb_arr, arr[..., 3]]).astype(np.uint8)
    img = Image.fromarray(out, "RGBA")
    # 接触线
    from scipy import ndimage
    alpha = np.asarray(img)[..., 3].astype(np.float32) / 255.0
    depth = ndimage.distance_transform_edt(alpha > 0.5)
    m = np.clip(1.0 - depth / 5.0, 0, 1) ** 1.6 * 0.45
    arr2 = np.asarray(img).astype(np.float32)
    ink = np.array([26, 20, 15], np.float32)
    for c in range(3):
        arr2[..., c] = arr2[..., c] * (1 - m) + ink[c] * m
    return Image.fromarray(np.clip(arr2, 0, 255).astype(np.uint8), "RGBA")


def main() -> None:
    names = sys.argv[1:] or ["Resident_01_final", "Resident_02_final", "Resident_04_final", "Shop_4"]
    os.makedirs(OUT, exist_ok=True)
    rows = []
    for name in names:
        sil = mask_of(name)
        block = Image.open(os.path.join(STRUCT, name + "_block.png")).convert("RGBA")
        a = np.asarray(block).copy()
        a[..., 3] = np.where(sil, 255, 0)
        img = watercolor(Image.fromarray(a, "RGBA"))
        img.save(os.path.join(OUT, name + ".png"))
        bg = Image.new("RGBA", img.size, (*PAPER, 255))
        bg.alpha_composite(img)
        rows.append((Image.open(os.path.join(ROOT, "Assets", "Sprites", name + ".png")).convert("RGBA"),
                     block, img, bg.convert("RGB")))
        print("wc", name)
    pad = 10
    W = max(r[0].width + r[1].width + r[2].width + pad * 4 for r in rows)
    H = sum(max(im.height for im in r) for r in rows) + pad * 5
    sheet = Image.new("RGB", (W, H), (250, 248, 242))
    y = pad
    for r in rows:
        x = pad
        for im in r:
            flat = Image.new("RGBA", im.size, (*PAPER, 255))
            flat.alpha_composite(im.convert("RGBA"))
            f = flat.convert("RGB")
            sheet.paste(f, (x, y))
            x += f.width + pad
        y += max(im.height for im in r) + pad
    sheet.save(os.path.join(OUT, "watercolor_compare.png"))
    print("saved", sheet.size)


if __name__ == "__main__":
    main()
