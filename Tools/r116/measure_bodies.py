# -*- coding: utf-8 -*-
"""Measure raised-feature ground contact in map plane (uv) from the original art.

Template group (shared synthetic paving): per-uv-pixel paving template = median across
sprites where the median color is paving-palette; feature = pixel differs from template.
Custom-paving sprites: tightened palette classifier.
Frontier (min-u per v, min-v per u) is the ground contact of visible walls; RANSAC
fits axis-aligned wall-base lines (|slope| <= 0.35) to avoid roof-smear diagonals.
"""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "body"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678
HALF = 35.355339
RES = 0.025
PAD = 0.3
TPL_IDS = {"row_house", "stone_house", "r59_white_stone_cottage", "r60_seafood_restaurant", "coastal_restaurant",
           "r60_instrument_shop", "r60_clock_shop", "r60_dessert_house", "r60_ice_cream", "pottery_shop",
           "cafe", "flower_shop", "r60_vegetable_stall", "r60_flower_cart", "fish_shop"}


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def paving_like(rgb):
    r = rgb[..., 0].astype(np.int32); g = rgb[..., 1].astype(np.int32); b = rgb[..., 2].astype(np.int32)
    return (r >= 190) & (g >= 150) & (b >= 100) & (r - g >= 20) & (r - g <= 50) & (g - b >= 20) & (g - b <= 56) & (r - b <= 108)


