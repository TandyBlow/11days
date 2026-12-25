# -*- coding: utf-8 -*-
"""R11.6.1 orientation measurement core: structure evidence first, angle second."""
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

CELL = 70.710678
HALF = 35.355339
ISO_DEG = math.degrees(math.atan(0.5))
ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")

# Verdicts (per structure line)
ALIGNED = "aligned"
MISALIGNED = "misaligned"
OCCLUDED = "occluded"
INSUFFICIENT = "insufficient_evidence"
NOT_APPLICABLE = "not_applicable"
NEEDS_REVIEW = "needs_art_review"


def px_to_uv(x, y):
    return (((x - 600.0) / CELL + (1150.0 - y) / HALF) / 2.0,
            ((1150.0 - y) / HALF - (x - 600.0) / CELL) / 2.0)


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def load_rgba(src):
    return np.array(Image.open(src).convert("RGBA"))


def composite_white(im):
    a = im[:, :, 3:4].astype(np.float32) / 255.0
    return (im[:, :, :3].astype(np.float32) * a + 255.0 * (1.0 - a)).astype(np.uint8)


def map_axes(dx, dy):
    """Direction in map plane; returns (u_angle_deg, family, deviation_deg)."""
    du = (dx / CELL - dy / HALF) / 2.0
    dv = (-dx / CELL - dy / HALF) / 2.0
    ang = math.degrees(math.atan2(dv, du))
    if du < 0:
        ang = ang - 180.0 if ang > 0 else ang + 180.0
    if abs(ang) <= 45.0:
        return ang, "u", ang
    dev = ang - 90.0 if ang >= 0 else ang + 90.0
    return ang, "v", dev


def screen_vertical_dev(dx, dy):
    if dy < 0:
        dx, dy = -dx, -dy
    return math.degrees(math.atan2(dx, dy))  # 0 = screen vertical (down)


def detect_segments(src, min_len=14.0, lsd_refine=None, gray_override=None, alpha_mask=None):
    """LSD on alpha-composited grayscale. Returns raw segments with px/uv/family/dev."""
    if gray_override is not None:
        gray = gray_override
    else:
        im = load_rgba(src)
        gray = cv2.cvtColor(composite_white(im), cv2.COLOR_RGB2GRAY)
    refine = cv2.LSD_REFINE_STD if lsd_refine is None else lsd_refine
    lsd = cv2.createLineSegmentDetector(refine)
    lines = lsd.detect(gray)[0]
    out = []
    if lines is None:
        return out
    for l in lines[:, 0]:
        x1, y1, x2, y2 = [float(t) for t in l]
        dx, dy = x2 - x1, y2 - y1
        L = math.hypot(dx, dy)
        if L < min_len:
            continue
        u1, v1 = px_to_uv(x1, y1)
        u2, v2 = px_to_uv(x2, y2)
        um, vm = px_to_uv((x1 + x2) / 2.0, (y1 + y2) / 2.0)
        if alpha_mask is not None:
            mx, my = int(round((x1 + x2) / 2)), int(round((y1 + y2) / 2))
            if not (0 <= my < alpha_mask.shape[0] and 0 <= mx < alpha_mask.shape[1] and alpha_mask[my, mx] >= 128):
                continue
        ang, fam, gdev = map_axes(dx, dy)
        vdev = screen_vertical_dev(dx, dy)
        out.append(dict(x1=x1, y1=y1, x2=x2, y2=y2, L=L, dx=dx, dy=dy,
                        u1=u1, v1=v1, u2=u2, v2=v2, um=um, vm=vm,
                        family=fam, ground_dev=gdev, map_ang=ang, vertical_dev=vdev))
    return out


def _fit_line_pts(pts, w):
    """Weighted TLS line fit. Returns (centroid, unit dir, mean residual)."""
    pts = np.asarray(pts, dtype=np.float64)
    w = np.asarray(w, dtype=np.float64)
    sw = w.sum()
    c = (pts * w[:, None]).sum(axis=0) / sw
    d = pts - c
    cov = (d * w[:, None]).T @ d
    evals, evecs = np.linalg.eigh(cov)
    v = evecs[:, int(np.argmax(evals))]
    if v[0] < 0:
        v = -v
    n = np.array([-v[1], v[0]])
    res = np.abs(d @ n)
    return c, v, float((res * w).sum() / sw)


