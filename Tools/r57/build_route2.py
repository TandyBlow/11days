# -*- coding: utf-8 -*-
"""Route 2 building samples: cut painted ground strip (keep body+props), rebuild grid-aligned sidewalk ground layer."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from scipy import ndimage as ndi
from config import ROOT, SPR, TEX_DIR, PREV, OUT

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
PX_CELL = 70.710678
HY_CELL = 35.355339
TILE_CELLS = 6.0

# name, source, footprint w,h, strip depth px, ground rgb test
SHOPS = [
    ("r57r2_flower_shop", "Assets/Resources/R56/Sprites/r56_flower_shop_v0_o0.png", 5, 5, 130, "cream"),
    ("r57r2_fish_shop", "Assets/Resources/R56/Sprites/r56_fish_shop_v0_o0.png", 4, 4, 120, "cream"),
    ("r57r2_cafe", "Assets/Resources/R56/Sprites/r56_cafe_v0_o0.png", 4, 4, 125, "cream"),
    ("r57r2_blue_house_6x6", "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png", 6, 6, 85, "grass"),
]


def base_diamond(w, h):
    ax, ay = ANCHOR
    pts = [np.array([ax, ay], np.float32),
           np.array([ax + w * PX_CELL, ay - w * HY_CELL], np.float32),
           np.array([ax + (w - h) * PX_CELL, ay - (w + h) * HY_CELL], np.float32),
           np.array([ax - h * PX_CELL, ay - h * HY_CELL], np.float32)]
    return np.array(pts, np.float32)  # bottom, right, top, left


def front_strip_mask(w, h, depth):
    yy, xx = np.mgrid[0:CANVAS, 0:CANVAS].astype(np.float32)
    pts = base_diamond(w, h)
    bottom, right, top, left = pts
    # signed distance inside the two front edges (pointing into diamond)
    def edge_dist(a, b):
        ab = b - a
        n = np.array([-ab[1], ab[0]], np.float32)  # rotate; choose direction pointing into diamond
        n /= np.linalg.norm(n)
        if np.dot(n, top - a) < 0:
            n = -n
        return (xx - a[0]) * n[0] + (yy - a[1]) * n[1]
    d1 = edge_dist(left, bottom)   # left-front edge
    d2 = edge_dist(bottom, right)  # right-front edge
    strip = (d1 > 0) & (d2 > 0) & ((d1 < depth) | (d2 < depth))
    # stay inside diamond
    dia = np.zeros((CANVAS, CANVAS), np.uint8)
    cv2.fillPoly(dia, [pts.astype(np.int32)], 1)
    return strip & (dia > 0)


def color_mask(arr, kind):
    rgb = arr[..., :3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1); mn = rgb.min(-1)
    v = mx / 255.0
    s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    # hue 0..360
    diff = np.maximum(mx - mn, 1e-3)
    hue = np.where(mx == r, ((g - b) / diff) % 6, np.where(mx == g, (b - r) / diff + 2, (r - g) / diff + 4)) * 60.0
    if kind == "cream":
        return (v > 0.80) & (s < 0.44) & (hue > 14) & (hue < 52)
    # grass: green foliage / lawn, but avoid dark outlines? keep greens
    return (hue > 62) & (hue < 165) & (s > 0.18) & (v > 0.25)


def keep_large(mask, min_area=1800, close_k=9):
    m = mask.astype(np.uint8)
    if m.sum() == 0:
        return mask
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (close_k, close_k))
    closed = cv2.morphologyEx(m, cv2.MORPH_CLOSE, k)
    lab, n = ndi.label(closed > 0)
    if n == 0:
        return mask
    sizes = ndi.sum(closed, lab, range(1, n + 1))
    keep_ids = [i + 1 for i, sz in enumerate(sizes) if sz >= min_area]
    big = np.isin(lab, keep_ids)
    return mask & big


def ground_layer(w, h, tex, path):
    yy, xx = np.mgrid[0:CANVAS, 0:CANVAS].astype(np.float32)
    # canvas px -> grid offsets (u along +gx, v along +gy)
    dx = (xx - ANCHOR[0]) / PX_CELL
    dy = (ANCHOR[1] - yy) / HY_CELL
    u = (dx + dy) * 0.5
    v = (dy - dx) * 0.5
    th, tw = tex.shape[:2]
    tx = (u / TILE_CELLS % 1.0) * tw - 0.5
    ty = (1.0 - v / TILE_CELLS % 1.0) * th - 0.5
    x0 = np.floor(tx).astype(int); y0 = np.floor(ty).astype(int)
    fx = (tx - x0)[..., None]; fy = (ty - y0)[..., None]
    x1 = (x0 + 1) % tw; y1 = (y0 + 1) % th
    x0 %= tw; y0 %= th
    c = ((tex[y0, x0] * (1 - fx) + tex[y0, x1] * fx) * (1 - fy) + (tex[y1, x0] * (1 - fx) + tex[y1, x1] * fx) * fy)
    # fill diamond + 4px feather
    pts = base_diamond(w, h)
    dia = np.zeros((CANVAS, CANVAS), np.uint8)
    cv2.fillPoly(dia, [pts.astype(np.int32)], 1)
    dist = ndi.distance_transform_edt(dia > 0)
    a = np.clip(dist / 3.0, 0, 1).astype(np.float32)
    arr = np.dstack([np.clip(c, 0, 255), a * 255.0])
    Image.fromarray(arr.round().astype(np.uint8), "RGBA").save(path)
    return arr


def main():
    SPR.mkdir(parents=True, exist_ok=True)
    side_tex = np.asarray(Image.open(TEX_DIR / "sidewalk_slab.png").convert("RGB"), np.float32)
    road_tex = np.asarray(Image.open(TEX_DIR / "road_ivory.png").convert("RGB"), np.float32)
    meta = {}
    previews = []
    for name, src, w, h, depth, kind in SHOPS:
        p = ROOT / src
        arr = np.asarray(Image.open(p).convert("RGBA"), np.float32)
        alpha = arr[..., 3] / 255.0
        strip = front_strip_mask(w, h, depth)
        cmask = color_mask(arr, kind) & (alpha > 0.35)
        cand = strip & cmask
        remove = keep_large(cand, min_area=1400 if kind == "cream" else 900, close_k=9)
        body = arr.copy()
        body[..., 3] = np.where(remove, 0.0, arr[..., 3])
        # feather: soften alpha 1px at removed boundary? leave crisp for props, ground edges transparent
        Image.fromarray(np.clip(body, 0, 255).round().astype(np.uint8), "RGBA").save(SPR / f"{name}.png")
        gpath = SPR / f"{name}_ground.png"
        # houses: ground under yard uses sidewalk slabs; shops: sidewalk slabs too
        ground_layer(w, h, side_tex, gpath)
        meta[name] = {"source": src, "w": w, "h": h, "depth": depth, "kind": kind,
                      "removed_px": int(remove.sum()), "canvas": [CANVAS, CANVAS]}
        # preview: green bg -> ground patch -> body
        bg = np.zeros((CANVAS, CANVAS, 4), np.float32)
        bg[..., 0] = 146; bg[..., 1] = 172; bg[..., 2] = 64; bg[..., 3] = 255
        garr = np.asarray(Image.open(gpath).convert("RGBA"), np.float32)
        def over(dst, src_rgba):
            sa = src_rgba[..., 3:4] / 255.0
            da = dst[..., 3:4] / 255.0
            oa = sa + da * (1 - sa)
            rgb = (src_rgba[..., :3] * sa + dst[..., :3] * da * (1 - sa)) / np.maximum(oa, 1e-4)
            return np.dstack([rgb, np.clip(oa * 255, 0, 255)])
        comp = over(over(bg, garr), body)
        im = Image.fromarray(np.clip(comp, 0, 255).round().astype(np.uint8), "RGBA").convert("RGB").crop((150, 650, 1050, 1200)).resize((450, 275), Image.LANCZOS)
        previews.append((name, im))
        print(name, "removed", int(remove.sum()))
    sheet = Image.new("RGB", (900, 550), (60, 60, 60))
    for i, (name, im) in enumerate(previews):
        sheet.paste(im, ((i % 2) * 450, (i // 2) * 275))
    sheet.save(PREV / "route2_preview.jpg", quality=90)
    (OUT / "route2_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
