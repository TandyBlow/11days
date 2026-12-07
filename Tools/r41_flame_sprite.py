# -*- coding: utf-8 -*-
"""A small watercolour flame sprite (luminance + alpha) for the burn flicker.

Additive tint comes from the SpriteRenderer colour, so the texture is drawn in
white/cream tones. Run with: python -I Tools/r41_flame_sprite.py
"""
from __future__ import annotations

import math
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Town", "flame.png")
W, H = 192, 256
SS = 2

rng = np.random.default_rng(7717)


def tongue_mask(cx: float, base_y: float, tip_y: float, half_w: float, lean: float) -> np.ndarray:
    """Filled teardrop: round base, pointed tip, slight lean."""
    yy, xx = np.mgrid[0:H * SS, 0:W * SS]
    yy = yy / SS
    xx = xx / SS
    span = max(1e-3, base_y - tip_y)
    t = np.clip((base_y - yy) / span, 0, 1)          # 0 at base, 1 at tip
    width = half_w * np.sin(np.pi * np.clip(t, 0, 1) ** 0.72) ** 0.9
    centre = cx + lean * t * t
    inside = (np.abs(xx - centre) < width) & (yy >= tip_y) & (yy <= base_y)
    # round the shoulders a little
    return inside.astype(np.float32)


def build() -> Image.Image:
    mask = np.zeros((H * SS, W * SS), np.float32)
    mask = np.maximum(mask, tongue_mask(96, 235, 68, 46, -16))
    mask = np.maximum(mask, tongue_mask(96, 240, 118, 54, 8))
    mask = np.maximum(mask, tongue_mask(60, 240, 178, 26, -6) * 0.9)
    mask = np.maximum(mask, tongue_mask(136, 242, 186, 22, 10) * 0.85)

    img = Image.fromarray((mask * 255).astype(np.uint8), "L")
    # watercolour edge: soften, then add pigment pooling at the rim
    soft = img.filter(ImageFilter.GaussianBlur(2.8))
    edge = np.asarray(img, np.float32) / 255.0 - np.asarray(soft, np.float32) / 255.0
    body = np.asarray(soft, np.float32) / 255.0

    yy, xx = np.mgrid[0:H * SS, 0:W * SS].astype(np.float32)
    yy /= SS
    xx /= SS
    # hot core low in the flame, cooling toward the tips (additive: bright = light)
    core = np.exp(-(((xx - 96) / 40.0) ** 2 + ((yy - 200) / 58.0) ** 2))
    tip = np.clip((235.0 - yy) / 210.0, 0, 1)
    lum = np.clip(0.38 + 0.62 * core + 0.10 * body - 0.34 * tip, 0, 1)

    # granulation
    noise = rng.normal(0, 0.05, lum.shape)
    lum = np.clip(lum + noise * body, 0, 1)
    rim = np.clip(edge * 3.0, 0, 1)
    lum = np.clip(lum - rim * 0.10, 0, 1)

    alpha = np.clip(body * 1.1 + rim * 0.3, 0, 1)
    rgba = np.zeros((H * SS, W * SS, 4), np.float32)
    val = (255 * lum).astype(np.float32)
    rgba[:, :, 0] = val
    rgba[:, :, 1] = val
    rgba[:, :, 2] = val
    rgba[:, :, 3] = np.clip(alpha * 255, 0, 255)
    out = Image.fromarray(rgba.astype(np.uint8), "RGBA").resize((W, H), Image.LANCZOS)
    return out


def main() -> None:
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img = build()
    img.save(OUT)
    print("wrote", OUT, img.size)


if __name__ == "__main__":
    main()