def _dist_to_line(p, a, b):
    ax, ay = a
    bx, by = b
    px, py = p
    dx, dy = bx - ax, by - ay
    L = math.hypot(dx, dy)
    if L < 1e-9:
        return math.hypot(px - ax, py - ay)
    return abs(dx * (ay - py) - (ax - px) * dy) / L


def _proj_t(p, a, b):
    ax, ay = a
    bx, by = b
    px, py = p
    dx, dy = bx - ax, by - ay
    L2 = dx * dx + dy * dy
    if L2 < 1e-9:
        return 0.0
    return ((px - ax) * dx + (py - ay) * dy) / math.sqrt(L2) / math.sqrt(L2)


def measure_ground(segs, hint_p1, hint_p2, family, tube=0.14, min_len=16.0, min_total=55.0,
                   min_coverage=0.12, occluders=None, seg_min_len=16.0):
    """Snap LSD segments to a hinted ground structure line in uv; measure map-plane slope."""
    p1 = np.array(hint_p1, dtype=float)
    p2 = np.array(hint_p2, dtype=float)
    span = float(np.linalg.norm(p2 - p1))
    cand = []
    for s in segs:
        if s["family"] != family or s["L"] < seg_min_len:
            continue
        if abs(s["ground_dev"]) > 14.0:
            continue
        a = np.array([s["u1"], s["v1"]])
        b = np.array([s["u2"], s["v2"]])
        m = np.array([s["um"], s["vm"]])
        if _dist_to_line(m, p1, p2) > tube and _dist_to_line(a, p1, p2) > tube + 0.06 and _dist_to_line(b, p1, p2) > tube + 0.06:
            continue
        t1 = _proj_t(a, p1, p2)
        t2 = _proj_t(b, p1, p2)
        tm = (t1 + t2) / 2.0
        if tm < -0.25 or tm > 1.25:
            continue
        # clip to hint extent for coverage
        cand.append((s, t1, t2, tm))
    excluded = []
    if occluders:
        kept = []
        for s, t1, t2, tm in cand:
            hit = None
            for oc in occluders:
                if family not in oc.get("edges", ["front", "left"]):
                    continue
                box = oc.get("box_uv")
                if not box:
                    continue
                if box[0] <= s["um"] <= box[2] and box[1] <= s["vm"] <= box[3]:
                    hit = oc
                    break
            if hit is not None:
                excluded.append((s, hit))
            else:
                kept.append((s, t1, t2, tm))
        cand = kept
    if not cand:
        return dict(status=INSUFFICIENT, measured_deg=None, error_deg=None, length_px=0.0,
                    coverage=0.0, n_segments=0, hint=[list(map(float, p1)), list(map(float, p2))],
                    excluded_segments=len(excluded), reason="no structural segment inside hinted band")
    # cluster by perpendicular offset to hint, keep the strongest collinear group
    offs = []
    for s, t1, t2, tm in cand:
        offs.append(_dist_to_line((s["um"], s["vm"]), p1, p2))
    order = np.argsort(offs)
    groups = []
    used = [False] * len(cand)
    for i in order:
        if used[i]:
            continue
        grp = [i]
        used[i] = True
        for j in order:
            if used[j]:
                continue
            if abs(offs[j] - offs[i]) <= tube * 1.15:
                # collinearity along the hint direction (no big gap)
                close = False
                for k in grp:
                    if min(abs(cand[j][3] - cand[k][3]), abs(cand[j][1] - cand[k][2]), abs(cand[j][2] - cand[k][1])) <= 0.45:
                        close = True
                        break
                if close or len(grp) >= 3:
                    grp.append(j)
                    used[j] = True
        groups.append(grp)
    def score(grp):
        return sum(cand[i][0]["L"] for i in grp)
    grp = max(groups, key=score)
    sel = [cand[i][0] for i in grp]
    pts = []
    w = []
    for s in sel:
        pts.append((s["u1"], s["v1"]))
        pts.append((s["u2"], s["v2"]))
        w += [max(s["L"], 1.0) / 2.0] * 2
    c, v, rms = _fit_line_pts(pts, w)
    if family == "u":
        slope = v[1] / v[0] if abs(v[0]) > 1e-9 else 0.0
    else:
        slope = v[0] / v[1] if abs(v[1]) > 1e-9 else 0.0
    measured = math.degrees(math.atan(slope))
    total_len = sum(s["L"] for s in sel)
    # coverage along hint axis (union of projected intervals, clipped 0..1)
    iv = []
    for s, t1, t2, tm in cand:
        if s in sel:
            lo, hi = min(max(t1, 0.0), 1.0), min(max(t2, 0.0), 1.0)
            if hi > lo:
                iv.append((lo, hi))
    iv.sort()
    cov = 0.0
    cur = None
    for lo, hi in iv:
        if cur is None:
            cur = [lo, hi]
        elif lo <= cur[1] + 0.02:
            cur[1] = max(cur[1], hi)
        else:
            cov += cur[1] - cur[0]
            cur = [lo, hi]
    if cur is not None:
        cov += cur[1] - cur[0]
    # endpoints of the fitted structural line (project hint endpoints onto fitted line)
    hp1 = np.array(p1)
    hp2 = np.array(p2)
    def proj_on_fit(pt):
        return c + np.dot(pt - c, v) * v
    fp1 = proj_on_fit(hp1)
    fp2 = proj_on_fit(hp2)
    # measured segment range along the hint
    ts = []
    for s in sel:
        ts.append(_proj_t((s["u1"], s["v1"]), p1, p2))
        ts.append(_proj_t((s["u2"], s["v2"]), p1, p2))
    t0, t1 = min(ts), max(ts)
    ep1 = c + np.dot((hp1 + (hp2 - hp1) * max(t0, 0.0)) - c, v) * v
    ep2 = c + np.dot((hp1 + (hp2 - hp1) * min(t1, 1.0)) - c, v) * v
    px1 = uv_to_px(float(ep1[0]), float(ep1[1]))
    px2 = uv_to_px(float(ep2[0]), float(ep2[1]))
    reliable = total_len >= min_total and cov >= min_coverage
    return dict(status=None, measured_deg=round(measured, 3), error_deg=round(measured, 3),
                length_px=round(total_len, 1), coverage=round(cov, 3), n_segments=len(sel),
                rms_uv=round(rms, 4), inlier_segments=[dict(L=round(s["L"], 1), dev=round(s["ground_dev"], 2),
                                                             p1=[round(s["x1"], 1), round(s["y1"], 1)],
                                                             p2=[round(s["x2"], 1), round(s["y2"], 1)]) for s in sel],
                excluded_segments=[dict(L=round(s["L"], 1), dev=round(s["ground_dev"], 2),
                                        occluder=oc.get("what", "occluder"))
                                   for s, oc in excluded],
                line_px=[[round(px1[0], 1), round(px1[1], 1)], [round(px2[0], 1), round(px2[1], 1)]],
                line_uv=[[round(float(ep1[0]), 3), round(float(ep1[1]), 3)], [round(float(ep2[0]), 3), round(float(ep2[1]), 3)]],
                reliable=bool(reliable),
                reason="" if reliable else ("line length %.0fpx < %.0f or coverage %.2f < %.2f" % (total_len, min_total, cov, min_coverage)))


