"""ComfyUI 生成图的游戏化后处理：抠背景、去烘焙阴影、补投影、裁切缩放。"""
from PIL import Image, ImageDraw, ImageFilter
import numpy as np
from scipy import ndimage
import sys


def cutout(im, tol=46, feather=1.2, min_area=400):
    a = np.asarray(im.convert("RGB")).astype(np.float32)
    h, w, _ = a.shape
    border = np.concatenate([a[0], a[-1], a[:, 0], a[:, -1]])
    bg = np.median(border, axis=0)
    dist = np.linalg.norm(a - bg, axis=2)
    near = dist < tol
    seed = np.zeros((h, w), bool)
    seed[0, :] = seed[-1, :] = seed[:, 0] = seed[:, -1] = True
    bgmask = ndimage.binary_propagation(seed & near, mask=near)
    # 被喷泉/建筑围住的纯背景块（与背景几乎同色）直接抠掉
    bgmask |= dist < tol * 0.4
    # 被建筑围住的烘焙阴影：仅清理紧邻背景的低饱和暗灰块
    mx = a.max(axis=2)
    sat = (mx - a.min(axis=2)) / np.maximum(mx, 1)
    lum = a.mean(axis=2)
    near_bg = ndimage.binary_dilation(bgmask, iterations=60)
    bgmask |= near_bg & (sat < 0.10) & (lum < bg.mean() * 0.96) & (lum > 55)
    alpha = (~bgmask)
    # 去掉悬空中最细碎的碎屑（花瓣、噪点），保留箱子等成块物件
    labels, n = ndimage.label(alpha)
    if n > 1:
        sizes = ndimage.sum(alpha, labels, range(1, n + 1))
        keep = np.zeros(n + 1, bool)
        keep[1:] = sizes >= min_area
        alpha = keep[labels]
    alpha = ndimage.gaussian_filter(alpha.astype(np.float32), feather)
    rgba = np.dstack([a, np.clip(alpha, 0, 1) * 255]).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA")


def add_shadow(im, strength=85, spread=0.86, height=0.16):
    w, h = im.size
    pad = int(h * 0.08)
    canvas = Image.new("RGBA", (w, h + pad), (0, 0, 0, 0))
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(sh)
    cx, cy = w / 2, h - h * height * 0.15
    ew, eh = w * spread, h * height
    d.ellipse([cx - ew / 2, cy - eh / 2, cx + ew / 2, cy + eh / 2], fill=(46, 54, 40, strength))
    canvas = Image.alpha_composite(canvas, sh.filter(ImageFilter.GaussianBlur(h * 0.02)))
    canvas.alpha_composite(im, (0, 0))
    return canvas


def fit(im, target_w):
    bbox = im.getbbox()
    if bbox:
        im = im.crop(bbox)
    w, h = im.size
    return im.resize((target_w, max(1, round(h * target_w / w))), Image.LANCZOS)


def process(src, dst, target_w, shadow=True, tol=46):
    im = cutout(Image.open(src), tol=tol)
    if shadow:
        im = add_shadow(im)
    im = fit(im, target_w)
    im.save(dst)
    print(dst, im.size)


if __name__ == "__main__":
    src, dst, w = sys.argv[1], sys.argv[2], int(sys.argv[3])
    process(src, dst, w, shadow="--noshadow" not in sys.argv)
