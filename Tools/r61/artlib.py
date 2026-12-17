# -*- coding: utf-8 -*-
"""R61 图像工具：透明清理/去白边色溢、底面拟合、垂直位移场、打包与量测。"""
import math
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
from scipy import sparse
from scipy.sparse.linalg import spsolve

from config import ANCHOR, CANVAS, GRID_ANGLE, HALF_CELL_PX, HALF_SLOPE


def clean_alpha(im):
    """保留主连通体（>=12px），柔化 1px 边，按最近实心色去白边/色溢。"""
    a = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb, al = a[..., :3], a[..., 3]
    m40 = al >= 40.0
    lab, n = ndi.label(m40)
    sizes = np.bincount(lab.ravel())
    sizes[0] = 0
    keep = sizes >= 12
    main = keep[lab]
    cnt = ndi.convolve(main.astype(np.int32), np.ones((3, 3), np.int32), mode="constant")
    isolated = main & (cnt <= 1)
    if isolated.any():
        main &= ~isolated
    near = ndi.binary_dilation(main, iterations=1)
    kept = near & (al > 0)
    al_out = np.where(kept, np.clip(al / 250.0, 0.0, 1.0), 0.0)
    core = (al >= 240.0) & main
    core_er = ndi.binary_erosion(core, iterations=1)
    if core_er.sum() > 200:
        core = core_er
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    near_rgb = rgb[ind[0], ind[1]]
    dist = np.sqrt(((rgb - near_rgb) ** 2).sum(2))
    whiteish = (rgb.min(2) > 200) & ((rgb.max(2) - rgb.min(2)) < 40)
    edge = kept & ~core
    fix = edge & ((al < 150.0) | whiteish | (dist > 70.0))
    out_rgb = np.where(fix[..., None], near_rgb, rgb)
    out = np.dstack([np.clip(out_rgb, 0, 255), al_out * 255.0])
    stats = {
        "kept_px": int(kept.sum()),
        "dropped_ghost_px": int(((al > 0) & ~kept).sum()),
        "fringe_fix_px": int(fix.sum()),
        "holes_kept": int((~kept & (al <= 0)).sum()),
    }
    return out.round().astype(np.uint8), stats


def bottom_boundary(alpha, thr=128):
    H, W = alpha.shape
    solid = alpha >= thr
    bot = np.full(W, -1.0)
    for x in range(W):
        ys = np.where(solid[:, x])[0]
        if len(ys):
            bot[x] = ys.max()
    return bot


def smooth_boundary(bot, k=2):
    out = bot.copy()
    for i in range(len(bot)):
        seg = bot[max(0, i - k):min(len(bot), i + k + 1)]
        seg = seg[seg >= 0]
        out[i] = np.median(seg) if len(seg) else -1
    return out


def fit_line_ransac(xs, ys, windows, tol=2.5, iters=600, seed=1):
    m = (ys >= 0)
    for lo, hi in windows:
        m &= (xs >= lo) & (xs <= hi)
    X = xs[m].astype(float)
    Y = ys[m].astype(float)
    if len(X) < 18:
        return None
    rng = np.random.RandomState(seed)
    best = None
    bestn = 0
    for _ in range(iters):
        i, j = rng.choice(len(X), 2, replace=False)
        if abs(X[i] - X[j]) < 30:
            continue
        k = (Y[i] - Y[j]) / (X[i] - X[j])
        b = Y[i] - k * X[i]
        n = int((np.abs(Y - (k * X + b)) <= tol).sum())
        if n > bestn:
            bestn = n
            best = (k, b)
    if best is None:
        return None
    k, b = best
    for _ in range(8):
        r = np.abs(Y - (k * X + b))
        keep = r <= max(tol, np.percentile(r, 65) * 0.8)
        if keep.sum() < 15:
            break
        k, b = np.polyfit(X[keep], Y[keep], 1)
    r = np.abs(Y - (k * X + b))
    n = int((r <= tol * 1.8).sum())
    return float(k), float(b), n, len(X)


