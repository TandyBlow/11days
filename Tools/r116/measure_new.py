# -*- coding: utf-8 -*-
"""R11.6 新素材占用/朝向量化：从独立标注 + 原画测量，输出 measure_new.json。"""
import json, math, os
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
PLOT = {r["file"]: r for r in json.load(open(ROOT / "_r116" / "plot_measure_raw.json", encoding="utf-8"))}
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
CELL = 70.710678; HALF = 35.355339
RES = 0.02
BORDER = 0.5

SPECIAL_DESIGN = {
    "D_well_o0": "compound",
    "C_bench_o0": "feet",
}
FENCE = {"D_orchard_o0": [0.2, 0.2, 5.8, 5.8], "D_ranch_o0": [0.2, 0.2, 7.8, 5.8], "D_fishery_o0": [0.18, 0.18, 5.82, 3.82]}
PLAZA = {"D_market_o0": [0.15, 0.15, 7.85, 7.85]}
BENCH_FEET = [(0.031, 0.752), (0.193, 0.142), (1.850, 0.152), (1.713, 0.624)]


def tag_of(b, it):
    if b == "B" and it.get("v"):
        return "%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))
    return "%s_%s_o%s" % (b, it["id"], it.get("o", 0))


def poly_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return abs(s) * 0.5


def signed_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return s * 0.5


def clip_poly(subject, clip):
    def inside(p, a, b):
        return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= 0
    def inter(p1, p2, a, b):
        x1, y1 = p1; x2, y2 = p2; x3, y3 = a; x4, y4 = b
        den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
        if abs(den) < 1e-12: return p2
        t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
        return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))
    if signed_area(clip) < 0: clip = list(reversed(clip))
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
            elif inside(s, a, b): out.append(inter(s, e, a, b))
            s = e
    return out


def rect_poly(r):
    u0, v0, u1, v1 = r
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def bounds(p):
    us = [q[0] for q in p]; vs = [q[1] for q in p]
    return min(us), min(vs), max(us), max(vs)


def metrics(p, w, d):
    u0, v0, u1, v1 = bounds(p)
    W = u1 - u0; D = v1 - v0
    cu = (u0 + u1) / 2; cv = (v0 + v1) / 2
    ov = [max(0.0, -u0), max(0.0, u1 - w), max(0.0, -v0), max(0.0, v1 - d)]
    inter = clip_poly(p, rect_poly((0, 0, w, d)))
    ai = poly_area(inter); ap = poly_area(p); al = float(w * d)
    union = ap + al - ai
    return dict(u0=round(u0, 4), v0=round(v0, 4), u1=round(u1, 4), v1=round(v1, 4),
                W=round(W, 4), D=round(D, 4), area=round(ap, 4),
                werr=round((W - w) / w, 4), derr=round((D - d) / d, 4),
                cu=round(cu, 4), cv=round(cv, 4),
                center_offset=round(math.hypot(cu - w / 2, cv - d / 2), 4),
                ov_front=round(ov[0], 4), ov_right=round(ov[1], 4), ov_back=round(ov[2], 4), ov_left=round(ov[3], 4),
                max_overflow=round(max(ov), 4),
                iou=round(ai / union if union > 1e-9 else 0.0, 4),
                fill=round(ap / al, 4))


