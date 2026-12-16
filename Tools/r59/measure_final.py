# -*- coding: utf-8 -*-
"""R59 校正后验收测量：双轴地面/锚点、墙脚/门槛/檐口/窗框/栅栏、亮暗底透明边缘；输出 JSON 与叠线图。"""
import json
import math

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import config as C
from features import FENCE_BOXES

META = C.OUT / "r59_meta.json"
FONT = "C:/Windows/Fonts/msyhbd.ttc"
GRID = C.GRID_ANGLE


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
    pad = np.pad(alpha, 1, constant_values=False)
    has_bg = ~(pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
    ring = alpha & has_bg
    ring_n = int(ring.sum())
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    ring_lum = float(lum[ring].mean()) if ring_n else 0.0
    ring_dark = float((lum[ring] < 70).mean()) if ring_n else 0.0
    ring_alpha = float(a[ring].mean()) if ring_n else 0.0
    semi = (a > 0) & (a < 160)
    semi_dark = float((semi & (lum < 60)).sum() / max(1, int(semi.sum())))
    return {"bbox": bbox, "opaque_px": int(opaque.sum()), "alpha_ratio": round(float(opaque.sum()) / a.size, 4),
            "ring_px": ring_n, "ring_lum": round(ring_lum, 1), "ring_darkFrac": round(ring_dark, 3),
            "ring_meanAlpha": round(ring_alpha, 1), "semiDarkFrac": round(semi_dark, 4)}


def detect_segments(arr):
    a = arr[..., 3]
    opaque = (a > 128).astype(np.uint8)
    ys, xs = np.where(opaque > 0)
    if len(xs) == 0:
        return [], (0, 0, 1)
    y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
    h = y1 - y0 + 1
    comp = np.full(arr.shape[:2], 245, np.float32)
    alpha = arr[..., 3].astype(np.float32) / 255.0
    gray = (0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]).astype(np.float32)
    comp = gray * alpha + comp * (1 - alpha)
    inner = cv2.erode(opaque, np.ones((5, 5), np.uint8)) > 0
    g8 = np.clip(comp, 0, 255).astype(np.uint8)
    lsd = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    segs = lsd.detect(g8)[0]
    out = []
    if segs is None:
        return out, (y0, h, 1)
    for s in segs.reshape(-1, 4):
        x1s, y1s, x2s, y2s = [float(v) for v in s]
        if x1s > x2s:
            x1s, y1s, x2s, y2s = x2s, y2s, x1s, y1s
        ln = math.hypot(x2s - x1s, y2s - y1s)
        if ln < 14:
            continue
        mx, my = int(round((x1s + x2s) / 2)), int(round((y1s + y2s) / 2))
        if not (0 <= my < inner.shape[0] and 0 <= mx < inner.shape[1] and inner[my, mx]):
            continue
        ang = math.degrees(math.atan2(y2s - y1s, x2s - x1s))
        out.append({"p0": [round(x1s, 1), round(y1s, 1)], "p1": [round(x2s, 1), round(y2s, 1)],
                    "len": round(ln, 1), "ang": round(ang, 2),
                    "rel_y": round((my - y0) / max(1, h), 3)})
    return out, (y0, h, 1)


def to_sprite(p, pack):
    sc = pack["scale"]
    ox, oy = pack["paste"]
    return [ox + p[0] * sc, oy + p[1] * sc]