def fit_ground_edges(alpha, band_frac=0.32, tol=2.8, force_single=None):
    """扫描候选前角，在底部轮廓左右拟合 ±0.5 斜边；返回最佳前角与两侧直线。"""
    H, W = alpha.shape
    bot = smooth_boundary(bottom_boundary(alpha, 128), 2)
    xs = np.arange(W)
    valid = bot >= 0
    if valid.sum() < 40:
        return None
    ymax = float(bot[valid].max())
    x0 = float(xs[valid].min())
    x1 = float(xs[valid].max())
    span = x1 - x0
    if span < 120:
        return None
    half = min(380.0, max(110.0, span * band_frac))
    gap = max(20.0, span * 0.045)
    best = None
    n_cand = 33
    for i in range(n_cand):
        tipx = x0 + span * (0.18 + 0.64 * i / (n_cand - 1))
        wl = [(max(x0, tipx - half), tipx - gap)]
        wr = [(tipx + gap, min(x1, tipx + half))]
        fl = fit_line_ransac(xs, bot, wl, tol=tol, seed=7 + i, iters=350)
        fr = fit_line_ransac(xs, bot, wr, tol=tol, seed=109 + i, iters=350)
        if fl is None or fr is None:
            continue
        kl, bl, nl, tl = fl
        kr, br, nr, tr = fr
        if not (0.15 <= kl <= 0.95 and -0.95 <= kr <= -0.15):
            continue
        vl = 0.25 <= kl <= 0.95 and nl >= 34 and nl / max(1, tl) >= 0.45
        vr = -0.95 <= kr <= -0.25 and nr >= 34 and nr / max(1, tr) >= 0.45
        if force_single == "R":
            vl = False
            vr = -0.95 <= kr <= -0.25 and nr >= 40 and nr / max(1, tr) >= 0.35
        elif force_single == "L":
            vr = False
            vl = 0.25 <= kl <= 0.95 and nl >= 40 and nl / max(1, tl) >= 0.35
        if not (vl or vr):
            continue
        ax = (br - bl) / (kl - kr)
        ay = kl * ax + bl
        if abs(ax - tipx) > span * 0.08:
            continue
        if ay > ymax + 24.0 or ay < ymax - 0.30 * span:
            continue
        single = None if (vl and vr) else ("R" if vr else "L")
        score = (nl + nr) - 1.5 * (ymax - ay) - 3.0 * abs(ax - tipx) + (40 if single is None else 0)
        if best is None or score > best[0]:
            best = (score, dict(ax=float(ax), ay=float(ay), kl=float(kl), bl=float(bl), kr=float(kr), br=float(br),
                                angL=math.degrees(math.atan(kl)), angR=math.degrees(math.atan(-kr)),
                                inl=[nl, tl, nr, tr], tipx=float(ax), span=span, score=float(score),
                                single=single))
    return None if best is None else best[1]


