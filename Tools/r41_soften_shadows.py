# -*- coding: utf-8 -*-
"""Soften the baked R41 shadow silhouettes.

The bake writes a solid alpha silhouette; at game zoom the cast reads as a flat
cut-out. Blur the alpha band, add a little granulation and trim the core so the
multiply-blend shadow has a wet watercolour falloff instead of a hard sticker.

Run with: python -I Tools/r41_soften_shadows.py
"""
from __future__ import annotations

import os
import shutil

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIR = os.path.join(ROOT, "Assets", "Resources", "R41Ground")
BACKUP = os.path.join(ROOT, "ArtSource", "R41Ground", "shadows_old")
NAMES = ["bungalow", "hut", "shop", "tower"]
SIGMA = 7.0


def soft_noise(shape: tuple[int, int], seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    small = rng.normal(0, 1, (12, 12)).astype(np.float32)
    im = Image.fromarray(((small - small.min()) / (np.ptp(small) + 1e-6) * 255).astype(np.uint8))
    im = im.resize((shape[1], shape[0]), Image.BICUBIC)
    n = np.asarray(im, np.float32) / 255.0
    return 0.94 + n * 0.06


def process(path: str, seed: int) -> None:
    im = Image.open(path).convert("RGBA")
    a = np.asarray(im.getchannel("A"), np.float32) / 255.0
    blurred = np.asarray(im.getchannel("A").filter(ImageFilter.GaussianBlur(SIGMA)), np.float32) / 255.0
    # keep the core a bit under 1 so the overlap with a neighbouring shadow does not double
    core = np.clip(blurred * 1.12, 0, 1)
    core = np.where(a > 0.02, core, 0)
    arr = np.asarray(im).astype(np.float32)
    arr[:, :, 3] = np.clip(core * soft_noise(core.shape, seed) * 255.0, 0, 255)
    out = Image.fromarray(arr.astype(np.uint8), "RGBA")
    out.save(path)


def main() -> None:
    os.makedirs(BACKUP, exist_ok=True)
    for i, name in enumerate(NAMES):
        for suffix in ("_shadow", "_cast"):
            p = os.path.join(DIR, name + suffix + ".png")
            if not os.path.exists(p):
                continue
            b = os.path.join(BACKUP, name + suffix + ".png")
            if not os.path.exists(b):
                shutil.copy2(p, b)
            process(p, 9101 + i * 7)
            print("softened", os.path.basename(p))


if __name__ == "__main__":
    main()
