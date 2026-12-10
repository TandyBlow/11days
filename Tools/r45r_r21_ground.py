# -*- coding: utf-8 -*-
"""R2.1：可信地表点稳健拟合连续二次曲面，残差统计与渲染。"""
import json
import os

import cv2
import numpy as np
import utils3d

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
V3 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R0", "v3")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R21")


def design(X, Y):
    return np.c_[np.ones_like(X), X, Y, X * X, X * Y, Y * Y]


def render(px, py, vals, path, title, cmap=cv2.COLORMAP_TURBO):
    cw, ch = 1000, 780
    lo, hi = np.percentile(vals, 1), np.percentile(vals, 99)
    if hi <= lo:
        hi = lo + 1e-6
    lut = cv2.applyColorMap(np.arange(256, dtype=np.uint8).reshape(256, 1), cmap).reshape(256, 3)
    canvas = np.full((ch, cw, 3), 248, np.uint8)
    s = 0.86 * min((cw - 40) / max(np.ptp(px), 1e-6), (ch - 60) / max(np.ptp(py), 1e-6))
    x1, y1 = px.max(), py.max()
    v8 = np.clip(((vals - lo) / (hi - lo) * 255), 0, 255).astype(np.int32)
    sx = ((x1 - px) * s + 20).astype(np.int32)
    sy = ((y1 - py) * s + 20).astype(np.int32)
    ok = (sx >= 0) & (sx < cw - 1) & (sy >= 0) & (sy < ch - 1)
    for i in np.nonzero(ok)[0]:
        canvas[sy[i]:sy[i] + 2, sx[i]:sx[i] + 2] = lut[v8[i]]
    cv2.putText(canvas, title, (16, 30), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 0, 0), 2, cv2.LINE_AA)
    cv2.imwrite(path, canvas)


def main():
    pts = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    depth = np.load(os.path.join(MOG, "depth.npy"))
    lab = np.load(os.path.join(R21, "labels.npz"))["labels"]
    with open(os.path.join(EVID, "..", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    n = np.asarray(meta["plane_camera_coords"]["n"])
    d = float(meta["plane_camera_coords"]["d"])
    e1 = np.asarray(meta["frame_camera_coords"]["e1"])
    e2 = np.asarray(meta["frame_camera_coords"]["e2"])

    edge = utils3d.np.depth_map_edge(depth, rtol=0.04)
    trust = (lab == 2) & mask & ~edge
    sub = np.zeros_like(mask)
    sub[::2, ::2] = True
    ys, xs = np.nonzero(trust & sub)
    P = pts[ys, xs]
    X, Y = P @ e1, P @ e2
    Z = P @ n + d
    A = design(X, Y)

    keep = np.ones(len(Z), bool)
    coef = None
    r = None
    for _ in range(8):
        coef, *_ = np.linalg.lstsq(A[keep], Z[keep], rcond=None)
        r = Z - A @ coef
        med = np.median(r[keep])
        mad = np.median(np.abs(r[keep] - med))
        thr = max(3.0 * 1.4826 * mad, 0.01)
        new_keep = np.abs(r - med) < thr
        if new_keep.sum() < 1000:
            break
        if np.array_equal(new_keep, keep):
            break
        keep = new_keep
    rk = r[keep] - np.median(r[keep])
    stats = {
        "points_trusted": int(len(Z)),
        "points_inliers": int(keep.sum()),
        "inlier_ratio": round(float(keep.mean()), 3),
        "coef": [round(float(c), 6) for c in coef],
        "residual": {
            "median_abs": round(float(np.median(np.abs(rk))), 4),
            "p90_abs": round(float(np.percentile(np.abs(rk), 90)), 4),
            "p99_abs": round(float(np.percentile(np.abs(rk), 99)), 4),
            "rms_inlier": round(float(np.sqrt(np.mean(rk ** 2))), 4),
        },
        "z_range_trusted": [round(float(np.percentile(Z, 1)), 3), round(float(np.percentile(Z, 99)), 3)],
    }

    render(X[keep], Y[keep], Z[keep], os.path.join(EVID, "ground_height_top.png"),
           "trusted ground points, height above water plane (model units)")
    render(X[keep], Y[keep], np.clip(rk, -1, 1) * (np.abs(rk) < np.percentile(np.abs(rk), 99)),
           os.path.join(EVID, "ground_residual_top.png"),
           "quadratic fit residual (clamped, model units)", cmap=cv2.COLORMAP_COOL)

    with open(os.path.join(V3, "regions_v3.json"), encoding="utf-8") as f:
        v3 = json.load(f)
    hgt, wid = mask.shape
    slope_stats = {}
    gx = coef[1] + 2 * coef[3] * X + coef[4] * Y
    gy = coef[2] + coef[4] * X + 2 * coef[5] * Y
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    for b in v3["buildable"]:
        m = np.zeros((hgt, wid), np.uint8)
        cv2.fillPoly(m, [np.asarray(b["points"], np.int32)], 1)
        sel = m[ys, xs] > 0
        if sel.sum() == 0:
            continue
        slope_stats[b["id"]] = {
            "points": int(sel.sum()),
            "z_median": round(float(np.median(Z[sel])), 3),
            "z_min_max": [round(float(np.percentile(Z[sel], 1)), 3), round(float(np.percentile(Z[sel], 99)), 3)],
            "slope_deg_p50": round(float(np.percentile(slope[sel], 50)), 1),
            "slope_deg_p90": round(float(np.percentile(slope[sel], 90)), 1),
        }
    stats["buildable"] = slope_stats

    flip = np.array([1.0, -1.0, -1.0])
    gx0, gx1 = float(np.percentile(X, 0.5)), float(np.percentile(X, 99.5))
    gy0, gy1 = float(np.percentile(Y, 0.5)), float(np.percentile(Y, 99.5))
    gxs = np.linspace(gx0, gx1, 140)
    gys = np.linspace(gy0, gy1, 140)
    GXg, GYg = np.meshgrid(gxs, gys)
    GZ = design(GXg.ravel(), GYg.ravel()) @ coef
    grid_pts = (e1[None, :] * GXg.ravel()[:, None] + e2[None, :] * GYg.ravel()[:, None]
                + n[None, :] * GZ[:, None] - d * n[None, :])
    rec = np.empty(len(grid_pts), dtype=[("x", "<f4"), ("y", "<f4"), ("z", "<f4")])
    gp = grid_pts * flip
    rec["x"], rec["y"], rec["z"] = gp[:, 0], gp[:, 1], gp[:, 2]
    header = ("ply\nformat binary_little_endian 1.0\nelement vertex %d\n"
              "property float x\nproperty float y\nproperty float z\nend_header\n" % len(grid_pts))
    with open(os.path.join(R21, "ground_surface_grid.ply"), "wb") as f:
        f.write(header.encode())
        rec.tofile(f)

    with open(os.path.join(R21, "ground_fit.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=1)
    print(json.dumps(stats, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
