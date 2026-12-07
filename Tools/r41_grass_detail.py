# -*- coding: utf-8 -*-
"""Generate the R41 ground detail tiles and the low-frequency coverage noise."""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R41Ground")
S = 1024


def draw_blade(d, rng, cx, cy, ang, length, width, col, alpha):
    lean = rng.uniform(-0.55, 0.55)
    pts = []
    for i in range(11):
        t = i / 10
        a = ang + lean * t
        pts.append((cx + math.sin(a) * length * t, cy - math.cos(a) * length * t * (1 - 0.12 * t)))
    for ox in (-S, 0, S):
        for oy in (-S, 0, S):
            d.line([(x + ox, y + oy) for x, y in pts], fill=col + (alpha,), width=max(1, int(round(width))), joint="curve")


def make_tile(seed, short, flowers, lean):
    rng = random.Random(seed)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    palette = [(56, 86, 32), (74, 104, 36), (96, 122, 46), (120, 140, 58), (150, 160, 74), (70, 96, 40)]
    dry = [(150, 136, 84), (166, 148, 96), (132, 118, 76)]
    light = [(176, 196, 92), (196, 208, 116)]
    for c in range(110):
        cx, cy = rng.uniform(0, S), rng.uniform(0, S)
        n = rng.randint(16, 48)
        spread = rng.uniform(18, 62)
        base_ang = rng.uniform(-lean, lean)
        for _ in range(n):
            bx = cx + rng.gauss(0, spread * 0.5)
            by = cy + rng.gauss(0, spread * 0.35)
            ln = rng.uniform(*short)
            draw_blade(d, rng, bx, by, base_ang + rng.uniform(-lean, lean), ln,
                       rng.uniform(1.0, 2.8), rng.choice(palette if rng.random() > 0.12 else dry),
                       rng.randint(80, 175))
    for _ in range(1600):
        ln = rng.uniform(short[0] * 0.6, short[1] * 0.8)
        draw_blade(d, rng, rng.uniform(0, S), rng.uniform(0, S),
                   rng.uniform(-lean * 1.3, lean * 1.3), ln, rng.uniform(0.8, 1.8),
                   rng.choice(palette if rng.random() > 0.1 else dry), rng.randint(55, 135))
    for _ in range(420):
        draw_blade(d, rng, rng.uniform(0, S), rng.uniform(0, S),
                   rng.uniform(-lean, lean), rng.uniform(6, 20), rng.uniform(0.8, 1.5),
                   rng.choice(light), rng.randint(50, 110))
    for _ in range(flowers):
        fx, fy = rng.uniform(0, S), rng.uniform(0, S)
        kind = rng.random()
        col = (250, 246, 214) if kind < 0.6 else ((246, 214, 96) if kind < 0.9 else (236, 160, 150))
        for _ in range(rng.randint(1, 3)):
            x, y, r = fx + rng.gauss(0, 5), fy + rng.gauss(0, 5), rng.uniform(1.0, 2.4)
            for ox in (-S, 0, S):
                for oy in (-S, 0, S):
                    d.ellipse([x - r + ox, y - r + oy, x + r + ox, y + r + oy], fill=col + (rng.randint(120, 200),))
    return img.filter(ImageFilter.GaussianBlur(0.5))


def make_noise(size=512):
    rng = np.random.default_rng(4119)
    acc = np.zeros((size, size), np.float32)
    amp = 1.0
    total = 0.0
    for cells in (4, 8, 16, 32, 64):
        small = rng.random((cells, cells)).astype(np.float32)
        layer = np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC), np.float32) / 255.0
        acc += layer * amp
        total += amp
        amp *= 0.55
    acc /= total
    acc = np.clip((acc - acc.min()) / max(1e-6, acc.max() - acc.min()), 0, 1)
    Image.fromarray((acc * 255).astype(np.uint8)).save(os.path.join(OUT, "ground_noise.png"))


def main():
    a = make_tile(4110, (16, 46), 55, 0.55)
    a.save(os.path.join(OUT, "grass_detail_a.png"))
    b = make_tile(4111, (10, 30), 24, 1.05)
    b.save(os.path.join(OUT, "grass_detail_b.png"))
    make_noise()
    print("grass detail tiles done")


if __name__ == "__main__":
    main()
