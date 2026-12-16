# -*- coding: utf-8 -*-
"""R60 图像工具：透明清理、底面/墙脚/门槛测量、垂直位移场求解、精灵打包。"""
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy import sparse
from scipy.sparse.linalg import spsolve

from config import (ANCHOR, CANVAS, GRID_ANGLE, HALF_CELL_PX, HALF_SLOPE, PAD)


def clean_alpha(im):
    """保留 alpha>=40 主连通体，剔除孤立残留，1px 柔边，低 alpha/偏白边缘去色污染。"""
    a = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb, al = a[..., :3], a[..., 3]
    m40 = al >= 40.0
    lab, n = ndi.label(m40)
    sizes = np.bincount(lab.ravel())
    sizes[0] = 0
    keep = sizes >= 64
    main = keep[lab]
    cnt = ndi.convolve(main.astype(np.int32), np.ones((3, 3), np.int32), mode="constant")
    isolated = main & (cnt <= 2)
    if isolated.any():
        main &= ~isolated
    near = ndi.binary_dilation(main, iterations=1)
    kept = near & (al > 0)
    al_out = np.where(kept, np.clip(al / 250.0, 0.0, 1.0), 0.0)
    core = (al >= 245.0) & main
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    near_rgb = rgb[ind[0], ind[1]]
    lum_diff = rgb.mean(2) - near_rgb.mean(2)
    whiteish = (rgb.min(2) > 205) & ((rgb.max(2) - rgb.min(2)) < 32)
    fix = (al < 128.0) | whiteish | (lum_diff > 45.0)
    out_rgb = np.where((core | ~fix)[..., None], rgb, near_rgb)
    out = np.dstack([np.clip(out_rgb, 0, 255), al_out * 255.0])
    stats = {
        "kept_mask_px": int(kept.sum()),
        "dropped_ghost_px": int(((al > 0) & ~kept).sum()),
        "isolated_dropped": int(isolated.sum()),
        "fringe_fix_px": int((fix & kept & ~core).sum()),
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


def fit_line_ransac(xs, ys, windows, tol=2.5, iters=500, seed=1):
    m = (ys >= 0)
    for lo, hi in windows:
        m &= (xs >= lo) & (xs <= hi)
    X = xs[m].astype(float)
    Y = ys[m].astype(float)
    if len(X) < 15:
        return None
    rng = np.random.RandomState(seed)
    best = None
    bestn = 0
    for _ in range(iters):
        i, j = rng.choice(len(X), 2, replace=False)
        if abs(X[i] - X[j]) < 25:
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
        if keep.sum() < 12:
            break
        k, b = np.polyfit(X[keep], Y[keep], 1)
    r = np.abs(Y - (k * X + b))
    n = int((r <= tol * 1.8).sum())
    return float(k), float(b), n, len(X)


def measure_base(alpha, grid_row, fit_left=None, fit_right=None, fit_tol=2.5, ext_tol=6.0, ext_gap=16, ext_override=None):
    """RANSAC 拟合底面左右外底边，返回前角、两轴角度与左右端点（像素）。"""
    bot = smooth_boundary(bottom_boundary(alpha), 2)
    H, W = alpha.shape
    xs = np.arange(W)
    ax = float(grid_row["front_px"][0])
    gl, gr = grid_row["angle_deg"]
    wl = fit_left or [(ax - 540, ax - 80)]
    wr = fit_right or [(ax + 80, ax + 540)]
    kl = math.tan(math.radians(gl))
    kr = -math.tan(math.radians(gr))
    bl = grid_row["front_px"][1] - kl * ax
    br = grid_row["front_px"][1] - kr * ax
    ay = grid_row["front_px"][1]
    nl = tl = nr = tr = 0
    lx, rx = int(ax), int(ax)
    for it in range(5):
        fl = fit_line_ransac(xs, bot, wl, tol=fit_tol, seed=11 + it)
        fr = fit_line_ransac(xs, bot, wr, tol=fit_tol, seed=101 + it)
        if fl is None or fr is None:
            if it == 0:
                raise RuntimeError("base fit failed")
            break
        kl, bl, nl, tl = fl
        kr, br, nr, tr = fr
        ax = (br - bl) / (kl - kr)
        ay = kl * ax + bl

        def extent(direction):
            x = int(round(ax))
            last = x
            miss = 0
            while 0 <= x < W:
                pred = (kl * x + bl) if direction < 0 else (kr * x + br)
                ok = bot[x] >= 0 and abs(bot[x] - pred) <= ext_tol
                if ok:
                    last = x
                    miss = 0
                else:
                    miss += 1
                    if miss > ext_gap:
                        break
                x += direction
            return last

        if ext_override is not None:
            lx, rx = int(ext_override[0]), int(ext_override[1])
        elif it == 0 and wl == fit_left and wr == fit_right and fit_left:
            lx, rx = extent(-1), extent(1)
        else:
            lx, rx = extent(-1), extent(1)
        if fit_tol > 2.5:
            wl = fit_left
            wr = fit_right
            break
        wl = [(max(0, lx + 15), max(0, int(round(ax)) - 90))]
        wr = [(min(W - 1, int(round(ax)) + 90), min(W - 1, rx - 15))]
    return dict(ax=float(ax), ay=float(ay), kl=float(kl), bl=float(bl), kr=float(kr), br=float(br),
                angL=float(math.degrees(math.atan(kl))), angR=float(math.degrees(math.atan(-kr))),
                lx=int(lx), rx=int(rx), left_ext=float(ax - lx), right_ext=float(rx - ax),
                inl=[nl, tl, nr, tr])


def solve_field(W, H, constraints, k=3):
    """约束垂直位移场：constraints 为 dict 列表，每项 {'mask': bool[H,W], 'val': array[H,W]}。
    粗网格 5 点拉普拉斯求自由区，再上采样；约束格直接取 val。"""
    hc, wc = H // k, W // k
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
        # 后加约束覆盖先加约束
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


def resize_rgba_premultiplied(im, size):
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    pm = Image.fromarray((rgb * al * 255.0 + 0.5).astype(np.uint8), "RGB").resize(size, Image.Resampling.LANCZOS)
    am = Image.fromarray((al[..., 0] * 255.0 + 0.5).astype(np.uint8), "L").resize(size, Image.Resampling.LANCZOS)
    pmf, alf = np.asarray(pm).astype(np.float32), np.asarray(am).astype(np.float32) / 255.0
    rgb_out = np.where(alf[..., None] > 1e-4, pmf / np.maximum(alf[..., None], 1e-4), 0.0)
    return Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), alf * 255.0]).round().astype(np.uint8), "RGBA")


