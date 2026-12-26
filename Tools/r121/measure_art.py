# -*- coding: utf-8 -*-
"""R12.1 independent art acceptance: footprint (alpha lower contour) + orientation (base edges + LSD structure)."""
import csv
import json
import math
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
STAGE = ROOT / "_r121_staging" / "art"
OUT = HERE / "out"

CELL, HALF, AX, AY = 70.71067811865476, 35.35533905932738, 600.0, 1150.0
TOL_W = TOL_D = 0.05
TOL_CENTER = 0.15
TOL_OVERFLOW = 0.15
IOU_RECT, IOU_OPEN = 0.90, 0.75
MAX_UPSCALE = 4.0 / 3.0

# sprite -> (batch, resource_id, logicalW, logicalH, open, slot, asset path)
SPECS = {
    "r60_clock_shop_o0": ("shops", "r60_clock_shop", 6, 4, False, 0, "Assets/Resources/R60/Sprites/r60_clock_shop_o0.png"),
    "r60_clock_shop_o1": ("shops", "r60_clock_shop", 6, 4, False, 1, "Assets/Resources/R60/Sprites/r60_clock_shop_o1.png"),
    "r60_instrument_shop_o0": ("shops", "r60_instrument_shop", 6, 4, False, 0, "Assets/Resources/R60/Sprites/r60_instrument_shop_o0.png"),
    "r60_instrument_shop_o1": ("shops", "r60_instrument_shop", 6, 4, False, 1, "Assets/Resources/R60/Sprites/r60_instrument_shop_o1.png"),
    "r60_seafood_restaurant_o0": ("shops", "r60_seafood_restaurant", 8, 6, False, 0, "Assets/Resources/R60/Sprites/r60_seafood_restaurant_o0.png"),
    "r60_seafood_restaurant_o1": ("shops", "r60_seafood_restaurant", 8, 6, False, 1, "Assets/Resources/R60/Sprites/r60_seafood_restaurant_o1.png"),
    "villa_o0": ("wc", "villa", 8, 8, False, 0, "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png"),
    "courtyard_house_o0": ("wc", "courtyard_house", 8, 8, False, 0, "Assets/Resources/R53/Sprites/r53_warp04_8x8.png"),
    "flower_shop_v0_o0": ("wc", "flower_shop", 4, 4, False, 0, "Assets/Resources/R56/Sprites/r56_flower_shop_v0_o0.png"),
    "flower_shop_v0_o1": ("wc", "flower_shop", 4, 4, False, 1, "Assets/Resources/R56/Sprites/r56_flower_shop_v0_o1.png"),
    "flower_shop_v1_o0": ("wc", "flower_shop", 4, 4, False, 0, "Assets/Resources/R56/Sprites/r56_flower_shop_v1_o0.png"),
    "flower_shop_v1_o1": ("wc", "flower_shop", 4, 4, False, 1, "Assets/Resources/R56/Sprites/r56_flower_shop_v1_o1.png"),
    "flower_shop_v2_o0": ("wc", "flower_shop", 4, 4, False, 0, "Assets/Resources/R56/Sprites/r56_flower_shop_v2_o0.png"),
    "flower_shop_v2_o1": ("wc", "flower_shop", 4, 4, False, 1, "Assets/Resources/R56/Sprites/r56_flower_shop_v2_o1.png"),
    "r60_fish_stall_o0": ("wc", "r60_fish_stall", 2, 2, True, 0, "Assets/Resources/R60/Sprites/r60_fish_stall_o0_np.png"),
    "r60_fish_stall_o1": ("wc", "r60_fish_stall", 2, 2, True, 1, "Assets/Resources/R60/Sprites/r60_fish_stall_o1_np.png"),
    "cafe_v2_o0": ("wc", "cafe", 6, 6, False, 0, "Assets/Resources/R56/Sprites/r56_cafe_v2_o0.png"),
    "cafe_v2_o1": ("wc", "cafe", 6, 6, False, 1, "Assets/Resources/R56/Sprites/r56_cafe_v2_o1.png"),
    "r59_white_stone_cottage_o0": ("wc", "r59_white_stone_cottage", 4, 6, False, 0, "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o0.png"),
    "r59_white_stone_cottage_o1": ("wc", "r59_white_stone_cottage", 6, 4, False, 1, "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o1.png"),
    "fish_shop_v0_o0": ("wc", "fish_shop", 4, 6, False, 0, "Assets/Resources/R56/Sprites/r56_fish_shop_v0_o0.png"),
    "fish_shop_v0_o1": ("wc", "fish_shop", 4, 6, False, 1, "Assets/Resources/R56/Sprites/r56_fish_shop_v0_o1.png"),
    "harbor_hut_o0": ("wc", "harbor_hut", 4, 4, False, 0, "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png"),
    "coastal_restaurant_o0": ("wc", "coastal_restaurant", 8, 6, False, 0, "Assets/Art/TownArt/Sprite_Commercial_06_01.png"),
}


