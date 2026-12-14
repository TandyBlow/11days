# -*- coding: utf-8 -*-
"""Warm watercolor recolor of the 16 road autotile sprites (keeps layout/alpha)."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "Assets/Resources/Ground/Road"
OUT = ROOT / "_simshots/r52/road_new"


def ramp(L):
    stops = [(0.08, (122, 82, 40)), (0.30, (176, 128, 78)), (0.55, (224, 180, 126)),
             (0.78, (244, 214, 160)), (0.95, (252, 240, 208))]
    L = np.clip(L, 0, 1)
    out = np.zeros(L.shape + (3,), np.float32)
    for (l0, c0), (l1, c1) in zip(stops[:-1], stops[1:]):
        t = np.clip((L - l0) / (l1 - l0), 0, 1)
        m = (L >= l0) & (L <= l1)
        for k in range(3):
            out[..., k] = np.where(m, c0[k] + (c1[k] - c0[k]) * t, out[..., k])
    out[L < stops[0][0]] = stops[0][1]
    out[L > stops[-1][0]] = stops[-1][1]
    return out / 255.0


def process(arr, seed=0):
    rgb = arr[..., :3].astype(np.float32) / 255.0
    a = arr[..., 3]
    L = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    base = ramp(L)
    # terracotta accent pixels (warm chroma)
    warm = np.clip((rgb[..., 0] - rgb[..., 2] - 0.12) * 4.0, 0, 1) * np.clip((L - 0.35) * 2.0, 0, 1)
    accent = np.array([226 / 255, 150 / 255, 104 / 255], np.float32)
    out = base * (1 - warm[..., None] * 0.55) + accent * (warm[..., None] * 0.55)
    out = out * 0.86 + rgb * 0.14
    # watercolor paper grain (low + fine)
    rng = np.random.RandomState(seed)
    h, w = L.shape
    n1 = rng.normal(0, 1, (h // 8 + 2, w // 8 + 2)).astype(np.float32)
    n1 = np.asarray(Image.fromarray(((n1 * 40) + 128).clip(0, 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32)
    n1 = (n1 - 128) / 255.0
    n2 = rng.normal(0, 1, (h, w)).astype(np.float32)
    grain = n1 * 0.06 + n2 * 0.022
    out = out * (1.0 + grain[..., None])
    out = np.clip(out, 0, 1)
    res = np.dstack([(out * 255).astype(np.uint8), a])
    return res


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for i in range(16):
        im = Image.open(SRC / f"road_{i:02d}.png").convert("RGBA")
        arr = np.asarray(im)
        res = process(arr, seed=i)
        Image.fromarray(res, "RGBA").save(OUT / f"road_{i:02d}.png")
    # sheet on grass
    sheet = Image.new("RGBA", (283 * 4, 141 * 4), (150, 198, 102, 255))
    for i in range(16):
        im = Image.open(OUT / f"road_{i:02d}.png").resize((283, 141), Image.LANCZOS)
        sheet.alpha_composite(im, ((i % 4) * 283, (i // 4) * 141))
    sheet.convert("RGB").save(OUT / "_sheet.jpg", quality=88)
    big = Image.new("RGBA", (566, 283), (150, 198, 102, 255))
    big.alpha_composite(Image.open(OUT / "road_05.png").convert("RGBA"))
    big.convert("RGB").save(OUT / "_tile05.jpg", quality=90)
    print("done", OUT)


if __name__ == "__main__":
    main()