def match_line(exp0, exp1, fam, segs, tol=14.0):
    x0, y0 = exp0
    x1, y1 = exp1
    if x1 < x0:
        x0, y0, x1, y1 = x1, y1, x0, y0
    k = (y1 - y0) / max(1e-6, x1 - x0)
    b = y0 - k * x0
    ex_len = math.hypot(x1 - x0, y1 - y0)
    best = None
    for s in segs:
        if fam == "L" and not (GRID - 14 <= s["ang"] <= GRID + 14):
            continue
        if fam == "R" and not (-GRID - 14 <= s["ang"] <= -GRID + 14):
            continue
        sx0, sx1 = s["p0"][0], s["p1"][0]
        if sx1 < sx0:
            sx0, sx1 = sx1, sx0
        ov = min(x1, sx1) - max(x0, sx0)
        if ov < max(10.0, 0.3 * min(ex_len, sx1 - sx0)):
            continue
        mx, my = s["p0"][0], s["p0"][1]
        nx, ny = s["p1"][0], s["p1"][1]
        if nx < mx:
            mx, my, nx, ny = nx, ny, mx, my
        d0 = abs(my - (k * mx + b))
        d1 = abs(ny - (k * nx + b))
        if min(d0, d1) > tol and 0.5 * (d0 + d1) > tol:
            continue
        score = ov - 1.5 * 0.5 * (d0 + d1)
        if best is None or score > best[0]:
            best = (score, s, 0.5 * (d0 + d1))
    if best is None:
        return {"found": False, "expected_angle": round(math.degrees(math.atan(k)), 2)}
    s = best[1]
    dev = (s["ang"] - GRID) if fam == "L" else (-s["ang"] - GRID)
    return {"found": True, "expected_angle": round(math.degrees(math.atan(k)), 2), "angle": s["ang"],
            "dev_deg": round(dev, 2), "len": s["len"], "offset_px": round(best[2], 1),
            "seg": [s["p0"], s["p1"]]}


def box_sprite(box, pack):
    sc = pack["scale"]
    ox, oy = pack["paste"]
    x0, y0, x1, y1 = box
    return [ox + x0 * sc, oy + y0 * sc, ox + x1 * sc, oy + y1 * sc]


