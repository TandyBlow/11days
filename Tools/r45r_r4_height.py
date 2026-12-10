# -*- coding: utf-8 -*-
"""R4：白模小样数据准备——平面网格高度（AI 表面 / 地表类 / 拟合面）与岩体质心。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
V3 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R0", "v3")
OUT = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox")
os.makedirs(OUT, exist_ok=True)
STEP = 0.5
GROUND_IDS = {1, 2}  # beach, ground


def fill_nearest(a, valid, iters=80):
    b = a.copy()
    v = valid.copy()
    for _ in range(iters):
        if v.all():
            break
        nv = v.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nb = np.roll(b, (dy, dx), axis=(0, 1))
            nvv = np.roll(v, (dy, dx), axis=(0, 1))
            take = ~nv & nvv
            b[take] = nb[take]
            nv |= take
        v = nv
    return b, v


def main():
    pts = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    lab = np.load(os.path.join(R21, "labels.npz"))["labels"]
    with open(os.path.join(ROOT, "ArtSource", "R45Evidence", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    flip = np.array([1.0, -1.0, -1.0])
    e1 = np.asarray(meta["frame_gl"]["e1"])
    e2 = np.asarray(meta["frame_gl"]["e2"])
    n = np.asarray(meta["frame_gl"]["n"])
    d = float(meta["plane_camera_coords"]["d"])
    P = pts[mask] * flip
    X = P @ e1
    Y = P @ e2
    Z = P @ n + d
    L = lab[mask]

    x0 = float(np.floor(X.min()))
    y0 = float(np.floor(Y.min()))
    nx = int(np.ceil((X.max() - x0) / STEP)) + 1
    ny = int(np.ceil((Y.max() - y0) / STEP)) + 1
    ix = np.clip(((X - x0) / STEP).astype(int), 0, nx - 1)
    iy = np.clip(((Y - y0) / STEP).astype(int), 0, ny - 1)

    def cell_mean(sel):
        s = np.zeros((ny, nx))
        c = np.zeros((ny, nx))
        np.add.at(s, (iy[sel], ix[sel]), Z[sel])
        np.add.at(c, (iy[sel], ix[sel]), 1)
        m = np.where(c > 0, s / np.maximum(c, 1), 0)
        return m, c > 0

    land = L != 0
    ta, va = cell_mean(land)
    gs = np.isin(L, list(GROUND_IDS))
    tg, vg = cell_mean(gs)

    obj = np.isin(L, [5, 6, 7])  # buildings, trees, fields：扩散插值填平
    _, vo = cell_mean(obj)
    obj_cells = vo & ~vg
    val = np.where(vg, tg, 0.0)
    filled = vg.copy()
    for _ in range(500):
        todo = obj_cells & ~filled
        if not todo.any():
            break
        nb_sum = np.zeros((ny, nx))
        nb_cnt = np.zeros((ny, nx))
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            v = np.roll(val, (dy, dx), axis=(0, 1))
            f = np.roll(filled, (dy, dx), axis=(0, 1))
            nb_sum += np.where(f, v, 0.0)
            nb_cnt += f
        upd = todo & (nb_cnt > 0)
        if not upd.any():
            break
        val[upd] = nb_sum[upd] / nb_cnt[upd]
        filled |= upd
    vg2 = vg | (obj_cells & filled)
    tg = np.where(vg2, val, 0.0)

    with open(os.path.join(R21, "ground_fit.json"), encoding="utf-8") as f:
        coef = np.asarray(json.load(f)["coef"])
    cx = x0 + (np.arange(nx) + 0.5) * STEP
    cy = y0 + (np.arange(ny) + 0.5) * STEP
    GX, GY = np.meshgrid(cx, cy)
    tf = coef[0] + coef[1] * GX + coef[2] * GY + coef[3] * GX * GX + coef[4] * GX * GY + coef[5] * GY * GY

    ta, ok_a = fill_nearest(ta, va)
    tg, ok_g = fill_nearest(tg, vg2)

    np.savez_compressed(os.path.join(OUT, "r4_grid.npz"),
                        x0=x0, y0=y0, step=STEP, ta=ta, tg=tg, tf=tf, va=va, vg=vg)

    with open(os.path.join(V3, "regions_v3.json"), encoding="utf-8") as f:
        v3 = json.load(f)
    h, w = mask.shape
    faces = []
    for r in v3["rock_faces"]:
        pm = np.zeros((h, w), np.uint8)
        cv2.fillPoly(pm, [np.asarray(r["points"], np.int32)], 1)
        sel = (pm > 0) & mask
        if sel.sum() < 30:
            continue
        Pl = pts[sel] * flip
        Xf, Yf = Pl @ e1, Pl @ e2
        Zf = Pl @ n + d
        from scipy.spatial import ConvexHull
        hull = ConvexHull(np.c_[Xf, Yf])
        hp = np.c_[Xf, Yf][hull.vertices]
        faces.append({
            "id": r["id"],
            "hull": [[round(float(a), 3), round(float(b), 3)] for a, b in hp],
            "z_bottom": round(float(np.percentile(Zf, 2)), 3),
            "z_top": round(float(np.percentile(Zf, 98)), 3),
            "area": round(float(hull.volume), 2),
        })
    with open(os.path.join(OUT, "r4_faces.json"), "w", encoding="utf-8") as f:
        json.dump(faces, f, ensure_ascii=False, indent=1)
    print("grid %dx%d step %.1f  cellsA %d  cellsG %d  faces %d" %
          (nx, ny, STEP, int(va.sum()), int(vg.sum()), len(faces)))
    for fc in faces:
        print("%-13s area %7.2f  z %6.2f..%6.2f  hull pts %d" %
              (fc["id"], fc["area"], fc["z_bottom"], fc["z_top"], len(fc["hull"])))


if __name__ == "__main__":
    main()