def solve_field(W, H, constraints, k=3):
    hc, wc = max(1, H // k), max(1, W // k)
    mc = np.zeros((hc, wc), bool)
    vc = np.zeros((hc, wc), float)
    for c in constraints:
        m = c["mask"]
        v = c["val"]
        if isinstance(v, (int, float)):
            v = np.full((H, W), float(v))
        mh = m[:hc * k, :wc * k].reshape(hc, k, wc, k).mean(axis=(1, 3))
        vh = v[:hc * k, :wc * k].reshape(hc, k, wc, k).mean(axis=(1, 3))
        take = mh > 0.5
        mc &= ~take
        mc |= take
        vc = np.where(take, vh, vc)
    n = hc * wc
    idx = np.arange(n).reshape(hc, wc)
    rows, cols, vals = [], [], []
    rhs = np.zeros(n, float)
    free = ~mc
    cidx = idx[mc]
    rows.append(cidx); cols.append(cidx); vals.append(np.ones(cidx.size))
    rhs[cidx] = vc[mc]
    fr = np.argwhere(free)
    fi = idx[free]
    rows.append(fi); cols.append(fi); vals.append(np.full(fi.size, 4.0))
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        nr = np.clip(fr[:, 0] + dy, 0, hc - 1)
        nc = np.clip(fr[:, 1] + dx, 0, wc - 1)
        nb = idx[nr, nc]
        is_c = mc[nr, nc]
        keep = ~is_c
        rows.append(fi[keep]); cols.append(nb[keep]); vals.append(np.full(int(keep.sum()), -1.0))
        np.add.at(rhs, fi[is_c], vc[nr[is_c], nc[is_c]])
    A = sparse.csr_matrix((np.concatenate(vals), (np.concatenate(rows), np.concatenate(cols))), shape=(n, n))
    sol = spsolve(A, rhs).reshape(hc, wc)
    D = ndi.zoom(sol, (H / hc, W / wc), order=1, mode="nearest")
    D = D[:H, :W]
    for c in constraints:
        m = c["mask"]
        v = c["val"]
        if isinstance(v, (int, float)):
            v = np.full((H, W), float(v))
        D[m] = v[m]
    return D


def warp_vertical(rgba, D):
    H, W = rgba.shape[:2]
    arr = rgba.astype(np.float32) / 255.0
    pm = arr.copy()
    pm[..., :3] *= arr[..., 3:4]
    out = np.zeros_like(pm)
    yg = np.arange(H, dtype=np.float64)
    for x in range(W):
        yo = yg + D[:, x]
        if np.any(np.diff(yo) <= 1e-3):
            yo = np.maximum.accumulate(yo + 1e-6 * yg)
        sy = np.interp(yg, yo, yg)
        valid = (yg >= yo[0]) & (yg <= yo[-1])
        for c in range(4):
            col = np.interp(sy, yg, pm[:, x, c])
            out[:, x, c] = np.where(valid, col, 0.0)
    al = np.clip(out[..., 3:4], 0, 1)
    rgb = np.where(al > 1e-4, out[..., :3] / np.maximum(al, 1e-4), 0.0)
    return (np.dstack([np.clip(rgb, 0, 1), al]).astype(np.float32) * 255.0).round().astype(np.uint8)


def warp_fields(rgba, g, band=26.0, gap=10.0):
    """按拟合底边构造垂直位移场：底边钉到 ±0.5 斜率，上部按中位位移刚性平移。"""
    H, W = rgba.shape[:2]
    alpha = rgba[..., 3]
    ax, ay, kl, kr = g["ax"], g["ay"], g["kl"], g["kr"]
    xs = np.arange(W, dtype=np.float64)
    yy = np.arange(H, dtype=np.float64)[:, None]
    y_old = np.where(xs <= ax, ay + kl * (xs - ax), ay + kr * (xs - ax))
    y_tgt = ay - HALF_SLOPE * np.abs(xs - ax)
    b_act = smooth_boundary(bottom_boundary(alpha, 128), 2)
    y_prof = np.where(xs <= ax, kl * xs + g["bl"], kr * xs + g["br"])
    rigid = (alpha >= 40) & (yy <= (y_prof[None, :] - gap))

    inl_l = (b_act >= 0) & (xs <= ax) & (np.abs(b_act - (kl * xs + g["bl"])) <= 12.0)
    inl_r = (b_act >= 0) & (xs >= ax) & (np.abs(b_act - (kr * xs + g["br"])) <= 12.0)
    lx = int(xs[inl_l].min()) if inl_l.any() else int(round(ax))
    rx = int(xs[inl_r].max()) if inl_r.any() else int(round(ax))
    cols = (xs >= lx) & (xs <= rx) & (b_act >= 0)
    house_dy = float(np.median((y_tgt - b_act)[cols])) if cols.any() else 0.0
    b_use = np.where(b_act >= 0, np.clip(b_act, 0, H - 1), y_old)
    d_base = np.clip(y_tgt - b_use, -180.0, 180.0)
    base_mask = ((xs >= lx - 4) & (xs <= rx + 4) &
                 (yy >= (b_use[None, :] - band)) & (yy <= (b_use[None, :] + 8.0)) & (b_act[None, :] >= 0))
    cons = [{"mask": rigid, "val": house_dy},
            {"mask": base_mask, "val": np.broadcast_to(d_base[None, :], (H, W))}]
    D = solve_field(W, H, cons)
    info = {"house_dy": round(house_dy, 2), "d_min": round(float(D.min()), 2), "d_max": round(float(D.max()), 2),
            "lx": int(lx), "rx": int(rx),
            "d_edge_l": round(float(y_tgt[int(lx)] - (kl * lx + g["bl"])), 2),
            "d_edge_r": round(float(y_tgt[int(rx)] - (kr * rx + g["br"])), 2)}
    return D, info


def resize_rgba_premultiplied(im, size):
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    pm = Image.fromarray((rgb * al * 255.0 + 0.5).astype(np.uint8), "RGB").resize(size, Image.Resampling.LANCZOS)
    am = Image.fromarray((al[..., 0] * 255.0 + 0.5).astype(np.uint8), "L").resize(size, Image.Resampling.LANCZOS)
    pmf, alf = np.asarray(pm).astype(np.float32), np.asarray(am).astype(np.float32) / 255.0
    rgb_out = np.where(alf[..., None] > 1e-4, pmf / np.maximum(alf[..., None], 1e-4), 0.0)
    return Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), alf * 255.0]).round().astype(np.uint8), "RGBA")