def metrics(key, meta, base):
    a = C.ASSETS[key]
    tag = a["tag"]
    arr = load_rgba(C.SPR / f"{tag}_o0.png")
    es = edge_stats(arr)
    segs, _ = detect_segments(arr)
    pack = meta[key]["pack"]
    m = meta[key]
    lines = {}
    for name, ln in m.get("lines", {}).items():
        e0 = to_sprite(ln["warped_p0"], pack)
        e1 = to_sprite(ln["warped_p1"], pack)
        r = match_line(e0, e1, ln["fam"], segs)
        r["expected_p0"] = [round(v, 1) for v in e0]
        r["expected_p1"] = [round(v, 1) for v in e1]
        r["pin"] = ln.get("pin", False)
        r["source_dev_deg"] = ln.get("dev_source")
        lines[name] = r
    ths = []
    for t in m.get("thresholds", []):
        e0 = to_sprite(t["warped_p0"], pack)
        e1 = to_sprite(t["warped_p1"], pack)
        r = match_line(e0, e1, t["fam"], segs)
        r["expected_p0"] = [round(v, 1) for v in e0]
        r["expected_p1"] = [round(v, 1) for v in e1]
        r["source_dev_deg"] = t.get("dev_source")
        ths.append(r)
    # 檐口近水平
    eaves = [s for s in segs if abs(s["ang"]) <= 10 and s["rel_y"] <= 0.6 and s["len"] >= 20]
    # 窗框竖边
    vj = [s for s in segs if abs(s["ang"]) >= 70 and 0.12 <= s["rel_y"] <= 0.88 and s["len"] >= 14]
    # 下立面门窗/窗台斜框（排除屋顶上部）
    wi_l = [s for s in segs if 12 <= s["ang"] <= 42 and 0.35 <= s["rel_y"] <= 0.88 and 16 <= s["len"] <= 180]
    wi_r = [s for s in segs if -42 <= s["ang"] <= -12 and 0.35 <= s["rel_y"] <= 0.88 and 16 <= s["len"] <= 180]
    # 庭院栅栏/围栏盒
    fence = {}
    for bi, box in enumerate(FENCE_BOXES.get(key, [])):
        bx0, by0, bx1, by1 = box_sprite(box, pack)
        inb = []
        for s in segs:
            mx = 0.5 * (s["p0"][0] + s["p1"][0])
            my = 0.5 * (s["p0"][1] + s["p1"][1])
            if bx0 <= mx <= bx1 and by0 <= my <= by1:
                inb.append(s)
        sl = [s for s in inb if 8 <= abs(s["ang"]) <= 50 and s["len"] >= 14]
        devs = [(s["ang"] - GRID) if s["ang"] > 0 else (-s["ang"] - GRID) for s in sl]
        posts = [s for s in inb if abs(s["ang"]) >= 65 and s["len"] >= 12]
        fence[f"box{bi}"] = {
            "src_box": list(box), "sprite_box": [round(v, 1) for v in (bx0, by0, bx1, by1)],
            "rails_or_fence": {"n": len(devs),
                               "median_abs_dev_deg": round(float(np.median([abs(d) for d in devs])), 2) if devs else None,
                               "median_dev_deg": round(float(np.median(devs)), 2) if devs else None},
            "posts_vertical": {"n": len(posts),
                               "median_abs_dev_from_90": round(float(np.median([90 - abs(s["ang"]) for s in posts])), 2) if posts else None},
        }
    ground = {"errL_deg": m["meas"]["errL"], "errR_deg": m["meas"]["errR"],
              "anchor_err_cells": m["meas"]["anchor_err_cells"], "anchor_err_norm": m["meas"]["anchor_err_norm"],
              "ext_left_cells": m["meas"]["ext_left_cells"], "ext_right_cells": m["meas"]["ext_right_cells"],
              "target_ok": bool(abs(m["meas"]["errL"]) <= 0.3 and abs(m["meas"]["errR"]) <= 0.3 and m["meas"]["anchor_err_norm"] <= 0.02)}
    res = {
        "key": key, "tag": tag, "display": a["display"], "kind": a["kind"], "cells": list(a["cells"]),
        "candidate": list(a["candidate"]), "entrance": a["entrance"], "doors": a["doors"],
        "sprite_file": f"{tag}_o0.png",
        "ground": ground,
        "pack": {"scale": pack["scale"], "size": pack["size"], "paste": pack["paste"],
                 "anchor_adjust_src": pack.get("anchor_adjust_src")},
        "wall_foot": lines,
        "thresholds": ths,
        "fence": fence,
        "lines": {
            "total": len(segs),
            "eaves_horizontal": {"n": len(eaves),
                                 "median_abs_deg": round(float(np.median([abs(s["ang"]) for s in eaves])), 2) if eaves else None,
                                 "max_abs_deg": round(max(abs(s["ang"]) for s in eaves), 2) if eaves else None},
            "window_vertical": {"n": len(vj),
                                "median_abs_dev_from_90": round(float(np.median([90 - abs(s["ang"]) for s in vj])), 2) if vj else None},
            "facade_iso_left": {"n": len(wi_l),
                                "median_dev_from_26_565": round(float(np.median([s["ang"] - GRID for s in wi_l])), 2) if wi_l else None},
            "facade_iso_right": {"n": len(wi_r),
                                 "median_dev_from_minus26_565": round(float(np.median([-s["ang"] - GRID for s in wi_r])), 2) if wi_r else None},
        },
        "edge": es,
        "clean": base.get(key, {}).get("clean"),
        "notes": m.get("notes", ""),
        "mirror_restore": m.get("mirror_restore"),
        "segs": segs,
    }
    return res, arr


def comp_bg(arr, bg):
    im = Image.fromarray(arr, "RGBA")
    out = Image.new("RGB", im.size, bg)
    out.paste(im, (0, 0), im)
    return out


