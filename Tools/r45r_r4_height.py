# -*- coding: utf-8 -*-
"""R4：白模网格数据——稳健高度统计（剔除断边与物体影响）与岩面数据。"""
import json
import os

import cv2
import numpy as np
import utils3d
from scipy.ndimage import binary_dilation, binary_fill_holes, median_filter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
V3 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R0", "v3")
OUT = os.path.join(ROOT, "ArtSource", "R45R", "04_whitebox")
os.makedirs(OUT, exist_ok=True)
STEP = 0.5
GROUND_IDS = {1, 2}
OBJ_IDS = {4, 5, 6, 7}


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


def cell_pct(c, v, ncells, pct):
    order = np.lexsort((v, c))
    c_s, v_s = c[order], v[order]
    counts = np.bincount(c_s, minlength=ncells)
    starts = np.concatenate([[0], np.cumsum(counts)])
    out_v = np.zeros(ncells)
    for i in range(ncells):
        n = counts[i]
        if n > 0:
            idx = starts[i] + int(pct / 100.0 * (n - 1))
            out_v[i] = v_s[idx]
    return out_v, counts


def main():
    pts = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    depth = np.load(os.path.join(MOG, "depth.npy"))
    lab = np.load(os.path.join(R21, "labels.npz"))["labels"]
    with open(os.path.join(ROOT, "ArtSource", "R45Evidence", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    flip = np.array([1.0, -1.0, -1.0])
    e1 = np.asarray(meta["frame_gl"]["e1"])
    e2 = np.asarray(meta["frame_gl"]["e2"])
    n = np.asarray(meta["frame_gl"]["n"])
    d = float(meta["plane_camera_coords"]["d"])

    edge = utils3d.np.depth_map_edge(depth, rtol=0.04)
    obj2d = (np.isin(lab, list(OBJ_IDS)) * 255).astype(np.uint8)
    obj2d = cv2.dilate(obj2d, np.ones((31, 31), np.uint8))

    P = pts[mask] * flip
    X = P @ e1
    Y = P @ e2
    Z = P @ n + d
    L = lab[mask]
    E = edge[mask]
    Obj = (obj2d > 0)[mask]

    x0 = float(np.floor(X.min()))
    y0 = float(np.floor(Y.min()))
    nx = int(np.ceil((X.max() - x0) / STEP)) + 1
    ny = int(np.ceil((Y.max() - y0) / STEP)) + 1
    ix = np.clip(((X - x0) / STEP).astype(int), 0, nx - 1)
    iy = np.clip(((Y - y0) / STEP).astype(int), 0, ny - 1)
    ncells = ny * nx

    def cell_set(sel, pct=40):
        sel = sel & ~E
        c = (iy[sel] * nx + ix[sel]).astype(np.int64)
        v = Z[sel]
        vals, counts = cell_pct(c, v, ncells, pct)
        m = vals.reshape(ny, nx)
        valid = (counts.reshape(ny, nx) >= 2)
        return m, valid

    ta, va = cell_set(L != 0, 45)
    va = binary_fill_holes(va)  # 补洞：内部空网格由邻近填充
    tg, vg = cell_set(np.isin(L, list(GROUND_IDS)) & ~Obj, 40)
    # 崖区保护：崖标注点周围 3 单位不做替换
    cliff_cell = np.zeros((ny, nx), bool)
    np.add.at(cliff_cell, (iy[L == 3], ix[L == 3]), 1)
    yy, xx = np.ogrid[-6:7, -6:7]
    cliff_zone = binary_dilation(cliff_cell > 0, np.hypot(xx, yy) <= 6.0)

    # 5x5 中值离群剔除：抑制树/建筑边缘深度拉伸造成的孤立高格
    from scipy.ndimage import median_filter
    for _ in range(3):
        tmp, ok = fill_nearest(np.where(vg, tg, 0.0), vg)
        med = median_filter(tmp, size=5, mode="nearest")
        bad = vg & (np.abs(tg - med) > 1.0)
        if not bad.any():
            break
        vg = vg & ~bad
    for _ in range(2):
        tmp, ok = fill_nearest(np.where(vg, tg, 0.0), vg)
        med = median_filter(tmp, size=3, mode="nearest")
        tg = np.where(vg, med, tg)

    obj_cells = np.zeros((ny, nx), bool)
    co = np.zeros((ny, nx), np.int64)
    np.add.at(co, (iy[Obj], ix[Obj]), 1)
    obj_cells = co > 0

    val = np.where(vg, tg, 0.0)
    filled = vg.copy()
    for _ in range(600):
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
    tg = np.minimum(tg, ta + 1.0)  # 填充高度不得超过全标签表面
    # 25x25 中值残差：清除建筑/植被残留凸起与填充坑（崖区外）
    nfix = 0
    for _ in range(6):
        med = median_filter(tg, size=25, mode="nearest")
        res = tg - med
        up = np.where(cliff_zone, 1.2, 3.0)
        dn = np.where(cliff_zone, 1.2, 2.0)
        fix = ((res > 0.45) & (res < up)) | ((res < -0.45) & (res > -dn))
        if not fix.any():
            break
        nfix += int(fix.sum())
        tg = np.where(fix, med, tg)

    # 小面积凸起/凹坑整块替换，保留崖体大结构
    from scipy.ndimage import label as ndlabel
    for _ in range(2):
        med = median_filter(tg, size=25, mode="nearest")
        res = tg - med
        for mm in (res > 0.45, res < -0.45):
            lb, ncomp = ndlabel(mm, structure=np.ones((3, 3)))
            if ncomp == 0:
                continue
            sizes = np.bincount(lb.ravel())
            small = np.isin(lb, np.nonzero(sizes <= 400)[0][1:])
            sel = small & ~cliff_zone
            if sel.any():
                nfix += int(sel.sum())
                tg[sel] = med[sel]

    np.savez_compressed(os.path.join(OUT, "r4_grid.npz"),
                        x0=x0, y0=y0, step=STEP, ta=ta, tg=tg, tf=tf, va=va, vg=vg2)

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
    print("grid %dx%d step %.1f  cellsA %d  cellsG %d  objcells %d  nfix %d  faces %d" %
          (nx, ny, STEP, int(va.sum()), int(vg2.sum()), int(obj_cells.sum()), nfix, len(faces)))


if __name__ == "__main__":
    main()