def load_uv(it, grid):
    w, d = it["w"], it["d"]
    us, vs = grid
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    U, V = np.meshgrid(us, vs)
    SX = 600.0 + (U - V) * CELL
    SY = 1150.0 - (U + V) * HALF
    samp = cv2.remap(im, SX, SY, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    return dict(U=U, V=V, rgb=samp[:, :, :3], alpha=samp[:, :, 3] >= 128)


def is_tpl(it):
    return it["id"] in TPL_IDS


def build_template():
    # template grid sized for max 8x8
    us = np.arange(-PAD, 8 + PAD, RES, dtype=np.float32)
    vs = np.arange(-PAD, 8 + PAD, RES, dtype=np.float32)
    rs = []; ms = []
    for b in ("A", "B"):
        for it in VER["batches"][b]["files"]:
            if not is_tpl(it):
                continue
            g = load_uv(it, (us, vs))
            rs.append(g["rgb"].astype(np.float32)); ms.append(g["alpha"])
    R = np.stack(rs, axis=0)                       # (N,H,W,3)
    M = np.stack(ms, axis=0)                       # (N,H,W)
    R = np.where(M[..., None], R, np.nan)
    H, W = M.shape[1], M.shape[2]
    Rf = R.reshape(R.shape[0], H * W, 3)
    med = np.nanmedian(Rf, axis=0).reshape(H, W, 3)
    cnt = M.sum(axis=0)
    agree = (np.abs(Rf - med.reshape(1, H * W, 3)) < 18).all(axis=2).sum(axis=0).reshape(H, W) / np.maximum(cnt, 1)
    ok = (cnt >= 6) & (agree >= 0.55) & paving_like(med)
    tpl = np.where(ok[..., None], med, 255.0).astype(np.uint8)
    return us, vs, tpl, ok.astype(np.uint8) * 255


TPL = None


def to_uv(it):
    global TPL
    w, d = it["w"], it["d"]
    us = np.arange(-PAD, w + PAD, RES, dtype=np.float32)
    vs = np.arange(-PAD, d + PAD, RES, dtype=np.float32)
    g = load_uv(it, (us, vs))
    a = g["alpha"]
    if is_tpl(it):
        if TPL is None:
            TPL = build_template()
        tus, tvs, tpl, tok = TPL
        W = len(us); H = len(vs)
        tc = tpl[:H, :W].astype(np.int32); tm = tok[:H, :W] > 0
        diff = np.abs(g["rgb"].astype(np.int32) - tc).max(axis=2)
        paving = tm & (diff < 22)
        # fallback palette where template not valid
        paving = paving | (paving_like(g["rgb"]) & ~tm)
    else:
        paving = paving_like(g["rgb"])
    feat = a & ~paving
    U, V = g["U"], g["V"]
    inside = (U >= 0.55) & (U <= w - 0.55) & (V >= 0.55) & (V <= d - 0.55)
    F = (feat & inside).astype(np.uint8)
    F = cv2.morphologyEx(F, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    F = cv2.morphologyEx(F, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    n, lab, stats, _ = cv2.connectedComponentsWithStats(F, 8)
    keep = np.zeros_like(F)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 12:
            keep[lab == i] = 1
    F = keep
    return dict(U=U, V=V, F=F, rgb=g["rgb"], us=us, vs=vs, w=w, d=d, alpha=a)


def ransac_axis(xs, ys, iters=1500, tol=0.05, max_slope=0.12):
    """Fit a near-horizontal line y = a*x + c with long contiguous inlier run."""
    pts = np.stack([xs, ys], axis=1).astype(np.float64)
    if len(pts) < 8:
        return None
    rng = np.random.RandomState(1)
    best = (0, None)
    for _ in range(iters):
        i, j = rng.choice(len(pts), 2, replace=False)
        if abs(pts[i, 0] - pts[j, 0]) < 0.5:
            continue
        a = (pts[j, 1] - pts[i, 1]) / (pts[j, 0] - pts[i, 0])
        if abs(a) > max_slope:
            continue
        c = pts[i, 1] - a * pts[i, 0]
        res = np.abs(pts[:, 1] - (a * pts[:, 0] + c))
        k = np.where(res < tol)[0]
        if len(k) < 8:
            continue
        runs = []; s = k[0]; p = k[0]
        for q in k[1:]:
            if q - p > 3:
                runs.append((s, p)); s = q
            p = q
        runs.append((s, p))
        span = max(runs, key=lambda r: r[1] - r[0])
        idx = k[(k >= span[0]) & (k <= span[1])]
        # density bonus: count inliers over span length
        score = len(idx)
        if score > best[0]:
            best = (score, idx)
    if best[1] is None:
        return None
    P = pts[best[1]]
    A = np.stack([P[:, 0], np.ones(len(P))], axis=1)
    sol, *_ = np.linalg.lstsq(A, P[:, 1], rcond=None)
    a, c = float(sol[0]), float(sol[1])
    return dict(slope=a, intercept=c, x0=float(P[:, 0].min()), x1=float(P[:, 0].max()),
                n=int(len(P)), angle_deg=math.degrees(math.atan(a)))


def measure(it):
    G = to_uv(it)
    us, vs, F, w, d = G["us"], G["vs"], G["F"], G["w"], G["d"]
    col_cnt = F.sum(axis=0); row_cnt = F.sum(axis=1)
    good_c = col_cnt >= 3
    fu = us[good_c]; fv = np.array([vs[np.argmax(F[:, c] > 0)] for c in np.where(good_c)[0]])
    order = np.argsort(fu); fu, fv = fu[order], fv[order]
    fl = ransac_axis(fu, fv, max_slope=0.12)
    good_r = row_cnt >= 3
    lv = vs[good_r]; lu = np.array([us[np.argmax(F[r, :] > 0)] for r in np.where(good_r)[0]])
    order = np.argsort(lv); lv, lu = lv[order], lu[order]
    ll = ransac_axis(lv, lu, max_slope=0.12)
    res = {"file": it["file"], "id": it["id"], "batch": it["batch"], "o": it.get("o", 0), "v": it.get("v", ""),
           "logical": [w, d], "front_line": fl, "left_line": ll}
    if fl and ll:
        fl_in = np.abs(fv - (fl["slope"] * fu + fl["intercept"])) < 0.05
        ll_in = np.abs(lu - (ll["slope"] * lv + ll["intercept"])) < 0.05
        uA, uB = float(fu[fl_in].min()), float(fu[fl_in].max())
        vA, vB = float(lv[ll_in].min()), float(lv[ll_in].max())
        v0 = float(fl["slope"] * (uA + uB) / 2 + fl["intercept"])
        u0 = float(ll["slope"] * (vA + vB) / 2 + ll["intercept"])
        res.update(front_span=[round(uA, 3), round(uB, 3)], left_span=[round(vA, 3), round(vB, 3)],
                   u0=round(u0, 3), v0=round(v0, 3), u1=round(uB, 3), v1=round(vB, 3),
                   front_dev_deg=round(fl["angle_deg"], 3), left_dev_deg=round(ll["angle_deg"], 3),
                   body_rect=[round(u0, 3), round(v0, 3), round(uB, 3), round(vB, 3)])
    vis = cv2.cvtColor(G["rgb"], cv2.COLOR_RGB2BGR).copy()
    ov = vis.copy()
    ov[F > 0] = (0.45 * vis[F > 0] + 0.55 * np.array([0, 0, 220])).astype(np.uint8)
    def XY(u, v):
        return int(round((u + PAD) / RES)), int(round((v + PAD) / RES))
    if "body_rect" in res:
        u0, v0, u1, v1 = res["body_rect"]
        cv2.rectangle(ov, XY(u0, v0), XY(u1, v1), (255, 0, 255), 2)
    for c in np.where(good_c)[0]:
        cv2.circle(ov, (int(c), int(np.argmax(F[:, c] > 0))), 1, (255, 255, 0), -1)
    for r in np.where(good_r)[0]:
        cv2.circle(ov, (int(np.argmax(F[r, :] > 0)), int(r)), 1, (255, 255, 0), -1)
    cv2.putText(ov, "%s %s o%s %s  %dx%d" % (it["batch"], it["id"], it.get("o", 0), it.get("v", ""), w, d),
                (4, 16), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 0), 1, cv2.LINE_AA)
    tag = "%s_%s_o%s%s" % (it["batch"], it["id"], it.get("o", 0), ("_" + it["v"]) if (it["batch"] == "B" and it.get("v")) else "")
    cv2.imwrite(str(OUT / (tag + ".jpg")), ov, [cv2.IMWRITE_JPEG_QUALITY, 86])
    return res


def main():
    rows = []
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); it["batch"] = b
            r = measure(it)
            rows.append(r)
            print("%-36s %-6s body=%-32s F=%-7s L=%-7s tpl=%d" % (
                r["file"], "%dx%d" % tuple(r["logical"]), r.get("body_rect"),
                r.get("front_dev_deg"), r.get("left_dev_deg"), is_tpl(it)))
    json.dump(rows, open(ROOT / "Tools" / "r116" / "out" / "body_raw.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