def main():
    meta = json.loads(META.read_text(encoding="utf-8"))
    base = json.loads((C.OUT / "base_src.json").read_text(encoding="utf-8"))
    results = {}
    arrs = {}
    for key in sorted(C.ASSETS):
        r, arr = metrics(key, meta, base)
        results[key] = r
        arrs[key] = arr
    ed = C.EVAL / "edges"
    ed.mkdir(parents=True, exist_ok=True)
    for key in sorted(C.ASSETS):
        arr = arrs[key]
        ys, xs = np.where(arr[..., 3] > 0)
        pad = 24
        x0, x1 = max(0, xs.min() - pad), min(arr.shape[1], xs.max() + pad)
        y0, y1 = max(0, ys.min() - pad), min(arr.shape[0], ys.max() + pad)
        crop = arr[y0:y1, x0:x1]
        for bgname, bg in (("bright", (255, 255, 255)), ("dark", (28, 30, 34))):
            im = comp_bg(crop, bg)
            im.thumbnail((760, 760))
            im.save(ed / f"{key}_{bgname}.jpg", quality=90)
    ld = C.EVAL / "lines"
    ld.mkdir(parents=True, exist_ok=True)
    for key in sorted(C.ASSETS):
        arr = arrs[key]
        r = results[key]
        im = comp_bg(arr, (245, 245, 240))
        dr = ImageDraw.Draw(im)
        # 期望墙脚/门槛（黄/粉虚线感：画细线）
        for name, ln in r["wall_foot"].items():
            dr.line([tuple(ln["expected_p0"]), tuple(ln["expected_p1"])], fill=(255, 200, 0), width=2)
            if ln["found"]:
                dr.line([tuple(ln["seg"][0]), tuple(ln["seg"][1])], fill=(255, 60, 60) if abs(ln["dev_deg"]) > 2 else (0, 190, 60), width=3)
        for ln in r["thresholds"]:
            dr.line([tuple(ln["expected_p0"]), tuple(ln["expected_p1"])], fill=(255, 120, 220), width=2)
            if ln["found"]:
                dr.line([tuple(ln["seg"][0]), tuple(ln["seg"][1])], fill=(170, 0, 190), width=3)
        for fb in r["fence"].values():
            dr.rectangle(fb["sprite_box"], outline=(0, 180, 230), width=2)
        # 其他类别细线
        for s in r["segs"]:
            ang = s["ang"]
            if abs(ang) <= 10 and s["rel_y"] <= 0.6 and s["len"] >= 20:
                dr.line([tuple(s["p0"]), tuple(s["p1"])], fill=(255, 150, 0), width=1)
            elif abs(ang) >= 70 and 0.12 <= s["rel_y"] <= 0.88:
                dr.line([tuple(s["p0"]), tuple(s["p1"])], fill=(0, 160, 220), width=1)
        im.thumbnail((1000, 1000))
        im.save(ld / f"{key}.jpg", quality=88)
    (C.EVAL / "art_final_metrics.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    ok_all = True
    for key in sorted(C.ASSETS):
        r = results[key]
        g = r["ground"]
        wl = r["wall_foot"].get("wall_left", {})
        wr = r["wall_foot"].get("wall_right", {})
        th = [t.get("dev_deg") if t["found"] else None for t in r["thresholds"]]
        fs = [f["rails_or_fence"]["median_abs_dev_deg"] for f in r["fence"].values()]
        ok_all = ok_all and g["target_ok"]
        print(f"{key} {r['tag']:24s} errL={g['errL_deg']:+.4f} errR={g['errR_deg']:+.4f} anchor={g['anchor_err_norm']:.4f} "
              f"wallL={wl.get('dev_deg')} wallR={wr.get('dev_deg')} th={th} fence={fs} "
              f"eaves={r['lines']['eaves_horizontal']['n']}/{r['lines']['eaves_horizontal']['median_abs_deg']} "
              f"vj={r['lines']['window_vertical']['n']}/{r['lines']['window_vertical']['median_abs_dev_from_90']} "
              f"ringLum={r['edge']['ring_lum']} semiDark={r['edge']['semiDarkFrac']}")
    print("ALL_GROUND_TARGET_OK", ok_all)


if __name__ == "__main__":
    main()
