# -*- coding: utf-8 -*-
"""Round 38 集成：生成图 → 精灵图。

- 背景去除（角点泛洪 + 羽化）
- 按真实占地缩放：底座菱形宽 566px（4 格 × 0.2 × √2 × 500px/单位）
- R30 分级（亮度/对比/饱和/暖色）
- 5px 接触线
- 落到 640×canvasH 画布，底座底角对齐画布底边中心（pivot 0.5,0）
- 输出到 Assets/Sprites/<name>.png（.meta 保留），并另存 ArtSource/R38Out/<name>.png 供复核
"""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GEN = os.path.join(ROOT, "ArtSource", "Props", "gen_r38")
OUT = os.path.join(ROOT, "ArtSource", "R38Out")
SPRITES = os.path.join(ROOT, "Assets", "Sprites")

BASE_WIDTH = 566  # 4 格建筑底座菱形宽（px）
PAPER = (245, 238, 225)

CANVAS = {
    "Resident_01_final": (640, 628), "Resident_02_final": (640, 671),
    "Resident_03_final": (640, 471), "Resident_04_final": (640, 601),
    "Resident_05_final": (640, 440), "Resident_07_final": (640, 471),
    "Shop_1": (640, 502), "Shop_2": (640, 517), "Shop_3": (640, 501),
    "Shop_4": (640, 489), "Shop_5": (640, 449), "Shop_6": (640, 511),
    "Farmland_00_final": (640, 249), "Tower": (640, 660),
}

R30 = {  # (亮度, 对比, 饱和, 纸色混合, 暖色)
    "default": (0.98, 1.05, 1.04, 0.02, (1.00, 0.98, 0.93)),
    "Shop_4": (0.97, 1.06, 1.05, 0.03, (1.00, 0.98, 0.93)),
    "Resident_04_final": (0.88, 1.06, 1.15, 0.02, (1.03, 1.00, 0.92)),
}


def foreground_alpha(im: Image.Image) -> np.ndarray:
    rgb = np.asarray(im.convert("RGB")).astype(np.int32)
    h, w = rgb.shape[:2]
    # 角点纸色估计
    corners = np.concatenate([rgb[:12, :12].reshape(-1, 3), rgb[:12, -12:].reshape(-1, 3),
                              rgb[-12:, :12].reshape(-1, 3), rgb[-12:, -12:].reshape(-1, 3)])
    paper = corners.mean(axis=0)
    dist = np.abs(rgb - paper).sum(axis=2)
    # 从边界泛洪：与纸色相近且连通的区域视为背景
    from scipy import ndimage
    near = dist < 58
    lab, n = ndimage.label(near)
    border = set(lab[0, :].tolist()) | set(lab[-1, :].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
    border.discard(0)
    bg = np.isin(lab, list(border))
    fg = ~bg
    # 去掉零星噪点
    lab2, n2 = ndimage.label(fg)
    if n2 > 1:
        sizes = ndimage.sum(fg, lab2, range(1, n2 + 1))
        keep = int(np.argmax(sizes)) + 1
        fg = lab2 == keep
    alpha = ndimage.binary_fill_holes(fg).astype(np.uint8) * 255
    a = Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(0.8))
    return np.asarray(a)


def base_width(mask: np.ndarray) -> int:
    ys, xs = np.nonzero(mask > 128)
    ymax, ymin = ys.max(), ys.min()
    band = (ys > ymax - (ymax - ymin) * 0.22) & (ys > ymax - 80)
    return int(xs[band].max() - xs[band].min() + 1)


