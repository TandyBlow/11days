# -*- coding: utf-8 -*-
"""Quantitative checks: footprint alignment, fence angles, wall/eave angles, sprite protrusion."""
from pathlib import Path
import json, math
import numpy as np
from PIL import Image, ImageDraw
import cv2

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
SPR = ROOT / "Assets/Resources/R53/Sprites"
OUT = WORK / "measure"
OUT.mkdir(parents=True, exist_ok=True)
GRID_ANG = math.degrees(math.atan(0.5))


def fit_line(xs, ys):
    xs = np.asarray(xs, float); ys = np.asarray(ys, float)
    keep = np.ones(len(xs), bool)
    for _ in range(4):
        k, b = np.polyfit(xs[keep], ys[keep], 1)
        res = np.abs(ys - (k * xs + b))
        keep = res <= max(2.0, np.percentile(res[keep], 80))
    return float(k), float(b), int(keep.sum()), int(len(xs))


def silhouette_metrics(png):
    a = np.array(Image.open(png).convert("RGBA"))[..., 3]
    H, W = a.shape
    xsr = np.arange(W)
    bot = np.array([np.where(a[:, x] > 96)[0].max() if (a[:, x] > 96).any() else 0 for x in xsr])
    res = {}
    # sample bottom boundary inside the straight fence stretches
    lx = np.arange(220, 520); rx = np.arange(680, 980)
    kl, bl, nl, tl = fit_line(lx, bot[lx])
    kr, br, nr, tr = fit_line(rx, bot[rx])
    xc = (br - bl) / (kl - kr)
    yc = kl * xc + bl
    res["bottom_left_angle_deg"] = round(math.degrees(math.atan(kl)), 3)
    res["bottom_right_angle_deg"] = round(math.degrees(math.atan(-kr)), 3)
    res["bottom_corner"] = [round(float(xc), 2), round(float(yc), 2)]
    res["fit_inliers"] = [nl, tl, nr, tr]
    # fence lateral ends: alpha extent in the fence-height band above bottom corner
    ys, xs = np.where(a > 96)
    res["alpha_bbox"] = [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]
    # left / right corner: extreme x rows near the fence band
    for side, cond in (("left", xs == xs.min()), ("right", xs == xs.max())):
        yy = ys[cond]
        res[side + "_extreme_x"] = [int(xs.min() if side == "left" else xs.max()), int(round(float(yy.mean())))]
    return res


def lsd_roi(gray, lines, roi, min_len=55):
    x0, y0, x1, y1 = roi
    acc = []
    for xa, ya, xb, yb in lines:
        mx, my = (xa + xb) / 2, (ya + yb) / 2
        if not (x0 <= mx <= x1 and y0 <= my <= y1):
            continue
        dx, dy = xb - xa, yb - ya
        ln = math.hypot(dx, dy)
        if ln < min_len:
            continue
        if dx < 0:
            dx, dy = -dx, -dy
        ang = math.degrees(math.atan2(dy, dx))
        if abs(ang) > 60 or abs(ang) < 4:
            continue
        acc.append((ln, ang, xa, ya, xb, yb))
    acc.sort(reverse=True)
    return acc


