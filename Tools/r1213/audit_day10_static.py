# -*- coding: utf-8 -*-
"""Independent R12.1.3 audit of 23 static Day10 rework inputs. No external pass marks trusted."""
import csv
import hashlib
import json
import math
import os
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools" / "r1212"))
import audit_static as A
import decide_static as D

EXT = ROOT / "_r1213" / "ext_day10"
OUT = ROOT / "_r1213" / "audit" / "static"

# Register bakery_o0 / stall_o0 into the shared visual_fit lookup (same entries, same formula).
_vf = json.loads((ROOT / "Assets/Resources/R115/visual_fit.json").read_text(encoding="utf-8"))
_vf_by = {e["id"]: e for e in _vf["entries"]}
for _e in _vf.get("variants", []):
    _vf_by[_e["id"]] = _e
for _sprite, _vid in (("bakery_o0", "bakery"), ("stall_o0", "stall")):
    _e = _vf_by[_vid]
    _sc = float(_e.get("scale", 1.0) or 1.0)
    _dx = float(_e.get("dx", 0.0) or 0.0)
    _dy = float(_e.get("dy", 0.0) or 0.0)
    _du = 3.5355339 * _dx + 7.0710678 * _dy
    _dv = 7.0710678 * _dy - 3.5355339 * _dx
    _gp = _e.get("groundPoly0")
    _poly = [(float(_gp[i]), float(_gp[i + 1])) for i in range(0, len(_gp), 2)] if _gp else None
    A.FIT_MAP[_sprite] = (_sc, _du, _dv, _poly)
OUT.mkdir(parents=True, exist_ok=True)


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


