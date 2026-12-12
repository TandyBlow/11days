# -*- coding: utf-8 -*-
"""R49B textures: thatch, green shingle, plaster, teal plank, awning stripes."""
import json, os, shutil
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter

ROOT = r"D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource/R49BTypes/textures")
SRC = os.path.join(ROOT, "ArtSource/R49Resident01/textures")
os.makedirs(OUT, exist_ok=True)
S = 512
rng = np.random.default_rng(4921)

def grain(size, amount=8, radius=1.1):
    n = rng.normal(0, 1, (size, size))
    n = gaussian_filter(n, radius)
    n /= max(1e-4, n.std())
    return n * amount

def finish(img, noise=5.0):
    a = np.asarray(img).astype(np.float32) + grain(S, noise)[..., None]
    a = gaussian_filter(a, (0.5, 0.5, 0))
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))

def normal_map(im, strength=1.2):
    a = np.asarray(im.convert("L")).astype(np.float32) / 255.0
    dx = np.roll(a, -1, axis=1) - np.roll(a, 1, axis=1)
    dy = np.roll(a, -1, axis=0) - np.roll(a, 1, axis=0)
    n = np.dstack((-dx * strength, dy * strength, np.ones_like(a)))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(np.clip((n * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8))

def thatch():
    img = Image.new("RGB", (S, S), (82, 132, 122))
    d = ImageDraw.Draw(img)
    for i in range(4200):
        x = int(rng.integers(0, S))
        y0 = int(rng.integers(-20, S))
        ln = int(rng.integers(18, 90))
        c = np.array([96, 150, 138], dtype=np.float32) * rng.uniform(0.72, 1.16, 3)
        if rng.random() < 0.18:
            c *= 0.78
        d.line([(x, y0), (x + int(rng.integers(-2, 3)), y0 + ln)],
               fill=tuple(int(v) for v in np.clip(c, 0, 255)), width=1)
    for y in range(0, S, 26):
        d.line([(0, y), (S, y)], fill=(64, 108, 100), width=1)
    return finish(img, 5.0)

def green():
    img = Image.new("RGB", (S, S), (32, 66, 50))
    d = ImageDraw.Draw(img)
    rows, cols = 12, 10
    rh, cw = S // rows, S // cols
    base = np.array([46, 96, 72], dtype=np.float32)
    for i in range(-1, rows + 1):
        off = cw // 2 if i % 2 else 0
        for j in range(-1, cols + 1):
            x, y = j * cw + off, i * rh
            c = base * rng.uniform(0.84, 1.12, 3)
            d.rounded_rectangle([x + 2, y + 2, x + cw - 3, y + rh + 4], radius=cw // 6,
                                fill=tuple(int(v) for v in np.clip(c, 0, 255)))
            d.line([(x + 4, y + 3), (x + cw - 6, y + 3)], fill=tuple(int(v) for v in np.minimum(255, c * 1.25)), width=1)
            d.line([(x + 3, y + rh - 3), (x + cw - 3, y + rh - 3)], fill=tuple(int(v) for v in c * 0.55), width=2)
    return finish(img, 5.0)

def plaster():
    img = Image.new("RGB", (S, S), (212, 184, 132))
    d = ImageDraw.Draw(img)
    for i in range(60):
        x, y = rng.integers(0, S), rng.integers(0, S)
        r = rng.integers(18, 70)
        c = np.array([212, 184, 132]) * rng.uniform(0.90, 1.05)
        d.ellipse([x - r, y - r, x + r, y + r], fill=tuple(int(v) for v in np.clip(c, 0, 255)))
    return finish(img, 4.0)

def teal():
    img = Image.new("RGB", (S, S), (52, 104, 104))
    d = ImageDraw.Draw(img)
    rh = S // 8
    for i in range(8):
        y = i * rh
        c = np.array([52, 104, 104], dtype=np.float32) * rng.uniform(0.90, 1.08, 3)
        d.rectangle([0, y, S, y + rh - 2], fill=tuple(int(v) for v in np.clip(c, 0, 255)))
        d.line([(0, y + rh - 1), (S, y + rh - 1)], fill=tuple(int(v) for v in c * 0.62), width=2)
        d.line([(0, y + 2), (S, y + 2)], fill=tuple(int(v) for v in np.minimum(255, c * 1.12)), width=1)
    return finish(img, 4.0)

def awning():
    img = Image.new("RGB", (S, S))
    d = ImageDraw.Draw(img)
    n = 8
    w = S // n
    red = np.array([178, 60, 50], dtype=np.float32)
    cream = np.array([234, 218, 188], dtype=np.float32)
    for i in range(n):
        c = red if i % 2 == 0 else cream
        d.rectangle([i * w, 0, (i + 1) * w, S], fill=tuple(int(v) for v in c))
        d.line([(i * w, 0), (i * w, S)], fill=(96, 44, 38), width=2)
    for i in range(180):
        x, y = rng.integers(0, S), rng.integers(0, S)
        d.point((x, y), fill=(120, 90, 70))
    return finish(img, 5.0)

items = {"thatch": thatch(), "green": green(), "plaster": plaster(), "teal": teal(), "awning": awning()}
for f in ("wood.png", "wood_n.png", "stone.png", "stone_n.png"):
    shutil.copy2(os.path.join(SRC, f), os.path.join(OUT, f))
meta = {}
for name, im in items.items():
    im.save(os.path.join(OUT, name + ".png"))
    normal_map(im).save(os.path.join(OUT, name + "_n.png"))
    meta[name] = {"size": im.size, "mean": [round(float(v), 1) for v in np.asarray(im).reshape(-1, 3).mean(0)]}
with open(os.path.join(OUT, "palette.json"), "w", encoding="utf-8") as f:
    json.dump(meta, f, ensure_ascii=False, indent=2)
print("TEXTURES", json.dumps(meta))
