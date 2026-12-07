# -*- coding: utf-8 -*-
"""Round 38 集成：生成图 → 精灵图。

- 背景去除（角点泛洪 + 羽化）
- 按真实占地缩放：底座菱形宽 566px（4 格 × 0.2 × √2 × 500px/单位）
- R30 分级（亮度/对比/饱和/暖色）
- 5px 接触线
- 落到生成尺寸画布（= 灰模尺寸），底座底角对齐画布底边中心（pivot 0.5,0）
- 输出到 Assets/Sprites/<name>.png（.meta 保留），并另存 ArtSource/R38Out/<name>.png 供复核
"""
from __future__ import annotations

import os
import sys

import tempfile

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import calibrate_r38  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GEN = os.path.join(ROOT, "ArtSource", "Props", "gen_r38")
OUT = os.path.join(ROOT, "ArtSource", "R38Out")
SPRITES = os.path.join(ROOT, "Assets", "Sprites")

BASE_WIDTH = 566  # 4 格建筑底座菱形宽（px）
PAPER = (245, 238, 225)

# 画布与生成尺寸一致（灰模留白即画布留白，避免顶部裁切）
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from r38_batch import DIMS as CANVAS  # noqa: E402

_struct_dims = os.path.join(ROOT, "ArtSource", "R38Struct", "dims.json")
if os.path.exists(_struct_dims):
    with open(_struct_dims, encoding="utf-8") as _f:
        import json as _json
        CANVAS.update({k: tuple(v) for k, v in _json.load(_f).items()})

R30 = {  # (亮度, 对比, 饱和, 纸色混合, 暖色)
    "default": (0.98, 1.05, 1.04, 0.02, (1.00, 0.98, 0.93)),
    "Resident_01_final": (0.90, 1.04, 0.96, 0.03, (0.99, 0.97, 0.92)),
    "Shop_4": (0.97, 1.06, 1.05, 0.03, (1.00, 0.98, 0.93)),
    "Resident_04_final": (0.88, 1.06, 1.15, 0.02, (1.03, 1.00, 0.92)),
}


def alpha_from_source(im: Image.Image, min_px: int = 16) -> np.ndarray:
    """真实 RGBA 拼合稿的 alpha 直接可用：保留封闭透空，去掉微尘连通块。"""
    alpha = np.array(im.getchannel("A"))
    alpha[alpha < 8] = 0
    lab, n = ndimage.label(alpha > 0)
    if n > 1:
        sizes = ndimage.sum(alpha > 0, lab, range(1, n + 1))
        for i, sz in enumerate(sizes, 1):
            if sz < min_px:
                alpha[lab == i] = 0
    return alpha


def matte_alpha(matte_path: str, size: tuple[int, int]) -> np.ndarray:
    """不透明修复稿用同几何的 alpha matte（原画 alpha 经同一平面拼合）。"""
    m = Image.open(matte_path).convert("RGBA")
    if m.size != size:
        m = m.resize(size, Image.BILINEAR)
    return alpha_from_source(m)


def unpremultiply(rgba: Image.Image) -> Image.Image:
    """拼合稿的半透明像素是预乘的；还原直通 RGB，保住发光/软边亮度。"""
    a = np.array(rgba).astype(np.float32)
    al = a[:, :, 3:4] / 255.0
    rgb = np.where(al > 0, np.clip(a[:, :, :3] / np.maximum(al, 1.0 / 255.0), 0, 255), 0)
    return Image.fromarray(np.dstack([rgb, a[:, :, 3:4]]).astype(np.uint8), "RGBA")


def bleed_rgb(rgba: Image.Image, radius: int = 24) -> Image.Image:
    """把不透明像素的颜色向外扩散一圈，防止过滤/缩小拉出黑边。"""
    arr = np.array(rgba)
    alpha = arr[:, :, 3]
    trans = alpha == 0
    if not trans.any():
        return rgba
    dist, idx = ndimage.distance_transform_edt(trans, return_indices=True)
    near = trans & (dist <= radius)
    out = arr.copy()
    out[near] = arr[idx[0][near], idx[1][near]]
    out[:, :, 3] = alpha
    return Image.fromarray(out, "RGBA")


def foreground_alpha(im: Image.Image, sil_path: str | None = None) -> np.ndarray:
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
    fg = ndimage.binary_fill_holes(fg)
    if sil_path and os.path.exists(sil_path):
        sil = np.asarray(Image.open(sil_path).convert("L")) > 128
        if sil.shape != fg.shape:
            sil = np.asarray(Image.fromarray(sil).resize((fg.shape[1], fg.shape[0]), Image.NEAREST))
        fg &= ndimage.binary_dilation(sil, iterations=8)
        # 只保留含底尖的连通域，去掉贴边的背景道具
        lab3, n3 = ndimage.label(fg)
        if n3 > 1:
            ys3, xs3 = np.nonzero(fg)
            vy3 = int(ys3.max())
            vx3 = int(np.nonzero(fg[vy3])[0].mean())
            keep3 = lab3[vy3, vx3]
            fg = lab3 == keep3
    alpha = fg.astype(np.uint8) * 255
    a = Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(0.8))
    return np.asarray(a)


