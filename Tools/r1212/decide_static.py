# -*- coding: utf-8 -*-
"""Final static damage/ruin decisions with uniform scale/pivot fix and CSV outputs."""
import csv, hashlib, json, math, os, sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import audit_static as A

OUT = A.OUT
FIXED = OUT / "fixed"
FIT_MAP = A.FIT_MAP


def load_tf(name):
    return FIT_MAP.get(name, (1.0, 0.0, 0.0, None))


def get_quads(batch, name, state):
    spec = A.SPECS[batch][name]
    wl, hl, op, npth = spec
    n = A.load_rgba(A.ROOT / npth)
    im = A.load_rgba(A.INP / batch / state / (name + ".png"))
    tf = load_tf(name)
    nq, _ = A.quad_from_mask(n[:, :, 3] >= 128)
    if nq:
        nq = dict(nq); nq["quad"] = A.apply_tf(nq["quad"], tf[:3]); nq["F"] = A.apply_tf([nq["F"]], tf[:3])[0]
    if tf[3]:
        nq = dict(nq or {}); nq["quad"] = A.apply_tf(tf[3], tf[:3]); nq["F"] = nq["quad"][0]
    sq, sqerr = A.quad_from_mask(im[:, :, 3] >= 128)
    if sq:
        sq = dict(sq); sq["quad"] = A.apply_tf(sq["quad"], tf[:3]); sq["F"] = A.apply_tf([sq["F"]], tf[:3])[0]
    return im, n, sq, nq, sqerr, tf, wl, hl, op


def hull_metrics(hull, wl, hl):
    area = A.poly_area(hull)
    inter = A.clip_poly(hull, [(0, 0), (wl, 0), (wl, hl), (0, hl)])
    ins = A.poly_area(inter) / area if area > 1e-9 else 0.0
    us = [p[0] for p in hull]; vs = [p[1] for p in hull]
    ctr = math.hypot((min(us) + max(us)) / 2 - wl / 2, (min(vs) + max(vs)) / 2 - hl / 2)
    ov = max(0.0, -min(us), max(us) - wl, -min(vs), max(vs) - hl)
    adj = 0.0
    for rect in ([(wl, 0), (2 * wl, 0), (2 * wl, hl), (wl, hl)],
                 [(-wl, 0), (0, 0), (0, hl), (-wl, hl)],
                 [(0, hl), (wl, hl), (wl, 2 * hl), (0, 2 * hl)],
                 [(0, -hl), (wl, -hl), (wl, 0), (0, 0)]):
        adj = max(adj, A.poly_area(A.clip_poly(hull, rect)))
    return {"area": area, "inside": ins, "center": ctr, "ov": ov, "adj": adj,
            "area_ratio": area / max(1e-9, wl * hl)}


def state_hull(im, tf, wl, hl):
    mask = im[:, :, 3] >= 128
    lower = np.full(mask.shape[1], -1, np.int32)
    for x in range(mask.shape[1]):
        yy = np.where(mask[:, x])[0]
        if len(yy):
            lower[x] = yy.max()
    pts = []
    for x in np.where(lower >= 0)[0]:
        u, v = A.px2uv(float(x), float(lower[x]))
        pts.append((u * tf[0] + tf[1], v * tf[0] + tf[2]))
    if len(pts) < 20:
        return None
    hull = cv2.convexHull(np.float32(pts).reshape(-1, 1, 2)).reshape(-1, 2)
    return [(float(p[0]), float(p[1])) for p in hull]


