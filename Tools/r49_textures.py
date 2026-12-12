# -*- coding: utf-8 -*-
"""R49 pilot textures: procedural wood/slate/stone/pale in the sprite palette, extracted door."""
import json, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter

ROOT = r"D:/others/TapTapGameJam/11days_2"
SRC = os.path.join(ROOT, "Assets/Sprites/Resident_01_final.png")
OUT = os.path.join(ROOT, "ArtSource/R49Resident01/textures")
os.makedirs(OUT, exist_ok=True)
S = 512
rng = np.random.default_rng(4911)

def grain(size, amount=10, radius=1.2):
    n = rng.normal(0, 1, (size, size))
    n = gaussian_filter(n, radius)
    n /= max(1e-4, n.std())
    return n * amount

def finish(img, noise=6.0):
    a = np.asarray(img).astype(np.float32)
    a += grain(S, noise)[..., None]
    a = gaussian_filter(a, (0.5, 0.5, 0))
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))

def normal_map(im, strength=1.4):
    a = np.asarray(im.convert("L")).astype(np.float32) / 255.0
    dx = np.roll(a, -1, axis=1) - np.roll(a, 1, axis=1)
    dy = np.roll(a, -1, axis=0) - np.roll(a, 1, axis=0)
    n = np.dstack((-dx * strength, dy * strength, np.ones_like(a)))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(np.clip((n * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8))

def wood(pale=False):
    img = Image.new("RGB", (S, S))
    d = ImageDraw.Draw(img)
    rows = 16
    rh = S // rows
    base = np.array([206, 186, 150] if pale else [135, 88, 50], dtype=np.float32)
    for i in range(rows):
        y = i * rh
        c = base * rng.uniform(0.92, 1.06, 3)
        d.rectangle([0, y, S, y + rh - 1], fill=tuple(int(v) for v in np.clip(c, 0, 255)))
        d.line([(0, y + rh - 1), (S, y + rh - 1)], fill=tuple(int(v) for v in c * 0.90), width=1)
        d.line([(0, y), (S, y)], fill=tuple(int(v) for v in np.minimum(255, c * 1.06)), width=1)
        for k in range(4 if pale else 6):
            ph = rng.uniform(0, 2 * np.pi)
            amp = rng.uniform(1, 4)
            freq = rng.integers(2, 5)
            yy = y + rng.uniform(6, rh - 8)
            col = tuple(int(v) for v in np.clip(c * rng.uniform(0.72, 1.15), 0, 255))
            pts = [(x, yy + amp * np.sin(2 * np.pi * freq * x / S + ph)) for x in range(0, S + 1, 8)]
            d.line(pts, fill=col, width=1)
        if not pale and i in (2, 5):
            kx, ky = rng.integers(40, S - 40), y + rh // 2
            for w, h in ((14, 6), (9, 4)):
                d.ellipse([kx - w, ky - h, kx + w, ky + h], outline=tuple(int(v) for v in c * 0.5), width=2)
    return finish(img, 4.0 if pale else 7.0)

def slate():
    img = Image.new("RGB", (S, S))
    d = ImageDraw.Draw(img)
    rows, cols = 10, 12
    rh, cw = S // rows, S // cols
    base = np.array([74, 78, 94], dtype=np.float32)
    d.rectangle([0, 0, S, S], fill=(48, 50, 60))
    for i in range(-1, rows + 1):
        off = (cw // 2) if i % 2 else 0
        for j in range(-1, cols + 1):
            x = j * cw + off
            y = i * rh
            ci = (i % rows, j % cols)
            r = np.random.default_rng(1000 + ci[0] * 31 + ci[1] * 7)
            c = base * r.uniform(0.82, 1.14)
            c[2] *= r.uniform(0.96, 1.06)
            box = [x + 2, y + 2, x + cw - 2, y + rh + 6]
            d.rounded_rectangle(box, radius=cw // 5, fill=tuple(int(v) for v in np.clip(c, 0, 255)))
            d.line([(x + 4, y + 4), (x + cw - 6, y + 4)], fill=tuple(int(v) for v in np.minimum(255, c * 1.45)), width=2)
            d.line([(x + 3, y + rh - 2), (x + cw - 3, y + rh - 2)], fill=tuple(int(v) for v in c * 0.55), width=2)
            for k in range(3):
                sy = y + r.uniform(8, rh - 4)
                d.line([(x + 8, sy), (x + cw - 10, sy + r.uniform(-3, 3))], fill=tuple(int(v) for v in c * r.uniform(0.7, 1.1)), width=1)
    return finish(img, 5.0)

def stone():
    img = Image.new("RGB", (S, S))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, S, S], fill=(150, 134, 122))
    y = -30
    while y < S:
        h = int(rng.integers(54, 86))
        x = -int(rng.integers(0, 100))
        while x < S:
            w = int(rng.integers(72, 150))
            c = np.array([176.0, 150.0, 134.0]) * rng.uniform(0.88, 1.10) + rng.uniform(-3, 3, 3)
            d.rounded_rectangle([x + 3, y + 3, x + w - 4, y + h - 4], radius=8,
                                fill=tuple(int(v) for v in np.clip(c, 0, 255)))
            d.line([(x + 6, y + 5), (x + w - 8, y + 5)], fill=tuple(int(v) for v in np.minimum(255, c * 1.14)), width=2)
            d.line([(x + 5, y + h - 6), (x + w - 5, y + h - 6)], fill=tuple(int(v) for v in c * 0.7), width=2)
            x += w
        y += h
    return finish(img, 8.0)

def door_texture():
    src = Image.open(SRC).convert("RGBA")
    bg = Image.new("RGBA", src.size, (235, 232, 225, 255))
    bg.alpha_composite(src)
    im = bg.convert("RGB").crop((140, 455, 172, 532))
    a = np.asarray(im).astype(np.float32)
    lum = a.mean(axis=2)
    low = gaussian_filter(lum, 12.0)
    low = np.maximum(low, 1e-3)
    a = a / low[..., None] * max(30.0, float(lum.mean()))
    a *= 0.82
    out = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((256, 512), Image.LANCZOS)
    return out

items = {"wood": wood(False), "pale": wood(True), "slate": slate(), "stone": stone(), "door": door_texture()}
meta = {}
for name, im in items.items():
    im.save(os.path.join(OUT, name + ".png"))
    normal_map(im, 1.2).save(os.path.join(OUT, name + "_n.png"))
    meta[name] = {"size": im.size, "mean": [round(float(v), 1) for v in np.asarray(im).reshape(-1, 3).mean(0)]}
with open(os.path.join(OUT, "palette.json"), "w", encoding="utf-8") as f:
    json.dump(meta, f, ensure_ascii=False, indent=2)
print("TEXTURES", json.dumps(meta))
