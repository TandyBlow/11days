# -*- coding: utf-8 -*-
"""R60 校正后验收测量：双轴地面偏差/锚点、透明边缘亮暗底、檐口/立柱/摊棚线段角、落地；输出 JSON 与检查图。"""
import json
import math

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import config as C
from layoutlib import size_of

META = C.OUT / "r60_meta.json"
FONT = "C:/Windows/Fonts/msyhbd.ttc"


def load_rgba(path):
    return np.array(Image.open(path).convert("RGBA"))


def edge_stats(arr):
    a = arr[..., 3]
    rgb = arr[..., :3].astype(np.float32)
    opaque = a > 8
    if not opaque.any():
        return None
    ys, xs = np.where(opaque)
    bbox = [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]
    alpha = a > 0
    # 4-neighbour transparent adjacency
    pad = np.pad(alpha, 1, constant_values=False)
    has_bg = ~(pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
    ring = alpha & has_bg
    ring_n = int(ring.sum())
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    ring_lum = float(lum[ring].mean()) if ring_n else 0.0
    ring_dark = float((lum[ring] < 70).mean()) if ring_n else 0.0
    ring_alpha = float(a[ring].mean()) if ring_n else 0.0
    semi_dark = float(((a > 0) & (a < 160) & (lum < 60)).sum() / max(1, int(((a > 0) & (a < 160)).sum())))
    return {"bbox": bbox, "opaque_px": int(opaque.sum()), "alpha_ratio": round(float(opaque.sum()) / a.size, 4),
            "ring_px": ring_n, "ring_lum": round(ring_lum, 1), "ring_darkFrac": round(ring_dark, 3),
            "ring_meanAlpha": round(ring_alpha, 1), "semiDarkFrac": round(semi_dark, 4)}


def line_angles(arr):
    a = arr[..., 3]
    opaque = (a > 128).astype(np.uint8)
    ys, xs = np.where(opaque > 0)
    if len(xs) == 0:
        return []
    y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
    h = y1 - y0 + 1
    # 在浅色底上取灰度，避免透明区黑边干扰
    comp = np.full(arr.shape[:2], 245, np.float32)
    alpha = arr[..., 3].astype(np.float32) / 255.0
    gray = (0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]).astype(np.float32)
    comp = gray * alpha + comp * (1 - alpha)
    # 仅在内部腐蚀后的不透明区域找线，减少外轮廓混入
    inner = cv2.erode(opaque, np.ones((5, 5), np.uint8)) > 0
    g8 = np.clip(comp, 0, 255).astype(np.uint8)
    lsd = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    segs = lsd.detect(g8)[0]
    out = []
    if segs is None:
        return out
    for s in segs.reshape(-1, 4):
        x1s, y1s, x2s, y2s = [float(v) for v in s]
        ln = math.hypot(x2s - x1s, y2s - y1s)
        if ln < 22:
            continue
        mx, my = int(round((x1s + x2s) / 2)), int(round((y1s + y2s) / 2))
        if not (0 <= my < inner.shape[0] and 0 <= mx < inner.shape[1] and inner[my, mx]):
            continue
        ang = math.degrees(math.atan2(y2s - y1s, x2s - x1s))
        if ang > 90:
            ang -= 180
        if ang < -90:
            ang += 180
        out.append({"p0": [round(x1s, 1), round(y1s, 1)], "p1": [round(x2s, 1), round(y2s, 1)], "len": round(ln, 1), "ang": round(ang, 2),
                    "rel_y": round((my - y0) / max(1, h), 3)})
    return out