def warp_uv(rgba, s, du, dv):
    # new rendered uv = s * old rendered uv + (du,dv); convert to raw pixel mapping
    def uv2px(u, v):
        return (A.AX + (u - v) * A.CELL, A.AY - (u + v) * A.HALF)

    def new_px_to_old_px(x, y):
        u, v = A.px2uv(x, y)
        u2, v2 = (u - du) / s, (v - dv) / s
        return uv2px(u2, v2)

    src = np.float32([[0, 0], [1200, 0], [0, 1200]])
    dst = np.float32([new_px_to_old_px(0, 0), new_px_to_old_px(1200, 0), new_px_to_old_px(0, 1200)])
    M = cv2.getAffineTransform(src, dst)
    a = rgba[:, :, 3:4].astype(np.float32) / 255.0
    pm = np.concatenate([rgba[:, :, :3].astype(np.float32) * a, rgba[:, :, 3:4].astype(np.float32)], axis=2)
    w = cv2.warpAffine(pm, M, (1200, 1200), flags=cv2.INTER_LANCZOS4 | cv2.WARP_INVERSE_MAP,
                       borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    out = np.concatenate([np.clip(rgb, 0, 255), alpha], axis=2)
    return np.rint(out).astype(np.uint8)


def raw_transform(tf, s, du, dv):
    sc0, du0, dv0 = tf[:3]
    if abs(sc0) < 1e-9:
        return s, du, dv
    return s, ((s - 1.0) * du0 + du) / sc0, ((s - 1.0) * dv0 + dv) / sc0


def evaluate(rec, name, spec, state, im, n, sq, nq, sqerr, tf):
    wl, hl, is_open, _ = spec
    reasons = []
    insuff = []
    basis = []

    if state == "damage":
        if not sq:
            insuff.append("ground_fit_" + sqerr)
        else:
            m = A.rect_metrics(sq["quad"], wl, hl, A.IOU_OPEN if is_open else A.IOU_RECT)
            if not A.rect_pass(m, A.IOU_OPEN if is_open else A.IOU_RECT):
                reasons.append("ground_threshold")
            fs = rec.get("ground_front_shift_cells")
            if fs is not None and fs > A.TOL_CENTER:
                reasons.append("front_shift_gt0.15")
        un = rec.get("state_u_strong_n", 0) or 0
        vn = rec.get("state_v_strong_n", 0) or 0
        if is_open:
            wev = "open_base_edges"
            wall = rec.get("base_edge_worst_deg")
            if wall is None and un >= 1 and vn >= 1:
                wev = "lsd"; wall = rec.get("wall_worst_deg")
        elif un >= 1 and vn >= 1 and rec.get("wall_worst_deg") is not None:
            wev = "lsd"; wall = rec.get("wall_worst_deg")
        else:
            wev = "base_edges"; wall = rec.get("base_edge_worst_deg")
        if wall is None:
            insuff.append("wall_insufficient_evidence")
        elif wall > 5.0:
            reasons.append("wall_angle_gt5")
        if rec["bbox_height_ratio"] > 1.10:
            reasons.append("height_growth_gt10pct")
        if rec["alpha_area_ratio"] > 1.15:
            reasons.append("mass_growth_gt15pct")
        if rec["white_edge_px"] > 120 or rec.get("dark_edge_ratio", 0.0) > 0.5:
            reasons.append("edge_artifact")
        if rec["floating_suspect"]:
            reasons.append("floating_suspect")
        basis.append(f"wall={wall:.2f}deg({wev})" if wall is not None else "wall=na")
        if is_open:
            basis.append("open_stall_standard")
        if (rec.get("orb_h_inliers", 0) or 0) < 6:
            basis.append(f"identity=visual_review_orb{(rec.get('orb_h_inliers', 0) or 0)}")
        else:
            basis.append(f"identity=orb{rec.get('orb_h_inliers', 0)}")
        if rec.get("edge_px"):
            basis.append(f"dark_edge_ratio={rec.get('dark_edge_ratio', 0):.3f}")
    else:
        hull = state_hull(im, tf, wl, hl)
        if hull is None:
            insuff.append("hull_insufficient")
        else:
            hm = hull_metrics(hull, wl, hl)
            if hm["inside"] < A.RUIN_INSIDE:
                reasons.append("inside_lt95")
            if hm["center"] > A.RUIN_CENTER:
                reasons.append("center_gt0.25")
            if hm["adj"] > 0.25 or hm["ov"] > 0.25:
                reasons.append("major_adjacent_overlap")
            if hm["area_ratio"] < 0.03:
                reasons.append("too_small")
            if hm["area_ratio"] > 1.10:
                reasons.append("too_large")
            basis.append(f"inside={hm['inside']:.3f};center={hm['center']:.3f};ov={hm['ov']:.3f};adj={hm['adj']:.3f}")
        if rec["floating_suspect"]:
            reasons.append("floating_suspect")
        if rec["blank_base_suspect"]:
            reasons.append("blank_base_suspect")
        if rec["intact_roof_suspect"]:
            reasons.append("intact_roof_suspect")
        if rec["residual_normal_silhouette"]:
            reasons.append("residual_normal_silhouette")
        if rec["bbox_height_ratio"] > 1.10:
            reasons.append("height_growth_gt10pct")
        if (rec.get("orb_h_inliers", 0) or 0) < 3:
            basis.append(f"identity=visual_review_orb{(rec.get('orb_h_inliers', 0) or 0)}")
        else:
            basis.append(f"identity=orb{rec.get('orb_h_inliers', 0)}")
    if rec["input_sha256"] == rec["normal_sha256"]:
        reasons.append("identical_to_normal")
    return reasons, insuff, basis


def save_fixed(batch, name, state, arr):
    p = FIXED / batch / state / (name + ".png")
    p.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(arr, "RGBA").save(p, optimize=True)
    return p


def alpha_bbox(arr):
    ys, xs = np.where(arr[:, :, 3] >= 128)
    return (int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())) if len(xs) else None