def measure_vertical(segs, hint_p1_px, hint_p2_px, tube_px=10.0, min_total=55.0, seg_min_len=18.0):
    """Snap near-vertical LSD segments (screen space) to a hinted vertical structure."""
    p1 = np.array(hint_p1_px, dtype=float)
    p2 = np.array(hint_p2_px, dtype=float)
    cand = []
    for s in segs:
        if s["L"] < seg_min_len or abs(s["vertical_dev"]) > 12.0:
            continue
        a = np.array([s["x1"], s["y1"]])
        b = np.array([s["x2"], s["y2"]])
        m = np.array([(s["x1"] + s["x2"]) / 2.0, (s["y1"] + s["y2"]) / 2.0])
        if _dist_to_line(m, p1, p2) > tube_px and _dist_to_line(a, p1, p2) > tube_px + 4 and _dist_to_line(b, p1, p2) > tube_px + 4:
            continue
        tm = _proj_t(m, p1, p2)
        if tm < -0.3 or tm > 1.3:
            continue
        cand.append(s)
    if not cand:
        return dict(status=INSUFFICIENT, measured_deg=None, error_deg=None, length_px=0.0,
                    n_segments=0, hint_px=[list(map(float, p1)), list(map(float, p2))],
                    reason="no near-vertical structural segment inside hinted band")
    pts = []
    w = []
    for s in cand:
        pts.append((s["x1"], s["y1"]))
        pts.append((s["x2"], s["y2"]))
        w += [max(s["L"], 1.0) / 2.0] * 2
    c, v, rms = _fit_line_pts(pts, w)
    if v[1] < 0:
        v = -v
    dev = math.degrees(math.atan2(v[0], v[1]))
    total = sum(s["L"] for s in cand)
    reliable = total >= min_total
    # fitted extent along hint
    ts = []
    for s in cand:
        ts.append(_proj_t((s["x1"], s["y1"]), p1, p2))
        ts.append(_proj_t((s["x2"], s["y2"]), p1, p2))
    t0, t1 = min(ts), max(ts)
    hp1 = p1 + (p2 - p1) * max(t0, 0.0)
    hp2 = p1 + (p2 - p1) * min(t1, 1.0)
    def proj(pt):
        return c + np.dot(pt - c, v) * v
    ep1, ep2 = proj(hp1), proj(hp2)
    return dict(status=None, measured_deg=round(dev, 3), error_deg=round(dev, 3),
                length_px=round(total, 1), n_segments=len(cand), rms_px=round(rms, 2),
                inlier_segments=[dict(L=round(s["L"], 1), dev=round(s["vertical_dev"], 2),
                                      p1=[round(s["x1"], 1), round(s["y1"], 1)],
                                      p2=[round(s["x2"], 1), round(s["y2"], 1)]) for s in cand],
                line_px=[[round(float(ep1[0]), 1), round(float(ep1[1]), 1)], [round(float(ep2[0]), 1), round(float(ep2[1]), 1)]],
                reliable=bool(reliable),
                reason="" if reliable else ("line length %.0fpx < %.0f" % (total, min_total)))