def src_path(batch, sprite):
    return (STAGE / "wc" / "art" / (sprite + ".png")) if batch == "wc" else (STAGE / "shops" / (sprite + ".png"))


def px2uv(x, y):
    return (((x - AX) / CELL + (AY - y) / HALF) / 2.0, ((AY - y) / HALF - (x - AX) / CELL) / 2.0)


def poly_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]
        x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return abs(s) * 0.5


def clip_poly(subject, clip):
    def inside(p, a, b):
        return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= 0

    def inter(p1, p2, a, b):
        x1, y1 = p1
        x2, y2 = p2
        x3, y3 = a
        x4, y4 = b
        den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
        if abs(den) < 1e-12:
            return p2
        t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
        return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))

    out = list(subject)
    for i in range(len(clip)):
        a = clip[i]
        b = clip[(i + 1) % len(clip)]
        inp = out
        out = []
        if not inp:
            break
        s = inp[-1]
        for e in inp:
            if inside(e, a, b):
                if not inside(s, a, b):
                    out.append(inter(s, e, a, b))
                out.append(e)
            elif inside(s, a, b):
                out.append(inter(s, e, a, b))
            s = e
    return out


def metrics_for(p, wl, hl, iou_min):
    us = [q[0] for q in p]
    vs = [q[1] for q in p]
    u0, v0, u1, v1 = min(us), min(vs), max(us), max(vs)
    W = u1 - u0
    D = v1 - v0
    cu = (u0 + u1) * 0.5
    cv = (v0 + v1) * 0.5
    center = math.hypot(cu - wl * 0.5, cv - hl * 0.5)
    ov = max(0.0, -u0, u1 - wl, -v0, v1 - hl)
    inter = clip_poly(p, [(0.0, 0.0), (wl, 0.0), (wl, hl), (0.0, hl)])
    ai = poly_area(inter)
    ap = poly_area(p)
    al = float(wl * hl)
    iou = ai / (ap + al - ai) if ap + al - ai > 1e-9 else 0.0
    return dict(u0=u0, v0=v0, u1=u1, v1=v1, W=W, D=D, werr=(W - wl) / wl, derr=(D - hl) / hl,
                cu=cu, cv=cv, center=center, ov=ov, iou=iou, iou_min=iou_min)


def passes(m):
    return (abs(m["werr"]) <= TOL_W + 1e-9 and abs(m["derr"]) <= TOL_D + 1e-9
            and m["center"] <= TOL_CENTER + 1e-9 and m["ov"] <= TOL_OVERFLOW + 1e-9
            and m["iou"] >= m["iou_min"] - 1e-9)


def centered(p, s, wl, hl, iou_min):
    us = [q[0] for q in p]
    vs = [q[1] for q in p]
    cu = (min(us) + max(us)) * 0.5
    cv = (min(vs) + max(vs)) * 0.5
    du = wl * 0.5 - s * cu
    dv = hl * 0.5 - s * cv
    return metrics_for([(q[0] * s + du, q[1] * s + dv) for q in p], wl, hl, iou_min), du, dv


def fit_for(quad, wl, hl, iou_min):
    pre = metrics_for(quad, wl, hl, iou_min)
    if passes(pre) and pre["ov"] <= 1e-6:
        return pre, dict(s=1.0, du=0.0, dv=0.0), pre, "identity_passed", ""
    W, D = pre["W"], pre["D"]
    s_fit = min(wl / W if W > 1e-9 else 9.0, hl / D if D > 1e-9 else 9.0)
    if s_fit <= MAX_UPSCALE + 1e-9:
        m, du, dv = centered(quad, s_fit, wl, hl, iou_min)
        if passes(m) and m["ov"] <= 1e-6:
            return pre, dict(s=s_fit, du=du, dv=dv), m, "fixed_and_passed", "等比缩放贴合并居中，零越界"
    return pre, dict(s=s_fit, du=0.0, dv=0.0), pre, "failed", "零越界等比缩放不可行"


def to_world(s, du, dv):
    return round(s, 6), round((du - dv) / 7.0710678, 6), round((du + dv) / 14.1421356, 6)


