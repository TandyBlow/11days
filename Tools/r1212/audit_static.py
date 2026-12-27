# -*- coding: utf-8 -*-
"""R12.1.2 independent acceptance for 108 A/B static damage/ruin sprites against formal normal art."""
import csv, hashlib, json, math, os, sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
INP = ROOT / "_r1212_work" / "inputs" / "extracted"
OUT = HERE / "out"
CELL, HALF, AX, AY = 70.71067811865476, 35.35533905932738, 600.0, 1150.0
TOL_W = TOL_D = 0.05
TOL_CENTER, TOL_OVERFLOW = 0.15, 0.15
IOU_RECT, IOU_OPEN = 0.90, 0.75
RUIN_CENTER = 0.25
RUIN_INSIDE = 0.95

# sprite -> (batch, logical_w, logical_h, open, formal_normal_path)
A = {
    "r60_clock_shop_o0": (6, 4, False, "Assets/Resources/R60/Sprites/r60_clock_shop_o0.png"),
    "r60_clock_shop_o1": (6, 4, False, "Assets/Resources/R60/Sprites/r60_clock_shop_o1.png"),
    "r60_instrument_shop_o0": (6, 4, False, "Assets/Resources/R60/Sprites/r60_instrument_shop_o0.png"),
    "r60_instrument_shop_o1": (6, 4, False, "Assets/Resources/R60/Sprites/r60_instrument_shop_o1.png"),
    "r60_seafood_restaurant_o0": (8, 6, False, "Assets/Resources/R60/Sprites/r60_seafood_restaurant_o0.png"),
    "r60_seafood_restaurant_o1": (8, 6, False, "Assets/Resources/R60/Sprites/r60_seafood_restaurant_o1.png"),
    "villa_o0": (8, 8, False, "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png"),
    "courtyard_house_o0": (8, 8, False, "Assets/Resources/R53/Sprites/r53_warp04_8x8.png"),
    "flower_shop_v0_o0": (4, 4, False, "Assets/Resources/R56/Sprites/r56_flower_shop_v0_o0.png"),
    "flower_shop_v0_o1": (4, 4, False, "Assets/Resources/R56/Sprites/r56_flower_shop_v0_o1.png"),
    "flower_shop_v1_o0": (4, 4, False, "Assets/Resources/R56/Sprites/r56_flower_shop_v1_o0.png"),
    "flower_shop_v1_o1": (4, 4, False, "Assets/Resources/R56/Sprites/r56_flower_shop_v1_o1.png"),
    "flower_shop_v2_o0": (4, 4, False, "Assets/Resources/R56/Sprites/r56_flower_shop_v2_o0.png"),
    "flower_shop_v2_o1": (4, 4, False, "Assets/Resources/R56/Sprites/r56_flower_shop_v2_o1.png"),
    "r60_fish_stall_o0": (2, 2, True, "Assets/Resources/R60/Sprites/r60_fish_stall_o0_np.png"),
    "r60_fish_stall_o1": (2, 2, True, "Assets/Resources/R60/Sprites/r60_fish_stall_o1_np.png"),
    "cafe_v2_o0": (6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v2_o0.png"),
    "cafe_v2_o1": (6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v2_o1.png"),
    "r59_white_stone_cottage_o0": (4, 6, False, "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o0.png"),
    "r59_white_stone_cottage_o1": (6, 4, False, "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o1.png"),
    "fish_shop_v0_o0": (4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v0_o0.png"),
    "fish_shop_v0_o1": (4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v0_o1.png"),
    "harbor_hut_o0": (4, 4, False, "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png"),
    "coastal_restaurant_o0": (8, 6, False, "Assets/Art/TownArt/Sprite_Commercial_06_01.png"),
}
B = {
    "apartment_o0": (6, 6, False, "Assets/Resources/R116/Sprites/apartment.png"),
    "cafe_v0_o0": (6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v0_o0.png"),
    "cafe_v0_o1": (6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v0_o1.png"),
    "cafe_v1_o0": (6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v1_o0.png"),
    "cafe_v1_o1": (6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v1_o1.png"),
    "fish_shop_v1_o0": (4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v1_o0.png"),
    "fish_shop_v1_o1": (4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v1_o1.png"),
    "fish_shop_v2_o0": (4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v2_o0.png"),
    "fish_shop_v2_o1": (4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v2_o1.png"),
    "garden_cabin_o0": (6, 6, False, "Assets/Resources/R54/Sprites/r54_green_house_6x6.png"),
    "pottery_shop_o0": (6, 4, False, "Assets/Art/TownArt/Sprite_Commercial_05_01.png"),
    "r59_color_terrace_o0": (6, 6, False, "Assets/Resources/R59/Sprites/r59_color_terrace_o0.png"),
    "r59_color_terrace_o1": (6, 6, False, "Assets/Resources/R59/Sprites/r59_color_terrace_o1.png"),
    "r59_flower_vine_cabin_o0": (6, 6, False, "Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o0.png"),
    "r59_flower_vine_cabin_o1": (6, 6, False, "Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o1.png"),
    "r60_dessert_house_o0": (6, 6, False, "Assets/Resources/R60/Sprites/r60_dessert_house_o0.png"),
    "r60_dessert_house_o1": (6, 6, False, "Assets/Resources/R60/Sprites/r60_dessert_house_o1.png"),
    "r60_flower_cart_o0": (2, 2, True, "Assets/Resources/R60/Sprites/r60_flower_cart_o0_np.png"),
    "r60_flower_cart_o1": (2, 2, True, "Assets/Resources/R60/Sprites/r60_flower_cart_o1_np.png"),
    "r60_ice_cream_o0": (6, 6, False, "Assets/Resources/R60/Sprites/r60_ice_cream_o0.png"),
    "r60_ice_cream_o1": (6, 6, False, "Assets/Resources/R60/Sprites/r60_ice_cream_o1.png"),
    "r60_lemonade_cart_o0": (2, 2, True, "Assets/Resources/R60/Sprites/r60_lemonade_cart_o0_np.png"),
    "r60_lemonade_cart_o1": (2, 2, True, "Assets/Resources/R60/Sprites/r60_lemonade_cart_o1_np.png"),
    "r60_vegetable_stall_o0": (2, 2, True, "Assets/Resources/R60/Sprites/r60_vegetable_stall_o0_np.png"),
    "r60_vegetable_stall_o1": (2, 2, True, "Assets/Resources/R60/Sprites/r60_vegetable_stall_o1_np.png"),
    "r60_wine_bar_o0": (6, 6, False, "Assets/Resources/R60/Sprites/r60_wine_bar_o0.png"),
    "r60_wine_bar_o1": (6, 6, False, "Assets/Resources/R60/Sprites/r60_wine_bar_o1.png"),
    "row_house_o0": (8, 4, False, "Assets/Art/TownArt/Sprite_Resident_04_01.png"),
    "stilt_house_o0": (4, 4, False, "Assets/Art/TownArt/Sprite_Resident_02_01.png"),
    "stone_house_o0": (4, 6, False, "Assets/Art/TownArt/Sprite_Resident_03_01.png"),
}
SPECS = {"A": A, "B": B}


def load_fit_map():
    vf = json.load(open(ROOT / "Assets/Resources/R115/visual_fit.json", encoding="utf-8"))
    by = {e["id"]: e for e in vf["entries"]}
    for e in vf.get("variants", []):
        by[e["id"]] = e
    mp = {}
    for batch, specs in SPECS.items():
        for sprite in specs:
            o = 1 if sprite.endswith("_o1") else 0
            stem = sprite[:-3] if sprite.endswith(("_o0", "_o1")) else sprite
            if stem.startswith(("flower_shop_v", "fish_shop_v", "cafe_v")):
                vid = stem
            else:
                vid = stem
            exact = vid in by
            e = by.get(vid)
            if e is None:
                e = by.get(stem.split("_v")[0])
            if e is None:
                mp[sprite] = (1.0, 0.0, 0.0, None); continue
            sfx = "1" if o == 1 else ""
            sc = float(e.get("scale" + sfx, e.get("scale", 1.0)) or 1.0)
            dx = float(e.get("dx" + sfx, e.get("dx", 0.0)) or 0.0)
            dy = float(e.get("dy" + sfx, e.get("dy", 0.0)) or 0.0)
            du = 3.5355339 * dx + 7.0710678 * dy
            dv = 7.0710678 * dy - 3.5355339 * dx
            gp = e.get("groundPoly" + ("0" if o == 0 else "1")) if exact else None
            poly = [(float(gp[i]), float(gp[i + 1])) for i in range(0, len(gp), 2)] if gp else None
            mp[sprite] = (sc, du, dv, poly)
    return mp


FIT_MAP = load_fit_map()


def sha_file(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def load_rgba(p):
    return np.array(Image.open(p).convert("RGBA"))


def px2uv(x, y):
    return (((x - AX) / CELL + (AY - y) / HALF) / 2.0, ((AY - y) / HALF - (x - AX) / CELL) / 2.0)


def contour(mask):
    xs, ys = [], []
    for x in range(mask.shape[1]):
        yy = np.where(mask[:, x])[0]
        if len(yy):
            xs.append(x)
            ys.append(int(yy.max()))
    return np.array(xs), np.array(ys)


def fit_side(x, y, fx, side):
    sel = (x <= fx) if side < 0 else (x >= fx)
    xs = x[sel].astype(float); ys = y[sel].astype(float)
    if len(xs) < 12:
        return np.empty((0, 2))
    lo, hi = (0.2, 0.85) if side < 0 else (-0.85, -0.2)
    rng = np.random.default_rng(421 if side < 0 else 422)
    best = None
    n = len(xs)
    for _ in range(500):
        i, j = rng.integers(0, n, 2)
        dx = xs[j] - xs[i]
        if abs(dx) < 40.0: continue
        m = (ys[j] - ys[i]) / dx
        if not (lo <= m <= hi): continue
        b = ys[i] - m * xs[i]
        inl = np.abs(ys - (m * xs + b)) <= 2.5
        cnt = int(inl.sum())
        if best is None or cnt > best[0]:
            best = (cnt, inl)
    if best is None or best[0] < 12:
        return np.empty((0, 2))
    inl = best[1]
    for _ in range(3):
        m, b = np.polyfit(xs[inl], ys[inl], 1)
        inl = np.abs(ys - (m * xs + b)) <= 3.0
        if inl.sum() < 12: break
    return np.stack([xs[inl], ys[inl]], axis=1)


def quad_from_mask(mask):
    x, y = contour(mask)
    if len(x) < 20:
        return None, "no_contour"
    ym = y.max(); bm = x[y >= ym - 1]; fx = int(round(bm.mean()))
    L = fit_side(x, y, fx, -1); R = fit_side(x, y, fx, 1)
    if len(L) < 12 or len(R) < 12:
        return None, "short_side"
    mL, bL = np.polyfit(L[:, 0], L[:, 1], 1)
    mR, bR = np.polyfit(R[:, 0], R[:, 1], 1)
    if abs(mL - mR) < 1e-6 or not (0.15 < mL < 0.85) or not (-0.85 < mR < -0.15):
        return None, "side_slope"
    Fx = (bR - bL) / (mL - mR); Fy = mL * Fx + bL
    Lx = float(L[:, 0].min()); Ly = mL * Lx + bL
    Rx = float(R[:, 0].max()); Ry = mR * Rx + bR
    if not (0 <= Fx < mask.shape[1] and 0 <= Fy < mask.shape[0]):
        return None, "front_outside"
    Fu, Fv = px2uv(Fx, Fy); Lu, Lv = px2uv(Lx, Ly); Ru, Rv = px2uv(Rx, Ry)
    Bu, Bv = Lu + Ru - Fu, Lv + Rv - Fv
    quad = [(Fu, Fv), (Ru, Rv), (Bu, Bv), (Lu, Lv)]
    return {"quad": quad, "F": (Fx, Fy), "L": (Lx, Ly), "R": (Rx, Ry), "mL": mL, "mR": mR}, ""


def poly_area(p):
    if len(p) < 3: return 0.0
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return abs(s) * 0.5


def apply_tf(points, tf):
    sc, du, dv = tf
    return [(u * sc + du, v * sc + dv) for u, v in points]


def quad_iou(a, b):
    inter = clip_poly(a, b)
    ai = poly_area(inter)
    return ai / max(1e-9, poly_area(a) + poly_area(b) - ai)


def clip_poly(subject, clip):
    def inside(p, a, b):
        return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= 0

    def inter(p1, p2, a, b):
        x1, y1 = p1; x2, y2 = p2; x3, y3 = a; x4, y4 = b
        den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
        if abs(den) < 1e-12: return p2
        t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
        return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))

    out = list(subject)
    for i in range(len(clip)):
        a = clip[i]; b = clip[(i + 1) % len(clip)]
        inp = out; out = []
        if not inp: break
        s = inp[-1]
        for e in inp:
            if inside(e, a, b):
                if not inside(s, a, b): out.append(inter(s, e, a, b))
                out.append(e)
            elif inside(s, a, b):
                out.append(inter(s, e, a, b))
            s = e
    return out


def rect_metrics(quad, wl, hl, iou_min):
    us = [q[0] for q in quad]; vs = [q[1] for q in quad]
    u0, v0, u1, v1 = min(us), min(vs), max(us), max(vs)
    W = u1 - u0; D = v1 - v0
    center = math.hypot((u0 + u1) * 0.5 - wl * 0.5, (v0 + v1) * 0.5 - hl * 0.5)
    ov = max(0.0, -u0, u1 - wl, -v0, v1 - hl)
    inter = clip_poly(quad, [(0.0, 0.0), (wl, 0.0), (wl, hl), (0.0, hl)])
    ai = poly_area(inter); ap = poly_area(quad); al = float(wl * hl)
    iou = ai / (ap + al - ai) if ap + al - ai > 1e-9 else 0.0
    return dict(W=W, D=D, werr=(W - wl) / wl, derr=(D - hl) / hl, center=center, ov=ov, iou=iou,
                u0=u0, v0=v0, u1=u1, v1=v1)


def rect_pass(m, iou_min):
    return (abs(m["werr"]) <= TOL_W + 1e-9 and abs(m["derr"]) <= TOL_D + 1e-9
            and m["center"] <= TOL_CENTER + 1e-9 and m["ov"] <= TOL_OVERFLOW + 1e-9
            and m["iou"] >= iou_min - 1e-9)


def lsd_axes(rgba):
    a = rgba[:, :, 3]
    rgb = rgba[:, :, :3].astype(float) * (a[:, :, None] / 255.0) + 255.0 * (1.0 - a[:, :, None] / 255.0)
    gray = cv2.cvtColor(rgb.astype("uint8"), cv2.COLOR_RGB2GRAY)
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(gray)[0]
    fams = {"u": [], "v": []}
    if lines is None:
        return {"u_n": 0, "v_n": 0, "u_strong_n": 0, "v_strong_n": 0, "u_worst": None, "v_worst": None}
    for l in lines.reshape(-1, 4):
        x1, y1, x2, y2 = [float(t) for t in l]
        dx, dy = x2 - x1, y2 - y1; L = math.hypot(dx, dy)
        if L < 40.0: continue
        mx, my = int((x1 + x2) * 0.5), int((y1 + y2) * 0.5)
        if not (0 <= my < a.shape[0] and 0 <= mx < a.shape[1] and a[my, mx] >= 128): continue
        du = (dx / CELL - dy / HALF) / 2.0; dv = (-dx / CELL - dy / HALF) / 2.0
        ang = math.degrees(math.atan2(dv, du))
        if du < 0: ang = ang - 180.0 if ang > 0 else ang + 180.0
        if abs(ang) <= 45.0: fam, dev = "u", ang
        else: fam, dev = "v", ang - 90.0 if ang >= 0 else ang + 90.0
        if abs(dev) <= 10.0: fams[fam].append((L, dev))
    out = {}
    for k in ("u", "v"):
        f = fams[k]; strong = [s for s in f if s[0] >= 70.0]
        out[k + "_n"] = len(f); out[k + "_strong_n"] = len(strong)
        out[k + "_worst"] = round(max(abs(s[1]) for s in strong), 3) if strong else None
        if strong:
            vals = np.array([s[1] for s in strong]); w = np.array([s[0] for s in strong])
            o = np.argsort(vals); c = np.cumsum(w[o])
            out[k + "_wmed"] = round(float(vals[o][np.searchsorted(c, c[-1] * 0.5)]), 3)
        else: out[k + "_wmed"] = None
    return out


def orb_identity(norm_rgba, state_rgba):
    def prep(im):
        a = im[:, :, 3:4].astype(float) / 255.0
        rgb = (im[:, :, :3].astype(float) * a + 255.0 * (1 - a)).astype("uint8")
        return cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
    g1, g2 = prep(norm_rgba), prep(state_rgba)
    orb = cv2.ORB_create(1200, 1.2)
    k1, d1 = orb.detectAndCompute(g1, None); k2, d2 = orb.detectAndCompute(g2, None)
    if d1 is None or d2 is None or len(k1) < 8 or len(k2) < 8:
        return {"orb_matches": 0, "orb_h_inliers": 0}
    bf = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=True)
    ms = bf.match(d1, d2)
    ms = [m for m in ms if m.distance < 48]
    if len(ms) < 6:
        return {"orb_matches": len(ms), "orb_h_inliers": 0}
    p1 = np.float32([k1[m.queryIdx].pt for m in ms]).reshape(-1, 1, 2)
    p2 = np.float32([k2[m.trainIdx].pt for m in ms]).reshape(-1, 1, 2)
    H, mask = cv2.findHomography(p1, p2, cv2.RANSAC, 6.0)
    inl = int(mask.sum()) if mask is not None else 0
    return {"orb_matches": len(ms), "orb_h_inliers": inl}


def comp_stats(mask):
    n, lab, st, cent = cv2.connectedComponentsWithStats(mask.astype("uint8"), 8)
    comps = []
    for i in range(1, n):
        x, y, w, h, area = [int(v) for v in st[i]]
        comps.append({"x": x, "y": y, "w": w, "h": h, "area": area, "bottom": y + h - 1})
    return comps


def edge_stats(rgba, mask):
    a = rgba[:, :, 3]
    opaque = mask
    b = cv2.dilate(opaque.astype("uint8"), np.ones((3, 3), np.uint8)) > 0
    edge = opaque & ~cv2.erode(opaque.astype("uint8"), np.ones((3, 3), np.uint8)).astype(bool)
    if not edge.any(): return {"edge_lum_mean": 0.0, "white_edge_px": 0, "dark_edge_px": 0}
    rgb = rgba[:, :, :3].astype(float)
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    ev = lum[edge]
    return {"edge_lum_mean": round(float(ev.mean()), 1), "edge_px": int(edge.sum()), "white_edge_px": int((ev > 240).sum()), "dark_edge_px": int((ev < 40).sum())}


def measure_one(batch, name, spec, state, state_path=None):
    wl, hl, is_open, norm_path = spec
    norm = load_rgba(ROOT / norm_path)
    state_path = Path(state_path) if state_path else (INP / batch / state / (name + ".png"))
    im = load_rgba(state_path)
    mask_n = norm[:, :, 3] >= 128
    mask_s = im[:, :, 3] >= 128
    tf_full = FIT_MAP.get(name, (1.0, 0.0, 0.0, None))
    tf = tf_full[:3]
    nq, nq_err = quad_from_mask(mask_n)
    sq, sq_err = quad_from_mask(mask_s)
    if nq:
        nq = dict(nq); nq["quad"] = apply_tf(nq["quad"], tf); nq["F"] = apply_tf([nq["F"]], tf)[0]
    if sq:
        sq = dict(sq); sq["quad"] = apply_tf(sq["quad"], tf); sq["F"] = apply_tf([sq["F"]], tf)[0]
        rec_base = max(abs(math.degrees(math.atan(sq["mL"]) - math.atan(0.5))),
                       abs(math.degrees(math.atan(sq["mR"]) - math.atan(-0.5))))
    else:
        rec_base = None
    if tf_full[3]:
        nq = dict(nq or {}); nq["quad"] = apply_tf(tf_full[3], tf); nq["F"] = nq["quad"][0]
    rec = {
        "batch": batch, "sprite": name, "state": state, "formal_normal": norm_path,
        "input_file": str(state_path.resolve().relative_to(ROOT.resolve())).replace(os.sep, "/"),
        "input_sha256": sha_file(state_path), "input_rgba_sha256": hashlib.sha256(im.tobytes()).hexdigest(),
        "normal_sha256": sha_file(ROOT / norm_path), "normal_rgba_sha256": hashlib.sha256(norm.tobytes()).hexdigest(),
        "logical_w": wl, "logical_h": hl, "open_stall": is_open, "iou_min": IOU_OPEN if is_open else IOU_RECT,
        "size": f"{im.shape[1]}x{im.shape[0]}", "alpha_px": int(mask_s.sum()),
        "normal_alpha_px": int(mask_n.sum()), "alpha_area_ratio": round(float(mask_s.sum()) / max(1, int(mask_n.sum())), 4),
        "vf_scale": round(tf[0], 6), "vf_du": round(tf[1], 4), "vf_dv": round(tf[2], 4),
        "base_edge_worst_deg": round(rec_base, 3) if rec_base is not None else None,
    }
    for tag, mask in (("normal", mask_n), ("state", mask_s)):
        ys, xs = np.where(mask)
        rec[tag + "_bbox"] = f"{xs.min()}-{xs.max()}/{ys.min()}-{ys.max()}" if len(xs) else ""
        rec[tag + "_bbox_w"] = int(xs.max() - xs.min() + 1) if len(xs) else 0
        rec[tag + "_bbox_h"] = int(ys.max() - ys.min() + 1) if len(xs) else 0
    rec["inter_alpha_iou"] = round(float((mask_n & mask_s).sum()) / max(1, int((mask_n | mask_s).sum())), 4)
    rec["bbox_height_ratio"] = round(rec["state_bbox_h"] / max(1, rec["normal_bbox_h"]), 4)
    rec["bbox_top_shift_px"] = (int(rec["normal_bbox"].split("/")[1].split("-")[0]) - int(rec["state_bbox"].split("/")[1].split("-")[0])) if rec["state_bbox"] and rec["normal_bbox"] else None
    # identity
    rec.update(orb_identity(norm, im))
    # normal ground metrics
    if nq:
        nm = rect_metrics(nq["quad"], wl, hl, rec["iou_min"])
        rec["normal_ground_werr_pct"] = round(nm["werr"] * 100, 2)
        rec["normal_ground_derr_pct"] = round(nm["derr"] * 100, 2)
        rec["normal_ground_center"] = round(nm["center"], 4)
        rec["normal_ground_overflow"] = round(nm["ov"], 4)
        rec["normal_ground_iou"] = round(nm["iou"], 4)
    # lsd
    rec.update({"state_" + k: v for k, v in lsd_axes(im).items()})
    rec.update(edge_stats(im, mask_s))
    rec["dark_edge_ratio"] = round(rec["dark_edge_px"] / max(1, rec.get("edge_px", 0)), 4)
    recs = comp_stats(mask_s)
    large = sorted([c for c in recs if c["area"] >= 200], key=lambda c: -c["area"])
    rec["component_count"] = len(recs)
    rec["large_component_count"] = len(large)
    rec["largest_component_px"] = large[0]["area"] if large else 0
    rec["small_stray_components"] = sum(1 for c in recs if c["area"] < 50)
    rec["large_component_bboxes"] = ";".join(f"{c['x']},{c['y']},{c['w']},{c['h']}:{c['area']}" for c in large[:6])
    # ground-contact connected components: touch bottom contour (within 10px above per column)
    lower = np.full(mask_s.shape[1], -1, np.int32)
    for x in range(mask_s.shape[1]):
        yy = np.where(mask_s[:, x])[0]
        if len(yy): lower[x] = yy.max()
    grounded_mask = np.zeros_like(mask_s)
    for x in range(mask_s.shape[1]):
        if lower[x] >= 0: grounded_mask[max(0, lower[x] - 10):lower[x] + 1, x] = True
    n, lab = cv2.connectedComponents(mask_s.astype("uint8"), 8)
    touch = set(np.unique(lab[grounded_mask])) - {0}
    grounded_area = 0; float_comps = []
    for i in range(1, n):
        area = int((lab == i).sum())
        ys, xs = np.where(lab == i)
        if i in touch: grounded_area += area
        elif area >= 80:
            float_comps.append({"area": area, "bbox": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]})
    rec["grounded_component_ratio"] = round(grounded_area / max(1, int(mask_s.sum())), 4)
    rec["ungrounded_component_count"] = len(float_comps)
    rec["ungrounded_component_px"] = sum(c["area"] for c in float_comps)
    rec["floating_suspect"] = bool(float_comps and max(c["area"] for c in float_comps) >= max(120, mask_s.sum() * 0.006))
    # ruin ground hull from lower contour
    xs = np.where(lower >= 0)[0]
    pts = []
    for x in xs:
        u, v = px2uv(float(x), float(lower[x]))
        us_, vs_ = u * tf[0] + tf[1], v * tf[0] + tf[2]
        pts.append((us_, vs_))
    hull_area = 0.0; inside_frac = 0.0; center = None; ovl = None; adj = None
    if len(pts) >= 20:
        hull = cv2.convexHull(np.float32(pts).reshape(-1, 1, 2)).reshape(-1, 2)
        hull = [(float(p[0]), float(p[1])) for p in hull]
        hull_area = poly_area(hull)
        inter = clip_poly(hull, [(0.0, 0.0), (wl, 0.0), (wl, hl), (0.0, hl)])
        inside_frac = poly_area(inter) / hull_area if hull_area > 1e-9 else 0.0
        us = [p[0] for p in hull]; vs = [p[1] for p in hull]
        center = math.hypot((min(us) + max(us)) * 0.5 - wl * 0.5, (min(vs) + max(vs)) * 0.5 - hl * 0.5)
        ovl = {"left": max(0.0, -min(us)), "right": max(0.0, max(us) - wl), "front": max(0.0, -min(vs)), "back": max(0.0, max(vs) - hl)}
        # max ground overlap with a same-size neighbour placed flush on each side
        adj = 0.0
        for rect in ([(wl, 0), (2 * wl, 0), (2 * wl, hl), (wl, hl)],
                     [(-wl, 0), (0, 0), (0, hl), (-wl, hl)],
                     [(0, hl), (wl, hl), (wl, 2 * hl), (0, 2 * hl)],
                     [(0, -hl), (wl, -hl), (wl, 0), (0, 0)]):
            adj = max(adj, poly_area(clip_poly(hull, rect)))
    rec.update({
        "hull_area_cells2": round(hull_area, 4), "ruin_ground_area_ratio": round(hull_area / max(1e-9, wl * hl), 4),
        "ruin_inside_fraction": round(inside_frac, 4), "ruin_center_err": round(center, 4) if center is not None else None,
        "ruin_overflow_left": round(ovl["left"], 4) if ovl else None, "ruin_overflow_right": round(ovl["right"], 4) if ovl else None,
        "ruin_overflow_front": round(ovl["front"], 4) if ovl else None, "ruin_overflow_back": round(ovl["back"], 4) if ovl else None,
        "ruin_adjacent_overlap_cells2": round(adj, 4) if adj is not None else None,
        "ruin_adjacent_major_cells2": round(adj, 4) if (adj is not None and (adj > 0.25 or (ovl and max(ovl.values()) > 0.25))) else 0.0,
        "ruin_overflow_max": round(max(ovl.values()), 4) if ovl else None,
    })
    # color variance / blank diamond heuristic
    op = im[mask_s][:, :3].astype(float)
    rec["opaque_rgb_std"] = round(float(op.std()), 1) if len(op) else 0.0
    rec["blank_base_suspect"] = bool(len(op) and op.std() < 16.0 and rec["alpha_area_ratio"] > 0.35)
    rec["intact_roof_suspect"] = bool(state == "ruin" and rec["inter_alpha_iou"] > 0.88 and rec["orb_h_inliers"] >= 25)
    rec["residual_normal_silhouette"] = bool(state == "ruin" and rec["inter_alpha_iou"] > 0.85)
    # damage orientation/ground
    rec["ground_fit"] = "ok" if sq else sq_err
    if sq:
        m = rect_metrics(sq["quad"], wl, hl, rec["iou_min"])
        rec.update({"ground_W": round(m["W"], 4), "ground_D": round(m["D"], 4),
                    "ground_werr_pct": round(m["werr"] * 100, 2), "ground_derr_pct": round(m["derr"] * 100, 2),
                    "ground_center_err": round(m["center"], 4), "ground_overflow": round(m["ov"], 4),
                    "ground_iou": round(m["iou"], 4), "ground_passes": bool(rect_pass(m, rec["iou_min"]))})
        if nq:
            nm2 = rect_metrics(nq["quad"], wl, hl, rec["iou_min"])
            rec["normal_ground_werr_pct"] = round(nm2["werr"] * 100, 2)
            rec["normal_ground_derr_pct"] = round(nm2["derr"] * 100, 2)
            rec["normal_ground_center"] = round(nm2["center"], 4)
            rec["normal_ground_overflow"] = round(nm2["ov"], 4)
            rec["normal_ground_iou"] = round(nm2["iou"], 4)
            su = [q[0] for q in sq["quad"]]; sv = [q[1] for q in sq["quad"]]
            nu = [q[0] for q in nq["quad"]]; nv = [q[1] for q in nq["quad"]]
            rec["rel_center_err"] = round(math.hypot((min(su)+max(su))*.5-(min(nu)+max(nu))*.5,
                                                     (min(sv)+max(sv))*.5-(min(nv)+max(nv))*.5), 4)
            rec["rel_werr_pct"] = round(((max(su)-min(su))/(max(nu)-min(nu)) - 1) * 100, 2)
            rec["rel_derr_pct"] = round(((max(sv)-min(sv))/(max(nv)-min(nv)) - 1) * 100, 2)
            rec["rel_edge_delta"] = round(max(abs(min(su)-min(nu)), abs(max(su)-max(nu)),
                                              abs(min(sv)-min(nv)), abs(max(sv)-max(nv))), 4)
            rec["rel_iou"] = round(quad_iou(sq["quad"], nq["quad"]), 4)
            fu, fv = sq["quad"][0]; nfu, nfv = nq["quad"][0]
            rec["ground_front_shift_cells"] = round(math.hypot(fu - nfu, fv - nfv), 4)
        else:
            rec["ground_front_shift_cells"] = None
    else:
        rec["ground_passes"] = False
    # wall angle
    un = rec.get("state_u_strong_n", 0) or 0; vn = rec.get("state_v_strong_n", 0) or 0
    uw = rec.get("state_u_wmed"); vw = rec.get("state_v_wmed")
    if un >= 1 and vn >= 1 and uw is not None and vw is not None:
        rec["wall_worst_deg"] = max(abs(uw), abs(vw))
        rec["wall_orientation"] = "aligned" if rec["wall_worst_deg"] <= 5.0 else "misaligned"
    else:
        rec["wall_worst_deg"] = None
        rec["wall_orientation"] = "insufficient_evidence"
    # decisions
    reasons = []
    if state == "damage":
        if not sq: reasons.append("ground_fit_" + sq_err)
        if not rec.get("ground_passes"): reasons.append("ground_threshold")
        if rec["wall_orientation"] == "insufficient_evidence": reasons.append("wall_insufficient_evidence")
        elif rec["wall_orientation"] == "misaligned": reasons.append("wall_angle_gt5")
        if rec.get("ground_front_shift_cells") is not None and rec["ground_front_shift_cells"] > TOL_CENTER: reasons.append("front_shift_gt0.15")
        if rec["bbox_height_ratio"] > 1.06: reasons.append("height_growth_gt6pct")
        if rec["alpha_area_ratio"] > 1.20: reasons.append("mass_growth_gt20pct")
        if rec["white_edge_px"] > 120 or rec["dark_edge_px"] > 200: reasons.append("edge_artifact")
        if rec["orb_h_inliers"] < 6: reasons.append("identity_weak_orb")
        if rec["floating_suspect"]: reasons.append("floating_suspect")
    else:
        if not sq: reasons.append("ground_fit_" + sq_err)
        if not (len(pts) >= 20): reasons.append("hull_insufficient")
        if rec["ruin_inside_fraction"] < RUIN_INSIDE: reasons.append("inside_lt95")
        if rec["ruin_center_err"] is not None and rec["ruin_center_err"] > RUIN_CENTER: reasons.append("center_gt0.25")
        if rec["ruin_adjacent_overlap_cells2"] is not None and rec["ruin_adjacent_overlap_cells2"] > 0.01: reasons.append("adjacent_overlap")
        if rec["ruin_ground_area_ratio"] < 0.03: reasons.append("too_small")
        if rec["ruin_ground_area_ratio"] > 1.10: reasons.append("too_large")
        if rec["floating_suspect"]: reasons.append("floating_suspect")
        if rec["blank_base_suspect"]: reasons.append("blank_base_suspect")
        if rec["intact_roof_suspect"]: reasons.append("intact_roof_suspect")
        if rec["residual_normal_silhouette"]: reasons.append("residual_normal_silhouette")
        if rec["bbox_height_ratio"] > 1.06: reasons.append("height_growth_gt6pct")
        if rec["orb_h_inliers"] < 3: reasons.append("identity_weak_orb")
    if rec["input_sha256"] == rec["normal_sha256"]:
        reasons.append("identical_to_normal")
    rec["reasons"] = ";".join(reasons)
    if not reasons:
        rec["decision"] = "passed"
    elif any(r in ("ground_fit_no_contour", "ground_fit_short_side", "ground_fit_side_slope", "hull_insufficient", "wall_insufficient_evidence") for r in reasons):
        rec["decision"] = "insufficient_evidence"
    else:
        rec["decision"] = "needs_art_rework"
    return rec


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = []
    for batch, specs in SPECS.items():
        for name, spec in specs.items():
            for state in ("damage", "ruin"):
                rec = measure_one(batch, name, spec, state)
                rows.append(rec)
                print(f"{batch} {name:30s} {state:6s} {rec['decision']:22s} fit={rec.get('ground_fit')} "
                      f"W{rec.get('ground_werr_pct')} D{rec.get('ground_derr_pct')} c{rec.get('ground_center_err')} "
                      f"ov{rec.get('ground_overflow')} iou{rec.get('ground_iou')} wall={rec['wall_orientation']}/{rec['wall_worst_deg']} "
                      f"area{rec['ruin_ground_area_ratio']} in{rec['ruin_inside_fraction']} ctr{rec['ruin_center_err']} "
                      f"adj{rec['ruin_adjacent_overlap_cells2']} orb{rec['orb_h_inliers']} | {rec['reasons']}")
    cols = []
    for r in rows:
        for k in r:
            if k not in cols: cols.append(k)
    with open(OUT / "R1212_static_audit_all.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=cols); w.writeheader(); w.writerows(rows)
    for state in ("damage", "ruin"):
        sub = [r for r in rows if r["state"] == state]
        with open(OUT / ("R1212_" + state + "_audit.csv"), "w", newline="", encoding="utf-8-sig") as fh:
            w = csv.DictWriter(fh, fieldnames=cols); w.writeheader(); w.writerows(sub)
    from collections import Counter
    print("COUNTS", Counter((r["batch"], r["state"], r["decision"]) for r in rows))
    print("TOTAL", Counter(r["decision"] for r in rows))


if __name__ == "__main__":
    main()