def uv_grid(it, w, d):
    us = np.arange(-0.25, w + 0.26, RES, dtype=np.float32)
    vs = np.arange(-0.25, d + 0.26, RES, dtype=np.float32)
    U, V = np.meshgrid(us, vs)
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    SX = 600.0 + (U - V) * CELL; SY = 1150.0 - (U + V) * HALF
    s = cv2.remap(im, SX, SY, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    return us, vs, s.astype(np.float32)


def ransac_line(xs, ys, tol=0.04, iters=500, max_slope=0.15):
    pts = np.stack([xs, ys], axis=1).astype(np.float64)
    if len(pts) < 6: return None
    rng = np.random.RandomState(2); best = None
    for _ in range(iters):
        i, j = rng.choice(len(pts), 2, replace=False)
        if abs(pts[i, 0] - pts[j, 0]) < 0.3: continue
        a = (pts[j, 1] - pts[i, 1]) / (pts[j, 0] - pts[i, 0])
        if abs(a) > max_slope: continue
        c = pts[i, 1] - a * pts[i, 0]
        inl = np.abs(pts[:, 1] - (a * pts[:, 0] + c)) < tol
        n = int(inl.sum())
        if best is None or n > best[0]: best = (n, inl)
    if best is None or best[0] < 6: return None
    P = pts[best[1]]
    A = np.stack([P[:, 0], np.ones(len(P))], axis=1)
    a, c = np.linalg.lstsq(A, P[:, 1], rcond=None)[0]
    return dict(angle_deg=round(math.degrees(math.atan(a)), 3), n=int(best[0]), slope=float(a), intercept=float(c))


def wall_angles(it, w, d, body):
    us, vs, g = uv_grid(it, w, d)
    rgb = g[:, :, :3]
    u0, v0, u1, v1 = body
    def idx_u(u): return int(round((u - us[0]) / RES))
    def idx_v(v): return int(round((v - vs[0]) / RES))
    # front wall: gradient along v near v0
    xs = []; ys = []
    for u in np.arange(u0 + 0.2, u1 - 0.2, 0.04):
        iu = idx_u(u)
        if iu < 2 or iu >= len(us) - 2: continue
        best = None
        for v in np.arange(v0 - 0.22, v0 + 0.22, RES):
            iv = idx_v(v)
            if iv < 2 or iv >= len(vs) - 2: continue
            d1 = rgb[iv + 2, iu] - rgb[iv - 2, iu]
            gm = float(np.abs(d1).sum())
            pen = 1.0 - 0.6 * min(1.0, abs(v - v0) / 0.22)
            sc = gm * pen
            if best is None or sc > best[0]: best = (sc, gm, v)
        if best and best[1] > 35:
            xs.append(u); ys.append(best[2])
    front = ransac_line(xs, ys)
    # left wall: gradient along u near u0
    xs = []; ys = []
    for v in np.arange(v0 + 0.2, v1 - 0.2, 0.04):
        iv = idx_v(v)
        if iv < 2 or iv >= len(vs) - 2: continue
        best = None
        for u in np.arange(u0 - 0.22, u0 + 0.22, RES):
            iu = idx_u(u)
            if iu < 2 or iu >= len(us) - 2: continue
            d1 = rgb[iv, iu + 2] - rgb[iv, iu - 2]
            gm = float(np.abs(d1).sum())
            pen = 1.0 - 0.6 * min(1.0, abs(u - u0) / 0.22)
            sc = gm * pen
            if best is None or sc > best[0]: best = (sc, gm, u)
        if best and best[1] > 35:
            xs.append(v); ys.append(best[2])
    left = ransac_line(xs, ys)
    # vertical structures: Hough on Canny
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    gray = cv2.cvtColor(im[:, :, :3], cv2.COLOR_RGB2GRAY)
    mask = (im[:, :, 3] >= 128).astype(np.uint8) * 255
    edges = cv2.Canny(gray, 60, 140)
    edges = cv2.bitwise_and(edges, mask)
    lines = cv2.HoughLinesP(edges, 1, np.pi / 360, threshold=30, minLineLength=36, maxLineGap=4)
    devs = []
    if lines is not None:
        for l in lines[:, 0]:
            x1, y1, x2, y2 = [float(t) for t in l]
            dx = x2 - x1; dy = y2 - y1
            L = math.hypot(dx, dy)
            if L < 36: continue
            ang = math.degrees(math.atan2(dx, dy))  # 0 = screen vertical
            if -9.0 <= ang <= 9.0:
                devs.append(abs(ang))
    vert = dict(n=len(devs))
    if devs:
        vert.update(median_abs=round(float(np.median(devs)), 2), p90_abs=round(float(np.percentile(devs, 90)), 2),
                    max_abs=round(float(max(devs)), 2))
    return front, left, vert


def main():
    out = {}
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0)
            tag = tag_of(b, it)
            a = ANN[tag]
            w, d = it["w"], it["d"]
            pm = PLOT[it["file"]]
            ff = pm.get("front_fit_uv") or [0.035, 0.035]
            lu = pm["left_uv"]; ru = pm["right_uv"]; fu = pm["front_uv"]
            u0 = round(float(np.mean([ff[0], lu[0], fu[0]])), 4)
            v0 = round(float(np.mean([ff[1], ru[1], fu[1]])), 4)
            u1 = round(float(ru[0]), 4); v1 = round(float(lu[1]), 4)
            plot_quad = rect_poly((u0, v0, u1, v1))
            mode = SPECIAL_DESIGN.get(tag, "plot")
            body_rect = a["body"]
            compound_rect = a.get("compound", body_rect)
            if mode == "feet":
                design_poly = [(0.031, 0.752), (0.193, 0.142), (1.850, 0.152), (1.713, 0.624)]
                design_kind = "bench_feet_hull"
            elif mode == "compound":
                design_rect = compound_rect
                design_poly = rect_poly(design_rect)
                design_kind = "well_platform"
            else:
                design_poly = plot_quad
                design_kind = "paving_plot"
            des = metrics(design_poly, w, d)
            bod = metrics(rect_poly(body_rect), w, d)
            comp = metrics(rect_poly(compound_rect), w, d)
            # margins (compound used for blank analysis when it differs from body)
            cr = compound_rect
            margins = dict(front=round(cr[1], 3), left=round(cr[0], 3), right=round(w - cr[2], 3), back=round(d - cr[3], 3))
            plain = {k: round(max(0.0, v - BORDER), 3) for k, v in margins.items()}
            # blank flag: plain margin >=1.1 cell on a side AND full-side strip >= 15% of logical
            flags = []
            side_len = dict(front=w, back=w, left=d, right=d)
            for k in ("front", "back", "left", "right"):
                strip = plain[k] * side_len[k]
                if plain[k] >= 1.1 - 1e-9 and strip >= 0.15 * w * d - 1e-9:
                    flags.append("%s 侧纯铺装留白 %.2f 格 × 整边 %d 格 = %.1f 格^2 (%.0f%%)" % (
                        {"front": "前", "back": "后", "left": "左", "right": "右"}[k], plain[k], side_len[k], strip,
                        100.0 * strip / (w * d)))
            if tag == "C_bench_o0":
                flags = []
            fr, lf, vt = wall_angles(it, w, d, body_rect)
            sub = None
            if tag in FENCE:
                fx = FENCE[tag]
                fm = metrics(rect_poly(fx), w, d)
                sub = dict(kind="fence", rect=fx, metrics=fm,
                           inset=dict(left=fx[0], front=fx[1], right=round(w - fx[2], 3), back=round(d - fx[3], 3)))
            elif tag in PLAZA:
                pl = PLAZA[tag]
                sub = dict(kind="plaza", rect=pl, metrics=metrics(rect_poly(pl), w, d))
            elif tag == "C_bench_o0":
                pts = BENCH_FEET
                a1 = math.degrees(math.atan2(pts[2][1] - pts[1][1], pts[2][0] - pts[1][0]))
                a2 = math.degrees(math.atan2(pts[3][1] - pts[0][1], pts[3][0] - pts[0][0]))
                mid = lambda a, b: ((a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0)
                m0 = mid(pts[0], pts[1]); m1 = mid(pts[3], pts[2])
                axis = math.degrees(math.atan2(m1[1] - m0[1], m1[0] - m0[0]))
                sub = dict(kind="bench", feet=[list(q) for q in pts], seat_axis_deg=round(axis, 2),
                           front_edge_deg=round(a1, 2), back_edge_deg=round(a2, 2), hull_area=round(poly_area(pts), 4))
            out[tag] = dict(
                file=it["file"], id=it["id"], batch=b, o=it.get("o", 0), v=it.get("v", ""), logical=[w, d],
                plot_quad=[[round(u, 4), round(v, 4)] for u, v in plot_quad],
                plot_rect=[u0, v0, u1, v1],
                design_kind=design_kind, design_rect=list(design_rect) if mode == "compound" else None,
                design=des, body=bod, compound=comp, plot=metrics(plot_quad, w, d),
                body_rect=list(body_rect), compound_rect=list(compound_rect),
                body_fill=round(poly_area(rect_poly(body_rect)) / (w * d), 4),
                compound_fill=round(poly_area(rect_poly(compound_rect)) / (w * d), 4), sub=sub,
                margins=margins, plain_margins=plain, blank_flags=flags, blank_suspect=len(flags) > 0,
                fence=FENCE.get(tag),
                angle=dict(front_base=fr, left_base=lf, vertical=vt),
                occ=a["occ"], conf=a["conf"], basis=a["basis"],
            )
            print("%-32s des[W=%.2f D=%.2f werr=%+.1f%% derr=%+.1f%% c=%.3f ov=%.2f iou=%.3f] body[%.2fx%.2f c=(%.2f,%.2f)] ang F=%s L=%s V=%s blank=%s" % (
                tag, des["W"], des["D"], des["werr"] * 100, des["derr"] * 100, des["center_offset"], des["max_overflow"], des["iou"],
                bod["W"], bod["D"], bod["cu"], bod["cv"],
                fr["angle_deg"] if fr else None, lf["angle_deg"] if lf else None,
                (vt.get("median_abs"), vt.get("n")), flags))
    json.dump(out, open(ROOT / "Tools" / "r116" / "out" / "measure_new.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
