# -*- coding: utf-8 -*-
"""Resident_01 detail cleanup: mute roof sheen, neutralise chimney stone and gold caps."""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation

ROOT = r"D:/others/TapTapGameJam/11days_2"
BASE = os.path.join(ROOT, "Assets/StrataShowcase/Art/R49/Resident01_2D_graded.png")
GUIDE = os.path.join(ROOT, "ArtSource/R49Resident01/resident01_color.png")
OUT = os.path.join(ROOT, "Assets/StrataShowcase/Art/R49B/Resident01b_2D.png")
os.makedirs(os.path.dirname(OUT), exist_ok=True)

a = np.asarray(Image.open(BASE).convert("RGBA")).astype(np.float32) / 255.0
g = np.asarray(Image.open(GUIDE).convert("RGBA")).astype(np.float32) / 255.0
alpha = a[..., 3] > 0.5
roof = (g[..., 2] > g[..., 0] + 0.04) & (g[..., 3] > 0.5)
stone = ((g[..., 1] / np.maximum(g[..., 0], 0.01) > 0.82) &
         (g[..., 2] / np.maximum(g[..., 0], 0.01) > 0.70) & (g[..., 0] > 0.35) & ~roof)
roof = binary_dilation(roof, iterations=2) & alpha
stone = binary_dilation(stone, iterations=2) & alpha & ~roof
lum = a[..., :3].mean(2, keepdims=True)

a[roof, :3] = lum[roof] + (a[roof, :3] - lum[roof]) * 0.40
a[roof, :3] = a[roof, :3] * 0.78 + np.array([0.30, 0.35, 0.52]) * 0.22
a[stone, :3] = lum[stone] + (a[stone, :3] - lum[stone]) * 0.55
a[stone, :3] = a[stone, :3] * 0.92 + np.array([0.56, 0.50, 0.45]) * 0.08

yy = np.indices(alpha.shape)[0] / alpha.shape[0]
gold = alpha & (yy < 0.30) & (a[..., 1] - a[..., 2] > 0.20) & (a[..., 0] > 0.55)
gold = binary_dilation(gold, iterations=1) & alpha
a[gold, :3] = lum[gold] + (a[gold, :3] - lum[gold]) * 0.10
a[gold, :3] = a[gold, :3] * 0.85 + np.array([0.55, 0.53, 0.48]) * 0.15

yy = np.indices(alpha.shape)[0] / alpha.shape[0]
xx = np.indices(alpha.shape)[1] / alpha.shape[1]
wall = alpha & (yy > 0.42) & (a[..., 0] - a[..., 2] > 0.05)
wall_l = wall & (xx < 0.5)
wall_r = wall & (xx >= 0.5)
a[wall_l, :3] *= np.array([1.18, 1.12, 1.02])
a[wall_r, :3] *= np.array([0.85, 0.86, 0.90])
lum2 = a[..., :3].mean(2, keepdims=True)
a[wall, :3] = np.clip(lum2[wall] + (a[wall, :3] - lum2[wall]) * 1.45, 0, 1)

a[..., :3] = np.clip(a[..., :3] * 1.10, 0, 1)

from scipy.ndimage import gaussian_filter
V = a[..., :3].max(2)
S = (a[..., :3].max(2) - a[..., :3].min(2)) / np.maximum(a[..., :3].max(2), 1e-6)
patch = roof & (xx < 0.55) & (yy < 0.48) & (S < 0.18) & (V > 0.45)
patch = binary_dilation(patch, iterations=1) & roof
blur = gaussian_filter(a[..., :3], (4, 4, 0))
a[patch, :3] = a[patch, :3] * 0.35 + blur[patch] * 0.65
print("PATCH", int(patch.sum()))

out = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
out.save(OUT)
print("SAVED", OUT, "roof", int(roof.sum()), "stone", int(stone.sum()), "gold", int(gold.sum()))
