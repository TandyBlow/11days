# -*- coding: utf-8 -*-
"""Measure the visible plot/paving outline of each new sprite from its alpha contour."""
import json, math, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
CELL = 70.710678
HALF = 35.355339
ISO = math.degrees(math.atan(0.5))


def px_to_uv(x, y):
    return (((x - 600.0) / CELL + (1150.0 - y) / HALF) / 2.0,
            ((1150.0 - y) / HALF - (x - 600.0) / CELL) / 2.0)


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def contour_pts(alpha):
    """Ordered outer boundary points of alpha>=128 (8-connected) sampled from mask edges."""
    m = (alpha >= 128).astype(np.uint8)
    # boundary pixels
    er = m.copy()
    import cv2
    er = cv2.erode(m, np.ones((3, 3), np.uint8))
    ys, xs = np.where((m > 0) & (er == 0))
    return xs.astype(np.float64), ys.astype(np.float64)


def line_fit(xs, ys, iters=200, tol=1.5):
    """Robust total-least-squares line fit, returns angle (deg, image coords), rho, endpoint params."""
    pts = np.stack([xs, ys], axis=1)
    if len(pts) < 10:
        return None
    rng = np.random.RandomState(0)
    best = None
    for _ in range(iters):
        i, j = rng.choice(len(pts), 2, replace=False)
        p, q = pts[i], pts[j]
        d = q - p
        n = math.hypot(d[0], d[1])
        if n < 20:
            continue
        nx, ny = -d[1] / n, d[0] / n
        dist = np.abs((pts[:, 0] - p[0]) * nx + (pts[:, 1] - p[1]) * ny)
        inl = dist < tol
        if best is None or inl.sum() > best[0]:
            best = (int(inl.sum()), inl)
    if best is None:
        return None
    P = pts[best[1]]
    if len(P) < 10:
        return None
    c = P.mean(axis=0)
    u, s, vt = np.linalg.svd(P - c)
    d = vt[0]
    if d[0] < 0:
        d = -d
    ang = math.degrees(math.atan2(d[1], d[0]))
    return dict(angle=round(ang, 3), c=[round(float(c[0]), 2), round(float(c[1]), 2)],
                dir=[round(float(d[0]), 5), round(float(d[1]), 5)], n=int(len(P)),
                tmin=round(float(((P - c) @ d).min()), 1), tmax=round(float(((P - c) @ d).max()), 1))


def measure(it):
    im = Image.open(it["src"]).convert("RGBA")
    a = np.array(im)
    alpha = a[:, :, 3]
    xs, ys = contour_pts(alpha)
    # extreme points (average of pixels within 2px of extreme)
    def avg_extreme(mask_fn, val, arr):
        m = mask_fn(arr, val)
        return float(arr[m].mean())
    x_imin = xs.min(); x_imax = xs.max(); y_imax = ys.max()
    # front corner: pixels near bottom-most
    fm = ys >= y_imax - 1.5
    fx, fy = xs[fm].mean(), ys[fm].mean()
    lm = xs <= x_imin + 1.5
    lx, ly = xs[lm].mean(), ys[lm].mean()
    rm = xs >= x_imax - 1.5
    rx, ry = xs[rm].mean(), ys[rm].mean()
    fu, fv = px_to_uv(fx, fy)
    lu, lv = px_to_uv(lx, ly)
    ru, rv = px_to_uv(rx, ry)
    out = dict(file=it["file"], id=it["id"], o=it.get("o", 0), v=it.get("v", ""),
               logical=[it["w"], it["d"]],
               front_px=[round(fx, 1), round(fy, 1)], front_uv=[round(fu, 4), round(fv, 4)],
               left_px=[round(lx, 1), round(ly, 1)], left_uv=[round(lu, 4), round(lv, 4)],
               right_px=[round(rx, 1), round(ry, 1)], right_uv=[round(ru, 4), round(rv, 4)])
    # fit front-left edge: contour points between front & left, in pixel space around expected line
    def fit_edge(p0, p1, expect_ang):
        # p0 front, p1 left/right; select contour points within 25px of segment p0-p1 (excluding 30px ends)
        p0 = np.array(p0); p1 = np.array(p1)
        d = p1 - p0; L = np.linalg.norm(d); d = d / L
        rel = np.stack([xs - p0[0], ys - p0[1]], axis=1)
        t = rel @ d
        n = np.abs(rel[:, 0] * (-d[1]) + rel[:, 1] * d[0])
        sel = (t > 35) & (t < L - 35) & (n < 14)
        if sel.sum() < 20:
            return None
        return line_fit(xs[sel], ys[sel])
    out["edge_left"] = fit_edge((fx, fy), (lx, ly), ISO)
    out["edge_right"] = fit_edge((fx, fy), (rx, ry), -ISO)
    # intersections -> front corner refined; then corners from extremes projected
    if out["edge_left"] and out["edge_right"]:
        # line: c + t*dir
        cl = np.array(out["edge_left"]["c"]); dl = np.array(out["edge_left"]["dir"])
        cr = np.array(out["edge_right"]["c"]); dr = np.array(out["edge_right"]["dir"])
        A = np.array([dl, -dr]).T
        try:
            t = np.linalg.solve(A, cr - cl)
            p = cl + t[0] * dl
            u, v = px_to_uv(p[0], p[1])
            out["front_fit_uv"] = [round(u, 4), round(v, 4)]
        except Exception:
            pass
    # angles in map plane: expected +ISO for left edge (+v constant u), -ISO for right edge (+u constant v)
    for k, exp in (("edge_left", ISO), ("edge_right", -ISO)):
        e = out.get(k)
        if e:
            e["dev_deg"] = round(e["angle"] - exp, 3)
    return out


def main():
    rows = []
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            r = measure(it)
            r["batch"] = b
            rows.append(r)
    json.dump(rows, open(ROOT / "_r116" / "plot_measure_raw.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("%-38s %-8s %-22s %-22s %-22s %s" % ("file", "logical", "front_uv", "left_uv", "right_uv", "devL/devR"))
    for r in rows:
        print("%-38s %-8s %-22s %-22s %-22s %s / %s" % (
            r["file"], "%dx%d" % tuple(r["logical"]), r["front_uv"], r["left_uv"], r["right_uv"],
            r["edge_left"]["dev_deg"] if r.get("edge_left") else None,
            r["edge_right"]["dev_deg"] if r.get("edge_right") else None))


if __name__ == "__main__":
    main()
