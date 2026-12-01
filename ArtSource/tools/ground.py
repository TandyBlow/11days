"""给岛屿贴图里那块纯色草地加手绘感纹理：多频噪声 + 草叶笔触 + 边缘暗角。只改草地。"""
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

SRC = r"D:/others/TapTapGameJam/11days_2/Assets/Sprites/island_final_final.png"
OUT = r"D:/others/TapTapGameJam/11days_2/Library/_island_ground_preview.png"
PREV = r"D:/others/TapTapGameJam/11days_2/Library/_island_ground_small.png"

BASE = np.array([181, 230, 29])
NEW = np.array([122, 186, 60], np.float32)
rng = np.random.default_rng(11)


def value_noise(h, w, cells, rng):
    small = (rng.random((cells, cells)) * 255).astype(np.uint8)
    img = Image.fromarray(small, mode="L").resize((w, h), Image.BICUBIC)
    return np.asarray(img, np.float32) / 255.0 - 0.5


im = Image.open(SRC).convert("RGBA")
arr = np.array(im)
h, w = arr.shape[:2]
rgb = arr[:, :, :3].astype(np.int16)

mask = ((np.abs(rgb[:, :, 0] - BASE[0]) < 16) & (np.abs(rgb[:, :, 1] - BASE[1]) < 16)
        & (np.abs(rgb[:, :, 2] - BASE[2]) < 26))
mask_img = Image.fromarray((mask * 255).astype(np.uint8), "L").filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9))
mask_np = np.asarray(mask_img, np.float32) / 255.0

# --- 多频噪声 ---
detail = (value_noise(h, w, 96, rng) * 0.10
          + value_noise(h, w, 260, rng) * 0.075
          + value_noise(h, w, 620, rng) * 0.05)
patch = value_noise(h, w, 34, rng) * 0.12          # 大块深浅
grain = (rng.random((h, w), dtype=np.float32) - 0.5) * 0.045

# --- 草叶笔触：画在一张灰度图上，作为明暗叠加 ---
strokes = Image.new("L", (w, h), 128)
d = ImageDraw.Draw(strokes)
ys, xs = np.nonzero(mask_np > 0.5)
count = 26000
idx = rng.integers(0, len(xs), count)
for i in idx:
    x, y = int(xs[i]), int(ys[i])
    ln = int(rng.integers(3, 9))
    ang = float(rng.normal(-1.15, 0.35))           # 大致斜向
    dx, dy = int(round(np.cos(ang) * ln)), int(round(np.sin(ang) * ln))
    v = int(128 + (rng.integers(-42, 46)))
    d.line((x, y, x + dx, y + dy), fill=v, width=1)
strokes = strokes.filter(ImageFilter.GaussianBlur(0.6))
stroke_arr = np.asarray(strokes, np.float32) / 128.0 - 1.0    # -1..1
stroke_arr *= mask_np

# --- 边缘暗角 ---
edge = np.asarray(mask_img.filter(ImageFilter.GaussianBlur(46)), np.float32) / 255.0
ao = 0.62 + 0.38 * np.clip((edge - 0.10) / 0.62, 0.0, 1.0)
inner = np.asarray(mask_img.filter(ImageFilter.GaussianBlur(7)), np.float32) / 255.0
ao *= (0.74 + 0.26 * np.clip(inner, 0, 1))

lum = 1.0 + detail + patch + grain + stroke_arr * 0.24
lum *= ao

new = np.empty((h, w, 3), np.float32)
new[:, :, 0] = NEW[0] * lum
new[:, :, 1] = NEW[1] * lum * (1.0 + patch * 0.25)
new[:, :, 2] = NEW[2] * lum * (1.0 - patch * 0.30)

alpha = (np.asarray(mask_img.filter(ImageFilter.GaussianBlur(1.6)), np.float32) / 255.0)[:, :, None]
out_rgb = arr[:, :, :3].astype(np.float32) * (1 - alpha) + np.clip(new, 0, 255) * alpha
out = np.dstack([np.clip(out_rgb, 0, 255), arr[:, :, 3]]).astype(np.uint8)

img = Image.fromarray(out, "RGBA")
img.save(OUT)
prev = img.copy(); prev.thumbnail((1200, 1200)); prev.save(PREV)
crop = img.crop((1150, 700, 1750, 1000)); crop = crop.resize((1200, 600), Image.LANCZOS)
crop.save(r"D:/others/TapTapGameJam/11days_2/Library/_island_ground_crop.png")
print("done", float(mask_np.mean()))