def verdict_for_measure(m, threshold, occ_cover=None, occluder_note=None):
    """Evidence quality decides first; angle is only compared for reliable measurements."""
    if m is None:
        if occ_cover:
            return dict(verdict=OCCLUDED, occlusion=occluder_note or "occluded", measured_deg=None, error_deg=None, evidence="occlusion annotation")
        return dict(verdict=INSUFFICIENT, occlusion="unknown", measured_deg=None, error_deg=None, evidence="no reliable structure")
    if not m.get("reliable"):
        if occ_cover:
            return dict(verdict=OCCLUDED, occlusion=occluder_note or "occluded", measured_deg=m.get("measured_deg"),
                        error_deg=m.get("error_deg"), evidence="visible segment %.0fpx below reliability threshold; occluder annotated" % m.get("length_px", 0))
        return dict(verdict=INSUFFICIENT, occlusion="unknown or unannotated", measured_deg=m.get("measured_deg"),
                    error_deg=m.get("error_deg"), evidence="segment evidence below threshold: " + (m.get("reason") or ""))
    err = abs(m["error_deg"])
    v = ALIGNED if err <= threshold else MISALIGNED
    return dict(verdict=v, occlusion="partial" if occ_cover else "none", measured_deg=m["measured_deg"],
                error_deg=m["error_deg"], evidence="LSD inlier fit n=%d length=%.0fpx coverage=%.2f" % (
                    m.get("n_segments", 0), m.get("length_px", 0.0), m.get("coverage", 0.0)))