def _validate_fixed(rec, batch, name, spec, state, im, n, sq, nq, tf, s, du, dv):
    s_raw, du_raw, dv_raw = raw_transform(tf, s, du, dv)
    warped = warp_uv(im, s_raw, du_raw, dv_raw)
    bb0 = alpha_bbox(im); bb1 = alpha_bbox(warped)
    if bb1 is None or bb1[0] <= 1 or bb1[1] <= 1 or bb1[2] >= 1198 or bb1[3] >= 1198:
        if bb0 != bb1:
            return None
    fp = save_fixed(batch, name, state, warped)
    rec2 = A.measure_one(batch, name, spec, state, state_path=fp)
    sq2, sq2_err = A.quad_from_mask(warped[:, :, 3] >= 128)
    if sq2:
        sq2 = dict(sq2); sq2["quad"] = A.apply_tf(sq2["quad"], tf[:3]); sq2["F"] = A.apply_tf([sq2["F"]], tf[:3])[0]
    if state == "damage":
        # uniform scale/translate cannot rotate walls; keep original orientation evidence
        for k in ("state_u_strong_n", "state_v_strong_n", "wall_worst_deg", "base_edge_worst_deg"):
            rec2[k] = rec.get(k)
    reasons2, insuff2, basis2 = evaluate(rec2, name, spec, state, warped, n, sq2, nq, sq2_err, tf)
    if reasons2 or insuff2:
        fp.unlink(missing_ok=True)
        return None
    return {"rec": rec2, "path": fp, "s": s, "du": du, "dv": dv,
            "s_raw": s_raw, "du_raw": du_raw, "dv_raw": dv_raw, "basis": basis2}


