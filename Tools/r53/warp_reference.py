# -*- coding: utf-8 -*-
"""A+C courtyard grid alignment: rigid house + harmonic vertical warp of yard/fence to exact 2:1 footprint."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy import sparse
from scipy.sparse.linalg import spsolve

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
SRC = WORK / "ref04_clean_alpha.png"

# measured fence geometry (original 1254 px space)
AX, AY = 626.8552, 1156.1325
LX, RX, CY = 40.6710, 1209.6572, 793.5
W = RX - LX
TARGET_CY = AY - W / 4.0  # 863.886 -> exact 2:1 with the same width
HOUSE_DY = 38.0
BASE_BAND = 68.0
CORNER_BAND = 64.0

# house silhouette polygon (clockwise, image coords)
HOUSE_POLY = [
    (213, 388), (240, 348), (280, 285), (320, 224), (360, 170), (398, 124),
    (505, 146), (520, 191), (560, 210), (600, 230), (640, 251), (680, 270),
    (720, 289), (760, 309), (800, 328), (840, 335), (880, 353), (920, 377),
    (960, 401), (1000, 425), (1032, 452), (1006, 472), (1002, 702),
    (725, 813), (528, 813), (528, 764), (392, 813), (392, 729), (255, 690),
    (248, 470), (232, 430),
]


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def fence_profile(x, H):
    """Old fence base y, vertical shift needed for exact 2:1, band height."""
    x = np.asarray(x, dtype=np.float64)
    left = x <= AX
    y_old = np.where(left, CY + (AY - CY) / (AX - LX) * (x - LX), CY + (AY - CY) / (RX - AX) * (RX - x))
    d = np.where(left, (TARGET_CY - CY) * (AX - x) / (AX - LX), (TARGET_CY - CY) * (x - AX) / (RX - AX))
    d = np.where(left, np.clip(d, 0, None), np.clip(d, 0, None))
    # extra band height near the two end posts
    wl = 1.0 - smoothstep((x - 95.0) / 80.0)
    wr = smoothstep((x - 1075.0) / 80.0)
    band = BASE_BAND + CORNER_BAND * np.maximum(wl, wr)
    return y_old, d, band


def solve_field(W_img, H_img, poly_mask):
    xs = np.arange(W_img, dtype=np.float64)
    y_old, d_f, band = fence_profile(xs, H_img)
    yy = np.arange(H_img, dtype=np.float64)[:, None]
    m_fence = yy >= (y_old[None, :] - band[None, :])
    m_house = poly_mask
    d_field_target = np.broadcast_to(d_f[None, :], (H_img, W_img)).copy()

    k = 3
    wc, hc = W_img // k, H_img // k
    xc = (np.arange(wc) + 0.5) * k
    yc = (np.arange(hc) + 0.5) * k
    yo_c, d_c, band_c = fence_profile(xc, H_img)
    mf_c = yc[:, None] >= (yo_c[None, :] - band_c[None, :])
    mh_c = poly_mask.reshape(hc, k, wc, k).mean(axis=(1, 3)) > 0.5
    mc = mf_c | mh_c
    val_c = np.where(mf_c, np.broadcast_to(d_c[None, :], (hc, wc)), HOUSE_DY)

    n = hc * wc
    idx = np.arange(n).reshape(hc, wc)
    rows, cols, vals = [], [], []
    rhs = np.zeros(n, dtype=np.float64)
    free = ~mc
    # identity rows for constrained cells
    cidx = idx[mc]
    rows.append(cidx); cols.append(cidx); vals.append(np.ones(cidx.size))
    rhs[cidx] = val_c[mc]
    # 5-point laplacian for free cells (nearest-neighbour, reflect at borders)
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
        # constrained neighbours move to rhs
        np.add.at(rhs, fi[is_c], val_c[nr[is_c], nc[is_c]])
    A = sparse.csr_matrix((np.concatenate(vals), (np.concatenate(rows), np.concatenate(cols))), shape=(n, n))
    sol = spsolve(A, rhs).reshape(hc, wc)
    D = ndi.zoom(sol, (H_img / hc, W_img / wc), order=1, mode="nearest")
    D = D[:H_img, :W_img]
    D[m_fence] = np.broadcast_to(d_f[None, :], (H_img, W_img))[m_fence]
    D[m_house] = HOUSE_DY
    return D, m_fence, m_house, y_old, d_f, band


def warp_vertical(rgba, D):
    H, W_img = rgba.shape[:2]
    arr = rgba.astype(np.float32) / 255.0
    pm = arr.copy()
    pm[..., :3] *= arr[..., 3:4]
    out = np.zeros_like(pm)
    yg = np.arange(H, dtype=np.float64)
    for x in range(W_img):
        y_out_map = yg + D[:, x]
        if np.any(np.diff(y_out_map) <= 1e-3):
            # enforce monotonic safety
            y_out_map = np.maximum.accumulate(y_out_map + 1e-6 * yg)
        src_y = np.interp(yg, y_out_map, yg)
        valid = (yg >= y_out_map[0]) & (yg <= y_out_map[-1])
        for c in range(4):
            col = np.interp(src_y, yg, pm[:, x, c])
            out[:, x, c] = np.where(valid, col, 0.0)
    al = np.clip(out[..., 3:4], 0, 1)
    rgb = np.where(al > 1e-4, out[..., :3] / np.maximum(al, 1e-4), 0.0)
    res = np.dstack([np.clip(rgb, 0, 1), al]).astype(np.float32) * 255.0
    return res.round().astype(np.uint8)


def main():
    im = Image.open(SRC).convert("RGBA")
    rgba = np.array(im)
    H, W_img = rgba.shape[:2]
    poly_im = Image.new("L", (W_img, H), 0)
    ImageDraw.Draw(poly_im).polygon(HOUSE_POLY, fill=255)
    poly_mask = np.array(poly_im) > 127
    poly_mask = ndi.binary_dilation(poly_mask, iterations=4)

    D, m_fence, m_house, y_old, d_f, band = solve_field(W_img, H, poly_mask)
    print("D stats: min %.2f max %.2f house %.1f" % (D.min(), D.max(), D[m_house].mean()))

    # overlay check
    ov = Image.fromarray(rgba[..., :3]).convert("RGB")
    dr = ImageDraw.Draw(ov)
    dr.polygon(HOUSE_POLY, outline=(255, 0, 255))
    xs = np.arange(W_img)
    dr.line([(int(x), int(y_old[x] - band[x])) for x in xs if LX <= x <= RX], fill=(0, 160, 255))
    dr.line([(int(x), int(y_old[x])) for x in xs if LX <= x <= RX], fill=(255, 60, 0))
    dr.line([(int(LX), int(TARGET_CY)), (int(AX), int(AY)), (int(RX), int(TARGET_CY))], fill=(0, 220, 0), width=2)
    ov.save(WORK / "warp_overlay.jpg", quality=88)

    out = warp_vertical(rgba, D)
    Image.fromarray(out, "RGBA").save(WORK / "ref04_warp_v1.png")
    (WORK / "warp_meta.json").write_text(json.dumps({
        "anchor": [AX, AY], "left_x": LX, "right_x": RX, "old_corner_y": CY,
        "target_corner_y": TARGET_CY, "drop_px": TARGET_CY - CY, "house_dy": HOUSE_DY,
        "width": W, "old_height": AY - CY, "target_height": AY - TARGET_CY,
    }, indent=2), encoding="utf-8")

    # previews
    pv = Image.new("RGBA", (W_img, H), (139, 174, 66, 255))
    comp = Image.alpha_composite(pv, Image.fromarray(out, "RGBA")).convert("RGB")
    comp.save(WORK / "warp_on_grass.jpg", quality=94)
    g = comp.copy()
    dg = ImageDraw.Draw(g)
    dg.line([(LX, TARGET_CY), (AX, AY), (RX, TARGET_CY)], fill=(0, 255, 0), width=2)
    dg.line([(LX, CY), (AX, AY), (RX, CY)], fill=(255, 0, 0), width=1)
    g.save(WORK / "warp_check_lines.jpg", quality=92)
    for nm, box in [("gate", (100, 820, 470, 1220)), ("leftwing", (40, 620, 360, 840)),
                    ("rightwing", (950, 600, 1254, 860)), ("full", (0, 80, 1254, 1240))]:
        c = comp.crop(box)
        if nm != "full":
            c = c.resize((c.width * 2, c.height * 2), Image.Resampling.LANCZOS)
        c.save(WORK / f"warp_zoom_{nm}.jpg", quality=92)
    print("saved")


if __name__ == "__main__":
    main()
