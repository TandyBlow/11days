from PIL import Image, ImageFilter
import numpy as np
import os
import sys

SRC = r"D:\others\TapTapGameJam\11days_2\Assets\Sprites"
OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1\celified"
os.makedirs(OUT, exist_ok=True)


def celify(name, out_name, smooth=0, bands=3, outline=2.4, rim=2.0, shade=0.18):
    im = Image.open(os.path.join(SRC, name)).convert("RGBA")
    if smooth:
        im = im.filter(ImageFilter.MedianFilter(smooth))
        im = im.filter(ImageFilter.GaussianBlur(0.8))
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb = a[..., :3]
    alpha = a[..., 3]
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]

    # 三段明暗：保留原色相，向暖高光/冷阴影各推一点
    lv = np.clip(np.floor(lum * bands) / max(1, bands - 1), 0, 1)
    lv = 0.55 * lv + 0.45 * lum
    shadow = np.array([0.82, 0.90, 1.04], np.float32)
    high = np.array([1.10, 1.03, 0.92], np.float32)
    tint = shadow[None, None, :] * (1 - lv[..., None]) + high[None, None, :] * lv[..., None]
    rgb2 = np.clip(rgb * tint, 0, 1)

    # 顶部略亮、底部略暗，补一点体积
    yy = np.linspace(1 + shade, 1 - shade, rgb.shape[0], dtype=np.float32)[:, None, None]
    rgb2 = np.clip(rgb2 * yy, 0, 1)

    # 内描边
    am = Image.fromarray((alpha * 255).astype(np.uint8), "L")
    inner = np.asarray(am.filter(ImageFilter.MinFilter(5))).astype(np.float32) / 255.0
    edge = np.clip(alpha - inner, 0, 1)
    ink = np.array([0.24, 0.18, 0.14], np.float32)
    rgb2 = rgb2 * (1 - edge[..., None] * min(0.85, outline / 3.0)) + ink[None, None, :] * (edge[..., None] * min(0.85, outline / 3.0))

    # 左上轮廓光：原 alpha 减去向右下偏移的 alpha
    shifted = np.zeros_like(alpha)
    dx, dy = 4, 4
    shifted[dy:, dx:] = alpha[:-dy, :-dx]
    rim_mask = np.clip(alpha - shifted, 0, 1)
    rim_mask = np.asarray(Image.fromarray((rim_mask * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) / 255.0
    warm = np.array([1.0, 0.90, 0.70], np.float32)
    rgb2 = np.clip(rgb2 + rim_mask[..., None] * warm[None, None, :] * (rim * 0.22), 0, 1)

    out = np.dstack([rgb2, alpha])
    Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, out_name))
    print(out_name, im.size)


if __name__ == "__main__":
    celify("Decoration_01.png", "tree_cel.png", smooth=0, bands=3, shade=0.10)
    celify("Shop_1.png", "shop1_cel.png", smooth=7, bands=3, shade=0.14)
    celify("Shop_2.png", "shop2_cel.png", smooth=7, bands=3, shade=0.14)
    celify("Shop_3.png", "shop3_cel.png", smooth=7, bands=3, shade=0.14)
    celify("Shop_4.png", "shop4_cel.png", smooth=7, bands=3, shade=0.14)
    celify("Shop_5.png", "shop5_cel.png", smooth=7, bands=3, shade=0.14)
    celify("Shop_6.png", "shop6_cel.png", smooth=7, bands=3, shade=0.14)
    celify("Farmland_00_final.png", "farm_cel.png", smooth=0, bands=3, shade=0.08, outline=1.2)
    celify("Road_01_final.png", "road_cel.png", smooth=0, bands=3, shade=0.06, outline=1.0)
    celify("Resident_01_final.png", "house_cel.png", smooth=0, bands=3, shade=0.14)
