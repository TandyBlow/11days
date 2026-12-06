# -*- coding: utf-8 -*-
"""R37：把净化居民贴图做成石像/结晶版（真结局运镜用）。

保持原 alpha 轮廓；石灰色阶 + 冷色结晶切面 + 裂纹。
运行：D:/software/Anaconda/python.exe Tools/gen_human_statue_r37.py
"""
from __future__ import annotations

import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets", "Sprites", "Human.png")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Town")
OUT = os.path.join(OUT_DIR, "human_statue.png")

DARK = np.array([74, 80, 90], np.float32)
MID = np.array([140, 147, 156], np.float32)
LIGHT = np.array([206, 212, 219], np.float32)
ICE = np.array([168, 196, 214], np.float32)

rng = np.random.default_rng(20261206)


def stone_grade(rgb: np.ndarray, alpha: np.ndarray) -> np.ndarray:
    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    lo, hi = np.percentile(lum[alpha > 40], 8), np.percentile(lum[alpha > 40], 97)
    t = np.clip((lum - lo) / max(1e-4, hi - lo), 0, 1)
    out = np.where(t[..., None] < 0.5,
                   DARK + (MID - DARK) * (t[..., None] / 0.5),
                   MID + (LIGHT - MID) * ((t[..., None] - 0.5) / 0.5))
    # 冷色偏移：暗部略偏蓝
    out[..., 2] += (1.0 - t) * 10
    return np.clip(out, 0, 255)


def paint_facets(img: Image.Image) -> Image.Image:
    w, h = img.size
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    planes = [
        [(120, 300), (210, 330), (196, 430), (120, 400)],
        [(150, 640), (250, 620), (262, 760), (168, 780)],
        [(190, 850), (300, 840), (310, 1000), (200, 1010)],
        [(95, 940), (190, 930), (196, 1090), (100, 1080)],
        [(210, 1180), (330, 1180), (338, 1310), (214, 1310)],
    ]
    for poly in planes:
        col = ICE if rng.random() < 0.6 else LIGHT
        pts = [(int(x * w / 329), int(y * h / 657)) for x, y in poly]
        a = int(rng.uniform(30, 52))
        d.polygon(pts, fill=tuple(int(c) for c in col) + (a,))
        d.line(pts + [pts[0]], fill=(236, 242, 248, 60), width=2)
    layer = layer.filter(ImageFilter.GaussianBlur(2.2))
    out = Image.alpha_composite(img, layer)
    # 只保留原 alpha 内的内容
    out.putalpha(img.getchannel("A"))
    return out


def paint_cracks(img: Image.Image) -> Image.Image:
    w, h = img.size
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    cracks = [
        [(150, 520), (168, 600), (150, 680), (160, 760)],
        [(220, 880), (206, 960), (222, 1040)],
        [(120, 1080), (140, 1160), (132, 1240)],
    ]
    for pts in cracks:
        scaled = [(int(x * w / 329), int(y * h / 657)) for x, y in pts]
        d.line(scaled, fill=(52, 58, 66, 120), width=2)
        d.line([(x + 1, y + 1) for x, y in scaled], fill=(226, 232, 238, 70), width=1)
    layer = layer.filter(ImageFilter.GaussianBlur(0.4))
    out = Image.alpha_composite(img, layer)
    out.putalpha(img.getchannel("A"))
    return out


def main() -> None:
    src = Image.open(SRC).convert("RGBA")
    assert src.size == (329, 657), src.size
    arr = np.array(src)
    rgb, alpha = arr[..., :3].astype(np.float32), arr[..., 3].astype(np.float32)
    stone = stone_grade(rgb, alpha).astype(np.uint8)
    img = Image.fromarray(np.dstack([stone, arr[..., 3]]), "RGBA")
    img = paint_facets(img)
    img = paint_cracks(img)
    os.makedirs(OUT_DIR, exist_ok=True)
    img.save(OUT)
    print("wrote", OUT, img.size)


if __name__ == "__main__":
    main()