def metrics(key, meta):
    a = C.ASSETS[key]
    tag = a["tag"]
    is_stall = a["kind"] == "stall"
    path = C.SPR / (f"{tag}_o0_np.png" if is_stall else f"{tag}_o0.png")
    arr = load_rgba(path)
    es = edge_stats(arr)
    segs = line_angles(arr)
    eaves = [s for s in segs if abs(s["ang"]) <= 10 and s["rel_y"] <= 0.6]
    isoL = [s for s in segs if 20 <= s["ang"] <= 34 and s["rel_y"] <= 0.75]
    isoR = [s for s in segs if -34 <= s["ang"] <= -20 and s["rel_y"] <= 0.75]
    cols = [s for s in segs if abs(s["ang"]) >= 75]
    canopy = [s for s in segs if s["rel_y"] <= 0.45 and s["len"] >= 30]
    m = meta[key]
    res = {
        "key": key, "tag": tag, "display": a["display"], "kind": a["kind"], "cells": list(a["cells"]),
        "sprite_file": path.name,
        "ground": {"errL_deg": m["meas"]["errL"], "errR_deg": m["meas"]["errR"],
                   "anchor_err_cells": m["meas"]["anchor_err_cells"], "anchor_err_norm": m["meas"]["anchor_err_norm"],
                   "ext_left_cells": m["meas"]["ext_left_cells"], "ext_right_cells": m["meas"]["ext_right_cells"]},
        "pack": {"scale": m["pack"]["scale"], "size": m["pack"]["size"], "anchor_adjust_src": m["pack"].get("anchor_adjust_src")},
        "edge": es,
        "lines": {
            "total": len(segs),
            "eaves_horizontal": {"n": len(eaves), "median_abs_deg": round(float(np.median([abs(s["ang"]) for s in eaves])), 2) if eaves else None},
            "roof_iso_left": {"n": len(isoL), "median_dev_from_26_565": round(float(np.median([s["ang"] - 26.565 for s in isoL])), 2) if isoL else None},
            "roof_iso_right": {"n": len(isoR), "median_dev_from_minus26_565": round(float(np.median([s["ang"] + 26.565 for s in isoR])), 2) if isoR else None},
            "columns_vertical": {"n": len(cols), "median_dev_from_90": round(float(np.median([90 - abs(s["ang"]) for s in cols])), 2) if cols else None},
            "canopy_top": {"n": len(canopy), "dominant_angle": round(float(np.average([s["ang"] for s in canopy], weights=[s["len"] for s in canopy])), 2) if canopy else None,
                           "longest_angle": sorted(canopy, key=lambda s: -s["len"])[0]["ang"] if canopy else None},
        },
        "segs": segs,
    }
    return res, arr


def comp_bg(arr, bg):
    out = Image.new("RGB", (arr.shape[1], arr.shape[0]), bg)
    im = Image.fromarray(arr, "RGBA")
    out.paste(im, (0, 0), im)
    return out


def main():
    meta = json.loads(META.read_text(encoding="utf-8"))
    results = {}
    seg_imgs = {}
    for key in sorted(C.ASSETS):
        r, arr = metrics(key, meta)
        seg_imgs[key] = (arr, r)
        results[key] = r
    # 亮/暗底边缘检查图（4 张 2×2 拼图，每款亮/暗并排）
    bright_dir = C.EVAL / "edges"
    bright_dir.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype(FONT, 22)
    keys = sorted(C.ASSETS)
    for key in keys:
        arr, r = seg_imgs[key]
        ys, xs = np.where(arr[..., 3] > 0)
        pad = 24
        x0, x1 = max(0, xs.min() - pad), min(arr.shape[1], xs.max() + pad)
        y0, y1 = max(0, ys.min() - pad), min(arr.shape[0], ys.max() + pad)
        crop = arr[y0:y1, x0:x1]
        for bgname, bg in (("bright", (255, 255, 255)), ("dark", (28, 30, 34))):
            im = comp_bg(crop, bg)
            im.thumbnail((760, 760))
            im.save(bright_dir / f"{key}_{bgname}.jpg", quality=90)
    # 叠线图：檐口黄、等轴屋面绿、立柱青、摊棚洋红
    ov_dir = C.EVAL / "lines"
    ov_dir.mkdir(parents=True, exist_ok=True)
    for key in keys:
        arr, r = seg_imgs[key]
        im = comp_bg(arr, (245, 245, 240)).convert("RGB")
        dr = ImageDraw.Draw(im)
        for s in r["segs"]:
            ang = s["ang"]; rel = s["rel_y"]
            if abs(ang) >= 75:
                col = (0, 200, 220)
            elif abs(ang) <= 10 and rel <= 0.6:
                col = (255, 190, 0)
            elif 20 <= ang <= 34 or -34 <= ang <= -20:
                col = (60, 180, 60)
            elif rel <= 0.45 and s["len"] >= 30:
                col = (230, 60, 200)
            else:
                continue
            dr.line([tuple(s["p0"]), tuple(s["p1"])], fill=col, width=3)
        im.thumbnail((900, 900))
        im.save(ov_dir / f"{key}.jpg", quality=88)
    (C.EVAL / "art_final_metrics.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    for key in keys:
        r = results[key]
        g = r["ground"]; l = r["lines"]
        print(f"{key} {r['tag']:22s} errL={g['errL_deg']:+.4f} errR={g['errR_deg']:+.4f} anchor={g['anchor_err_norm']:.4f} "
              f"eaves={l['eaves_horizontal']['n']}/{l['eaves_horizontal']['median_abs_deg']} isoL={l['roof_iso_left']['n']}/{l['roof_iso_left']['median_dev_from_26_565']} "
              f"isoR={l['roof_iso_right']['n']}/{l['roof_iso_right']['median_dev_from_minus26_565']} cols={l['columns_vertical']['n']}/{l['columns_vertical']['median_dev_from_90']} "
              f"canopy={l['canopy_top']['n']}/{l['canopy_top']['dominant_angle']} ringLum={r['edge']['ring_lum']} semiDark={r['edge']['semiDarkFrac']}")


if __name__ == "__main__":
    main()