def grade(im: Image.Image, params) -> Image.Image:
    b, c, s, lift, warm = params
    rgb = im.convert("RGB")
    rgb = ImageEnhance.Brightness(rgb).enhance(b)
    rgb = ImageEnhance.Contrast(rgb).enhance(c)
    rgb = ImageEnhance.Color(rgb).enhance(s)
    if lift > 0:
        rgb = Image.blend(rgb, Image.new("RGB", rgb.size, PAPER), lift)
    arr = np.asarray(rgb).astype(np.float32)
    arr *= np.array(warm)[None, None, :]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def watercolor_pass(im: Image.Image, grain: float = 0.06, blur: float = 0.45) -> Image.Image:
    """纸纹 + 轻柔化，把生成稿拉回水彩质感。"""
    arr = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb = Image.fromarray(arr[..., :3].astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))
    rgb_arr = np.asarray(rgb).astype(np.float32)
    h, w = rgb_arr.shape[:2]
    rng = np.random.default_rng(1234)
    fine = rng.normal(0, 1, (h, w)).astype(np.float32)
    fine_img = Image.fromarray(np.clip((fine * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8))
    fine = np.asarray(fine_img.filter(ImageFilter.GaussianBlur(0.6)), np.float32) / 255.0
    coarse_small = (rng.random((max(2, h // 24), max(2, w // 24))) * 255).astype(np.uint8)
    coarse = np.asarray(Image.fromarray(coarse_small).resize((w, h), Image.BICUBIC), np.float32) / 255.0
    tex = 1.0 + (coarse - 0.5) * grain * 2.0 + (fine - 0.5) * grain
    rgb_arr = np.clip(rgb_arr * tex[..., None], 0, 255)
    return Image.fromarray(np.dstack([rgb_arr, arr[..., 3]]).astype(np.uint8), "RGBA")


def contact_line(rgba: Image.Image, band: int = 5, strength: float = 0.5, ink=(26, 20, 15)) -> Image.Image:
    arr = np.asarray(rgba).astype(np.float32)
    alpha = arr[..., 3] / 255.0
    from scipy import ndimage
    depth = ndimage.distance_transform_edt(alpha > 0.5)
    m = np.clip(1.0 - depth / band, 0, 1) ** 1.6 * strength
    for c in range(3):
        arr[..., c] = arr[..., c] * (1 - m) + ink[c] * m
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def integrate(name: str, gen_path: str) -> str:
    canvas_w, canvas_h = CANVAS[name]
    src = Image.open(gen_path).convert("RGB")
    alpha = foreground_alpha(src)
    rgba = src.convert("RGBA")
    rgba.putalpha(Image.fromarray(alpha))

    ys, xs = np.nonzero(alpha > 128)
    if len(xs) == 0:
        raise SystemExit("empty foreground " + name)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    bw = base_width(alpha)
    scale = BASE_WIDTH / max(1, bw)
    crop = rgba.crop((x0, y0, x1 + 1, y1 + 1))
    new_size = (max(1, int(crop.width * scale)), max(1, int(crop.height * scale)))
    crop = crop.resize(new_size, Image.LANCZOS)

    graded = grade(crop.convert("RGB"), R30.get(name, R30["default"]))
    graded.putalpha(crop.getchannel("A"))
    graded = watercolor_pass(graded)
    crop = contact_line(graded)

    canvas = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
    px = (canvas_w - crop.width) // 2
    py = canvas_h - crop.height
    canvas.alpha_composite(crop, (px, py))
    os.makedirs(OUT, exist_ok=True)
    out_path = os.path.join(OUT, name + ".png")
    canvas.save(out_path)
    print("integrated", name, "scale=%.2f" % scale, "size", canvas.size, "->", out_path)
    return out_path


def main():
    args = sys.argv[1:]
    if not args:
        gens = sorted(os.listdir(GEN))
        picks = {}
        for g in gens:
            if "__" not in g:
                continue
            name = g.split("__")[0]
            if name in CANVAS:
                picks[name] = os.path.join(GEN, g)
        names = sorted(picks)
    else:
        names = args
        picks = {}
        for name in names:
            cands = sorted([g for g in os.listdir(GEN) if g.startswith(name + "__")])
            if not cands:
                print("no gen for", name)
                continue
            picks[name] = os.path.join(GEN, cands[-1])
    for name in names:
        if name in picks:
            integrate(name, picks[name])


if __name__ == "__main__":
    main()
