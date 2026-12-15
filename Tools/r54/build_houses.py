# -*- coding: utf-8 -*-
"""R54 house pipeline: clean alpha, local entry patches, A+C grid warp, sprite pack."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy import sparse
from scipy.sparse.linalg import spsolve
from config import ROOT, WORK, SRC, OUT, HOUSES

SPR = ROOT / "Assets/Resources/R54/Sprites"
RAW_SPR = ROOT / "Assets/Resources/R54Baseline/Sprites"
CANVAS = 1200
ANCHOR_OUT = (600.0, 1150.0)
PX_PER_CELL = 0.2 * np.sqrt(2.0) * 500.0
PREV = WORK / "previews"


def clean_alpha(im):
    a = np.asarray(im.convert("RGBA")).astype(np.float32)
    rgb, al = a[..., :3], a[..., 3]
    mask = al >= 128.0
    lab, n = ndi.label(mask)
    sizes = np.bincount(lab.ravel())
    keep = sizes >= 24
    keep[0] = False
    mask = keep[lab]
    a_clean = np.where(mask, np.clip(al / 250.0, 0, 1), 0.0)
    core = (al >= 245.0) & mask
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    rgb_fill = rgb[ind[0], ind[1]]
    out_rgb = np.where(core[..., None], rgb, rgb_fill)
    out = np.dstack([np.clip(out_rgb, 0, 255), np.clip(a_clean * 255.0, 0, 255)]).round().astype(np.uint8)
    return out


def fit_base(alpha):
    H, W = alpha.shape
    xs = np.arange(W)
    bot = np.full(W, -1.0)
    for x in xs:
        col = np.where(alpha[:, x] >= 128)[0]
        if len(col):
            bot[x] = col.max()
    valid = bot >= 0
    xc = int(np.argmax(np.where(valid, bot, -1)))
    xmin, xmax = int(xs[valid].min()), int(xs[valid].max())

    def fit(xlo, xhi):
        m = valid.copy(); m[:xlo] = False; m[xhi:] = False
        x, y = xs[m].astype(float), bot[m].astype(float)
        keep = np.ones(len(x), bool)
        for _ in range(6):
            k, b = np.polyfit(x[keep], y[keep], 1)
            res = np.abs(y - (k * x + b))
            keep = res <= max(1.5, np.percentile(res[keep], 75))
        return float(k), float(b)

    kl, bl = fit(xmin + 30, xc - 90)
    kr, br = fit(xc + 90, xmax - 30)
    ax = (br - bl) / (kl - kr)
    ay = kl * ax + bl
    yl, yr = kl * xmin + bl, kr * xmax + br
    ycom = (yl + yr) / 2.0
    lx = (ycom - bl) / kl
    rx = (ycom - br) / kr
    return dict(kl=kl, bl=bl, kr=kr, br=br, ax=ax, ay=ay, lx=lx, rx=rx,
                width=rx - lx, cy_target=ay - (rx - lx) / 4.0, drop=(ay - (rx - lx) / 4.0) - ycom)


def fill_grass_mask(rgba, mask, grass_box, feather=2.0):
    """Fill masked pixels with a tiled grass patch sampled from the same yard."""
    x0, y0, x1, y1 = grass_box
    patch = rgba[y0:y1, x0:x1, :3].astype(np.float32)
    ph, pw = patch.shape[:2]
    H, W = rgba.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    tile = patch[yy % ph, xx % pw]
    m = ndi.gaussian_filter(mask.astype(np.float32), feather)
    m = np.where(mask, np.maximum(m, 0.92), 0.0)
    out = rgba.copy()
    out[..., :3] = np.clip(rgba[..., :3].astype(np.float32) * (1 - m[..., None]) + tile * m[..., None], 0, 255).round().astype(np.uint8)
    return out


def fence_mask(rgba, x0, x1, geom, band_top, posts=()):
    H, W = rgba.shape[:2]
    ys, xs = np.mgrid[0:H, 0:W]
    base = geom["kl"] * xs + geom["bl"]
    region = (rgba[..., 3] > 128)
    m = (xs >= x0) & (xs <= x1) & (ys >= base - band_top) & (ys <= base + 4) & region
    for xc, halfw, top, bottom in posts:
        b0 = geom["kl"] * xc + geom["bl"]
        m |= (np.abs(xs - xc) <= halfw) & (ys >= b0 - top) & (ys <= b0 + bottom) & region
    return m


def paste_ellipse(dst, donor, src_center, dst_center, radii, scale=1.0, feather=4.0, clip_alpha=True, clip_box=None):
    H, W = dst.shape[:2]
    cx, cy = dst_center
    rw, rh = radii[0] * scale, radii[1] * scale
    x0, x1 = max(0, int(cx - rw - 2)), min(W, int(cx + rw) + 3)
    y0, y1 = max(0, int(cy - rh - 2)), min(H, int(cy + rh) + 3)
    yy, xx = np.mgrid[y0:y1, x0:x1]
    dx = (xx + 0.5 - cx) / rw
    dy = (yy + 0.5 - cy) / rh
    d = np.sqrt(dx * dx + dy * dy)
    edge_px = (1.0 - d) * min(rw, rh)
    w = np.clip(edge_px / feather, 0, 1)
    w = w * w * (3 - 2 * w)
    if clip_box:
        bx0, bx1 = clip_box
        w = w * np.clip((xx + 0.5 - bx0) / 6.0, 0, 1) * np.clip((bx1 - (xx + 0.5)) / 6.0, 0, 1)
    sx = (xx + 0.5 - cx) / scale + src_center[0]
    sy = (yy + 0.5 - cy) / scale + src_center[1]
    samp = donor[np.clip(np.round(sy).astype(int), 0, H - 1), np.clip(np.round(sx).astype(int), 0, W - 1)].astype(np.float32)
    a_src = samp[..., 3] / 255.0 * w
    if clip_alpha:
        a_src *= (dst[y0:y1, x0:x1, 3] >= 100)
    a_dst = dst[y0:y1, x0:x1, 3].astype(np.float32) / 255.0
    a_out = a_src + a_dst * (1 - a_src)
    rgb = (samp[..., :3] * a_src[..., None] + dst[y0:y1, x0:x1, :3] * (a_dst * (1 - a_src))[..., None]) / np.maximum(a_out[..., None], 1e-5)
    dst[y0:y1, x0:x1, :3] = np.clip(rgb, 0, 255).round().astype(np.uint8)
    dst[y0:y1, x0:x1, 3] = np.clip(a_out * 255, 0, 255).round().astype(np.uint8)
    return dst


def open_fence_01(rgba_clean, geom):
    """Open 01 fence between gate posts: inpaint wood only, add two clean stepping stones."""
    H, W = rgba_clean.shape[:2]
    ys, xs = np.mgrid[0:H, 0:W]
    base = geom["kl"] * xs + geom["bl"]
    region = (xs >= 312) & (xs <= 462) & (ys >= base - 66) & (ys <= base + 4) & (rgba_clean[..., 3] > 128)
    for xc, halfw, top in [(382, 21, 88), (430, 21, 88)]:
        b0 = geom["kl"] * xc + geom["bl"]
        region |= (np.abs(xs - xc) <= halfw) & (ys >= b0 - top) & (ys <= base + 5)
    # keep untouched stepper stone above the rails
    stone_keep = (xs >= 300) & (xs <= 410) & (ys >= 878) & (ys <= 929)
    region &= ~stone_keep & (rgba_clean[..., 3] > 128)
    R = rgba_clean[..., 0].astype(np.int16); G = rgba_clean[..., 1].astype(np.int16); B = rgba_clean[..., 2].astype(np.int16)
    wood = region & (R > G + 2) & (B > 55) & (R > 105)
    wood = ndi.binary_dilation(wood, iterations=4) & region
    mask = (wood.astype(np.uint8)) * 255
    opaque = rgba_clean[..., 3] > 128
    ind = ndi.distance_transform_edt(~opaque, return_distances=False, return_indices=True)
    rgb_ext = rgba_clean[..., :3][ind[0], ind[1]].copy()
    inp = cv2.inpaint(cv2.cvtColor(rgb_ext, cv2.COLOR_RGB2BGR), mask, 5, cv2.INPAINT_TELEA)
    inp = cv2.cvtColor(inp, cv2.COLOR_BGR2RGB)
    out = rgba_clean.copy()
    mf = np.clip(ndi.gaussian_filter(wood.astype(np.float32), 1.0), 0, 1)[..., None]
    base_rgb = rgba_clean[..., :3].astype(np.float32) * (1 - mf) + inp.astype(np.float32) * mf
    # restore grass brush detail inside the inpainted area
    px0, py0, px1, py1 = 700, 935, 764, 999
    patch = rgba_clean[py0:py1, px0:px1, :3].astype(np.float32)
    detail = patch - ndi.gaussian_filter(patch, (5, 5, 0))
    tile = detail[ys % detail.shape[0], xs % detail.shape[1]]
    base_rgb = np.clip(base_rgb + tile * mf * 0.95, 0, 255)
    out[..., :3] = base_rgb.round().astype(np.uint8)
    donor = rgba_clean
    out = paste_ellipse(out, donor, (327, 858), (391, 956), (52, 20), scale=0.78, feather=2.5)
    out = paste_ellipse(out, donor, (327, 858), (421, 1003), (52, 20), scale=0.68, feather=2.5)
    return out


def open_fence_02(rgba_clean, geom):
    """Open 02 fence rails at brick path; grass patch + continue brick paving."""
    m = fence_mask(rgba_clean, 172, 260, geom, band_top=62)
    out = fill_grass_mask(rgba_clean, m, (570, 1030, 640, 1100), feather=2.0)
    tmp = out.copy()
    paste_ellipse(tmp, rgba_clean, (250, 862), (222, 918), (52, 58), scale=1.0, feather=8, clip_alpha=True, clip_box=(174, 258))
    diff = np.abs(tmp[..., :3].astype(np.int16) - out[..., :3].astype(np.int16)).sum(axis=2) > 10
    out[diff] = tmp[diff]
    return out


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def solve_field(W, H, poly_mask, geom, drop, house_dy, band, corner_band):
    xs = np.arange(W, dtype=np.float64)
    ax, lx, rx = geom["ax"], geom["lx"], geom["rx"]
    cy_t = geom["cy_target"]
    left = xs <= ax
    d_f = np.where(left, drop * (ax - xs) / max(1e-6, ax - lx), drop * (xs - ax) / max(1e-6, rx - ax))
    d_f = np.clip(d_f, 0, None)
    d_f[(xs < lx) | (xs > rx)] = 0
    y_old = np.where(left, geom["kl"] * xs + geom["bl"], geom["kr"] * xs + geom["br"])
    wl = 1.0 - smoothstep((xs - (lx + 55.0)) / 80.0)
    wr = smoothstep((xs - (rx - 55.0)) / 80.0)
    band_x = band + corner_band * np.maximum(wl, wr)
    yy = np.arange(H, dtype=np.float64)[:, None]
    m_fence = (yy >= (y_old[None, :] - band_x[None, :])) & (yy <= (y_old[None, :] + 6.0)) & (xs[None, :] >= lx - 4) & (xs[None, :] <= rx + 4)
    m_house = poly_mask

    k = 3
    wc, hc = W // k, H // k
    xc = (np.arange(wc) + 0.5) * k
    yc = (np.arange(hc) + 0.5) * k
    leftc = xc <= ax
    dc = np.where(leftc, drop * (ax - xc) / max(1e-6, ax - lx), drop * (xc - ax) / max(1e-6, rx - ax))
    dc = np.clip(dc, 0, None)
    dc[(xc < lx) | (xc > rx)] = 0
    yo_c = np.where(leftc, geom["kl"] * xc + geom["bl"], geom["kr"] * xc + geom["br"])
    wlc = 1.0 - smoothstep((xc - (lx + 55.0)) / 80.0)
    wrc = smoothstep((xc - (rx - 55.0)) / 80.0)
    band_c = band + corner_band * np.maximum(wlc, wrc)
    mf_c = (yc[:, None] >= (yo_c[None, :] - band_c[None, :])) & (yc[:, None] <= (yo_c[None, :] + 6.0)) & (xc[None, :] >= lx - 4) & (xc[None, :] <= rx + 4)
    mh_c = poly_mask.reshape(hc, k, wc, k).mean(axis=(1, 3)) > 0.5
    mc = mf_c | mh_c
    val_c = np.where(mf_c, np.broadcast_to(dc[None, :], (hc, wc)), house_dy)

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
    D[m_fence] = np.broadcast_to(d_f[None, :], (H, W))[m_fence]
    D[m_house] = house_dy
    return D, m_fence, m_house, y_old, d_f, band_x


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


def terrace_open_04(warped, geom, house_dy):
    """Extend bakery stone paving to both front edges, keep flowers and planters."""
    arr = warped.copy()
    H, W = arr.shape[:2]
    ax, lx, rx, cy_t, ay = geom["ax"], geom["lx"], geom["rx"], geom["cy_target"], geom["ay"]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float64)
    left = xx <= ax
    y_edge = np.where(left, cy_t + 0.5 * (xx - lx), cy_t + 0.5 * (rx - xx))
    rim_w = 88.0
    in_rim = (arr[..., 3] > 128) & (yy >= y_edge - rim_w) & (yy <= y_edge + 4) & (xx >= lx - 4) & (xx <= rx + 4)
    protect = np.zeros((H, W), bool)
    for cx, cy, rx0, ry0 in [(128, 862, 134, 82), (566, 1048, 196, 86), (1090, 868, 140, 88)]:
        protect |= ((xx - cx) / rx0) ** 2 + ((yy - cy) / ry0) ** 2 <= 1.0
    rgb = arr[..., :3].astype(np.float32)
    R, G, B = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = np.maximum(np.maximum(R, G), B); mn = np.minimum(np.minimum(R, G), B)
    bright = (R + G + B) / 3.0
    sat = (mx - mn) / np.maximum(mx, 1)
    flower_like = (B > R + 6) | ((R > G + 38) & (B > G - 10)) | ((R > 235) & (G > 228) & (B > 200))
    replace = in_rim & ~protect & ~flower_like
    strong_stone = (R >= G + 12) & (G >= B + 12) & (B < 222) & (R > 165) & (sat > 0.12)
    # sample inward along edge normal until hitting paving
    nx = np.where(left, 0.4472, -0.4472)
    ny = -0.8944
    donor_rgb = np.zeros_like(rgb)
    found = np.zeros((H, W), bool)
    for dist in range(36, 236, 5):
        sx = np.clip(np.round(xx + nx * dist).astype(int), 0, W - 1)
        sy = np.clip(np.round(yy + ny * dist).astype(int), 0, H - 1)
        ok = strong_stone[sy, sx] & (yy + ny * dist < y_edge - 34) & ~found
        donor_rgb[ok] = rgb[sy[ok], sx[ok]]
        found |= ok
    interior_stone = strong_stone & (arr[..., 3] > 200) & (yy < y_edge - rim_w * 0.75) & (yy > 520)
    ind = ndi.distance_transform_edt(~interior_stone, return_distances=False, return_indices=True)
    fb = rgb[ind[0], ind[1]]
    donor_rgb = np.where(found[..., None], donor_rgb, fb)
    mask_f = ndi.gaussian_filter(replace.astype(np.float32), 1.4)
    mask_f = np.clip(mask_f, 0, 1)
    mask_f[protect] = 0
    out_rgb = rgb * (1 - mask_f[..., None]) + donor_rgb * mask_f[..., None]
    arr[..., :3] = np.clip(out_rgb, 0, 255).round().astype(np.uint8)
    return arr


def resize_rgba_premultiplied(im, size):
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    pm = Image.fromarray((rgb * al * 255.0 + 0.5).astype(np.uint8), "RGB").resize(size, Image.Resampling.LANCZOS)
    am = Image.fromarray((al[..., 0] * 255.0 + 0.5).astype(np.uint8), "L").resize(size, Image.Resampling.LANCZOS)
    pmf, alf = np.asarray(pm).astype(np.float32), np.asarray(am).astype(np.float32) / 255.0
    rgb_out = np.where(alf[..., None] > 1e-4, pmf / np.maximum(alf[..., None], 1e-4), 0.0)
    return Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), alf * 255.0]).round().astype(np.uint8), "RGBA")


def fit_sprite(im, cells, anchor, width, out_path, preview_path=None, grid=True):
    target_w = cells * PX_PER_CELL
    scale = target_w / width
    rs = resize_rgba_premultiplied(im, (max(1, round(im.width * scale)), max(1, round(im.height * scale))))
    ox = int(round(ANCHOR_OUT[0] - anchor[0] * scale))
    oy = int(round(ANCHOR_OUT[1] - anchor[1] * scale))
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.alpha_composite(rs, (ox, oy))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path)
    if preview_path:
        preview_path.parent.mkdir(parents=True, exist_ok=True)
        bg = Image.new("RGBA", (CANVAS, CANVAS), (118, 156, 76, 255))
        comp = Image.alpha_composite(bg, canvas).convert("RGB").crop((0, 200, 1200, 1200))
        if grid:
            d = ImageDraw.Draw(comp)
            wpx = target_w
            B = (600, 1150 - 200)
            L = (600 - wpx / 2, 1150 - 200 - wpx / 4)
            R = (600 + wpx / 2, 1150 - 200 - wpx / 4)
            T = (600, 1150 - 200 - wpx / 2)
            d.line([L, B, R, T, L], fill=(0, 230, 90), width=2)
        comp.save(preview_path, quality=90)
    a = np.asarray(canvas); al = a[..., 3]
    ys, xs = np.where(al > 8)
    return dict(scale=round(float(scale), 5), bbox=[int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())])


def process(key, overlay_only=False):
    cfg = HOUSES[key]
    raw = np.array(Image.open(SRC / f"{key}.png").convert("RGBA"))
    cleaned = clean_alpha(Image.fromarray(raw, "RGBA"))
    geom = fit_base(cleaned[..., 3])
    if overlay_only:
        return geom, cleaned
    # local patches
    patched = cleaned.copy()
    if key == "01":
        patched = open_fence_01(cleaned, geom)
    elif key == "02":
        patched = open_fence_02(cleaned, geom)
    Image.fromarray(patched, "RGBA").save(OUT / f"{key}_patched.png")
    geom = fit_base(patched[..., 3])
    # warp
    H, W = patched.shape[:2]
    poly_im = Image.new("L", (W, H), 0)
    ImageDraw.Draw(poly_im).polygon(cfg["house_poly"], fill=255)
    poly_mask = ndi.binary_dilation(np.array(poly_im) > 127, iterations=4)
    drop = geom["drop"]
    D, m_fence, m_house, y_old, d_f, band_x = solve_field(W, H, poly_mask, geom, drop, cfg["house_dy"], cfg["band"], cfg["corner_band"])
    warped = warp_vertical(patched, D)
    if key == "04":
        warped = terrace_open_04(warped, geom, cfg["house_dy"])
    Image.fromarray(warped, "RGBA").save(OUT / f"{key}_warped.png")
    # overlays
    ov = Image.fromarray(patched[..., :3]).convert("RGB")
    dr = ImageDraw.Draw(ov)
    dr.polygon(cfg["house_poly"], outline=(255, 0, 255))
    xs = np.arange(W)
    dr.line([(int(x), int(y_old[x])) for x in xs if geom["lx"] <= x <= geom["rx"]], fill=(255, 50, 0))
    dr.line([(geom["lx"], geom["cy_target"]), (geom["ax"], geom["ay"]), (geom["rx"], geom["cy_target"])], fill=(0, 230, 0), width=2)
    ov.save(OUT / f"{key}_warp_overlay.jpg", quality=88)
    # sprites
    cells = cfg["cells"]
    tag = cfg["tag"]
    meta = fit_sprite(Image.fromarray(warped, "RGBA"), cells, (geom["ax"], geom["ay"]), geom["width"],
                      SPR / f"{tag}_{cells}x{cells}.png", PREV / f"{tag}_{cells}x{cells}.jpg")
    # raw baseline sprite (untouched image fitted with measured anchor)
    fit_sprite(Image.fromarray(raw, "RGBA"), cells, (geom["ax"], geom["ay"]), geom["width"],
               RAW_SPR / f"raw_{tag}_{cells}x{cells}.png", PREV / f"raw_{tag}_{cells}x{cells}.jpg")
    meta.update(key=key, tag=tag, cells=cells, anchor=[round(geom["ax"], 2), round(geom["ay"], 2)],
                width_px=round(geom["width"], 2), drop_px=round(drop, 2), house_dy=cfg["house_dy"],
                corner_target_y=round(geom["cy_target"], 2))
    return meta


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True)
    metas = {}
    for key in HOUSES:
        metas[key] = process(key)
        print(key, metas[key])
    (OUT / "houses_meta.json").write_text(json.dumps(metas, ensure_ascii=False, indent=2), encoding="utf-8")
    # comparison sheets: patched vs warped on grass
    sheet = Image.new("RGB", (1254 * 2, 1254 * 2), (24, 24, 24))
    for i, key in enumerate(HOUSES):
        p = Image.open(OUT / f"{key}_patched.png").convert("RGBA")
        w = Image.open(OUT / f"{key}_warped.png").convert("RGBA")
        bg = Image.new("RGBA", p.size, (118, 156, 76, 255))
        cp = Image.alpha_composite(bg, p).convert("RGB").resize((627, 627), Image.Resampling.LANCZOS)
        cw = Image.alpha_composite(bg.copy(), w).convert("RGB").resize((627, 627), Image.Resampling.LANCZOS)
        sheet.paste(cp, ((i % 2) * 1254, (i // 2) * 1254))
        sheet.paste(cw, ((i % 2) * 1254 + 627, (i // 2) * 1254))
    sheet.resize((1500, 1500)).save(PREV / "houses_before_after.jpg", quality=90)
    print("done")


if __name__ == "__main__":
    main()
