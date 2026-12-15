# -*- coding: utf-8 -*-
"""R54 broadleaf tree: clean alpha, canopy variants, size packs (1x1 / 2x2 / 3x3)."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from config import ROOT, WORK, SRC, OUT

OUTDIR = ROOT / "Assets/Resources/R54/TreeSprites"
PREV = WORK / "previews"
CANVAS = 1200
ANCHOR_OUT = (600.0, 1150.0)
SIZES = {
    "small": dict(cells=1, height_world=0.95),
    "medium": dict(cells=2, height_world=1.50),
    "large": dict(cells=3, height_world=2.15),
}
ANCHOR_SRC = (555.0, 1146.0)


def clean_alpha(im):
    a = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb, al = a[..., :3], a[..., 3]
    mask = al >= 128.0
    lab, n = ndi.label(mask)
    sizes = np.bincount(lab.ravel())
    keep = sizes >= 48
    keep[0] = False
    mask = keep[lab]
    a_clean = np.where(mask, np.clip(al / 250.0, 0, 1), 0.0)
    core = (al >= 245.0) & mask
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    rgb_fill = rgb[ind[0], ind[1]]
    out_rgb = np.where(core[..., None], rgb, rgb_fill)
    return np.dstack([np.clip(out_rgb, 0, 255), np.clip(a_clean * 255.0, 0, 255)]).round().astype(np.uint8)


def smoothstep(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def canopy_warp(rgba, sx, sy):
    H, W = rgba.shape[:2]
    a = rgba.astype(np.float32) / 255.0
    pm = np.dstack([a[..., :3] * a[..., 3:4], a[..., 3]])
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    w = 1.0 - smoothstep((yy - 620.0) / 240.0)
    xc, y0 = 600.0, 560.0
    kx = 1.0 + (sx - 1.0) * w
    ky = 1.0 + (sy - 1.0) * w
    src_x = xc + (xx - xc) / kx
    src_y = y0 + (yy - y0) / ky
    out = cv2.remap(pm, src_x, src_y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
    al = np.clip(out[..., 3:4], 0, 1)
    rgb = np.where(al > 1e-4, out[..., :3] / np.maximum(al, 1e-4), 0.0)
    return (np.dstack([np.clip(rgb, 0, 1), al]) * 255.0).round().astype(np.uint8)


def grade_canopy(rgba, mul, add=(0, 0, 0)):
    H, W = rgba.shape[:2]
    yy = np.arange(H, dtype=np.float32)[:, None]
    w = 1.0 - smoothstep((yy - 650.0) / 200.0)
    rgb = rgba[..., :3].astype(np.float32)
    m = np.array(mul, np.float32)[None, None, :]
    a = np.array(add, np.float32)[None, None, :]
    adj = np.clip(rgb * m + a, 0, 255)
    out = rgba.copy()
    out[..., :3] = np.clip(rgb * (1 - w[..., None]) + adj * w[..., None], 0, 255).round().astype(np.uint8)
    return out


def build_variants(cleaned):
    H, W = cleaned.shape[:2]
    v0 = cleaned.copy()
    v1 = np.ascontiguousarray(cleaned[:, ::-1, :])
    v1 = canopy_warp(v1, 1.07, 1.02)
    v1 = grade_canopy(v1, (0.94, 1.01, 0.91))
    v2 = canopy_warp(cleaned, 0.94, 1.06)
    v2 = grade_canopy(v2, (1.07, 1.04, 0.93), (4, 3, 0))
    v3 = np.ascontiguousarray(cleaned[:, ::-1, :])
    v3 = canopy_warp(v3, 0.95, 0.98)
    v3 = grade_canopy(v3, (0.94, 1.0, 1.01))
    anchors = [ANCHOR_SRC, (W - ANCHOR_SRC[0], ANCHOR_SRC[1]), ANCHOR_SRC, (W - ANCHOR_SRC[0], ANCHOR_SRC[1])]
    return [v0, v1, v2, v3], anchors


def resize_rgba_premultiplied(arr, size):
    a = arr.astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    pm = cv2.resize(rgb * al, size, interpolation=cv2.INTER_AREA if size[0] < arr.shape[1] else cv2.INTER_CUBIC)
    am = cv2.resize(al[..., 0], size, interpolation=cv2.INTER_AREA if size[0] < arr.shape[1] else cv2.INTER_CUBIC)
    rgb_out = np.where(am[..., None] > 1e-4, pm / np.maximum(am[..., None], 1e-4), 0.0)
    return np.dstack([np.clip(rgb_out, 0, 1), np.clip(am, 0, 1)]) * 255.0


def pack_tree(var_rgba, anchor, size_key, var_idx):
    cfg = SIZES[size_key]
    a = var_rgba[..., 3]
    ys, xs = np.where(a > 96)
    src_h = int(ys.max() - ys.min() + 1)
    target_h_px = cfg["height_world"] * 500.0  # canvas px: 1 world = 500 canvas px
    scale = target_h_px / src_h
    nw, nh = max(1, int(round(var_rgba.shape[1] * scale))), max(1, int(round(var_rgba.shape[0] * scale)))
    rs = resize_rgba_premultiplied(var_rgba, (nw, nh)).round().astype(np.uint8)
    ox = int(round(ANCHOR_OUT[0] - anchor[0] * scale))
    oy = int(round(ANCHOR_OUT[1] - anchor[1] * scale))
    canvas = np.zeros((CANVAS, CANVAS, 4), np.uint8)
    x0, y0 = max(0, ox), max(0, oy)
    x1, y1 = min(CANVAS, ox + nw), min(CANVAS, oy + nh)
    canvas[y0:y1, x0:x1] = rs[y0 - oy:y1 - oy, x0 - ox:x1 - ox]
    name = f"r54_tree_{size_key}_{var_idx}"
    Image.fromarray(canvas, "RGBA").save(OUTDIR / (name + ".png"))
    # preview with footprint diamond
    bg = Image.new("RGBA", (CANVAS, CANVAS), (118, 156, 76, 255))
    comp = Image.alpha_composite(bg, Image.fromarray(canvas, "RGBA")).convert("RGB").crop((0, 150, 1200, 1200))
    d = ImageDraw.Draw(comp)
    wpx = cfg["cells"] * 141.421356
    B = (600, 1150 - 150); L = (600 - wpx / 2, 1150 - 150 - wpx / 4); R = (600 + wpx / 2, 1150 - 150 - wpx / 4)
    T = (600, 1150 - 150 - wpx / 2)
    d.line([L, B, R, T, L], fill=(0, 230, 90), width=2)
    comp.save(PREV / f"{name}_grid.jpg", quality=88)
    return dict(name=name, size=size_key, variant=var_idx, cells=cfg["cells"], scale=round(float(scale), 4),
                root_anchor=[round(anchor[0], 1), round(anchor[1], 1)])


def main():
    OUTDIR.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True)
    raw = np.array(Image.open(SRC / "05.png").convert("RGBA"))
    cleaned = clean_alpha(Image.fromarray(raw, "RGBA"))
    Image.fromarray(cleaned, "RGBA").save(OUT / "05_clean_alpha.png")
    variants, anchors = build_variants(cleaned)
    meta = []
    for i, (v, anc) in enumerate(zip(variants, anchors)):
        Image.fromarray(v, "RGBA").save(OUT / f"05_variant_{i}.png")
    for sk in SIZES:
        for i, (v, anc) in enumerate(zip(variants, anchors)):
            meta.append(pack_tree(v, anc, sk, i))
    (OUT / "tree_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    # comparison sheet: raw vs clean vs 4 variants on dark and grass
    bgc = np.array([118, 156, 76], np.float32)
    tiles = []
    for label, arr in [("raw", raw), ("clean", cleaned)] + [(f"v{i}", v) for i, v in enumerate(variants)]:
        a = arr[..., 3:4].astype(np.float32) / 255.0
        comp = (arr[..., :3].astype(np.float32) * a + bgc * (1 - a)).astype(np.uint8)
        im = Image.fromarray(comp).resize((420, 420), Image.Resampling.LANCZOS)
        d = ImageDraw.Draw(im); d.rectangle([0, 0, 92, 26], fill=(20, 20, 20)); d.text((6, 4), label, fill=(255, 235, 160))
        tiles.append(im)
    sheet = Image.new("RGB", (420 * 3, 420 * 2), (24, 24, 24))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % 3) * 420, (i // 3) * 420))
    sheet.save(WORK / "tree_variants_sheet.jpg", quality=90)
    print("tree done", len(meta))


if __name__ == "__main__":
    main()
