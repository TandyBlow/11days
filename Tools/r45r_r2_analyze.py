# -*- coding: utf-8 -*-
"""R2：MoGe 点云分析——水面平面、相机仰角交叉验证、多角度预览、剖面。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R2")
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
os.makedirs(EVID, exist_ok=True)

MEASURED_ELEV = 33.5


def main():
    z = np.load(os.path.join(OUT, "points.npz"))
    pts = z["points"].astype(np.float64)  # H,W,3 camera space (x right, y down, z forward)
    mask = np.load(os.path.join(OUT, "mask.npy")).astype(bool)
    img = cv2.cvtColor(cv2.imread(SRC), cv2.COLOR_BGR2RGB)
    h, w = mask.shape

    with open(os.path.join(V2, "island_final.json"), encoding="utf-8") as f:
        island = np.asarray(json.load(f), np.int32)
    isl_mask = np.zeros((h, w), np.uint8)
    cv2.fillPoly(isl_mask, [island], 1)
    sea = mask & (isl_mask == 0)

    sub = np.zeros((h, w), bool)
    sub[::3, ::3] = True
    sea_s = sea & sub
    P = pts[sea_s]
    rng = np.random.default_rng(0)
    scale = float(np.median(np.linalg.norm(P, axis=1)))
    tol = 0.004 * scale
    best = None
    for _ in range(400):
        i = rng.integers(0, len(P), 3)
        p0, p1, p2 = P[i]
        n = np.cross(p1 - p0, p2 - p0)
        L = np.linalg.norm(n)
        if L < 1e-9:
            continue
        n /= L
        d = -n @ p0
        cnt = int((np.abs(P @ n + d) < tol).sum())
        if best is None or cnt > best[0]:
            best = (cnt, n, d)
    cnt, n, d = best
    inl = np.abs(P @ n + d) < tol
    A = np.c_[P[inl], np.ones(inl.sum())]
    w, V = np.linalg.eigh(A.T @ A)
    coef = V[:, np.argmin(w)]
    nrm = np.linalg.norm(coef[:3])
    n = coef[:3] / nrm
    d = coef[3] / nrm
    if n[2] > 0:
        n, d = -n, -d
    elev = float(np.degrees(np.arcsin(np.clip(abs(n[2]), 0, 1))))

    Rv = np.array([1.0, 0.0, 0.0])
    e1 = Rv - (Rv @ n) * n
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(n, e1)

    Ps = pts[(mask & sub)]
    cols = img[::3, ::3][mask[::3, ::3]]
    Zr = Ps @ n + d
    X = Ps @ e1
    Y = Ps @ e2

    isl_s = (mask & sub & (isl_mask == 1))
    Pi = pts[isl_s]
    Zi = Pi @ n + d
    Xi, Yi = Pi @ e1, Pi @ e2
    z_top = float(np.percentile(Zi, 99.5))
    width = float(np.ptp(Xi))
    depth_span = float(np.ptp(Yi))
    ratio = z_top / max(width, depth_span)

    def render(px, py, cols_, name, title, thr=0.0):
        cw, ch = 1000, 780
        x0, x1 = px.min(), px.max()
        y0, y1 = py.min(), py.max()
        s = 0.86 * min((cw - 40) / max(x1 - x0, 1e-6), (ch - 60) / max(y1 - y0, 1e-6))
        canvas = np.full((ch, cw, 3), 248, np.uint8)
        order = np.argsort(-thr)
        for i in order:
            sx = int((x1 - px[i]) * s + 20)
            sy = int((y1 - py[i]) * s + 20)
            if not (0 <= sx < cw - 1 and 0 <= sy < ch - 1):
                continue
            c = cols_[i]
            canvas[sy:sy + 2, sx:sx + 2] = (int(c[2]), int(c[1]), int(c[0]))
        cv2.putText(canvas, title, (16, 30), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 0, 0), 2, cv2.LINE_AA)
        cv2.imwrite(os.path.join(EVID, name), canvas)

    for k, th in enumerate((-35, 20, 75, 130)):
        a = np.radians(th)
        cr = e1 * np.cos(a) + e2 * np.sin(a)
        cd = -e1 * np.sin(a) + e2 * np.cos(a)
        render(Ps @ cr, Zr, cols, "pc_view_%d.png" % (k + 1),
               "point cloud  az=%d  (up = water plane, MoGe-2)" % th, Ps @ cd)

    prof = {}
    cx, cy = float(np.median(Xi)), float(np.median(Yi))
    for nm, ax, c0 in (("along_e1", e1, (cx, cy)), ("along_e2", e2, (cx, cy))):
        t_isl = Pi @ ax
        t_all = Ps @ ax
        sel_all = np.abs(Ps @ (e2 if nm == "along_e1" else e1) - (cy if nm == "along_e1" else cx)) < 0.03 * max(width, depth_span)
        t_sel = t_all[sel_all]
        z_sel = Zr[sel_all]
        bins = 220
        edges = np.linspace(t_sel.min(), t_sel.max(), bins + 1)
        idx = np.clip(np.digitize(t_sel, edges) - 1, 0, bins - 1)
        med = np.full(bins, np.nan)
        for b in range(bins):
            m = idx == b
            if m.sum() >= 3:
                med[b] = np.median(z_sel[m])
        prof[nm] = {"centers": ((edges[:-1] + edges[1:]) / 2).tolist(),
                    "median_z": np.where(np.isnan(med), None, med).tolist(),
                    "bin": 3 * 0.03 * max(width, depth_span)}

    ch, cw = 380, 1000
    canvas = np.full((ch * 2 + 20, cw, 3), 250, np.uint8)
    for row, nm in enumerate(("along_e1", "along_e2")):
        cs = np.asarray(prof[nm]["centers"], np.float64)
        mz = np.asarray([np.nan if v is None else v for v in prof[nm]["median_z"]], np.float64)
        t0, t1 = cs[0], cs[-1]
        zmax = max(0.5, np.nanpercentile(Zr, 99.5))
        top = row * (ch + 10)
        for i in range(len(cs) - 1):
            if np.isnan(mz[i]) or np.isnan(mz[i + 1]):
                continue
            xa = int((cs[i] - t0) / (t1 - t0) * (cw - 40)) + 20
            xb = int((cs[i + 1] - t0) / (t1 - t0) * (cw - 40)) + 20
            ya = int(top + ch - 40 - mz[i] / zmax * (ch - 80))
            yb = int(top + ch - 40 - mz[i + 1] / zmax * (ch - 80))
            cv2.line(canvas, (xa, ya), (xb, yb), (60, 60, 60), 2)
        cv2.line(canvas, (20, top + ch - 40), (cw - 20, top + ch - 40), (130, 130, 130), 1)
        cv2.putText(canvas, "MoGe surface profile %s (median per bin, water plane z=0, model units)" % nm,
                    (20, top + 24), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(EVID, "profiles_moge.png"), canvas)

    fl = np.array([1.0, -1.0, -1.0])
    n_gl = n * fl
    e1_gl = e1 * fl
    e2_gl = e2 * fl
    Pc = (Ps.mean(axis=0))
    c_gl = np.array([float(np.median(Xi)), float(np.median(Yi)), 0.0])
    c_world = e1 * c_gl[0] + e2 * c_gl[1] - d * n
    c_world_gl = c_world * fl
    span = max(width, depth_span)
    meta = {
        "fov": json.load(open(os.path.join(OUT, "fov.json"), encoding="utf-8")),
        "plane_camera_coords": {"n": n.round(6).tolist(), "d": round(float(d), 6),
                                "inlier_ratio": round(float(inl.mean()), 4), "tol": tol},
        "implied_camera_elevation_deg": round(elev, 2),
        "measured_concept_elevation_deg": MEASURED_ELEV,
        "frame_camera_coords": {"e1": e1.round(6).tolist(), "e2": e2.round(6).tolist(), "n": n.round(6).tolist()},
        "frame_gl": {"e1": e1_gl.round(6).tolist(), "e2": e2_gl.round(6).tolist(), "n": n_gl.round(6).tolist()},
        "island": {"plan_width_e1": round(width, 4), "plan_depth_e2": round(depth_span, 4),
                   "z_top_p995": round(z_top, 4), "height_over_width": round(ratio, 4)},
        "views_gl": {
            "top": {"location": (c_world_gl + n_gl * span * 2).round(4).tolist(),
                    "target": c_world_gl.round(4).tolist(),
                    "up": (-e2_gl).round(6).tolist(), "ortho_scale": round(span * 1.15, 4)},
            "side": {"location": (c_world_gl + e1_gl * span * 2).round(4).tolist(),
                     "target": c_world_gl.round(4).tolist(),
                     "up": n_gl.round(6).tolist(), "ortho_scale": round(span * 1.15, 4)},
        },
        "profile_bins": prof,
        "note": "相机坐标：x 右, y 下, z 前；GL 坐标用于 Blender：y 上, z 后。z 为水面平面高程，单位是 MoGe 模型单位（无公制尺度）。",
    }
    with open(os.path.join(EVID, "r2_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    print("plane inliers %.2f  implied elev %.2f deg  (measured %.1f)" % (inl.mean(), elev, MEASURED_ELEV))
    print("island: width %.3f depth %.3f z_top %.3f ratio %.3f" % (width, depth_span, z_top, ratio))
    print("wrote previews, profiles, r2_meta.json")


if __name__ == "__main__":
    main()