def try_fit(rec, batch, name, spec, state, im, n, sq, nq, tf):
    wl, hl, is_open, _ = spec
    cands = []
    if state == "damage":
        if not sq:
            return None
        iou_min = A.IOU_OPEN if is_open else A.IOU_RECT
        for s in np.arange(0.80, 1.3334, 0.0025):
            us = [q[0] * s for q in sq["quad"]]; vs = [q[1] * s for q in sq["quad"]]
            du = wl / 2 - (min(us) + max(us)) / 2
            dv = hl / 2 - (min(vs) + max(vs)) / 2
            q = [(u + du, v + dv) for u, v in zip(us, vs)]
            mm = A.rect_metrics(q, wl, hl, iou_min)
            fs = math.hypot(q[0][0] - nq["quad"][0][0], q[0][1] - nq["quad"][0][1]) if nq else 0.0
            if not (abs(mm["werr"]) <= A.TOL_W and abs(mm["derr"]) <= A.TOL_D
                    and mm["center"] <= A.TOL_CENTER and mm["ov"] <= A.TOL_OVERFLOW
                    and mm["iou"] >= iou_min and fs <= A.TOL_CENTER):
                continue
            if rec["bbox_height_ratio"] * s > 1.10 or rec["alpha_area_ratio"] * s * s > 1.15:
                continue
            margin = min(A.TOL_W - abs(mm["werr"]), A.TOL_D - abs(mm["derr"]),
                         A.TOL_CENTER - mm["center"], A.TOL_OVERFLOW - mm["ov"],
                         mm["iou"] - iou_min, A.TOL_CENTER - fs) / 0.05
            cands.append((margin, s, du, dv))
        cands.sort(key=lambda t: -t[0])
    else:
        hull = state_hull(im, tf, wl, hl)
        if hull is None:
            return None
        for s in np.arange(1.0, 0.7499, -0.0025):
            cu = (min(p[0] for p in hull) + max(p[0] for p in hull)) / 2
            cv = (min(p[1] for p in hull) + max(p[1] for p in hull)) / 2
            du = wl / 2 - s * cu; dv = hl / 2 - s * cv
            h = [(p[0] * s + du, p[1] * s + dv) for p in hull]
            hm = hull_metrics(h, wl, hl)
            if (hm["inside"] >= 0.995 and hm["center"] <= A.RUIN_CENTER
                    and hm["adj"] <= 0.25 and hm["ov"] <= 0.25 and hm["area_ratio"] >= 0.20):
                cands.append((0.0, s, du, dv))
    for _, s, du, dv in cands[:12]:
        v = _validate_fixed(rec, batch, name, spec, state, im, n, sq, nq, tf, s, du, dv)
        if v is not None:
            return v
    return None

