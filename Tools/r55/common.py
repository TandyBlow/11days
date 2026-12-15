# -*- coding: utf-8 -*-
import numpy as np
import cv2
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi

from config import CANVAS, ANCHOR, PREV


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def resize_rgba(arr, size, interp=None):
    a = arr.astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    if interp is None:
        interp = cv2.INTER_AREA if size[0] < arr.shape[1] else cv2.INTER_CUBIC
    pm = cv2.resize(rgb * al, size, interpolation=interp)
    am = cv2.resize(al[..., 0], size, interpolation=interp)
    rgb_out = np.where(am[..., None] > 1e-4, pm / np.maximum(am[..., None], 1e-4), 0.0)
    return np.dstack([np.clip(rgb_out, 0, 1), np.clip(am, 0, 1)]) * 255.0


def decontaminate(rgb, core):
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    return rgb[ind[0], ind[1]]


def clean_source_alpha(arr, core_thresh=245, min_area=64, norm=250.0):
    a = arr.astype(np.float32)
    rgb, al = a[..., :3], a[..., 3]
    mask = al >= 40
    lab, n = ndi.label(mask)
    if n:
        sizes = np.bincount(lab.ravel())
        keep = sizes >= min_area
        keep[0] = False
        mask = keep[lab]
    al_clean = np.where(mask, np.clip(al / norm, 0, 1), 0.0)
    core = (al >= core_thresh) & mask
    rgb_fill = decontaminate(rgb, core)
    out_rgb = np.where(core[..., None], rgb, rgb_fill)
    return np.dstack([np.clip(out_rgb, 0, 255), np.clip(al_clean * 255, 0, 255)]).round().astype(np.uint8)


def tight_bbox(arr, thresh=8):
    ys, xs = np.where(arr[..., 3] > thresh)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def pack_canvas(rgba, anchor_src, target_w=None, target_h=None, scale=None,
                anchor_dst=ANCHOR, canvas=CANVAS, interp=None):
    x0, y0, x1, y1 = tight_bbox(rgba)
    crop = rgba[y0:y1, x0:x1]
    if scale is None:
        if target_w is not None:
            scale = target_w / crop.shape[1]
        else:
            scale = target_h / crop.shape[0]
    nw, nh = max(1, round(crop.shape[1] * scale)), max(1, round(crop.shape[0] * scale))
    rs = resize_rgba(crop, (nw, nh), interp).round().astype(np.uint8)
    ax = (anchor_src[0] - x0) * scale
    ay = (anchor_src[1] - y0) * scale
    ox = int(round(anchor_dst[0] - ax))
    oy = int(round(anchor_dst[1] - ay))
    out = np.zeros((canvas, canvas, 4), np.uint8)
    xa, ya = max(0, ox), max(0, oy)
    xb, yb = min(canvas, ox + nw), min(canvas, oy + nh)
    out[ya:yb, xa:xb] = rs[ya - oy:yb - oy, xa - ox:xb - ox]
    return out, dict(scale=round(float(scale), 5), bbox=[xa, ya, xb, yb])


def comp_bbox(arr, alpha_thresh=16):
    return tight_bbox(arr, alpha_thresh)


def save_rgba(path, arr):
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(arr, "RGBA").save(path)


def preview_on(bg_col, rgba, size=None, crop=None):
    bg = Image.new("RGBA", (rgba.shape[1], rgba.shape[0]), tuple(bg_col) + (255,))
    comp = Image.alpha_composite(bg, Image.fromarray(rgba, "RGBA")).convert("RGB")
    if crop:
        comp = comp.crop(crop)
    if size:
        comp = comp.resize(size, Image.Resampling.LANCZOS)
    return comp


def contact_sheet(tiles, cols, cell_w, cell_h, path, labels=None):
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell_w, rows * cell_h), (24, 26, 28))
    d = ImageDraw.Draw(sheet)
    for i, im in enumerate(tiles):
        x, y = (i % cols) * cell_w, (i // cols) * cell_h
        im2 = im.copy()
        im2.thumbnail((cell_w, cell_h), Image.Resampling.LANCZOS)
        sheet.paste(im2, (x + (cell_w - im2.width) // 2, y + (cell_h - im2.height) // 2))
        if labels:
            d.rectangle([x, y, x + 12 * len(labels[i]) + 12, y + 22], fill=(15, 18, 20))
            d.text((x + 6, y + 4), labels[i], fill=(255, 235, 160))
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path, quality=90)


def make_soft_dot(size=128, power=2.0):
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    dx = (xx + 0.5 - size / 2) / (size / 2)
    dy = (yy + 0.5 - size / 2) / (size / 2)
    d = np.sqrt(dx * dx + dy * dy)
    a = np.clip(1 - d, 0, 1) ** power
    out = np.zeros((size, size, 4), np.uint8)
    out[..., :3] = 255
    out[..., 3] = (a * 255).astype(np.uint8)
    return out


def make_noise(h, w, scales=(4, 8, 16, 32), seed=0, gain=0.5):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32)
    amp = 1.0
    total = 0.0
    for s in scales:
        gh, gw = max(2, int(np.ceil(h / s))), max(2, int(np.ceil(w / s)))
        g = rng.random((gh, gw)).astype(np.float32)
        up = cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC)
        out += up * amp
        total += amp
        amp *= gain
    out /= max(total, 1e-5)
    return np.clip(out, 0, 1)