# req_id, sprite, state, logical_w, logical_h, open, formal normal, ext rel path
SPECS = [
    ("R01", "apartment_o0", "damage", 6, 6, False, "Assets/Resources/R116/Sprites/apartment.png", "damage/apartment_o0.png"),
    ("R02", "bakery_o0", "damage", 6, 6, False, "Assets/Resources/R54/Sprites/r54_bakery_6x6.png", "damage/bakery_o0.png"),
    ("R03", "bakery_o0", "ruin", 6, 6, False, "Assets/Resources/R54/Sprites/r54_bakery_6x6.png", "ruin/bakery_o0.png"),
    ("R04", "cafe_v1_o1", "damage", 6, 6, False, "Assets/Resources/R56/Sprites/r56_cafe_v1_o1.png", "damage/cafe_v1_o1.png"),
    ("R05", "coastal_restaurant_o0", "damage", 8, 6, False, "Assets/Art/TownArt/Sprite_Commercial_06_01.png", "damage/coastal_restaurant_o0.png"),
    ("R06", "fish_shop_v1_o0", "damage", 4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v1_o0.png", "damage/fish_shop_v1_o0.png"),
    ("R07", "fish_shop_v1_o1", "damage", 4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v1_o1.png", "damage/fish_shop_v1_o1.png"),
    ("R08", "fish_shop_v2_o0", "damage", 4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v2_o0.png", "damage/fish_shop_v2_o0.png"),
    ("R09", "fish_shop_v2_o1", "damage", 4, 6, False, "Assets/Resources/R56/Sprites/r56_fish_shop_v2_o1.png", "damage/fish_shop_v2_o1.png"),
    ("R10", "garden_cabin_o0", "damage", 6, 6, False, "Assets/Resources/R54/Sprites/r54_green_house_6x6.png", "damage/garden_cabin_o0.png"),
    ("R11", "garden_cabin_o0", "ruin", 6, 6, False, "Assets/Resources/R54/Sprites/r54_green_house_6x6.png", "ruin/garden_cabin_o0.png"),
    ("R12", "pottery_shop_o0", "damage", 6, 4, False, "Assets/Art/TownArt/Sprite_Commercial_05_01.png", "damage/pottery_shop_o0.png"),
    ("R13", "r59_color_terrace_o0", "damage", 6, 6, False, "Assets/Resources/R59/Sprites/r59_color_terrace_o0.png", "damage/r59_color_terrace_o0.png"),
    ("R14", "r59_color_terrace_o1", "damage", 6, 6, False, "Assets/Resources/R59/Sprites/r59_color_terrace_o1.png", "damage/r59_color_terrace_o1.png"),
    ("R15", "r60_flower_cart_o0", "damage", 2, 2, True, "Assets/Resources/R60/Sprites/r60_flower_cart_o0_np.png", "damage/r60_flower_cart_o0.png"),
    ("R16", "r60_flower_cart_o1", "damage", 2, 2, True, "Assets/Resources/R60/Sprites/r60_flower_cart_o1_np.png", "damage/r60_flower_cart_o1.png"),
    ("R17", "r60_vegetable_stall_o0", "damage", 2, 2, True, "Assets/Resources/R60/Sprites/r60_vegetable_stall_o0_np.png", "damage/r60_vegetable_stall_o0.png"),
    ("R18", "r60_vegetable_stall_o1", "damage", 2, 2, True, "Assets/Resources/R60/Sprites/r60_vegetable_stall_o1_np.png", "damage/r60_vegetable_stall_o1.png"),
    ("R19", "row_house_o0", "damage", 8, 4, False, "Assets/Art/TownArt/Sprite_Resident_04_01.png", "damage/row_house_o0.png"),
    ("R20", "stall_o0", "damage", 2, 2, True, "Assets/Art/TownArt/Sprite_Commercial_01_01.png", "damage/stall_o0.png"),
    ("R21", "stall_o0", "ruin", 2, 2, True, "Assets/Art/TownArt/Sprite_Commercial_01_01.png", "ruin/stall_o0.png"),
    ("R22", "stilt_house_o0", "damage", 4, 4, False, "Assets/Art/TownArt/Sprite_Resident_02_01.png", "damage/stilt_house_o0.png"),
    ("R23", "stone_house_o0", "damage", 4, 6, False, "Assets/Art/TownArt/Sprite_Resident_03_01.png", "damage/stone_house_o0.png"),
]


def comp_white(rgba):
    a = rgba[:, :, 3:4].astype(np.float32) / 255.0
    rgb = rgba[:, :, :3].astype(np.float32) * a + 255.0 * (1 - a)
    return rgb.astype(np.uint8)


def structure_metrics(norm, im, rec, wl, hl, tf):
    mn = norm[:, :, 3] >= 128
    ms = im[:, :, 3] >= 128
    gn = cv2.cvtColor(comp_white(norm), cv2.COLOR_RGB2GRAY)
    gs = cv2.cvtColor(comp_white(im), cv2.COLOR_RGB2GRAY)
    # ORB matches with displacement and homography residual.
    orb = cv2.ORB_create(1200, 1.2)
    k1, d1 = orb.detectAndCompute(gn, None)
    k2, d2 = orb.detectAndCompute(gs, None)
    dx = dy = resid = None
    if d1 is not None and d2 is not None and len(k1) >= 8 and len(k2) >= 8:
        bf = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=True)
        ms0 = [m for m in bf.match(d1, d2) if m.distance < 48]
        if len(ms0) >= 6:
            p1 = np.float32([k1[m.queryIdx].pt for m in ms0]).reshape(-1, 1, 2)
            p2 = np.float32([k2[m.trainIdx].pt for m in ms0]).reshape(-1, 1, 2)
            H, mask = cv2.findHomography(p1, p2, cv2.RANSAC, 6.0)
            if H is not None and mask is not None and int(mask.sum()) > 0:
                inl = mask.ravel().astype(bool)
                disp = (p2.reshape(-1, 2) - p1.reshape(-1, 2))[inl]
                dx, dy = float(np.median(disp[:, 0])), float(np.median(disp[:, 1]))
                proj = cv2.perspectiveTransform(p1[inl].reshape(-1, 1, 2), H).reshape(-1, 2)
                resid = float(np.median(np.linalg.norm(proj - p2[inl].reshape(-1, 2), axis=1)))
    # Edge retention inside normal mask (Canny).
    en = cv2.Canny(gn, 60, 160) > 0
    es = cv2.Canny(gs, 60, 160) > 0
    en &= mn
    es_d = cv2.dilate(es.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    edge_ret = float((en & es_d).sum()) / max(1, int(en.sum()))
    # Pixel change fraction and bbox/centroid body offset in rendered uv cells.
    adiff = np.abs(im.astype(np.int16) - norm.astype(np.int16)).max(axis=2)
    changed = (adiff > 12) | ((im[:, :, 3] >= 128) != mn)
    change_frac = float((changed & (mn | ms)).sum()) / max(1, int(mn.sum()))
    ys_n, xs_n = np.where(mn); ys_s, xs_s = np.where(ms)
    def uv_centroid(xs, ys):
        us, vs = [], []
        for x, y in zip(xs[::max(1, len(xs)//4000)], ys[::max(1, len(ys)//4000)]):
            u, v = A.px2uv(float(x), float(y))
            us.append(u * tf[0] + tf[1]); vs.append(v * tf[0] + tf[2])
        return (float(np.mean(us)), float(np.mean(vs))) if us else (0.0, 0.0)
    cn = uv_centroid(xs_n, ys_n); cs = uv_centroid(xs_s, ys_s)
    body_delta = math.hypot(cs[0] - cn[0], cs[1] - cn[1])
    # lower-quadrant roof retention (top 55% of normal bbox height).
    y_cut = int(ys_n.min() + (ys_n.max() - ys_n.min()) * 0.55)
    top = np.zeros_like(mn); top[ys_n.min():y_cut + 1, :] = mn[ys_n.min():y_cut + 1, :]
    top_ret = float((top & ms).sum()) / max(1, int(top.sum()))
    # Outer alpha extension beyond normal silhouette (halo / double outline suspect).
    ext_px = int((ms & ~mn).sum())
    ext_frac = ext_px / max(1, int(mn.sum()))
    # Saturated white halo in outer ring of candidate alpha.
    ring = (ms & ~cv2.erode(ms.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool))
    lum = 0.299 * im[:, :, 0].astype(float) + 0.587 * im[:, :, 1].astype(float) + 0.114 * im[:, :, 2].astype(float)
    ring_white = int((ring & (lum > 240)).sum())
    ring_dark = int((ring & (lum < 40)).sum())
    return {
        "visible_edge_retention": round(edge_ret, 4),
        "changed_pixel_fraction": round(change_frac, 4),
        "feature_match_dx_px": round(dx, 3) if dx is not None else None,
        "feature_match_dy_px": round(dy, 3) if dy is not None else None,
        "feature_h_residual_px": round(resid, 3) if resid is not None else None,
        "main_body_centroid_delta_cells": round(body_delta, 4),
        "roof_upper_alpha_retention": round(top_ret, 4),
        "alpha_extension_ratio": round(ext_frac, 4),
        "edge_ring_white_px": ring_white,
        "edge_ring_dark_px": ring_dark,
        "double_outline_suspect": bool(ext_frac > 0.06 or (ext_frac > 0.03 and ring_white + ring_dark > 200)
                                       or ring_white > 400 or ring_dark > 800),
    }


def draw_grid(im, wl, hl, tf):
    # px for uv (render transform included)
    def uv2px(u, v):
        u0, v0 = (u - tf[1]) / tf[0], (v - tf[2]) / tf[0]
        return (A.AX + (u0 - v0) * A.CELL, A.AY - (u0 + v0) * A.HALF)
    base = Image.fromarray(comp_white(im)).convert("RGBA")
    ov = Image.new("RGBA", base.size, (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)
    for i in range(wl + 1):
        a = uv2px(i, 0); b = uv2px(i, hl)
        dr.line([a, b], fill=(25, 120, 255, 230), width=2)
    for j in range(hl + 1):
        a = uv2px(0, j); b = uv2px(wl, j)
        dr.line([a, b], fill=(25, 120, 255, 230), width=2)
    # footprint cells at 0.5 alpha-centroid lines and anchor
    dr.ellipse([A.AX - 5, A.AY - 5, A.AX + 5, A.AY + 5], outline=(255, 40, 40, 255), width=3)
    return Image.alpha_composite(base, ov).convert("RGB")


def save_evidence(req_id, norm, im, wl, hl, tf, rec):
    d = OUT / req_id
    d.mkdir(parents=True, exist_ok=True)
    n_im = Image.fromarray(norm, "RGBA")
    c_im = Image.fromarray(im, "RGBA")
    n_im.save(d / "normal.png")
    c_im.save(d / "candidate.png")
    # alpha overlay: normal red, candidate cyan
    a_n = norm[:, :, 3] >= 128; a_s = im[:, :, 3] >= 128
    ov = np.zeros((norm.shape[0], norm.shape[1], 3), dtype=np.uint8)
    ov[a_n] = (220, 60, 60)
    ov[a_s] = (40, 190, 210)
    ov[a_n & a_s] = (245, 240, 225)
    Image.fromarray(ov).save(d / "alpha_overlay.png")
    # diff heatmap
    diff = np.abs(im.astype(np.int16) - norm.astype(np.int16))[:, :, :3].max(axis=2).astype(np.float32)
    diff = np.clip(diff * 3.0, 0, 255).astype(np.uint8)
    heat = cv2.applyColorMap(diff, cv2.COLORMAP_INFERNO)
    Image.fromarray(cv2.cvtColor(heat, cv2.COLOR_BGR2RGB)).save(d / "diff_heatmap.png")
    grid = draw_grid(im, wl, hl, tf)
    grid.save(d / "ground_grid_overlay.png")
    # combined review sheet with labels
    w, h = 600, 600
    sheet = Image.new("RGB", (w * 2, h * 2), (245, 245, 240))
    tiles = [
        ("normal", Image.fromarray(comp_white(norm))),
        ("candidate", Image.fromarray(comp_white(im))),
        ("alpha overlay (red=normal, cyan=cand)", Image.fromarray(ov)),
        ("diff heatmap", Image.fromarray(cv2.cvtColor(heat, cv2.COLOR_BGR2RGB))),
    ]
    draw = ImageDraw.Draw(sheet)
    for idx, (label, img) in enumerate(tiles):
        im2 = img.resize((w, h), Image.LANCZOS)
        x = (idx % 2) * w; y = (idx // 2) * h
        sheet.paste(im2, (x, y))
        draw.rectangle([x + 4, y + 4, x + 390, y + 28], fill=(20, 20, 20))
        draw.text((x + 10, y + 9), req_id + " " + rec["sprite"] + " " + rec["state"] + " | " + label, fill=(255, 255, 255))
    sheet.save(d / "sheet.jpg", quality=88)
    # ground grid alone 1200
    return str((d / "sheet.jpg").relative_to(ROOT)).replace(os.sep, "/")


def main():
    mapping = list(csv.DictReader(open(EXT / "mapping.csv", encoding="utf-8-sig")))
    mapping = [r for r in mapping if r["req_id"].startswith("R") and not r["req_id"].startswith("R73") and r["req_id"] != "ANIM-01"]
    manifest = {r["path"]: r["sha256"] for r in json.loads((EXT / "MANIFEST.json").read_text(encoding="utf-8-sig"))}
    man_rows = []
    for r in mapping:
        p = EXT / r["path"]
        man_rows.append({
            "req_id": r["req_id"], "path": r["path"], "exists": p.exists(),
            "sha_ok": p.exists() and sha(p) == r["output_sha256"],
            "manifest_ok": manifest.get(r["path"]) == r["output_sha256"],
            "size_ok": p.exists() and Image.open(p).size == (1200, 1200),
            "mode": Image.open(p).mode if p.exists() else "",
        })
    print("mapping rows", len(mapping), "files ok", sum(1 for x in man_rows if x["sha_ok"] and x["manifest_ok"] and x["size_ok"]))
    rows = []
    for req_id, sprite, state, wl, hl, open_stall, normal_path, rel in SPECS:
        spec = (wl, hl, open_stall, normal_path)
        spath = EXT / rel
        norm = A.load_rgba(ROOT / normal_path)
        im = A.load_rgba(spath)
        tf = A.FIT_MAP.get(sprite, (1.0, 0.0, 0.0, None))
        rec = A.measure_one("R1213", sprite, spec, state, state_path=spath)
        # recompute quads for evaluate, same definitions as audit_static/decide_static.
        sq, sqerr = A.quad_from_mask(im[:, :, 3] >= 128)
        nq, nqerr = A.quad_from_mask(norm[:, :, 3] >= 128)
        if nq:
            nq = dict(nq); nq["quad"] = A.apply_tf(nq["quad"], tf[:3]); nq["F"] = A.apply_tf([nq["F"]], tf[:3])[0]
        if sq:
            sq = dict(sq); sq["quad"] = A.apply_tf(sq["quad"], tf[:3]); sq["F"] = A.apply_tf([sq["F"]], tf[:3])[0]
        if tf[3]:
            nq = dict(nq or {}); nq["quad"] = A.apply_tf(tf[3], tf[:3]); nq["F"] = nq["quad"][0]
        reasons, insuff, basis = D.evaluate(rec, sprite, spec, state, im, norm, sq, nq, sqerr, tf)
        sm = structure_metrics(norm, im, rec, wl, hl, tf)
        extra_fail = []
        if sm["double_outline_suspect"]:
            extra_fail.append("double_outline_suspect")
        if sm["feature_h_residual_px"] is not None and sm["feature_h_residual_px"] > 4.0:
            extra_fail.append("feature_residual_gt4px")
        if state == "damage":
            if sm["main_body_centroid_delta_cells"] > 0.15:
                extra_fail.append("body_centroid_gt0.15")
            if sm["roof_upper_alpha_retention"] < 0.30:
                extra_fail.append("roof_upper_retention_lt30")
            if sm["changed_pixel_fraction"] < 0.002:
                extra_fail.append("no_visible_damage_edit")
            if sm["visible_edge_retention"] < 0.5:
                extra_fail.append("visible_structure_edge_retention_lt50")
        else:
            if sm["changed_pixel_fraction"] < 0.005:
                extra_fail.append("ruin_no_visible_edit")
        verdict = "passed"
        if insuff:
            verdict = "insufficient_evidence"
        elif reasons or extra_fail:
            verdict = "needs_rework_or_review"
        rec.update({
            "req_id": req_id, "verdict": verdict, "ext_path": rel,
            "normal_exists": (ROOT / normal_path).exists(),
            "normal_sha_matches_mapping": sha(ROOT / normal_path) == next((m["source_sha256"] for m in mapping if m["path"] == rel), ""),
            "input_mode": Image.open(spath).mode, "input_size": "x".join(map(str, Image.open(spath).size)),
            "evaluate_reasons": ";".join(reasons), "evaluate_insufficient": ";".join(insuff),
            "evaluate_basis": ";".join(basis), "extra_review_flags": ";".join(extra_fail),
            "sheet": save_evidence(req_id, norm, im, wl, hl, tf, rec),
        })
        # recompute metrics with evaluate applied? keep rec from measure_one.
        rec.update(sm)
        rows.append(rec)
        print(req_id, sprite, state, verdict, "reasons=", rec["evaluate_reasons"], "extra=", rec["extra_review_flags"],
              "W", rec.get("ground_werr_pct"), "D", rec.get("ground_derr_pct"), "center", rec.get("ground_center_err"),
              "ov", rec.get("ground_overflow"), "iou", rec.get("ground_iou"), "wall", rec.get("wall_worst_deg"),
              "fs", rec.get("ground_front_shift_cells"), "area", rec.get("ruin_ground_area_ratio"),
              "in", rec.get("ruin_inside_fraction"), "rc", rec.get("ruin_center_err"), "adj", rec.get("ruin_adjacent_overlap_cells2"),
              "edge", rec.get("visible_edge_retention"), "chg", rec.get("changed_pixel_fraction"), "top", rec.get("roof_upper_alpha_retention"))
    cols = []
    for r in rows:
        for k in r:
            if k not in cols:
                cols.append(k)
    with open(OUT / "R1213_static_audit.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=cols); w.writeheader(); w.writerows(rows)
    summary = {
        "schema": "r1213-day10-static-audit-1",
        "inputs": len(rows),
        "verdicts": {v: sum(1 for r in rows if r["verdict"] == v) for v in sorted({r["verdict"] for r in rows})},
        "input_hash_checks": man_rows,
        "rows": [{k: r.get(k) for k in ("req_id", "sprite", "state", "verdict", "evaluate_reasons", "evaluate_insufficient",
                                         "extra_review_flags", "ground_werr_pct", "ground_derr_pct", "ground_center_err",
                                         "ground_overflow", "ground_iou", "wall_worst_deg", "ground_front_shift_cells",
                                         "ruin_ground_area_ratio", "ruin_inside_fraction", "ruin_center_err",
                                         "ruin_adjacent_overlap_cells2", "orb_h_inliers", "visible_edge_retention",
                                         "changed_pixel_fraction", "main_body_centroid_delta_cells",
                                         "roof_upper_alpha_retention", "double_outline_suspect", "sheet")} for r in rows],
    }
    (OUT / "R1213_static_audit_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    print("VERDICTS", summary["verdicts"])


if __name__ == "__main__":
    main()
