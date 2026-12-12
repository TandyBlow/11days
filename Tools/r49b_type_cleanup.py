# -*- coding: utf-8 -*-
"""Fix stilt colour on Resident_02 and gold ridge on Shop_1 sprites."""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation

ROOT = r"D:/others/TapTapGameJam/11days_2"
ART = os.path.join(ROOT, "Assets/StrataShowcase/Art/R49B")


def load(p):
    return np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255.0


def save(a, p):
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(p)


a = load(os.path.join(ART, "Resident02_2D.png"))
alpha = a[..., 3] > 0.5
yy = np.indices(alpha.shape)[0] / alpha.shape[0]
stilt = alpha & (yy > 0.53) & (a[..., 2] > a[..., 0] + 0.03) & (a[..., 1] > a[..., 0] + 0.01)
stilt = binary_dilation(stilt, iterations=1) & alpha
lum = a[..., :3].mean(2, keepdims=True)
wood = np.array([0.47, 0.31, 0.18], dtype=np.float32)
a[stilt, :3] = np.clip(wood[None, :] * (0.45 + 1.25 * lum[stilt]), 0, 1)
save(a, os.path.join(ART, "Resident02_2D.png"))
print("STILT", int(stilt.sum()))

a = load(os.path.join(ART, "Shop1_2D.png"))
g = load(os.path.join(ROOT, "ArtSource/R49BTypes/shop1/shop1_color.png"))
alpha = a[..., 3] > 0.5
roof = (g[..., 1] > g[..., 0] + 0.03) & (g[..., 1] > g[..., 2] + 0.03) & (g[..., 3] > 0.5)
roof = binary_dilation(roof, iterations=3) & alpha
V = a[..., :3].max(2)
warm = roof & (a[..., 0] > a[..., 2] + 0.10) & (a[..., 1] > a[..., 2] + 0.06) & (V > 0.40)
warm = binary_dilation(warm, iterations=1) & roof
base = a[roof & ~warm][:, :3].mean(0)
lum = a[..., :3].mean(2, keepdims=True)
a[warm, :3] = np.clip(base[None, :] * (0.65 + 0.7 * lum[warm]), 0, 1)
save(a, os.path.join(ART, "Shop1_2D.png"))
print("RIDGE", int(warm.sum()), "roof", int(roof.sum()))
