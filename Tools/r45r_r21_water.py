# -*- coding: utf-8 -*-
"""R2.1：海面点云对水面的残差随距离变化（近场拟合 + 远场弯曲检查）。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R21")


def main():
    pts = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    lab = np.load(os.path.join(R21, "labels.npz"))["labels"]
    with open(os.path.join(EVID, "..", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    n = np.asarray(meta["plane_camera_coords"]["n"])
    d = float(meta["plane_camera_coords"]["d"])
    e1 = np.asarray(meta["frame_camera_coords"]["e1"])
    e2 = np.asarray(meta["frame_camera_coords"]["e2"])

    land = mask & (lab != 0) & (lab != 255)
    Pl = pts[land]
    cx, cy = float(np.median(Pl @ e1)), float(np.median(Pl @ e2))
    r_land = np.hypot(Pl @ e1 - cx, Pl @ e2 - cy)
    island_r = float(np.percentile(r_land, 98))

    sub = np.zeros_like(mask)
    sub[::2, ::2] = True
    sea = (lab == 0) & mask & sub
    ys, xs = np.nonzero(sea)
    P = pts[ys, xs]
    X, Y = P @ e1 - cx, P @ e2 - cy
    r = np.hypot(X, Y)
    resid = P @ n + d

    bins = np.linspace(r.min(), r.max(), 33)
    idx = np.clip(np.digitize(r, bins) - 1, 0, len(bins) - 2)
    centers, med = [], []
    for b in range(len(bins) - 1):
        selb = idx == b
        if selb.sum() >= 30:
            centers.append((bins[b] + bins[b + 1]) / 2)
            med.append(float(np.median(resid[selb])))

    near = r < island_r
    far = r > 1.5 * island_r
    stats = {
        "island_radius": round(island_r, 3),
        "near_field_r_lt_island": {
            "points": int(near.sum()),
            "resid_median": round(float(np.median(resid[near])), 4),
            "resid_abs_p90": round(float(np.percentile(np.abs(resid[near]), 90)), 4),
        },
        "far_field_r_gt_1p5_island": {
            "points": int(far.sum()),
            "resid_median": round(float(np.median(resid[far])), 4),
            "resid_abs_p90": round(float(np.percentile(np.abs(resid[far]), 90)), 4),
        },
        "curve_bins": {"r": [round(v, 3) for v in centers],
                       "median_resid": [round(v, 4) for v in med]},
        "note": "resid>0 = above fitted water plane; far-field positive drift = curved sea read by MoGe",
    }
    with open(os.path.join(R21, "water_check.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=1)

    cw, ch = 1000, 420
    canvas = np.full((ch, cw, 3), 250, np.uint8)
    if centers:
        cs = np.asarray(centers)
        ms = np.asarray(med)
        lo, hi = float(ms.min()), float(ms.max())
        rng = max(hi - lo, 1e-6)
        for i in range(len(cs) - 1):
            xa = int((cs[i] - cs[0]) / max(cs[-1] - cs[0], 1e-6) * (cw - 80)) + 40
            xb = int((cs[i + 1] - cs[0]) / max(cs[-1] - cs[0], 1e-6) * (cw - 80)) + 40
            ya = int(ch - 50 - (ms[i] - lo) / rng * (ch - 110))
            yb = int(ch - 50 - (ms[i + 1] - lo) / rng * (ch - 110))
            cv2.line(canvas, (xa, ya), (xb, yb), (60, 60, 60), 2)
        xr = int((island_r - cs[0]) / max(cs[-1] - cs[0], 1e-6) * (cw - 80)) + 40
        cv2.line(canvas, (xr, 30), (xr, ch - 30), (0, 0, 180), 1)
        cv2.putText(canvas, "island edge r=%.1f" % island_r, (xr + 6, 46),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 180), 1, cv2.LINE_AA)
    cv2.putText(canvas, "sea residual vs plan distance (median per bin, water plane z=0)", (40, 24),
                cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(EVID, "water_residual_curve.png"), canvas)

    print(json.dumps({k: stats[k] for k in ("island_radius", "near_field_r_lt_island",
                                            "far_field_r_gt_1p5_island")}, ensure_ascii=False, indent=1))
    print("bins:", list(zip([round(c, 1) for c in centers], [round(v, 3) for v in med]))[:40])


if __name__ == "__main__":
    main()
