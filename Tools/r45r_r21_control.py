# -*- coding: utf-8 -*-
"""R2.1：原图 vs 重绘对照——各类别相对水面高度对比。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
REP = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge_repaint")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R21")


def fit_plane(pts, mask, island_pts):
    h, w = mask.shape
    isl = np.zeros((h, w), np.uint8)
    cv2.fillPoly(isl, [np.asarray(island_pts, np.int32)], 1)
    sea = mask & (isl == 0)
    sub = np.zeros((h, w), bool)
    sub[::3, ::3] = True
    P = pts[sea & sub]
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
    w_, V = np.linalg.eigh(A.T @ A)
    coef = V[:, np.argmin(w_)]
    nrm = np.linalg.norm(coef[:3])
    n = coef[:3] / nrm
    d = coef[3] / nrm
    if n[2] > 0:
        n, d = -n, -d
    return n, d, float(inl.mean())


def zstats(Z, sel):
    if sel.sum() == 0:
        return None
    return [round(float(np.percentile(Z[sel], p)), 3) for p in (2, 50, 98)]


def main():
    with open(os.path.join(V2, "island_final.json"), encoding="utf-8") as f:
        island = json.load(f)
    with open(os.path.join(EVID, "..", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    n1 = np.asarray(meta["plane_camera_coords"]["n"])
    d1 = float(meta["plane_camera_coords"]["d"])

    po = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    mo = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    pr = np.load(os.path.join(REP, "points.npz"))["points"].astype(np.float64)
    mr = np.load(os.path.join(REP, "mask.npy")).astype(bool)
    lab = np.load(os.path.join(R21, "labels.npz"))["labels"]

    n2, d2, ratio2 = fit_plane(pr, mr, island)
    Zo = po @ n1 + d1
    Zr = pr @ n2 + d2

    names = {0: "sea", 1: "beach", 2: "ground", 3: "cliff", 4: "vegetation",
             5: "buildings", 6: "trees", 7: "fields", 8: "shore_rock"}
    out = {"repaint_plane_inlier_ratio": round(ratio2, 3), "classes": {}}
    for cid, nm in names.items():
        sel = lab == cid
        out["classes"][nm] = {
            "orig_z": zstats(Zo, sel & mo),
            "repaint_z": zstats(Zr, sel & mr),
            "orig_px": int((sel & mo).sum()),
            "repaint_px": int((sel & mr).sum()),
        }
    g_o = out["classes"]["ground"]["orig_z"][1]
    g_r = out["classes"]["ground"]["repaint_z"][1]
    for nm in ("buildings", "trees"):
        co = out["classes"][nm]["orig_z"]
        cr = out["classes"][nm]["repaint_z"]
        if co and cr:
            out["classes"][nm]["excess_over_ground_orig"] = round(co[2] - g_o, 3)
            out["classes"][nm]["excess_over_ground_repaint"] = round(cr[2] - g_r, 3)

    e1 = np.asarray(meta["frame_camera_coords"]["e1"])
    e2 = np.asarray(meta["frame_camera_coords"]["e2"])
    sub = np.zeros(mo.shape, bool)
    sub[::2, ::2] = True

    def quad(pts, mk, n, d):
        sel = (lab == 2) & mk & sub
        ys, xs = np.nonzero(sel)
        P = pts[ys, xs]
        X, Y, Z = P @ e1, P @ e2, P @ n + d
        A = np.c_[np.ones_like(X), X, Y, X * X, X * Y, Y * Y]
        return np.linalg.lstsq(A, Z, rcond=None)[0], (X, Y, Z)

    coef_o, _ = quad(po, mo, n1, d1)
    coef_r, _ = quad(pr, mr, n2, d2)
    land = (lab != 0) & (lab != 255)
    out["plan_span"] = {
        "orig": [round(float(np.ptp(po[land & mo] @ e1)), 3), round(float(np.ptp(po[land & mo] @ e2)), 3)],
        "repaint": [round(float(np.ptp(pr[land & mr] @ e1)), 3), round(float(np.ptp(pr[land & mr] @ e2)), 3)],
    }
    for nm in ("buildings", "trees"):
        cid = [k for k, v in names.items() if v == nm][0]
        sel = (lab == cid) & mo
        ys, xs = np.nonzero(sel)
        P = po[ys, xs]
        Xc, Yc = float(np.median(P @ e1)), float(np.median(P @ e2))
        f_o = float(np.r_[1, Xc, Yc, Xc * Xc, Xc * Yc, Yc * Yc] @ coef_o)
        Pr = pr[ys, xs]
        Xcr, Ycr = float(np.median(Pr @ e1)), float(np.median(Pr @ e2))
        f_r = float(np.r_[1, Xcr, Ycr, Xcr * Xcr, Xcr * Ycr, Ycr * Ycr] @ coef_r)
        zo = Zo[sel & mo]
        zr = Zr[sel & mr]
        out["classes"][nm]["local_excess_orig"] = [
            round(float(np.percentile(zo, 50)) - f_o, 3), round(float(np.percentile(zo, 98)) - f_o, 3)]
        out["classes"][nm]["local_excess_repaint"] = [
            round(float(np.percentile(zr, 50)) - f_r, 3), round(float(np.percentile(zr, 98)) - f_r, 3)]

    with open(os.path.join(R21, "control_stats.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)

    a = cv2.imread(os.path.join(MOG, "depth_vis.png"))
    b = cv2.imread(os.path.join(REP, "depth_vis.png"))
    hh = min(a.shape[0], b.shape[0])
    aw = int(a.shape[1] * hh / a.shape[0])
    bw = int(b.shape[1] * hh / b.shape[0])
    a = cv2.resize(a, (aw, hh))
    b = cv2.resize(b, (bw, hh))
    canvas = np.full((hh + 40, aw + bw + 10, 3), 250, np.uint8)
    canvas[40:, :aw] = a
    canvas[40:, aw + 10:aw + 10 + bw] = b
    cv2.putText(canvas, "original MoGe depth", (10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.putText(canvas, "repainted (control) depth", (aw + 20, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(EVID, "control_depth_compare.png"), canvas)

    print(json.dumps(out, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
