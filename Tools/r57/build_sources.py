# -*- coding: utf-8 -*-
"""R57 source prep: seamless surface checks, curb unroll/correction, 04/07 split, hedge/planter angle fix."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from config import SRC_CLOUD, SRC, SRC_WORK, OUT, PREV, TEX_DIR, DECOR_DIR

SRC_WORK.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)
PREV.mkdir(parents=True, exist_ok=True)
TEX_DIR.mkdir(parents=True, exist_ok=True)
DECOR_DIR.mkdir(parents=True, exist_ok=True)


def seam_stats(im):
    a = np.asarray(im.convert("RGB"), np.float32)
    return {
        "lr_wrap": float(np.abs(a[:, 0] - a[:, -1]).mean()),
        "lr_adj": float((np.abs(a[:, 1] - a[:, 0]).mean() + np.abs(a[:, -1] - a[:, -2]).mean()) / 2),
        "tb_wrap": float(np.abs(a[0] - a[-1]).mean()),
        "tb_adj": float((np.abs(a[1] - a[0]).mean() + np.abs(a[-1] - a[-2]).mean()) / 2),
        "size": [im.width, im.height],
        "mean": [round(float(v), 1) for v in a.reshape(-1, 3).mean(0)],
        "std": round(float(a.std()), 1),
    }


def prep_surfaces(meta):
    for key, dst in (("road", "road_ivory.png"), ("sidewalk", "sidewalk_slab.png")):
        im = Image.open(SRC_CLOUD / SRC[key]).convert("RGB")
        meta[key] = seam_stats(im)
        if key == "road":
            # 轻微校色：贴近概念图暖象牙色，压低蓝通道
            arr = np.asarray(im, np.float32)
            arr[..., 0] *= 1.015; arr[..., 1] *= 0.985; arr[..., 2] *= 0.925
            im = Image.fromarray(np.clip(arr, 0, 255).round().astype(np.uint8))
        im.save(TEX_DIR / dst)
        # 2x2 tiled preview
        t = Image.new("RGB", (im.width * 2, im.height * 2))
        for i in range(2):
            for j in range(2):
                t.paste(im, (i * im.width, j * im.height))
        t.resize((1024, 1024), Image.LANCZOS).save(PREV / f"tile_{key}_2x2.jpg", quality=90)
    print("surface seams", json.dumps(meta, ensure_ascii=False))


def unroll_curb():
    im = np.array(Image.open(SRC_CLOUD / SRC["curb"]).convert("RGBA"))
    a = im[..., 3]
    ys, xs = np.where(a > 40)
    c = np.array([xs.mean(), ys.mean()], np.float64)
    pts = np.stack([xs, ys], 1).astype(np.float32)
    _, _, vt = np.linalg.svd(pts - pts.mean(0), full_matrices=False)
    ax = vt[0].astype(np.float64)
    if ax[0] < 0:
        ax = -ax
    ap = np.array([-ax[1], ax[0]], np.float64)
    ang = math.degrees(math.atan2(-ax[1], ax[0]))
    U, V = 1780, 150
    uu = (np.arange(U)[None, :] - U / 2).astype(np.float32)
    vv = (np.arange(V)[:, None] - V / 2).astype(np.float32)
    mapx = (c[0] + uu * ax[0] + vv * ap[0]).astype(np.float32)
    mapy = (c[1] + uu * ax[1] + vv * ap[1]).astype(np.float32)
    un = cv2.remap(im, mapx, mapy, cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))
    return un, ang


def curb_strip():
    un, ang = unroll_curb()
    U, V = un.shape[1], un.shape[0]
    alpha = un[..., 3] > 40
    # vertical extent of strip (use middle columns)
    rows = np.where(alpha[:, U // 3:2 * U // 3].any(axis=1))[0]
    v0, v1 = int(rows.min()), int(rows.max())
    # front face starts at the steepest luminance drop in the lower half
    from scipy.signal import find_peaks
    lum = un[..., :3].astype(np.float32).mean(2)
    prof = np.array([lum[max(0, v - 2):v + 3, 200:U - 200].mean() for v in range(V)])
    grad = np.gradient(prof)
    lo, hi = v0 + int((v1 - v0) * 0.45), v1 - 6
    front_v = int(lo + np.argmin(grad[lo:hi]))
    # stone joints: dark vertical lines in top face band
    top0, top1 = v0 + 14, front_v - 8
    col = lum[top0:top1, :].mean(0)
    col_s = np.convolve(np.pad(col, (8, 8), mode="edge"), np.ones(17) / 17, mode="valid")
    pk, _ = find_peaks(-col_s, distance=120, prominence=2.0)
    joints = [int(p) for p in pk if 150 < p < U - 120]
    diffs = np.diff(joints).tolist()
    print("curb unrolled", U, V, "v", v0, v1, "front_v", front_v, "top_band", top0, top1, "joints", joints, "diffs", diffs)
    if len(joints) < 5:
        raise RuntimeError("curb joints not found")
    # pick 4 consecutive stones with the most even spacing
    best = None
    for i in range(len(joints) - 4):
        seg = diffs[i:i + 4]
        if len(seg) == 4 and min(seg) > 150:
            score = max(seg) - min(seg)
            if best is None or score < best[0]:
                best = (score, i)
    i = best[1] if best else 0
    x0, x1 = joints[i], joints[i + 4]
    tw, th, fh = 1024, 192, 64
    # sample top face band (slightly inside alpha to avoid transparent top border)
    top = un[top0:front_v, x0:x1].astype(np.float32)
    front = un[front_v:min(v1, front_v + (v1 - front_v)), x0:x1].astype(np.float32)
    top_img = cv2.resize(top, (tw, th), interpolation=cv2.INTER_AREA)
    front_img = cv2.resize(front, (tw, fh), interpolation=cv2.INTER_AREA)
    # alpha edges: clean low alpha, keep rgb decontaminated
    def clean_rgba(arr):
        a = arr[..., 3:4] / 255.0
        rgb = arr[..., :3]
        a2 = np.clip((a - 0.12) / 0.88, 0, 1)
        out = np.dstack([np.clip(rgb, 0, 255), np.clip(a2 * 255, 0, 255)])
        return out.round().astype(np.uint8)
    strip = np.vstack([clean_rgba(top_img), clean_rgba(front_img)])
    Image.fromarray(strip, "RGBA").save(SRC_WORK / "curb_strip.png")
    # preview on green
    bg = Image.new("RGBA", (tw, th + fh), (150, 170, 80, 255))
    Image.alpha_composite(bg, Image.fromarray(strip, "RGBA")).convert("RGB").save(PREV / "curb_strip_preview.jpg", quality=92)
    return {"source_angle_deg": round(ang, 2), "grid_angle_deg": 26.565, "stones_per_2cells": 4,
            "top_face_rows": [v0, front_v], "front_rows": [front_v, v1], "joints": joints,
            "crop_stones": [i, i + 4], "strip": [tw, th + fh]}


def split_grid_sprites(key, prefix, pad=10):
    im = Image.open(SRC_CLOUD / SRC[key]).convert("RGBA")
    a = np.array(im.getchannel("A")) > 16
    cols = a.any(axis=0)
    rows = a.any(axis=1)

    def runs(mask, min_gap):
        out = []
        s = None
        gap = 0
        for i, v in enumerate(mask):
            if v:
                if s is None:
                    s = i
                gap = 0
            elif s is not None:
                gap += 1
                if gap > min_gap:
                    out.append((s, i - gap))
                    s = None
        if s is not None:
            out.append((s, len(mask) - 1))
        return out

    cr = runs(cols, 30)
    rr = runs(rows, 30)
    assert len(cr) == 3 and len(rr) == 2, (key, cr, rr)
    idx = 0
    meta = []
    for ry0, ry1 in rr:
        for cx0, cx1 in cr:
            sub = np.array(im)[max(0, ry0 - pad):ry1 + pad + 1, max(0, cx0 - pad):cx1 + pad + 1]
            ys, xs = np.where(sub[..., 3] > 16)
            bb = (max(0, xs.min() - pad), max(0, ys.min() - pad), min(sub.shape[1], xs.max() + pad + 1), min(sub.shape[0], ys.max() + pad + 1))
            crop = sub[bb[1]:bb[3], bb[0]:bb[2]]
            if key == "stones":
                # 04 stones sit at 22-26deg hand drawn; shear to grid ground line handled in prop packing
                pass
            out = Image.fromarray(crop, "RGBA")
            out.save(DECOR_DIR / f"{prefix}_{idx}.png")
            meta.append({"index": idx, "size": [out.width, out.height], "alpha_bbox_in_source": [int(cx0), int(ry0), int(cx1), int(ry1)]})
            idx += 1
    print(key, "split", len(meta), meta)
    return meta


def shear_to_slope(im, src_slope, target_slope, out_name):
    """Vertical shear so a ground line with src_slope becomes target_slope."""
    arr = np.array(im.convert("RGBA"))
    H, W = arr.shape[:2]
    k = target_slope - src_slope
    # y' = y + k*(x - W/2); warpAffine maps dst->src, so src_y = dst_y - k*(dst_x-W/2)
    M = np.array([[1.0, 0.0, 0.0], [k, 1.0, -k * W / 2]], np.float32)
    out = cv2.warpAffine(arr, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    ys, xs = np.where(out[..., 3] > 16)
    out = out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    res = Image.fromarray(out, "RGBA")
    res.save(SRC_WORK / out_name)
    return res


def bottom_slope(arr):
    a = arr[..., 3]
    xs, ys = [], []
    for x in range(arr.shape[1]):
        yy = np.where(a[:, x] > 40)[0]
        if len(yy):
            xs.append(x)
            ys.append(yy.max())
    xs = np.array(xs); ys = np.array(ys)
    m = (xs > xs.min() + (xs.max() - xs.min()) * 0.18) & (xs < xs.max() - (xs.max() - xs.min()) * 0.12)
    p = np.polyfit(xs[m], ys[m], 1)
    return float(p[0])


def prep_hedge_planter(meta):
    h = np.array(Image.open(SRC_CLOUD / SRC["hedge"]).convert("RGBA"))
    hs = bottom_slope(h)
    # source art shares the ~22.9 deg iso basis with the curb strip (top 23.4 / bottom 21.5)
    src_slope = -math.tan(math.radians(22.9))
    hf = shear_to_slope(Image.fromarray(h, "RGBA"), src_slope, -0.5, "hedge_grid.png")
    hf.transpose(Image.FLIP_LEFT_RIGHT).save(SRC_WORK / "hedge_grid_mirror.png")
    meta["hedge"] = {"bottom_fit_slope": round(hs, 4), "source_basis_deg": 22.9, "grid_slope": -0.5,
                     "size": [hf.width, hf.height]}
    p = np.array(Image.open(SRC_CLOUD / SRC["planter"]).convert("RGBA"))
    # planter base edges: fit lower-left and lower-right base contours
    a = p[..., 3]
    ys, xs = np.where(a > 40)
    meta["planter"] = {"bbox": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())],
                       "size": [int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1)]}
    # purple hydrangea clusters in hedge (size estimate)
    rgb = h[..., :3].astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    purple = (b > r * 1.08) & (b > g * 1.05) & (b > 90) & (h[..., 3] > 60)
    ys, xs = np.where(purple)
    meta["hedge"]["purple_px"] = int(purple.sum())
    if purple.sum() > 50:
        meta["hedge"]["purple_span"] = [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]
    print("hedge", meta["hedge"], "planter", meta["planter"])
    # previews
    bg = Image.new("RGBA", hf.size, (150, 170, 80, 255))
    Image.alpha_composite(bg, hf).convert("RGB").resize((900, round(900 * hf.height / hf.width)), Image.LANCZOS).save(PREV / "hedge_grid.jpg", quality=90)


def main():
    meta = {}
    prep_surfaces(meta)
    meta["curb"] = curb_strip()
    meta["stones"] = split_grid_sprites("stones", "stone")
    meta["flowers"] = split_grid_sprites("flowers", "flower")
    prep_hedge_planter(meta)
    (OUT / "sources_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    print("sources done")


if __name__ == "__main__":
    main()
