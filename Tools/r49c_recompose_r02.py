# -*- coding: utf-8 -*-
"""R49C method B: rebuild the Resident_02 opening from original blue plank patches."""
import os
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
C = ROOT / "ArtSource" / "R49C"
OUT = C / "resident02_recompose"
OUT.mkdir(parents=True, exist_ok=True)

orig = Image.open(ROOT / "Assets/Sprites/Resident_02_final.png").convert("RGBA")
draft = Image.open(ROOT / "Assets/StrataShowcase/Art/R49B/Resident02_2D.png").convert("RGBA")
W, H = draft.size

wall_patch = orig.crop((264, 392, 298, 455))
win_patch = orig.crop((300, 398, 332, 440))

tile = Image.new("RGBA", (wall_patch.width * 4, wall_patch.height * 2))
for j in range(2):
    for i in range(4):
        p = wall_patch.transpose(Image.FLIP_LEFT_RIGHT) if i % 2 else wall_patch
        tile.paste(p, (i * wall_patch.width, j * wall_patch.height))

quad = np.float32([[345, 352], [480, 350], [480, 506], [345, 508]])
src = np.float32([[0, 0], [tile.width, 0], [tile.width, tile.height], [0, tile.height]])
M = cv2.getPerspectiveTransform(src, quad)
wall = cv2.warpPerspective(np.asarray(tile), M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)

mask = Image.new("L", (W, H), 0)
ImageDraw.Draw(mask).polygon([tuple(p) for p in quad], fill=255)
mask = mask.filter(ImageFilter.GaussianBlur(2))

draft_rgb = np.asarray(draft.convert("RGB")).astype(np.float32)
wall_rgb = wall[..., :3].astype(np.float32)
m = np.asarray(mask).astype(np.float32)[..., None] / 255.0
blend = wall_rgb * 0.82 + draft_rgb * 0.18

# low-strength Poisson blend on the wall area
mask3 = (np.asarray(mask) > 127).astype(np.uint8) * 255
seam = cv2.seamlessClone(blend.astype(np.uint8), draft_rgb.astype(np.uint8), mask3, (412, 430), cv2.NORMAL_CLONE).astype(np.float32)
out_rgb = seam * 0.35 + blend * 0.65
out_rgb = draft_rgb * (1 - m) + out_rgb * m

# small dark window from the original
wx, wy = 380, 442
ww, wh = 33, 43
win = win_patch.resize((ww, wh), Image.LANCZOS)
wrgb = np.asarray(win.convert("RGB")).astype(np.float32)
wm = np.asarray(win.getchannel("A")).astype(np.float32)[..., None] / 255.0
wm = cv2.GaussianBlur(wm[..., 0], (3, 3), 0)[..., None]
x0, y0 = wx, wy
x1, y1 = wx + ww, wy + wh
region = out_rgb[y0:y1, x0:x1]
out_rgb[y0:y1, x0:x1] = region * (1 - wm) + wrgb * wm

out_rgb = np.clip(out_rgb, 0, 255).astype(np.uint8)
rgba = np.dstack([out_rgb, np.asarray(draft)[..., 3]])
Image.fromarray(rgba).save(OUT / "r02_recompose.png")

overlay = draft.copy()
ov = ImageDraw.Draw(overlay)
ov.line([tuple(p) for p in quad] + [tuple(quad[0])], fill=(255, 0, 0, 255), width=2)
ov.rectangle([wx, wy, wx + ww, wy + wh], outline=(0, 255, 0, 255), width=1)
overlay.save(OUT / "r02_recompose_overlay.png")
print("saved", OUT / "r02_recompose.png")