def contour(path):
    a = np.array(Image.open(path).convert("RGBA"))[:, :, 3] >= 128
    xs, ys = [], []
    for x in range(a.shape[1]):
        yy = np.where(a[:, x])[0]
        if len(yy):
            xs.append(x)
            ys.append(int(yy.max()))
    return np.array(xs), np.array(ys)


def fit_side(x, y, fx, side):
    idx = np.where(x <= fx)[0][::-1] if side < 0 else np.where(x >= fx)[0]
    pts = []
    for i in idx:
        xi, yi = int(x[i]), int(y[i])
        r = yi - (-side) * 0.5 * xi
        if not pts:
            pts.append((xi, yi, r))
            continue
        recent = np.mean([p[2] for p in pts[-60:]])
        if abs(r - recent) <= 3.0:
            pts.append((xi, yi, r))
        else:
            break
    return np.array([(p[0], p[1]) for p in pts])


def map_axes(dx, dy):
    du = (dx / CELL - dy / HALF) / 2.0
    dv = (-dx / CELL - dy / HALF) / 2.0
    ang = math.degrees(math.atan2(dv, du))
    if du < 0:
        ang = ang - 180.0 if ang > 0 else ang + 180.0
    if abs(ang) <= 45.0:
        return "u", ang
    return "v", ang - 90.0 if ang >= 0 else ang + 90.0


def wmedian(vals, wts):
    order = np.argsort(vals)
    v = np.array(vals, dtype=float)[order]
    w = np.array(wts, dtype=float)[order]
    c = np.cumsum(w)
    return float(v[np.searchsorted(c, c[-1] * 0.5)])


def lsd_segments(path):
    im = np.array(Image.open(path).convert("RGBA"))
    a = im[:, :, 3]
    try:
        import cv2
    except Exception:
        return a, None
    rgb = im[:, :, :3].astype(float) * (a[:, :, None] / 255.0) + 255.0 * (1.0 - a[:, :, None] / 255.0)
    gray = cv2.cvtColor(rgb.astype("uint8"), cv2.COLOR_RGB2GRAY)
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(gray)[0]
    segs = []
    if lines is None:
        return a, segs
    for l in lines[:, 0]:
        x1, y1, x2, y2 = [float(t) for t in l]
        dx, dy = x2 - x1, y2 - y1
        L = math.hypot(dx, dy)
        if L < 40.0:
            continue
        mx, my = int((x1 + x2) * 0.5), int((y1 + y2) * 0.5)
        if not (0 <= my < a.shape[0] and 0 <= mx < a.shape[1] and a[my, mx] >= 128):
            continue
        fam, dev = map_axes(dx, dy)
        segs.append((L, fam, dev, mx, my))
    return a, segs


def lsd_angles(path, regions=None):
    a, segs = lsd_segments(path)
    out = {}
    if segs is None:
        return out
    for fam in ("u", "v"):
        f = [s for s in segs if s[1] == fam and abs(s[2]) <= 10.0]
        if not f:
            out[fam + "_wmed_deg"] = None
            out[fam + "_strong_wmed_deg"] = None
            out[fam + "_strong_max_abs_deg"] = None
            out[fam + "_strong_n"] = 0
            out[fam + "_n"] = 0
            continue
        strong = [s for s in f if s[0] >= 70.0]
        out[fam + "_wmed_deg"] = round(wmedian([s[2] for s in f], [s[0] for s in f]), 3)
        out[fam + "_strong_wmed_deg"] = round(wmedian([s[2] for s in strong], [s[0] for s in strong]), 3) if strong else None
        out[fam + "_strong_max_abs_deg"] = round(max(abs(s[2]) for s in strong), 3) if strong else None
        out[fam + "_strong_n"] = len(strong)
        out[fam + "_n"] = len(f)
    if regions:
        for part, (ry0, ry1) in regions.items():
            rows = a[ry0:ry1]
            ys, xs = np.where(rows >= 128)
            out[part + "_rows"] = f"{ry0}-{ry1 - 1}"
            out[part + "_alpha_px"] = int(len(xs))
            if len(xs):
                out[part + "_bbox_px"] = f"{xs.min()}-{xs.max()}/{ry0 + ys.min()}-{ry0 + ys.max()}"
                out[part + "_w_px"] = int(xs.max() - xs.min() + 1)
                out[part + "_h_px"] = int(ys.max() - ys.min() + 1)
            else:
                out[part + "_bbox_px"] = ""
                out[part + "_w_px"] = 0
                out[part + "_h_px"] = 0
            ps = [s for s in segs if ry0 <= s[4] < ry1 and abs(s[2]) <= 10.0]
            pstrong = [s for s in ps if s[0] >= 70.0]
            out[part + "_line_n"] = len(ps)
            out[part + "_strong_n"] = len(pstrong)
            out[part + "_strong_max_abs_deg"] = round(max(abs(s[2]) for s in pstrong), 3) if pstrong else None
            out[part + "_strong_wmed_deg"] = round(wmedian([s[2] for s in pstrong], [s[0] for s in pstrong]), 3) if pstrong else None
            out[part + "_status"] = "ok" if pstrong else "insufficient_evidence"
    return out