def pack_to_canvas(im, anchor, scale, out_path=None, canvas_size=CANVAS, anchor_dst=ANCHOR):
    nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
    rs = resize_rgba_premultiplied(im, (nw, nh))
    ox = int(round(anchor_dst[0] - anchor[0] * scale))
    oy = int(round(anchor_dst[1] - anchor[1] * scale))
    canvas = Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    canvas.alpha_composite(rs, (ox, oy))
    if out_path:
        out_path.parent.mkdir(parents=True, exist_ok=True)
        canvas.save(out_path)
    return canvas, dict(scale=round(float(scale), 5), size=[nw, nh], paste=[ox, oy],
                        bbox=[int(v) for v in (canvas.getbbox() or [])])


def measure_packed(alpha, anchor=ANCHOR, cells=(1, 1), fit=True, organic=False, single=None):
    """打包后量测：直边款拟合两轴角度/前角/锚点误差；有机款量接触中心与半径。"""
    bot = smooth_boundary(bottom_boundary(alpha, 128), 2)
    H, W = alpha.shape
    xs = np.arange(W)
    valid = bot >= 0
    if not valid.any():
        return None
    ymax = float(bot[valid].max())
    tip = xs[valid & (bot >= ymax - 2.5)]
    fx = float(np.median(tip))
    # 接触带：底部 12px 内所有实心像素
    ys, xc = np.where(alpha >= 128)
    sel = ys >= ymax - 11
    cxs = xc[sel].astype(float)
    cys = ys[sel].astype(float)
    contact = {"cx": float(cxs.mean()), "cy": float(cys.mean()),
               "x0": float(cxs.min()), "x1": float(cxs.max()), "y1": float(cys.max()),
               "radius_px": float(max(cxs.max() - cxs.min(), cys.max() - cys.min()) * 0.5),
               "radius_cells": float(max(cxs.max() - cxs.min(), cys.max() - cys.min()) * 0.5 / HALF_CELL_PX)}
    anchor_err = [(contact["cx"] - anchor[0]) / HALF_CELL_PX, (contact["y1"] - anchor[1]) / HALF_CELL_PX]
    res = {"contact": {k: round(v, 2) for k, v in contact.items()},
           "contact_anchor_err_cells": [round(anchor_err[0], 4), round(anchor_err[1], 4)],
           "contact_anchor_err_norm": round(float(math.hypot(*anchor_err)), 4),
           "organic": bool(organic)}
    if fit and single in ("L", "R"):
        w, h = cells
        ls = max(40.0, h * HALF_CELL_PX * 0.94)
        rs = max(40.0, w * HALF_CELL_PX * 0.94)
        fl = fit_line_ransac(xs, bot, [(max(0, fx - ls), fx - 12)], tol=2.5, seed=7, iters=800) if single == "L" else None
        fr = fit_line_ransac(xs, bot, [(fx + 12, min(W - 1, fx + rs))], tol=2.5, seed=9, iters=800) if single == "R" else None
        g = fl if single == "L" else fr
        if g is not None:
            k = g[0]
            ang = math.degrees(math.atan(k)) if single == "L" else math.degrees(math.atan(-k))
            res.update({
                "errL": round(ang - GRID_ANGLE, 4) if single == "L" else None,
                "errR": round(ang - GRID_ANGLE, 4) if single == "R" else None,
                "anchor_err_cells": [round(anchor_err[0], 4), round(anchor_err[1], 4)],
                "anchor_err_norm": round(float(math.hypot(*anchor_err)), 4),
                "fit_inl": [g[2], g[3]], "single": single,
            })
        return res
    if fit:
        w, h = cells
        ls = max(40.0, h * HALF_CELL_PX * 0.94)
        rs = max(40.0, w * HALF_CELL_PX * 0.94)
        wl = [(max(0, fx - ls), fx - 12)]
        wr = [(fx + 12, min(W - 1, fx + rs))]
        fl = fit_line_ransac(xs, bot, wl, tol=2.5, seed=7, iters=800)
        fr = fit_line_ransac(xs, bot, wr, tol=2.5, seed=9, iters=800)
        if fl is not None and fr is not None:
            kl, bl, nl, tl = fl
            kr, br, nr, tr = fr
            ax = (br - bl) / (kl - kr)
            ay = kl * ax + bl
            angL = math.degrees(math.atan(kl))
            angR = math.degrees(math.atan(-kr))
            dx = ax - anchor[0]
            dy = ay - anchor[1]
            dgx = 0.5 * (dx / HALF_CELL_PX - dy / (HALF_CELL_PX * 0.5))
            dgy = 0.5 * (-dx / HALF_CELL_PX - dy / (HALF_CELL_PX * 0.5))
            ok = (abs(ax - anchor[0]) <= 0.4 * HALF_CELL_PX and nl >= 14 and nr >= 14 and
                  0.15 <= kl <= 1.1 and -1.1 <= kr <= -0.15)
            if ok:
                res.update({
                    "angL": round(angL, 4), "angR": round(angR, 4),
                    "errL": None if single == "R" else round(angL - GRID_ANGLE, 4),
                    "errR": None if single == "L" else round(angR - GRID_ANGLE, 4),
                    "front": [round(ax, 2), round(ay, 2)],
                    "anchor_err_cells": [round(dgx, 4), round(dgy, 4)],
                    "anchor_err_norm": round(float(math.hypot(dgx, dgy)), 4),
                    "fit_inl": [nl, tl, nr, tr], "single": single,
                })
    return res


def mirror_rgba(arr):
    return arr[:, ::-1].copy()


def make_icon(spr, dst, size=256):
    bb = spr.getbbox()
    crop = spr.crop(bb)
    s = (size - 12) / float(max(crop.width, crop.height))
    nw, nh = max(1, round(crop.width * s)), max(1, round(crop.height * s))
    rs = resize_rgba_premultiplied(crop, (nw, nh))
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.alpha_composite(rs, ((size - nw) // 2, (size - nh) // 2))
    out.save(dst)
