# -*- coding: utf-8 -*-
"""Paint 16 road autotile variants.

Bit order: 1 = +x neighbour, 2 = +y, 4 = -x, 8 = -y.
Sprite edges: +x top-right, +y top-left, -x bottom-left, -y bottom-right.
Run with: python -I Tools/gen_road_tiles.py
"""
from __future__ import annotations

import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Ground", "Road")
os.makedirs(OUT_DIR, exist_ok=True)

W, H = 283, 142
SS = 4
rng = np.random.default_rng(1147)

TEX_PATH = os.path.join(ROOT, "ArtSource", "Day1", "textures", "road_stone.png")
_tex = None
if os.path.exists(TEX_PATH):
    _tex = Image.open(TEX_PATH).convert("RGB")

FILL = (196, 178, 148)
FILL_L = (212, 196, 166)
FILL_D = (176, 158, 130)
RIM = (116, 96, 74)
PEBBLE = (168, 150, 122)
PEBBLE_L = (206, 190, 160)
GRASS = (118, 164, 84)


def diamond_poly(inset: float = 0.0) -> list[tuple[float, float]]:
    cx, cy = W / 2, H / 2
    return [(cx, inset), (W - inset, cy), (cx, H - inset), (inset, cy)]


def scaled(points: list[tuple[float, float]]) -> list[tuple[float, float]]:
    return [(x * SS, y * SS) for x, y in points]


def edge_rims(mask: int) -> list[tuple[tuple[float, float], tuple[float, float]]]:
    """Rim segments for edges without a neighbour."""
    cx, cy = W / 2, H / 2
    top, right, bottom, left = (cx, 0), (W, cy), (cx, H), (0, cy)
    segments = []
    if not (mask & 1): segments.append((top, right))       # +x
    if not (mask & 2): segments.append((left, top))        # +y
    if not (mask & 4): segments.append((left, bottom))     # -x
    if not (mask & 8): segments.append((bottom, right))    # -y
    return segments


def draw_tile(mask: int) -> Image.Image:
    img = Image.new("RGBA", (W * SS, H * SS), (0, 0, 0, 0))
    poly = scaled(diamond_poly())
    if _tex is not None:
        tex = _tex.resize((W * SS, W * SS), Image.LANCZOS).resize((W * SS, H * SS), Image.LANCZOS)
        dm = Image.new("L", img.size, 0)
        ImageDraw.Draw(dm).polygon(poly, fill=255)
        img.paste(tex, (0, 0), dm)
    else:
        ImageDraw.Draw(img).polygon(poly, fill=FILL + (255,))

    # 细节画在独立图层再叠回去，直接往底图上画会改写 alpha 打出半透明洞
    overlay = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)

    # mottling, kept low-contrast so neighbouring tiles join softly
    for _ in range(0 if _tex is not None else int(rng.integers(12, 20))):
        x = rng.uniform(20, W - 20)
        y = rng.uniform(10, H - 10)
        rx = rng.uniform(10, 32)
        ry = rx * rng.uniform(0.35, 0.6)
        tone = FILL_L if rng.random() < 0.5 else FILL_D
        d.ellipse([(x - rx) * SS, (y - ry) * SS, (x + rx) * SS, (y + ry) * SS], fill=tone + (48,))

    # pebbles
    for _ in range(0 if _tex is not None else int(rng.integers(10, 17))):
        x = rng.uniform(14, W - 14)
        y = rng.uniform(8, H - 8)
        rx = rng.uniform(1.2, 3.6)
        ry = rx * rng.uniform(0.6, 0.9)
        d.ellipse([(x - rx) * SS, (y - ry) * SS, (x + rx) * SS, (y + ry) * SS], fill=PEBBLE + (230,))
        d.ellipse([(x - rx * 0.6) * SS, (y - ry * 0.65) * SS, x * SS, y * SS], fill=PEBBLE_L + (200,))

    # rim only where the path is exposed
    for a, b in edge_rims(mask):
        d.line(scaled([a, b]), fill=RIM + (255,), width=int(5.2 * SS), joint="curve")

    # little grass bites into exposed edges
    for a, b in edge_rims(mask):
        for _ in range(2):
            t = rng.uniform(0.18, 0.82)
            x = a[0] + (b[0] - a[0]) * t
            y = a[1] + (b[1] - a[1]) * t
            inward = (-(b[1] - a[1]), b[0] - a[0])
            length = math.hypot(*inward) or 1.0
            nx, ny = inward[0] / length, inward[1] / length
            if (x - W / 2) * nx + (y - H / 2) * ny < 0:
                nx, ny = -nx, -ny
            for _ in range(3):
                sx = x + nx * rng.uniform(0.5, 3.0)
                sy = y + ny * rng.uniform(0.5, 3.0)
                ex = sx + nx * rng.uniform(2, 5) + rng.uniform(-1.5, 1.5)
                ey = sy + ny * rng.uniform(2, 5) - rng.uniform(2, 6)
                d.line([(sx * SS, sy * SS), (ex * SS, ey * SS)], fill=GRASS + (150,), width=int(1.6 * SS))

    img = Image.alpha_composite(img, overlay)

    # hard diamond mask: everything outside is transparent
    mask_img = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask_img).polygon(poly, fill=255)
    img.putalpha(Image.composite(img.getchannel("A"), Image.new("L", img.size, 0), mask_img))

    # 外缘草须：只在没有邻居的边向外伸出，弱化“贴纸”硬边
    fringe = ImageDraw.Draw(img)
    cx, cy = W / 2, H / 2
    for a, b in edge_rims(mask):
        for _ in range(14):
            t = rng.uniform(0.12, 0.88)
            x = a[0] + (b[0] - a[0]) * t
            y = a[1] + (b[1] - a[1]) * t
            nx, ny = x - cx, y - cy
            ln = math.hypot(nx, ny) or 1.0
            nx, ny = nx / ln, ny / ln
            sx, sy = x + nx * rng.uniform(0.5, 2.0), y + ny * rng.uniform(0.5, 2.0)
            ex, ey = sx + nx * rng.uniform(4.0, 10.0) + rng.uniform(-1.6, 1.6), sy + ny * rng.uniform(1.0, 4.0)
            fringe.line([(sx * SS, sy * SS), (ex * SS, ey * SS)],
                        fill=GRASS + (int(rng.integers(90, 160)),), width=int(1.3 * SS))

    arr = np.array(img).astype(np.float32)
    noise = rng.normal(0, 4.5, (arr.shape[0], arr.shape[1], 1))
    arr[:, :, :3] = np.clip(arr[:, :, :3] + noise, 0, 255)
    img = Image.fromarray(arr.astype(np.uint8), "RGBA")
    return img.resize((W, H), Image.LANCZOS)


def main() -> None:
    for mask in range(16):
        tile = draw_tile(mask)
        path = os.path.join(OUT_DIR, f"road_{mask:02d}.png")
        tile.save(path)
    print("wrote", 16, "tiles to", OUT_DIR)


if __name__ == "__main__":
    main()