def part_regions(bbox):
    x0, x1, y0, y1 = bbox
    H = max(1, y1 - y0 + 1)
    return {
        "eaves": (y0, min(y1 + 1, y0 + max(1, int(round(H * 0.30))))),
        "wall_foot": (y0 + int(round(H * 0.55)), min(y1 + 1, y0 + int(round(H * 0.80)))),
        "plinth": (y0 + int(round(H * 0.80)), y1 + 1),
    }


def classify_orientation(base_left_deg, base_right_deg, lsd):
    u = lsd.get("u_strong_wmed_deg")
    v = lsd.get("v_strong_wmed_deg")
    un = lsd.get("u_strong_n", 0) or 0
    vn = lsd.get("v_strong_n", 0) or 0
    if u is None or v is None or un < 1 or vn < 1:
        return "insufficient_evidence", None
    wall_worst = max(abs(u), abs(v))
    base_worst = max(abs(base_left_deg), abs(base_right_deg))
    if wall_worst > 5.0 or base_worst > 5.0:
        return "misaligned", round(wall_worst, 3)
    if wall_worst > 3.0 or base_worst > 3.0:
        return "needs_review", round(wall_worst, 3)
    return "aligned", round(wall_worst, 3)


def accept_record(rec):
    return (bool(rec.get("post_passes")) and rec.get("fit_status") in ("identity_passed", "fixed_and_passed")
            and rec.get("orientation") == "aligned")