def pack_sprite(im, anchor, slab_w, cells, out_path=None):
    w, h = cells
    target_w = (w + h) * HALF_CELL_PX
    scale = target_w / max(1e-6, slab_w)
    nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
    rs = resize_rgba_premultiplied(im, (nw, nh))
    ox = int(round(ANCHOR[0] - anchor[0] * scale))
    oy = int(round(ANCHOR[1] - anchor[1] * scale))
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.alpha_composite(rs, (ox, oy))
    if out_path:
        out_path.parent.mkdir(parents=True, exist_ok=True)
        canvas.save(out_path)
    return canvas, dict(scale=round(float(scale), 5), target_w=round(target_w, 2), size=(nw, nh),
                        paste=(ox, oy), bbox=list(canvas.getbbox() or []))


def measure_corrected(alpha, anchor=ANCHOR, grid_row=None, fit_left=None, fit_right=None):
    """在打包后的精灵上量测底面两轴角度、前角与锚点误差（格）。"""
    H = alpha.shape[0]
    row = {"front_px": [anchor[0], anchor[1]], "angle_deg": [GRID_ANGLE, GRID_ANGLE]}
    if grid_row is not None:
        # 粗略范围：锚点附近；用 RANSAC 重新拟合，初值用锚点
        row = {"front_px": [anchor[0], anchor[1]], "angle_deg": [GRID_ANGLE, GRID_ANGLE]}
    ax = float(anchor[0])
    fl = fit_left or [(ax - 560, ax - 90)]
    fr = fit_right or [(ax + 90, ax + 560)]
    # 用宽窗口的 RANSAC，初值取网格角
    g = measure_base(alpha, row, fit_left=fl, fit_right=fr)
    dx = g["ax"] - anchor[0]
    dy_down = g["ay"] - anchor[1]
    dgx = 0.5 * (dx / HALF_CELL_PX - dy_down / (HALF_CELL_PX * 0.5))
    dgy = 0.5 * (-dx / HALF_CELL_PX - dy_down / (HALF_CELL_PX * 0.5))
    return dict(
        angL=round(g["angL"], 4), angR=round(g["angR"], 4),
        errL=round(g["angL"] - GRID_ANGLE, 4), errR=round(g["angR"] - GRID_ANGLE, 4),
        front=[round(g["ax"], 2), round(g["ay"], 2)],
        anchor_err_cells=[round(float(dgx), 4), round(float(dgy), 4)],
        anchor_err_norm=round(float(math.hypot(dgx, dgy)), 4),
        ext=[g["lx"], g["rx"]], left_ext=round(g["left_ext"], 1), right_ext=round(g["right_ext"], 1),
    )
