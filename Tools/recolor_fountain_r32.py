"""Recolor the fountain water toward blue; stone stays warm.
Run with Anaconda python (numpy + PIL). Writes a candidate for review first.
"""
from pathlib import Path
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"D:\others\TapTapGameJam\11days_2")
SRC = ROOT / "Assets/Sprites/Decoration_02.png"
BAK = ROOT / "ArtSource/Backup/r32_fountain/Decoration_02.pre_blue.png"
OUT = ROOT / "_simshots/r32_water/fountain_blue_candidate.png"

BAK.parent.mkdir(parents=True, exist_ok=True)
OUT.parent.mkdir(parents=True, exist_ok=True)
if not BAK.exists():
    shutil.copy2(SRC, BAK)

im = Image.open(SRC).convert("RGBA")
w, h = im.size
mask = Image.new("L", (w, h), 0)
d = ImageDraw.Draw(mask)
# bottom basin water ring, pulled inside the stone rim
d.ellipse((95, 790, 805, 1225), fill=255)
d.ellipse((285, 815, 615, 1200), fill=0)
# middle bowl water, inside the rim
d.ellipse((310, 560, 610, 710), fill=255)
d.ellipse((365, 600, 555, 690), fill=0)
# top bowl water, inside the rim
d.ellipse((335, 305, 565, 405), fill=255)
d.ellipse((380, 330, 520, 390), fill=0)
# falling streams stay cream/foam; only the pools get the blue shift
mask = mask.filter(ImageFilter.GaussianBlur(4))
m = np.asarray(mask).astype(np.float32) / 255.0

rgba = np.asarray(im).astype(np.float32) / 255.0
alpha = rgba[:, :, 3]
# color gate: inside stream polygons only recolor pale (low-sat) pixels
rgb = rgba[:, :, :3]
mx = rgb.max(axis=2)
mn = rgb.min(axis=2)
sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
hsv = np.asarray(im.convert("HSV")).astype(np.float32)
H = hsv[:, :, 0] / 255.0
S = hsv[:, :, 1] / 255.0
V = hsv[:, :, 2] / 255.0

# water is green/teal (hue 0.14-0.40); warm stone (0.05-0.13) is protected
hue_gate = np.clip((H - 0.12) / 0.04, 0, 1) * np.clip((0.44 - H) / 0.05, 0, 1)
m = m * hue_gate * (alpha > 0.15) * 0.85
blue_h = 0.555  # PIL HSV hue 0..1; 0.555 ~ water blue
newH = H * (1 - m) + blue_h * m
newS = np.clip(S * (1 - m) + np.clip(S * 1.15 + 0.10, 0, 1) * m, 0, 1)
newV = np.clip(V * (1 - m) + np.clip(V * 1.04 + 0.01, 0, 1) * m, 0, 1)
hsv2 = np.stack([newH * 255, newS * 255, newV * 255], axis=2).astype(np.uint8)
out = Image.fromarray(hsv2, "HSV").convert("RGBA")
out.putalpha(Image.fromarray((alpha * 255).astype(np.uint8), "L"))

out.save(OUT)
print(OUT, out.size)