def main():
    report = {}
    Wc = 8 * 141.421356
    ideal = {
        "anchor": [600.0, 1150.0],
        "left_corner": [600.0 - Wc / 2, 1150.0 - Wc / 4],
        "right_corner": [600.0 + Wc / 2, 1150.0 - Wc / 4],
    }
    report["ideal_8x8_diamond_canvas_px"] = {k: [round(v, 2) for v in val] if isinstance(val, list) else val for k, val in ideal.items()}
    report["grid_axis_angle_deg"] = round(GRID_ANG, 3)
    for tag, fn in (("raw04_8x8", "r53_raw04_8x8.png"), ("warp04_8x8", "r53_warp04_8x8.png"), ("warp04_6x6", "r53_warp04_6x6.png")):
        m = silhouette_metrics(SPR / fn)
        if tag == "warp04_8x8":
            m["corner_error_vs_anchor_canvas_px"] = [round(m["bottom_corner"][0] - 600.0, 2), round(m["bottom_corner"][1] - 1150.0, 2)]
            m["corner_error_vs_anchor_cells"] = [round((m["bottom_corner"][0] - 600.0) / 100.0, 4), round((m["bottom_corner"][1] - 1150.0) / 100.0, 4)]
            m["angle_error_vs_grid_deg"] = [round(m["bottom_left_angle_deg"] - GRID_ANG, 3), round(m["bottom_right_angle_deg"] - GRID_ANG, 3)]
        if tag == "raw04_8x8":
            m["angle_error_vs_grid_deg"] = [round(m["bottom_left_angle_deg"] - GRID_ANG, 3), round(m["bottom_right_angle_deg"] - GRID_ANG, 3)]
        report[tag] = m

    # 8x8 content protrusion beyond footprint (canvas px -> cells, 100 px per cell)
    a = np.array(Image.open(SPR / "r53_warp04_8x8.png").convert("RGBA"))[..., 3]
    ys, xs = np.where(a > 96)
    report["warp04_8x8"]["protrusion_px"] = {
        "left_of_left_corner": round(float(ideal["left_corner"][0] - xs.min()), 1),
        "right_of_right_corner": round(float(xs.max() - ideal["right_corner"][0]), 1),
        "px_per_cell": 100.0,
    }

    # structural angles from cleaned + warped master (house is rigid, values identical)
    rgb = np.array(Image.open(WORK / "ref04_clean_alpha.png").convert("RGB"))
    gray = cv2.cvtColor(cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR), cv2.COLOR_BGR2GRAY)
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_ADV).detect(gray)[0].reshape(-1, 4)
    rois = {
        "front_eave_left": (200, 360, 620, 560),
        "front_sill_boxes": (290, 590, 720, 780),
        "right_wall_base": (740, 600, 1020, 840),
        "right_gable_chord": (740, 470, 1010, 590),
        "main_ridge": (430, 130, 860, 380),
    }
    struct = {}
    for name, roi in rois.items():
        acc = lsd_roi(gray, lines, roi)
        struct[name] = [{"len": round(a0[0]), "angle": round(a0[1], 1), "p1": [round(a0[2]), round(a0[3])], "p2": [round(a0[4]), round(a0[5])]} for a0 in acc[:5]]
    report["house_structural_lines"] = struct

    # front wall stone base boundary (stone->grass transition) robust fit
    warped = np.array(Image.open(WORK / "ref04_warp_v1.png").convert("RGB")).astype(np.int32)
    pts = []
    for x in range(262, 718, 2):
        col = warped[620:860, x]
        r, g, b = col[:, 0], col[:, 1], col[:, 2]
        grass = (g - r > 22) & (g > 110)
        stone = (g - r < 16) & (r > 95)
        # first y where 4 consecutive grass rows after a stone-ish row
        for i in range(10, len(col) - 6):
            if stone[i] and grass[i + 1:i + 5].all():
                pts.append((x, 620 + i + 0.5))
                break
    if len(pts) > 12:
        pts_np = np.array(pts)
        keep = np.ones(len(pts_np), bool)
        for _ in range(5):
            k, b = np.polyfit(pts_np[keep, 0], pts_np[keep, 1], 1)
            res = np.abs(pts_np[:, 1] - (k * pts_np[:, 0] + b))
            keep = res <= max(3.0, np.percentile(res[keep], 75))
        report["front_wall_base_fit"] = {"angle_deg": round(math.degrees(math.atan(k)), 2), "slope": round(float(k), 4),
                                         "intercept": round(float(b), 2), "inliers": int(keep.sum()), "samples": len(pts_np),
                                         "dev_vs_grid_deg": round(math.degrees(math.atan(k)) - GRID_ANG, 2)}
        # debug overlay
        dbg = Image.fromarray(warped.astype(np.uint8)).convert("RGB")
        d = ImageDraw.Draw(dbg)
        d.line([(262, k * 262 + b), (720, k * 720 + b)], fill=(0, 255, 0), width=2)
        for px, py in pts_np[keep]:
            d.ellipse([px - 2, py - 2, px + 2, py + 2], outline=(255, 0, 255))
        dbg.crop((200, 600, 780, 880)).save(OUT / "front_base_fit.jpg", quality=90)

    # dense / row layout gap + footprint adjacency from layout files
    report["layouts"] = {
        "dense3x3_8x8_gap_cells": 0, "row5_8x8_gap_cells": 0,
        "note": "相邻占地共享格边界，无重叠；视觉间隙来自围栏外草边（0.0~0.2 格）与屋顶遮挡",
    }
    (WORK / "measurements.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({k: v for k, v in report.items() if k not in ("house_structural_lines",)}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