def base_width(mask: np.ndarray) -> int:
    """底部菱形宽：取底部 28% 高度带内最宽的一行（菱形角点处），而非底尖宽度。"""
    ys, xs = np.nonzero(mask > 128)
    ymax, ymin = ys.max(), ys.min()
    y0 = ymax - int((ymax - ymin) * 0.28)
    best = 0
    for y in range(max(0, y0), ymax + 1):
        row = np.nonzero(mask[y] > 128)[0]
        if len(row) > 0:
            best = max(best, int(row.max() - row.min() + 1))
    return best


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


def watercolor_pass(im: Image.Image, grain: float = 0.14, blur: float = 0.7) -> Image.Image:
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
    # 低频颜料斑驳（模拟水彩沉积）
    mottle = rng.random((max(2, h // 18), max(2, w // 18))).astype(np.float32)
    mottle = np.asarray(Image.fromarray((mottle * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255.0
    tex = tex * (1.0 + (mottle - 0.5) * 0.10)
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


def integrate(name: str, gen_path: str, target_scale: float | None = None, matte_path: str | None = None) -> str:
    canvas_w, canvas_h = CANVAS[name]
    src_rgba = Image.open(gen_path).convert("RGBA")
    src = src_rgba.convert("RGB")
    plan_mode = target_scale is not None
    if plan_mode:
        # 世界单位拼合稿：几何已正确，不缩放、不加剪影约束
        src_alpha = np.array(src_rgba.getchannel("A"))
        if matte_path:
            alpha = matte_alpha(matte_path, src_rgba.size)
        elif src_alpha.min() < 250 and (src_alpha == 0).mean() > 0.05:
            alpha = alpha_from_source(src_rgba)
            src_rgba = unpremultiply(src_rgba)
            src = src_rgba.convert("RGB")
        else:
            alpha = foreground_alpha(src)
        # 防误选：整幅近似矩形的不透明背景不是有效切图
        if alpha.size and (alpha > 128).mean() > 0.985:
            alpha = foreground_alpha(src)
    else:
        sil_struct = os.path.join(ROOT, "ArtSource", "R38Struct", name + "_sil.png")
        sil_grey = os.path.join(ROOT, "ArtSource", "R38Greybox", name + "_sil.png")
        sil_use = sil_struct if os.path.exists(sil_struct) else sil_grey
        alpha = foreground_alpha(src, sil_use)
    rgba = src.convert("RGBA")
    rgba.putalpha(Image.fromarray(alpha))

    ys, xs = np.nonzero(alpha > 128)
    if len(xs) == 0:
        raise SystemExit("empty foreground " + name)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    crop0 = rgba.crop((x0, y0, x1 + 1, y1 + 1))
    if plan_mode:
        scale = float(target_scale)
        crop = crop0 if scale == 1.0 else crop0.resize(
            (max(1, round(crop0.width * scale)), max(1, round(crop0.height * scale))), Image.LANCZOS)
    else:
        target_w = BASE_WIDTH
        scale = target_w / max(1, base_width(alpha))
        crop = crop0
        # 与验收器同法的收敛修正；度量失真或尺寸失控时停止
        for _ in range(5):
            new_size = (max(1, int(round(crop0.width * scale))), max(1, int(round(crop0.height * scale))))
            if new_size == crop.size:
                break
            if max(new_size) > 4096:
                print("warn: scale capped at", scale)
                break
            crop = crop0.resize(new_size, Image.LANCZOS)
            with tempfile.NamedTemporaryFile(suffix=".png", delete=False) as tf:
                tmp = tf.name
            crop.save(tmp)
            m = calibrate_r38.calibrate(tmp)["base_width"]
            os.remove(tmp)
            if m < 64 or abs(m - target_w) <= 2:
                break
            scale *= target_w / max(1, m)

    graded = grade(crop.convert("RGB"), R30.get(name, R30["default"]))
    graded.putalpha(crop.getchannel("A"))
    graded = watercolor_pass(graded)
    crop = contact_line(graded)

    # 锚定：最低内容点置于画布底边中点（pivot 0.5,0）
    a = np.asarray(crop.getchannel("A"))
    row = np.nonzero(a[-1] > 128)[0]
    x_bot = float(row.mean()) if len(row) else crop.width / 2.0
    canvas_w = max(canvas_w, crop.width + 6, 2 * int(max(x_bot, crop.width - 1 - x_bot)) + 7)
    canvas_h = max(canvas_h, crop.height + 6)
    canvas = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
    px = int(round(canvas_w / 2.0 - x_bot))
    py = canvas_h - crop.height
    canvas.paste(crop, (px, py))
    canvas = bleed_rgb(canvas)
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