def measure(sprite):
    batch, rid, wl, hl, is_open, slot, asset = SPECS[sprite]
    path = src_path(batch, sprite)
    iou_min = IOU_OPEN if is_open else IOU_RECT
    x, y = contour(path)
    ym = y.max()
    bm = x[y >= ym - 1]
    fx = int(round(bm.mean()))
    L = fit_side(x, y, fx, -1)
    R = fit_side(x, y, fx, 1)
    mL, bL = np.polyfit(L[:, 0].astype(float), L[:, 1].astype(float), 1)
    mR, bR = np.polyfit(R[:, 0].astype(float), R[:, 1].astype(float), 1)
    Fx = (bR - bL) / (mL - mR)
    Fy = mL * Fx + bL
    Lx = float(L[-1, 0])
    Ly = mL * Lx + bL
    Rx = float(R[-1, 0])
    Ry = mR * Rx + bR
    Fu, Fv = px2uv(Fx, Fy)
    Lu, Lv = px2uv(Lx, Ly)
    Ru, Rv = px2uv(Rx, Ry)
    Bu, Bv = Lu + Ru - Fu, Lv + Rv - Fv
    quad = [(Fu, Fv), (Ru, Rv), (Bu, Bv), (Lu, Lv)]
    pre, fit, post, status, reason = fit_for(quad, wl, hl, iou_min)
    s_world, dx_world, dy_world = to_world(fit["s"], fit["du"], fit["dv"])
    left_deg = math.degrees(math.atan2(Lu - Fu, Lv - Fv))
    right_deg = math.degrees(math.atan2(Rv - Fv, Ru - Fu))
    am = np.array(Image.open(path).convert("RGBA"))[:, :, 3] >= 128
    ay, ax = np.where(am)
    bbox = (int(ax.min()), int(ax.max()), int(ay.min()), int(ay.max())) if len(ax) else (0, 0, 0, 0)
    regions = part_regions(bbox)
    lsd = lsd_angles(path, regions) or {}
    orient, wall_worst = classify_orientation(left_deg, right_deg, lsd)
    base_worst = max(abs(left_deg), abs(right_deg))
    rec = {
        "sprite": sprite, "resource_id": rid, "slot": slot, "target_asset": asset,
        "logical_w": wl, "logical_h": hl, "cls": "building_open" if is_open else "building", "iou_min": iou_min,
        "F_px": f"{Fx:.1f},{Fy:.1f}", "L_px": f"{Lx:.0f},{Ly:.1f}", "R_px": f"{Rx:.0f},{Ry:.1f}",
        "quad": [round(v, 4) for p in quad for v in p],
        "raw_W": round(pre["W"], 4), "raw_D": round(pre["D"], 4),
        "werr_pct": round(pre["werr"] * 100, 2), "derr_pct": round(pre["derr"] * 100, 2),
        "center_err": round(pre["center"], 4), "max_overflow": round(pre["ov"], 4), "iou": round(pre["iou"], 4),
        "raw_passes": bool(passes(pre)), "fit_status": status, "fit_reason": reason,
        "fit_s": round(fit["s"], 6), "fit_dx": dx_world, "fit_dy": dy_world,
        "post_W": round(post["W"], 4), "post_D": round(post["D"], 4),
        "post_werr_pct": round(post["werr"] * 100, 2), "post_derr_pct": round(post["derr"] * 100, 2),
        "post_center_err": round(post["center"], 4), "post_overflow": round(post["ov"], 4), "post_iou": round(post["iou"], 4),
        "post_passes": bool(passes(post)), "upscale": bool(fit["s"] > 1.0),
        "base_left_deg": round(left_deg, 3), "base_right_deg": round(right_deg, 3),
        "wall_worst_deg": round(wall_worst, 3) if wall_worst is not None else "",
        "orientation": orient,
    }
    rec.update(lsd)
    return rec, fit, pre, post, quad


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows, fits = [], {}
    all_ok = True
    for sprite in SPECS:
        rec, fit, pre, post, quad = measure(sprite)
        rows.append(rec)
        fits[sprite] = {
            "sprite": sprite, "resource_id": rec["resource_id"], "slot": rec["slot"], "asset": rec["target_asset"],
            "cls": rec["cls"], "iou_min": rec["iou_min"], "quad": rec["quad"],
            "fit_status": rec["fit_status"], "s": rec["fit_s"], "dx": rec["fit_dx"], "dy": rec["fit_dy"],
            "post": {k: rec[k] for k in ("post_W", "post_D", "post_werr_pct", "post_derr_pct", "post_center_err",
                                         "post_overflow", "post_iou")},
        }
        ok = accept_record(rec)
        all_ok = all_ok and ok
        print(f"{sprite:30s} raw {rec['raw_W']:5.2f}x{rec['raw_D']:5.2f} W{rec['werr_pct']:+5.2f}% D{rec['derr_pct']:+5.2f}% "
              f"ctr{rec['center_err']:.3f} ov{rec['max_overflow']:.3f} IoU{rec['iou']:.3f} | "
              f"{rec['fit_status']:16s} s{rec['fit_s']:.4f} post W{rec['post_werr_pct']:+5.2f}% D{rec['post_derr_pct']:+5.2f}% "
              f"ov{rec['post_overflow']:.3f} IoU{rec['post_iou']:.3f} | base L{rec['base_left_deg']:+.2f} R{rec['base_right_deg']:+.2f} "
              f"wall{rec['wall_worst_deg']} {rec['orientation']} {'PASS' if ok else 'FAIL'} | "
              f"eaves {rec.get('eaves_strong_n', 0)}L/{rec.get('eaves_strong_max_abs_deg', '')} "
              f"wall_foot {rec.get('wall_foot_strong_n', 0)}L/{rec.get('wall_foot_strong_max_abs_deg', '')} "
              f"plinth {rec.get('plinth_strong_n', 0)}L/{rec.get('plinth_strong_max_abs_deg', '')}")
    cols = list(rows[0].keys())
    with open(OUT / "R1211_art_measurement.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=cols)
        w.writeheader()
        w.writerows(rows)
    json.dump({"schema": "r121-art-measure-2", "staging": str(STAGE.relative_to(ROOT)).replace("\\", "/"),
               "method": "alpha>=128 lower contour per column; two 0.5-slope side lines RANSAC-free sequential fit; "
                         "quad -> map cells (anchors 600,1150; cell 70.710678); LSD structure lines |dev|<=10deg, strong L>=70px; "
                         "strict pass requires both u and v strong lines, orientation==aligned (<=3deg), post fit passes; "
                         "eaves/wall_foot/plinth recorded as separate alpha and LSD bands",
               "rows": rows, "fits": fits}, open(OUT / "R1211_art_measurement.json", "w", encoding="utf-8"),
              ensure_ascii=False, indent=1)
    print("all_ok", all_ok, "n", len(rows), "out", OUT)
    return 0 if all_ok else 1


if __name__ == "__main__":
    sys.exit(main())
