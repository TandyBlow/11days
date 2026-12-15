# -*- coding: utf-8 -*-
"""R56 shop pipeline: alpha clean, grid measurement, harmonic base warp, sprite pack."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy import sparse
from scipy.sparse.linalg import spsolve
from config import (ROOT, SRC, OUT, PREV, SRC_CLOUD, SPR, CANVAS, ANCHOR, PAD,
                    HALF_SLOPE, HALF_CELL_PX, SHOPS, GRID_ANGLE)


def log(*a):
    print(*a, flush=True)


def clean_alpha(im):
    """Keep main alpha>=40 body, drop ghost specks, keep 1px soft fringe, decontaminate low-alpha RGB."""
    a = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb, al = a[..., :3], a[..., 3]
    m40 = al >= 40.0
    lab, n = ndi.label(m40)
    sizes = np.bincount(lab.ravel())
    sizes[0] = 0
    keep = (sizes >= 64)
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
        "whiteish_px": int((whiteish & kept).sum()),
    }
    return out.round().astype(np.uint8), stats


def measure_base(alpha):
    """Fit slab outer bottom edges; return front corner, lines, extents, angles."""
    H, W = alpha.shape
    bot = np.full(W, -1.0)
    for x in range(W):
        ys = np.where(alpha[:, x] >= 128)[0]
        if len(ys):
            bot[x] = ys.max()
    valid = bot >= 0
    xs = np.where(valid)[0]
    xmin, xmax = int(xs.min()), int(xs.max())
    ymax = float(bot[xs].max())
    tip = xs[bot[xs] >= ymax - 2.0]
    fx = int(round(float(np.median(tip))))
    fy = float(bot[fx])

    def fit(x0, x1):
        m = (xs >= x0) & (xs <= x1)
        X = xs[m].astype(np.float64)
        Y = bot[xs[m]]
        keep = np.ones(len(X), bool)
        for _ in range(10):
            k, b = np.polyfit(X[keep], Y[keep], 1)
            r = Y - (k * X + b)
            keep = np.abs(r - np.median(r[keep])) <= max(1.2, np.percentile(np.abs(r[keep]), 60))
        return float(k), float(b), float(np.std(r[keep]))

    kl, bl, sl = fit(xmin + 30, fx - 130)
    kr, br, sr = fit(fx + 130, xmax - 30)
    ax = (br - bl) / (kl - kr)
    ay = kl * ax + bl

    def extent(direction):
        x = int(round(ax))
        last = x
        while 0 <= x < W:
            if not valid[x]:
                break
            yl = (kl * x + bl) if direction < 0 else (kr * x + br)
            if abs(bot[x] - yl) > 12:
                break
            last = x
            x += direction
        return last

    leftx = min(extent(-1), xmax)
    rightx = max(extent(1), xmin)
    return dict(ax=float(ax), ay=float(ay), kl=kl, bl=bl, kr=kr, br=br,
                leftx=int(leftx), rightx=int(rightx), fx_init=fx, fy_init=float(fy),
                angL=float(np.degrees(np.arctan(kl))), angR=float(np.degrees(np.arctan(kr))),
                resL=sl, resR=sr)


def solve_field(W, H, alpha_mask, geom, base_band, offset, house_dy):
    xs = np.arange(W, dtype=np.float64)
    ax, ay, kl, bl, kr, br = geom["ax"], geom["ay"], geom["kl"], geom["bl"], geom["kr"], geom["br"]
    leftx, rightx = geom["leftx"], geom["rightx"]
    y_old = np.where(xs <= ax, kl * xs + bl, kr * xs + br)
    y_tgt = ay - HALF_SLOPE * np.abs(xs - ax)
    d_edge = np.clip(y_tgt - y_old, -80.0, 160.0)
    valid_x = (xs >= leftx - 4) & (xs <= rightx + 4)

    yy = np.arange(H, dtype=np.float64)[:, None]
    valid = valid_x[None, :]
    m_base = valid & (yy >= (y_old[None, :] - base_band)) & (yy <= (y_old[None, :] + 10.0))
    m_house = alpha_mask & valid & (yy <= (y_old[None, :] - offset))

    k = 3
    wc, hc = W // k, H // k
    xc = (np.arange(wc) + 0.5) * k
    yc = (np.arange(hc) + 0.5) * k
    yo_c = np.where(xc <= ax, kl * xc + bl, kr * xc + br)
    yt_c = ay - HALF_SLOPE * np.abs(xc - ax)
    dc = np.clip(yt_c - yo_c, -80.0, 160.0)
    vx_c = (xc >= leftx - 4) & (xc <= rightx + 4)
    mb_c = vx_c[None, :] & (yc[:, None] >= (yo_c[None, :] - base_band)) & (yc[:, None] <= (yo_c[None, :] + 10.0))
    am_c = alpha_mask[:hc * k, :wc * k].reshape(hc, k, wc, k).mean(axis=(1, 3)) > 0.35
    mh_c = am_c & vx_c[None, :] & (yc[:, None] <= (yo_c[None, :] - offset))
    mc = mb_c | mh_c
    val_c = np.where(mb_c, np.broadcast_to(dc[None, :], (hc, wc)), house_dy)

    n = hc * wc
    idx = np.arange(n).reshape(hc, wc)
    rows, cols, vals = [], [], []
    rhs = np.zeros(n, dtype=np.float64)
    free = ~mc
    cidx = idx[mc]
    rows.append(cidx); cols.append(cidx); vals.append(np.ones(cidx.size))
    rhs[cidx] = val_c[mc]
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
        np.add.at(rhs, fi[is_c], val_c[nr[is_c], nc[is_c]])
    A = sparse.csr_matrix((np.concatenate(vals), (np.concatenate(rows), np.concatenate(cols))), shape=(n, n))
    sol = spsolve(A, rhs).reshape(hc, wc)
    D = ndi.zoom(sol, (H / hc, W / wc), order=1, mode="nearest")
    D = D[:H, :W]
    D[m_base] = np.broadcast_to(d_edge[None, :], (H, W))[m_base]
    D[m_house] = house_dy
    return D, dict(y_old=y_old, y_tgt=y_tgt, d_edge=d_edge, m_base=m_base, m_house=m_house,
                   boundary=y_old - offset)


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


def measure_corrected(alpha, anchor):
    """Measure base lines on a packed/warped image; returns angle errors & anchor error in cells."""
    geom = measure_base(alpha)
    angL, angR = geom["angL"], -geom["angR"]
    dx = geom["ax"] - anchor[0]
    dy_down = geom["ay"] - anchor[1]
    dgx = 0.5 * (dx / HALF_CELL_PX - dy_down / (HALF_CELL_PX * 0.5))
    dgy = 0.5 * (-dx / HALF_CELL_PX - dy_down / (HALF_CELL_PX * 0.5))
    return dict(
        angL=round(angL, 4), angR=round(angR, 4),
        errL=round(angL - GRID_ANGLE, 4), errR=round(angR - GRID_ANGLE, 4),
        front=[round(geom["ax"], 2), round(geom["ay"], 2)],
        anchor_err_cells=[round(float(dgx), 4), round(float(dgy), 4)],
        anchor_err_norm=round(float(math.hypot(dgx, dgy)), 4),
        ext=[geom["leftx"], geom["rightx"]],
    )


def process(key, write_sprites=True):
    cfg = SHOPS[key]
    SRC.mkdir(parents=True, exist_ok=True); OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True)
    raw_path = SRC / f"{key}_raw.png"
    if not raw_path.exists():
        Image.open(SRC_CLOUD / cfg["src"]).save(raw_path)
    raw = Image.open(SRC_CLOUD / cfg["src"]).convert("RGBA")
    cleaned, clean_stats = clean_alpha(raw)
    cleaned_p = np.zeros((cleaned.shape[0] + 2 * PAD, cleaned.shape[1] + 2 * PAD, 4), np.uint8)
    cleaned_p[PAD:PAD + cleaned.shape[0], PAD:PAD + cleaned.shape[1]] = cleaned
    Image.fromarray(cleaned_p, "RGBA").save(OUT / f"{key}_clean.png")

    geom0 = measure_base(cleaned_p[..., 3])
    D, dbg = solve_field(cleaned_p.shape[1], cleaned_p.shape[0], cleaned_p[..., 3] >= 40,
                         geom0, cfg["base_band"], cfg["offset"], cfg["house_dy"])
    warped = warp_vertical(cleaned_p, D)
    Image.fromarray(warped, "RGBA").save(OUT / f"{key}_warped.png")

    anchor = (geom0["ax"], geom0["ay"])
    bg = Image.new("RGBA", (warped.shape[1], warped.shape[0]), (92, 124, 84, 255))
    comp = Image.alpha_composite(bg, Image.fromarray(warped, "RGBA")).convert("RGB")
    dr = ImageDraw.Draw(comp)
    xs = range(max(0, geom0["leftx"] - 20), min(warped.shape[1], geom0["rightx"] + 20))
    dr.line([(x, float(dbg["y_old"][x])) for x in xs], fill=(255, 60, 40), width=2)
    dr.line([(x, float(dbg["y_tgt"][x])) for x in xs], fill=(0, 240, 90), width=2)
    dr.line([(x, float(dbg["boundary"][x])) for x in xs], fill=(255, 0, 255), width=1)
    dr.ellipse([anchor[0] - 6, anchor[1] - 6, anchor[0] + 6, anchor[1] + 6], outline=(255, 230, 0), width=2)
    comp.save(PREV / f"{key}_warp_overlay.jpg", quality=90)

    spr, pack_meta = pack_sprite(Image.fromarray(warped, "RGBA"), anchor,
                                 geom0["rightx"] - geom0["leftx"], cfg["cells"], SPR / f"{cfg['tag']}_v0_o0.png")
    meas = measure_corrected(np.asarray(spr)[..., 3], (ANCHOR[0], ANCHOR[1]))
    meas.update(
        key=key, tag=cfg["tag"], cells=list(cfg["cells"]),
        source_geom=dict(ax=round(geom0["ax"] - PAD, 2), ay=round(geom0["ay"] - PAD, 2),
                         leftx=geom0["leftx"] - PAD, rightx=geom0["rightx"] - PAD,
                         angL=round(geom0["angL"], 4), angR=round(-geom0["angR"], 4),
                         dropL=round(float(dbg["d_edge"][geom0["leftx"]]), 2),
                         dropR=round(float(dbg["d_edge"][geom0["rightx"]]), 2)),
        clean=clean_stats, pack=pack_meta,
        house_dy=cfg["house_dy"], offset=cfg["offset"], base_band=cfg["base_band"],
    )
    grass = Image.new("RGBA", (CANVAS, CANVAS), (118, 156, 76, 255))
    pc = Image.alpha_composite(grass, spr).convert("RGB")
    d2 = ImageDraw.Draw(pc)
    w, h = cfg["cells"]
    L = (ANCHOR[0] - h * HALF_CELL_PX, ANCHOR[1] - h * HALF_CELL_PX * 0.5)
    R = (ANCHOR[0] + w * HALF_CELL_PX, ANCHOR[1] - w * HALF_CELL_PX * 0.5)
    B = ANCHOR
    T = (ANCHOR[0] + (w - h) * HALF_CELL_PX, ANCHOR[1] - (w + h) * HALF_CELL_PX * 0.5)
    d2.line([L, B, R, T, L], fill=(0, 235, 100), width=2)
    d2.ellipse([B[0] - 6, B[1] - 6, B[0] + 6, B[1] + 6], outline=(255, 60, 40), width=2)
    pc.crop((0, 150, CANVAS, CANVAS)).save(PREV / f"{key}_sprite_grid.jpg", quality=90)
    return meas


def main():
    metas = {}
    for key in SHOPS:
        metas[key] = process(key)
        m = metas[key]
        log(key, "base", m["source_geom"], "-> err", (m["errL"], m["errR"], m["anchor_err_norm"]), "cells", m["cells"], "scale", m["pack"]["scale"])
        log("   clean", m["clean"])
    (OUT / "shops_meta.json").write_text(json.dumps(metas, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