def render_review(src, out_path, title, structures=None, occluders=None, size=1200, pad=0.4, logical=None):
    """Render a fine-grid review page with proposed structure lines and occluder boxes."""
    im = load_rgba(src)
    rgba = Image.fromarray(im)
    w, d = logical if logical else (8, 8)
    pts = [uv_to_px(u, v) for u, v in ((-pad, -pad), (w + pad, -pad), (w + pad, d + pad), (-pad, d + pad))]
    ys, xs = np.where(im[:, :, 3] >= 128)
    x0 = max(0, int(min(min(p[0] for p in pts), xs.min()) - 12))
    x1 = min(1200, int(max(max(p[0] for p in pts), xs.max()) + 12))
    y0 = max(0, int(min(p[1] for p in pts) - 150))
    y1 = min(1200, int(max(max(p[1] for p in pts), ys.max()) + 20))
    bg = Image.new("RGB", (1200, 1200), (252, 252, 252))
    bg.paste(rgba, (0, 0), rgba)
    crop = bg.crop((x0, y0, x1, y1))
    cw, ch = crop.size
    sc = size / float(max(cw, ch))
    out = crop.resize((int(cw * sc), int(ch * sc)), Image.LANCZOS)
    canvas = Image.new("RGB", (out.size[0], out.size[1] + 28), (255, 255, 255))
    canvas.paste(out, (0, 28))
    dr = cv2.cvtColor(np.array(canvas), cv2.COLOR_RGB2BGR)
    px0, py0 = 0, 28
    def T(x, y):
        return (px0 + (x - x0) * sc, py0 + (y - y0) * sc)
    # fine grid 0.5 cell, strong lines every 1 cell
    for k in np.arange(-pad, w + pad + 1e-6, 0.5):
        p0, p1 = T(*uv_to_px(k, -pad)), T(*uv_to_px(k, d + pad))
        major = abs(k - round(k)) < 1e-6
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])),
                 (70, 70, 230) if major else (190, 190, 250), 1, cv2.LINE_AA)
    for k in np.arange(-pad, d + pad + 1e-6, 0.5):
        p0, p1 = T(*uv_to_px(-pad, k)), T(*uv_to_px(w + pad, k))
        major = abs(k - round(k)) < 1e-6
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])),
                 (230, 90, 40) if major else (250, 190, 160), 1, cv2.LINE_AA)
    for k in range(0, w + 1):
        x, y = T(*uv_to_px(k, -pad + 0.02)); cv2.putText(dr, "u%d" % k, (int(x) - 10, int(y) + 14), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 190), 1, cv2.LINE_AA)
    for k in range(0, d + 1):
        x, y = T(*uv_to_px(-pad + 0.02, k)); cv2.putText(dr, "v%d" % k, (int(x) - 12, int(y) + 12), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (150, 60, 0), 1, cv2.LINE_AA)
    if occluders:
        for oc in occluders:
            box = oc.get("box_uv")
            if not box:
                continue
            q = [T(*uv_to_px(box[0], box[1])), T(*uv_to_px(box[2], box[1])), T(*uv_to_px(box[2], box[3])), T(*uv_to_px(box[0], box[3]))]
            cv2.polylines(dr, [np.array(q, np.int32).reshape(-1, 1, 2)], True, (0, 140, 255), 2, cv2.LINE_AA)
            cv2.putText(dr, oc.get("what", "occ"), (int(q[0][0]) + 3, int(q[0][1]) - 4), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 100, 200), 1, cv2.LINE_AA)
    if structures:
        cols = {"u": (0, 0, 255), "v": (255, 80, 0), "vertical": (0, 170, 0)}
        for st in structures:
            if st.get("line_uv"):
                a, b = st["line_uv"]
                pa, pb = T(*uv_to_px(a[0], a[1])), T(*uv_to_px(b[0], b[1]))
                col = cols.get(st.get("family", "u"), (0, 0, 0))
                cv2.line(dr, (int(pa[0]), int(pa[1])), (int(pb[0]), int(pb[1])), col, 3, cv2.LINE_AA)
                lab = "%s %.2fdeg L%.0f %s" % (st.get("name", ""), st.get("error_deg") or 0.0, st.get("length_px", 0), st.get("verdict", ""))
                cv2.putText(dr, lab, (int(pa[0]) + 4, int(pa[1]) - 5), cv2.FONT_HERSHEY_SIMPLEX, 0.46, col, 1, cv2.LINE_AA)
            elif st.get("line_px"):
                a, b = st["line_px"]
                pa, pb = T(*a), T(*b)
                col = cols.get(st.get("family", "vertical"), (0, 0, 0))
                cv2.line(dr, (int(pa[0]), int(pa[1])), (int(pb[0]), int(pb[1])), col, 3, cv2.LINE_AA)
                lab = "%s %.2fdeg L%.0f %s" % (st.get("name", ""), st.get("error_deg") or 0.0, st.get("length_px", 0), st.get("verdict", ""))
                cv2.putText(dr, lab, (int(pa[0]) + 4, int(pa[1]) - 5), cv2.FONT_HERSHEY_SIMPLEX, 0.46, col, 1, cv2.LINE_AA)
    cv2.putText(dr, title, (6, 19), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(str(out_path), dr, [cv2.IMWRITE_JPEG_QUALITY, 90])


# ---------- legacy judge (kept verbatim for counterexample proof; never used for verdicts) ----------
def legacy_judge(edge, thr):
    if not edge:
        return "no_evidence", None, None
    a = edge["angle_deg"]
    n = edge["n"]
    if abs(a) <= thr:
        return "aligned", a, n
    return "occluded_unclear", a, n


# ---------- texture-level aggregation ----------
STRUCTURE_ORDER = ["front", "left", "right", "back", "fence", "vertical"]


def aggregate(texture_verdicts):
    """Combine per-structure verdicts into one texture verdict without letting angle override evidence."""
    vs = [v["verdict"] for v in texture_verdicts]
    if not vs:
        return NOT_APPLICABLE
    if MISALIGNED in vs:
        return MISALIGNED
    if NEEDS_REVIEW in vs:
        return NEEDS_REVIEW
    if ALIGNED in vs:
        if OCCLUDED in vs or INSUFFICIENT in vs:
            return "aligned_with_unmeasured_edges"
        return ALIGNED
    if OCCLUDED in vs:
        return OCCLUDED
    if INSUFFICIENT in vs:
        return INSUFFICIENT
    return NOT_APPLICABLE


# ---------- gradient baseline measurement (composited image, alpha-masked) ----------
GRES = 0.02


def _uv_sample_grid(src, w, d, pad=0.35):
    """Remap composited RGB + alpha into uv grid at GRES. Alpha edges blend with white."""
    im = load_rgba(src)
    comp = composite_white(im)
    us = np.arange(-pad, w + pad + 1e-6, GRES, dtype=np.float32)
    vs = np.arange(-pad, d + pad + 1e-6, GRES, dtype=np.float32)
    U, V = np.meshgrid(us, vs)
    SX = (600.0 + (U - V) * CELL).astype(np.float32)
    SY = (1150.0 - (U + V) * HALF).astype(np.float32)
    g = cv2.remap(comp, SX, SY, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(255, 255, 255))
    a = cv2.remap(im[:, :, 3], SX, SY, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
    gray = cv2.cvtColor(g, cv2.COLOR_RGB2GRAY).astype(np.float32)
    return us, vs, gray, a


def _robust_line(ts, ys, tol=0.045, iters=400, max_slope=0.12):
    """RANSAC + TLS on (t, y) where y = edge offset (v for front, u for side)."""
    pts = np.stack([ts, ys], axis=1).astype(np.float64)
    if len(pts) < 6:
        return None
    rng = np.random.RandomState(7)
    best = None
    for _ in range(iters):
        i, j = rng.choice(len(pts), 2, replace=False)
        if abs(pts[i, 0] - pts[j, 0]) < 0.25:
            continue
        a = (pts[j, 1] - pts[i, 1]) / (pts[j, 0] - pts[i, 0])
        if abs(a) > max_slope:
            continue
        c = pts[i, 1] - a * pts[i, 0]
        inl = np.abs(pts[:, 1] - (a * pts[:, 0] + c)) < tol
        n = int(inl.sum())
        if best is None or n > best[0]:
            best = (n, inl)
    if best is None or best[0] < 6:
        return None
    P = pts[best[1]]
    A = np.stack([P[:, 0], np.ones(len(P))], axis=1)
    a, c = np.linalg.lstsq(A, P[:, 1], rcond=None)[0]
    res = P[:, 1] - (a * P[:, 0] + c)
    return dict(angle_deg=math.degrees(math.atan(a)), n=int(best[0]), n_pts=int(len(pts)),
                rms=float(np.sqrt(np.mean(res * res))), a=float(a), c=float(c),
                span=[float(P[:, 0].min()), float(P[:, 0].max())])


def measure_gradient(src, body, edge, logical, search=0.30, step=0.04, grad_min=18.0):
    """Wall baseline from intensity gradient perpendicular to the hinted edge (composited only)."""
    w, d = logical
    cache = _uv_cache.get((str(src), int(w), int(d)))
    if cache is None:
        cache = _uv_sample_grid(src, w, d)
        _uv_cache[(str(src), int(w), int(d))] = cache
    us, vs, gray, alpha = cache
    u0, v0, u1, v1 = body
    du = 2  # 2 grid steps = 0.04 cell
    ts, ys = [], []
    if edge == "front":
        rng_t = np.arange(u0 + 0.12, u1 - 0.12 + 1e-6, step)
        for u in rng_t:
            iu = int(round((u - us[0]) / GRES))
            if iu < du or iu >= len(us) - du:
                continue
            iv0 = int(round((v0 - search - vs[0]) / GRES))
            iv1 = int(round((v0 + search - vs[0]) / GRES))
            iv0, iv1 = max(du, iv0), min(len(vs) - du - 1, iv1)
            best = None
            for iv in range(iv0, iv1 + 1):
                if alpha[iv, iu] < 128:
                    continue
                gm = abs(float(gray[iv + du, iu] - gray[iv - du, iu]))
                if gm < grad_min:
                    continue
                pen = 1.0 - 0.55 * min(1.0, abs(vs[iv] - v0) / search)
                sc = gm * pen
                if best is None or sc > best[0]:
                    best = (sc, vs[iv])
            if best is not None:
                ts.append(u); ys.append(best[1])
        sign = 1.0
    else:
        ue = u0 if edge == "left" else (u1 if edge == "right" else None)
        if ue is None:
            return None
        rng_t = np.arange(v0 + 0.12, v1 - 0.12 + 1e-6, step)
        for v in rng_t:
            iv = int(round((v - vs[0]) / GRES))
            if iv < du or iv >= len(vs) - du:
                continue
            iu0 = int(round((ue - search - us[0]) / GRES))
            iu1 = int(round((ue + search - us[0]) / GRES))
            iu0, iu1 = max(du, iu0), min(len(us) - du - 1, iu1)
            best = None
            for iu in range(iu0, iu1 + 1):
                if alpha[iv, iu] < 128:
                    continue
                gm = abs(float(gray[iv, iu + du] - gray[iv, iu - du]))
                if gm < grad_min:
                    continue
                pen = 1.0 - 0.55 * min(1.0, abs(us[iu] - ue) / search)
                sc = gm * pen
                if best is None or sc > best[0]:
                    best = (sc, us[iu])
            if best is not None:
                ts.append(v); ys.append(best[1])
        sign = 1.0
    if len(ts) < 8:
        return None
    fit = _robust_line(ts, ys)
    if fit is None:
        return None
    fit["edge"] = edge
    fit["ok"] = fit["n"] >= 12 and fit["rms"] <= 0.035
    return fit


_uv_cache = {}


def _wmedian(vals, weights):
    order = np.argsort(vals)
    v = np.asarray(vals)[order]
    w = np.asarray(weights)[order]
    cw = np.cumsum(w)
    k = int(np.searchsorted(cw, 0.5 * cw[-1]))
    return float(v[min(k, len(v) - 1)])


def measure_ground_robust(segs, hint_p1, hint_p2, family, tube=0.20, min_total=55.0,
                          min_coverage=0.10, seg_min_len=14.0, max_dev=14.0, angle_tol=2.5):
    """Per-segment LSD direction vote near a hinted ground edge (no endpoint cross-line fit)."""
    p1 = np.array(hint_p1, dtype=float)
    p2 = np.array(hint_p2, dtype=float)
    cand = []
    for s in segs:
        if s["family"] != family or s["L"] < seg_min_len or abs(s["ground_dev"]) > max_dev:
            continue
        a = np.array([s["u1"], s["v1"]]); b = np.array([s["u2"], s["v2"]])
        m = np.array([s["um"], s["vm"]])
        if _dist_to_line(m, p1, p2) > tube and _dist_to_line(a, p1, p2) > tube + 0.06 and _dist_to_line(b, p1, p2) > tube + 0.06:
            continue
        tm = (_proj_t(a, p1, p2) + _proj_t(b, p1, p2)) / 2.0
        if tm < -0.25 or tm > 1.25:
            continue
        cand.append((s, _proj_t(a, p1, p2), _proj_t(b, p1, p2)))
    if not cand:
        return dict(status=INSUFFICIENT, measured_deg=None, length_px=0.0, coverage=0.0,
                    n_segments=0, reliable=False, reason="no segment near hinted edge")
    vals = [c[0]["ground_dev"] for c in cand]
    wts = [c[0]["L"] for c in cand]
    med = _wmedian(vals, wts)
    sel = [c for c in cand if abs(c[0]["ground_dev"] - med) <= angle_tol]
    # keep the largest collinear run among selected (consecutive along hint with gaps <= 0.25)
    sel.sort(key=lambda c: (c[1] + c[2]) / 2.0)
    runs = []
    cur = []
    for c in sel:
        lo, hi = min(c[1], c[2]), max(c[1], c[2])
        if cur and lo > cur[-1][3] + 0.25:
            runs.append(cur); cur = []
        cur.append((c[0], lo, hi, max(hi, cur[-1][3] if cur else hi)))
        cur[-1] = (c[0], cur[0][1] if len(cur) == 1 else cur[-2][1], hi, max(hi, cur[-2][3] if len(cur) > 1 else hi))
    if cur:
        runs.append(cur)
    if not runs:
        runs = [[(c[0], min(c[1], c[2]), max(c[1], c[2]), max(c[1], c[2]))] for c in sel]
    # reconstruct intervals properly without the in-place trick
    runs = []
    cur = []
    for c in sel:
        lo, hi = min(c[1], c[2]), max(c[1], c[2])
        if cur and lo > max(x[2] for x in cur) + 0.25:
            runs.append(cur); cur = []
        cur.append((c[0], lo, hi))
    if cur:
        runs.append(cur)
    run = max(runs, key=lambda r: sum(x[0]["L"] for x in r))
    seg_sel = [x[0] for x in run]
    tot = sum(s["L"] for s in seg_sel)
    wv = [s["ground_dev"] for s in seg_sel]; ww = [s["L"] for s in seg_sel]
    ang = sum(v * w for v, w in zip(wv, ww)) / tot
    spread = float(np.sqrt(sum(w * (v - ang) ** 2 for v, w in zip(wv, ww)) / tot))
    iv = []
    for c in run:
        lo, hi = min(max(c[1], 0.0), 1.0), min(max(c[2], 0.0), 1.0)
        if hi > lo:
            iv.append((lo, hi))
    iv.sort()
    cov = 0.0; cur = None
    for lo, hi in iv:
        if cur is None:
            cur = [lo, hi]
        elif lo <= cur[1] + 0.02:
            cur[1] = max(cur[1], hi)
        else:
            cov += cur[1] - cur[0]; cur = [lo, hi]
    if cur is not None:
        cov += cur[1] - cur[0]
    reliable = tot >= min_total and cov >= min_coverage and spread <= 2.0
    # draw line through weighted centroid along voted direction
    cu = sum((s["u1"] + s["u2"]) * s["L"] for s in seg_sel) / tot
    cv = sum((s["v1"] + s["v2"]) * s["L"] for s in seg_sel) / tot
    rad = math.radians(ang)
    if family == "u":
        dirv = np.array([math.cos(rad), math.sin(rad)])
    else:
        dirv = np.array([math.sin(rad), math.cos(rad)])
    if dirv[0] < 0 and family == "u":
        dirv = -dirv
    if dirv[1] < 0 and family == "v":
        dirv = -dirv
    cpt = np.array([cu, cv])
    ts = []
    for s in seg_sel:
        ts.append(_proj_t((s["u1"], s["v1"]), tuple(p1), tuple(p2)))
        ts.append(_proj_t((s["u2"], s["v2"]), tuple(p1), tuple(p2)))
    t0, t1 = min(ts), max(ts)
    hp1 = p1 + (p2 - p1) * max(t0, 0.0)
    hp2 = p1 + (p2 - p1) * min(t1, 1.0)
    def on_line(pt):
        return cpt + np.dot(pt - cpt, dirv) * dirv
    e1, e2 = on_line(hp1), on_line(hp2)
    px1, px2 = uv_to_px(float(e1[0]), float(e1[1])), uv_to_px(float(e2[0]), float(e2[1]))
    return dict(status=None, measured_deg=round(ang, 3), error_deg=round(ang, 3),
                length_px=round(tot, 1), coverage=round(cov, 3), n_segments=len(seg_sel),
                spread_deg=round(spread, 2), reliable=bool(reliable),
                inlier_segments=[dict(L=round(s["L"], 1), dev=round(s["ground_dev"], 2),
                                      p1=[round(s["x1"], 1), round(s["y1"], 1)], p2=[round(s["x2"], 1), round(s["y2"], 1)]) for s in seg_sel],
                line_px=[[round(px1[0], 1), round(px1[1], 1)], [round(px2[0], 1), round(px2[1], 1)]],
                line_uv=[[round(float(e1[0]), 3), round(float(e1[1]), 3)], [round(float(e2[0]), 3), round(float(e2[1]), 3)]],
                reason="" if reliable else "len %.0fpx cov %.2f spread %.1f" % (tot, cov, spread))