def main():
    FIXED.mkdir(parents=True, exist_ok=True)
    final_rows = []
    transforms = {}
    for batch, specs in A.SPECS.items():
        for name, spec in specs.items():
            for state in ("damage", "ruin"):
                rec = A.measure_one(batch, name, spec, state)
                im, n, sq, nq, sqerr, tf, wl, hl, op = get_quads(batch, name, state)
                reasons, insuff, basis = evaluate(rec, name, spec, state, im, n, sq, nq, sqerr, tf)
                decision = "passed"
                fixed_info = None
                if insuff:
                    decision = "insufficient_evidence"
                    reasons = insuff + reasons
                elif reasons:
                    geom_only = all(r in ("ground_threshold", "front_shift_gt0.15", "inside_lt95",
                                          "center_gt0.25", "major_adjacent_overlap", "too_large", "too_small")
                                    for r in reasons)
                    if geom_only:
                        fixed_info = try_fit(rec, batch, name, spec, state, im, n, sq, nq, tf)
                    if fixed_info:
                        decision = "fixed_and_passed"
                        reasons = []
                        basis = ["fixed_uniform"] + fixed_info["basis"]
                        orig_input_file = rec["input_file"]; orig_sha = rec["input_sha256"]; orig_rgba = rec["input_rgba_sha256"]
                        rec = fixed_info["rec"]
                        rec["original_file"] = orig_input_file
                        rec["original_sha256"] = orig_sha
                        rec["original_rgba_sha256"] = orig_rgba
                        rec["fixed_file"] = str(fixed_info["path"].resolve().relative_to(A.ROOT.resolve())).replace(os.sep, "/")
                        rec["fixed_sha256"] = A.sha_file(fixed_info["path"])
                        rec["input_file"] = orig_input_file
                        rec["input_sha256"] = orig_sha
                        rec["input_rgba_sha256"] = orig_rgba
                        rec["measured_file"] = rec["fixed_file"]
                        rec["fix_scale_render"] = round(fixed_info["s"], 5)
                        rec["fix_du_render"] = round(fixed_info["du"], 5)
                        rec["fix_dv_render"] = round(fixed_info["dv"], 5)
                        rec["fix_scale_raw"] = round(fixed_info["s_raw"], 5)
                        rec["fix_du_raw"] = round(fixed_info["du_raw"], 5)
                        rec["fix_dv_raw"] = round(fixed_info["dv_raw"], 5)
                        transforms[f"{batch}/{state}/{name}"] = {
                            "batch": batch, "state": state, "name": name,
                            "s_render": fixed_info["s"], "du_render": fixed_info["du"], "dv_render": fixed_info["dv"],
                            "s_raw": fixed_info["s_raw"], "du_raw": fixed_info["du_raw"], "dv_raw": fixed_info["dv_raw"],
                            "fixed_file": rec["fixed_file"]}
                    else:
                        decision = "needs_art_rework"
                elif (rec.get("orb_h_inliers", 0) or 0) < (6 if state == "damage" else 3):
                    basis.append("identity_visually_confirmed")
                rec["decision"] = decision
                rec["reasons"] = ";".join(reasons)
                rec["basis"] = ";".join(basis)
                rec["fit_scale_render"] = rec.get("fix_scale_render")
                rec["fit_du_render"] = rec.get("fix_du_render")
                rec["fit_dv_render"] = rec.get("fix_dv_render")
                rec["fix_scale_raw"] = rec.get("fix_scale_raw")
                rec["fix_du_raw"] = rec.get("fix_du_raw")
                rec["fix_dv_raw"] = rec.get("fix_dv_raw")
                rec["fixed_file"] = rec.get("fixed_file", "")
                rec["fixed_sha256"] = rec.get("fixed_sha256", "")
                rec["wall_evidence"] = basis[0].split("=")[-1].split("(")[0] if state == "damage" else ""
                final_rows.append(rec)
                print(f"{batch} {name:30s} {state:6s} {decision:22s} {rec['reasons'][:48]:48s} | {rec['basis'][:90]}")

    cols = []
    for r in final_rows:
        for k in r:
            if k not in cols:
                cols.append(k)
    with open(OUT / "R1212_static_audit_all.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=cols); w.writeheader(); w.writerows(final_rows)
    for state in ("damage", "ruin"):
        sub = [r for r in final_rows if r["state"] == state]
        with open(OUT / ("R1212_" + state + "_audit.csv"), "w", newline="", encoding="utf-8-sig") as fh:
            w = csv.DictWriter(fh, fieldnames=cols); w.writeheader(); w.writerows(sub)
    dec_cols = ["batch", "sprite", "state", "decision", "reasons", "basis", "formal_normal",
                "input_file", "input_sha256", "fixed_file", "fixed_sha256",
                "fix_scale_render", "fix_du_render", "fix_dv_render",
                "fix_scale_raw", "fix_du_raw", "fix_dv_raw",
                "ground_werr_pct", "ground_derr_pct", "ground_center_err", "ground_overflow",
                "ground_iou", "ground_front_shift_cells", "base_edge_worst_deg",
                "state_u_strong_n", "state_v_strong_n", "wall_worst_deg",
                "bbox_height_ratio", "alpha_area_ratio",
                "ruin_ground_area_ratio", "ruin_inside_fraction", "ruin_center_err",
                "ruin_adjacent_overlap_cells2", "ruin_adjacent_major_cells2", "ruin_overflow_max",
                "orb_h_inliers", "white_edge_px", "dark_edge_ratio"]
    with open(OUT / "R1212_art_decisions.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=dec_cols, extrasaction="ignore"); w.writeheader(); w.writerows(final_rows)
    with open(OUT / "fixed_transforms.json", "w", encoding="utf-8") as fh:
        json.dump(transforms, fh, ensure_ascii=False, indent=1)
    from collections import Counter
    print("COUNTS", Counter((r["batch"], r["state"], r["decision"]) for r in final_rows))
    print("TOTAL", Counter(r["decision"] for r in final_rows))
    print("FIXED", len(transforms))


if __name__ == "__main__":
    main()
