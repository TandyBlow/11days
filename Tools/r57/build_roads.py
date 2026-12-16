# -*- coding: utf-8 -*-
"""R57 road tiles: 16 masks x 3 variants x {round,chamfer} base sprites + 16 sidewalk overlays."""
import sys, json, math, argparse
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image
from config import (W, H, PAD, CX, CY, PX_CELL, HY_CELL, CURB_W, GRASS_BAND, FRONT_H, W_OUT, SIDE_W,
                    ROAD_TILE_U, ROAD_TILE_V, SIDE_TILE_U, SIDE_TILE_V, VARIANTS,
                    SRC_WORK, OUT, PREV, ROAD_DIR, MASK_DIR, OV_DIR, OV_MASK_DIR, TEX_DIR)
import roadlib as rl

TAPER_LEN = 0.55
TOP_ROWS = rl.TOP_ROWS


def load_inputs():
    road = np.asarray(Image.open(TEX_DIR / "road_ivory.png").convert("RGB"), np.float32)
    side = np.asarray(Image.open(TEX_DIR / "sidewalk_slab.png").convert("RGB"), np.float32)
    strip = np.asarray(Image.open(SRC_WORK / "curb_strip.png").convert("RGBA"), np.float32)
    return road, side, strip


def nearest_side(dlist, shape):
    sides = list(dlist.keys())
    best = np.full(shape, 1e9, np.float32)
    arg = np.zeros(shape, np.int32)
    for s in sides:
        d = dlist[s]
        m = d < best
        best = np.where(m, d, best)
        arg = np.where(m, s, arg)
    return arg


def curb_top_rgb(strip, side_idx, gx, gy, d_norm):
    is_gx = (side_idx == 0) | (side_idx == 2)
    a = np.where(is_gx, gy, gx)
    u = (a / 2.0) % 1.0
    front_at_hi = (side_idx == 0) | (side_idx == 1)
    vf = np.where(front_at_hi, d_norm, 1.0 - d_norm)
    v = vf * (TOP_ROWS - 1) / (strip.shape[0] - 1)
    return rl.sample_strip(strip, u, v)


def build_base(gx, gy, mask, var, style, road, side, strip, seed_base=0):
    dlist, d = rl.base_fields(gx, gy, mask, style)
    active = list(dlist.keys())
    guard = rl.guard_band(gx, gy)
    S_shape = rl.smoothstep(d / 0.010 + 0.5) * guard
    S_road = rl.smoothstep((d - CURB_W) / 0.010 + 0.5) * guard
    S_top = np.clip(S_shape - S_road, 0, 1)

    # base layer: road placeholder / curb top
    road_col = rl.sample_tex(road, gx / ROAD_TILE_U, gy / ROAD_TILE_V)[..., :3]
    if active:
        sarr = nearest_side(dlist, d.shape)
        d_norm = np.clip(d / CURB_W, 0.0, 1.0)
        curb_col = curb_top_rgb(strip, sarr, gx, gy, d_norm)[..., :3]
    else:
        curb_col = np.zeros(d.shape + (3,), np.float32)
    base_rgb = curb_col * (1 - S_road[..., None]) + road_col * S_road[..., None]
    rgb = base_rgb
    alpha = S_shape.copy()

    # fringe
    fr_col, fr_a = rl.fringe_layer(gx, gy, d, seed=1000 + var * 37 + mask * 7 + seed_base)
    fr_a = fr_a * guard
    rgb, alpha = rl.over(rgb, alpha, fr_col, fr_a)

    # curb top silhouette for front face + shadow
    top_bin = (d > 0.006) & (d < CURB_W - 0.004) & (guard > 0.5) & (S_shape > 0.6)
    if active and top_bin.any():
        frgb, fa, Fm = rl.front_face_from_top(top_bin, gx, gy, dlist, strip, active)
        sil = top_bin | Fm
        sh = rl.blur_shift_shadow(sil, shift=4, sigma=3.2, strength=0.30)
        sh = sh * (1 - S_top) * guard
        rgb, alpha = rl.over(rgb, alpha, np.broadcast_to(np.array([44, 50, 28], np.float32), rgb.shape), sh)
        rgb, alpha = rl.over(rgb, alpha, frgb, fa)
    else:
        fa = np.zeros_like(alpha)

    # decor overlay
    if active:
        ov = rl.draw_decor(gx, gy, dlist, S_shape, seed=2000 + var * 53 + mask * 11 + seed_base, density=1.0)
        oa = ov[..., 3] / 255.0 * np.clip((1 - S_shape) * 2.2, 0, 1) * guard
        rgb, alpha = rl.over(rgb, alpha, ov[..., :3], oa)

    mask_tex = S_road
    return rgb, np.clip(alpha, 0, 1), mask_tex


def build_overlay(gx, gy, side_idx, end_lo, end_hi, style, side_tex, strip):
    """end_lo/end_hi: 1 = flush (neighbor road same frontage), 0 = taper."""
    prev_side = {0: 3, 1: 2, 2: 3, 3: 2}[side_idx]
    next_side = {0: 1, 1: 0, 2: 1, 3: 0}[side_idx]
    v_active = {side_idx}
    if end_lo == 0:
        v_active.add(prev_side)
    if end_hi == 0:
        v_active.add(next_side)
    dlist = {}
    for i in sorted(v_active):
        if i == side_idx:
            flo, fhi = (end_lo == 1), (end_hi == 1)
        else:
            flo = fhi = False
        d, _ = rl.side_field(i, gx, gy, flo, fhi)
        dlist[i] = d
    d = rl.combine_sides(dlist, style)
    d_s = dlist[side_idx]
    guard = rl.guard_band(gx, gy)

    a = gy if side_idx in (0, 2) else gx
    t = np.ones_like(a)
    if end_lo == 0:
        t = np.minimum(t, rl.smoothstep(a / TAPER_LEN))
    if end_hi == 0:
        t = np.minimum(t, 1.0 - rl.smoothstep((a - (2.0 - TAPER_LEN)) / TAPER_LEN))
    t = np.clip(t, 0.0, 1.0)
    band_max = (SIDE_W + CURB_W) * t + 0.06
    valid = np.ones_like(a)
    if end_lo == 0 or end_hi == 0:
        valid = rl.smoothstep((band_max - d_s) / 0.04 + 0.5)
    valid = valid * guard

    lo = -W_OUT * t
    hi = SIDE_W * t
    c0 = SIDE_W * t
    c1 = (SIDE_W + CURB_W) * t
    eps = 0.010
    S_side = rl.smoothstep((d - lo) / eps + 0.5) * (1.0 - rl.smoothstep((d - hi) / eps + 0.5)) * valid
    S_top = rl.smoothstep((d - c0) / eps + 0.5) * (1.0 - rl.smoothstep((d - c1) / eps + 0.5)) * valid
    # collapse degenerate widths at taper tip
    S_side = S_side * rl.smoothstep(t / 0.06 + 0.2)
    S_top = S_top * rl.smoothstep(t / 0.10 + 0.1)

    side_col = rl.sample_tex(side_tex, gx / SIDE_TILE_U, gy / SIDE_TILE_V)[..., :3]
    d_norm = np.clip((d - c0) / np.maximum(c1 - c0, 1e-4), 0.0, 1.0)
    is_gx = (side_idx == 0) | (side_idx == 2)
    along = np.where(is_gx, gy, gx)
    u = (along / 2.0) % 1.0
    front_at_hi = (side_idx == 0) | (side_idx == 1)
    vf = np.where(front_at_hi, d_norm, 1.0 - d_norm)
    v = vf * (TOP_ROWS - 1) / (strip.shape[0] - 1)
    curb_col = rl.sample_strip(strip, u, v)[..., :3]

    base_rgb = curb_col * (1 - S_side[..., None]) + side_col * S_side[..., None]
    base_a = np.maximum(S_side, S_top)
    rgb = base_rgb
    alpha = base_a.copy()

    # outer fringe beyond sidewalk outer edge (d' = d + W_OUT*t)
    d_out = d + W_OUT * t
    fr_col, fr_a = rl.fringe_layer(gx, gy, d_out, seed=4000 + side_idx * 31 + end_lo * 3 + end_hi * 7, density=0.8, band=0.16)
    # shift fringe to lie outside overlay band: fringe_layer is zero where d_out>0, outside is d_out<0
    fr_a = fr_a * guard * (S_side < 0.5)
    rgb, alpha = rl.over(rgb, alpha, fr_col, fr_a)

    # curb shadow on road side
    road_sh = rl.smoothstep((d - c1) / 0.012 + 0.5) * (1.0 - rl.smoothstep((d - c1 - 0.06 * t) / 0.05)) * valid * rl.smoothstep(t / 0.1 + 0.1)
    road_sh = np.clip(road_sh * 0.20, 0, 1)
    rgb, alpha = rl.over(rgb, alpha, np.broadcast_to(np.array([40, 46, 28], np.float32), rgb.shape), road_sh)
    if front_at_hi:
        top_bin = (d > c0 + 0.004) & (d < c1 - 0.004) & (valid > 0.5) & (t > 0.25)
        if top_bin.any():
            frgb, fa, Fm = rl.front_face_from_top(top_bin, gx, gy, {side_idx: d_s}, strip, [side_idx])
            sil = top_bin | Fm
            sh = rl.blur_shift_shadow(sil, shift=4, sigma=3.0, strength=0.26) * (1 - S_top) * valid
            rgb, alpha = rl.over(rgb, alpha, np.broadcast_to(np.array([44, 50, 28], np.float32), rgb.shape), sh)
            rgb, alpha = rl.over(rgb, alpha, frgb, fa)

    mask_tex = S_side
    return rgb, np.clip(alpha, 0, 1), mask_tex


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", action="store_true")
    ap.add_argument("--overlays", action="store_true")
    ap.add_argument("--only", default="")
    args = ap.parse_args()
    do_base = args.base or not args.overlays
    do_ov = args.overlays or not args.base
    ROAD_DIR.mkdir(parents=True, exist_ok=True); MASK_DIR.mkdir(parents=True, exist_ok=True)
    OV_DIR.mkdir(parents=True, exist_ok=True); OV_MASK_DIR.mkdir(parents=True, exist_ok=True)
    road, side, strip = load_inputs()
    gx, gy, _, _ = rl.grid_coords()
    meta = {"tile_px": [W, H], "px_cell": PX_CELL, "road_tile": [ROAD_TILE_U, ROAD_TILE_V],
            "side_tile": [SIDE_TILE_U, SIDE_TILE_V], "curb_w": CURB_W, "side_w": SIDE_W,
            "front_h": FRONT_H, "w_out": W_OUT}
    if do_base:
        for style in ("round", "chamfer"):
            out_dir = ROAD_DIR if style == "round" else ROAD_DIR.parent / "RoadChamfer"
            m_dir = MASK_DIR if style == "round" else MASK_DIR.parent / "RoadMasksChamfer"
            out_dir.mkdir(parents=True, exist_ok=True); m_dir.mkdir(parents=True, exist_ok=True)
            for m in range(16):
                if args.only and str(m) not in args.only.split(","):
                    continue
                for v in range(VARIANTS):
                    rgb, a, mk = build_base(gx, gy, m, v, style, road, side, strip)
                    rl.save_rgba(rgb, a, out_dir / f"road_{m:02d}_{v}.png")
                    rl.save_mask(mk, m_dir / f"road_{m:02d}_{v}.png")
            print("base done", style)
        # contact sheet: all 16 masks v0 on green, round style
        cw, ch = W // 2, H // 2
        sheet = Image.new("RGB", (cw * 4, ch * 4), (146, 172, 64))
        for m in range(16):
            p = ROAD_DIR / f"road_{m:02d}_0.png"
            if not p.exists(): continue
            im = Image.open(p).convert("RGBA").resize((cw, ch), Image.LANCZOS)
            sheet.paste(im, ((m % 4) * cw, (m // 4) * ch), im)
        sheet.save(PREV / "base_masks_sheet.jpg", quality=90)
        # single tile large previews
        for m in (0, 5, 10, 15):
            p = ROAD_DIR / f"road_{m:02d}_0.png"
            if p.exists():
                im = Image.open(p).convert("RGBA")
                bg = Image.new("RGBA", im.size, (146, 172, 64, 255))
                Image.alpha_composite(bg, im).convert("RGB").resize((W, H)).save(PREV / f"base_tile_{m:02d}.jpg", quality=92)
    if do_ov:
        for side_idx in range(4):
            for lo in (0, 1):
                for hi in (0, 1):
                    rgb, a, mk = build_overlay(gx, gy, side_idx, lo, hi, "round", side, strip)
                    rl.save_rgba(rgb, a, OV_DIR / f"ov_{side_idx}_{lo}{hi}.png")
                    rl.save_mask(mk, OV_MASK_DIR / f"ov_{side_idx}_{lo}{hi}.png")
        print("overlays done")
        cw, ch = W // 2, H // 2
        sheet = Image.new("RGB", (cw * 4, ch * 4), (146, 172, 64))
        k = 0
        for side_idx in range(4):
            for lo in (0, 1):
                for hi in (0, 1):
                    p = OV_DIR / f"ov_{side_idx}_{lo}{hi}.png"
                    im = Image.open(p).convert("RGBA").resize((cw, ch), Image.LANCZOS)
                    sheet.paste(im, ((k % 4) * cw, (k // 4) * ch), im)
                    k += 1
        sheet.save(PREV / "overlays_sheet.jpg", quality=90)
    (OUT / "roads_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
