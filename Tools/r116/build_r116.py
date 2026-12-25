# -*- coding: utf-8 -*-
"""R11.6 build: runtime visual_fit.json (96 entries) + manifest/footprint/annotation/rework outputs.

New-art ids (27): identity runtime fit (scale=1, dx=dy=0), measured from independent annotations.
Retained ids (69): keep R11.5 fits, with loophole fixes (tree/lamp real rules, big_tree shift, occlusion, stale basis).
"""
import csv
import json
import math
import os
import shutil
from copy import deepcopy
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
R116 = ROOT / "Tools" / "r116"
OUT = R116 / "out"
RES = ROOT / "Assets" / "Resources" / "R115"
CELL = 70.71067811865476
HALF = CELL * 0.5
PX_WORLD = 0.002
MAX_UPSCALE = 4.0 / 3.0
TOL_W = 0.05
TOL_D = 0.05
TOL_CENTER = 0.15
TOL_OVERFLOW = 0.15
IOU_RECT = 0.90
IOU_ORGANIC = 0.75
BENCH_IOU_MIN = 0.30

CN_STATUS = {
    "passed": "已量化通过", "fixed_and_passed": "工程修复后通过", "needs_redraw": "美术需要返修",
    "needs_design_decision": "需要设计决定", "missing_art": "缺少正式资源", "uncertain": "无法可靠测量",
}
RULE_BY_CLS = {
    "building": "strict_rect_iou90", "building_courtyard": "strict_rect_iou90",
    "building_open": "open_stall_iou75", "landmark": "strict_rect_iou90",
    "ground_cover_rect": "strict_rect_iou90", "ground_cover_organic": "organic_iou75",
    "landmark_circle": "organic_iou75", "prop": "prop_anchor_overflow15",
    "fence_wall": "prop_anchor_overflow15", "bench": "bench_feet_rule",
    "tree": "tree_trunk_rule", "lamp": "lamp_base_rule", "well": "well_platform_rule",
}
IOU_MIN_BY_CLS = {
    "building": IOU_RECT, "building_courtyard": IOU_RECT, "landmark": IOU_RECT,
    "ground_cover_rect": IOU_RECT, "building_open": IOU_ORGANIC,
    "ground_cover_organic": IOU_ORGANIC, "landmark_circle": IOU_ORGANIC,
    "prop": 0.0, "fence_wall": 0.0, "bench": BENCH_IOU_MIN, "tree": 0.0, "lamp": 0.0, "well": 0.0,
}


def poly_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]
        x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return abs(s) * 0.5


def signed_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]
        x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return s * 0.5


def clip_poly(subject, clip):
    def inside(p, a, b):
        return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= 0

    def inter(p1, p2, a, b):
        x1, y1 = p1
        x2, y2 = p2
        x3, y3 = a
        x4, y4 = b
        den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
        if abs(den) < 1e-12:
            return p2
        t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
        return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))

    if signed_area(clip) < 0:
        clip = list(reversed(clip))
    out = list(subject)
    for i in range(len(clip)):
        a = clip[i]
        b = clip[(i + 1) % len(clip)]
        inp = out
        out = []
        if not inp:
            break
        s = inp[-1]
        for e in inp:
            if inside(e, a, b):
                if not inside(s, a, b):
                    out.append(inter(s, e, a, b))
                out.append(e)
            elif inside(s, a, b):
                out.append(inter(s, e, a, b))
            s = e
    return out


def rect_poly(r):
    u0, v0, u1, v1 = r
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def bounds_of(p):
    us = [q[0] for q in p]
    vs = [q[1] for q in p]
    return min(us), min(vs), max(us), max(vs)


def transform_poly(p, s, du, dv):
    return [(q[0] * s + du, q[1] * s + dv) for q in p]


def transpose_poly(p):
    return [(v, u) for (u, v) in p]


def metrics_for(p, wl, hl, iou_min):
    u0, v0, u1, v1 = bounds_of(p)
    W = u1 - u0
    D = v1 - v0
    werr = (W - wl) / float(wl)
    derr = (D - hl) / float(hl)
    cu = (u0 + u1) * 0.5
    cv = (v0 + v1) * 0.5
    center = math.hypot(cu - wl * 0.5, cv - hl * 0.5)
    ov = [max(0.0, -u0), max(0.0, u1 - wl), max(0.0, -v0), max(0.0, v1 - hl)]
    logical = rect_poly((0.0, 0.0, float(wl), float(hl)))
    inter = clip_poly(p, logical)
    ai = poly_area(inter)
    ap = poly_area(p)
    al = float(wl * hl)
    union = ap + al - ai
    iou = ai / union if union > 1e-9 else 0.0
    return dict(u0=u0, v0=v0, u1=u1, v1=v1, W=W, D=D, werr=werr, derr=derr,
                cu=cu, cv=cv, center=center, ov_front=ov[0], ov_right=ov[1],
                ov_back=ov[2], ov_left=ov[3], max_overflow=max(ov),
                iou=iou, iou_min=iou_min)


def passes(m, cls):
    if cls in ("tree",):
        return (m["max_overflow"] <= TOL_OVERFLOW + 1e-9 and 0.25 - 1e-9 <= 1.0 + m["werr"] <= 0.5 + 1e-9
                and 0.25 - 1e-9 <= 1.0 + m["derr"] <= 0.5 + 1e-9)
    if cls == "lamp":
        return (m["max_overflow"] <= TOL_OVERFLOW + 1e-9 and 0.3 - 1e-9 <= 1.0 + m["werr"] <= 1.0 + 1e-9
                and 0.3 - 1e-9 <= 1.0 + m["derr"] <= 1.0 + 1e-9)
    if cls == "well":
        return (m["max_overflow"] <= TOL_OVERFLOW + 1e-9 and m["center"] <= TOL_CENTER + 1e-9
                and 1.0 + m["werr"] >= 0.5 - 1e-9 and 1.0 + m["derr"] >= 0.5 - 1e-9)
    if cls == "bench":
        return (m["max_overflow"] <= TOL_OVERFLOW + 1e-9 and m["center"] <= TOL_CENTER + 1e-9
                and m["iou"] >= BENCH_IOU_MIN - 1e-9)
    if cls in ("prop", "fence_wall"):
        return m["max_overflow"] <= TOL_OVERFLOW + 1e-9
    return (abs(m["werr"]) <= TOL_W + 1e-9 and abs(m["derr"]) <= TOL_D + 1e-9
            and m["center"] <= TOL_CENTER + 1e-9 and m["max_overflow"] <= TOL_OVERFLOW + 1e-9
            and m["iou"] >= m["iou_min"] - 1e-9)


def to_world(s, du, dv):
    dx = (du - dv) * CELL * PX_WORLD
    dy = (du + dv) * HALF * PX_WORLD
    return round(s, 6), round(dx, 6), round(dy, 6)


def from_world(s, dx, dy):
    du = 3.5355339 * dx + 7.0710678 * dy
    dv = -3.5355339 * dx + 7.0710678 * dy
    return s, du, dv


def is_identity(e, orient):
    s = e["scale1"] if orient == 1 else e["scale"]
    dx = e["dx1"] if orient == 1 else e["dx"]
    dy = e["dy1"] if orient == 1 else e["dy"]
    return abs(s - 1.0) < 1e-9 and abs(dx) < 1e-9 and abs(dy) < 1e-9


def dec_name(s):
    if s and (chr(92) + "u") in s:
        try:
            return s.encode("ascii").decode("unicode_escape")
        except Exception:
            return s
    return s


def tag_of(batch, it):
    if batch == "B" and it.get("v"):
        return "%s_%s_%s_o%s" % (batch, it["id"], it["v"], it.get("o", 0))
    return "%s_%s_o%s" % (batch, it["id"], it.get("o", 0))


def entry_poly(e, orient):
    flat = e["groundPoly1"] if orient == 1 else e["groundPoly0"]
    return [(flat[i], flat[i + 1]) for i in range(0, len(flat), 2)]


def rendered_metrics_from_entry(e, orient, flip=False):
    s, du, dv = from_world(e["scale1"] if orient == 1 else e["scale"], e["dx1"] if orient == 1 else e["dx"], e["dy1"] if orient == 1 else e["dy"])
    p = entry_poly(e, orient)
    if flip:
        p = transpose_poly(p)
    p = transform_poly(p, s, du, dv)
    wl = e["logicalW1"] if orient == 1 else e["logicalW"]
    hl = e["logicalH1"] if orient == 1 else e["logicalH"]
    return metrics_for(p, wl, hl, e.get("iouMin", IOU_RECT))


def old_sprite_file(cid, x, orient, variant):
    kind = x["kind"]
    if x.get("source") == "R56":
        prefix = os.path.basename(x["sprite"]).split("_v")[0]
        return "Assets/Resources/R56/Sprites/%s_v%d_o%d.png" % (prefix, variant, orient)
    if x.get("source") == "R59":
        return "Assets/Resources/R59/Sprites/%s_o%d.png" % (cid, orient)
    if x.get("source") == "R60":
        np = "_np" if cid in ("r60_fish_stall", "r60_lemonade_cart", "r60_flower_cart", "r60_vegetable_stall") else ""
        return "Assets/Resources/R60/Sprites/%s_o%d%s.png" % (cid, orient, np)
    if kind == "r61":
        if cid in ("r61_fence_white", "r61_stone_wall"):
            return "Assets/Resources/R61/Sprites/%s_m0.png" % cid
        return "Assets/Resources/R61/Sprites/%s_o%d.png" % (cid, orient)
    sp = x["sprite"]
    return sp.replace(str(ROOT).replace("\\", "/") + "/", "")


def states_for(cid, x):
    kind = x["kind"]
    if kind == "r61":
        if cid in ("r61_fence_white", "r61_stone_wall"):
            return [(0, 0)]
        return [(0, 0), (1, 0)] if x.get("swap") else [(0, 0)]
    if kind == "skin":
        return [(0, 0), (1, 0)]
    if cid == "bench":
        return [(0, 0), (1, 0)]
    if x.get("source") == "R56":
        return [(o, v) for v in range(3) for o in (0, 1)]
    return [(0, 0)]


def clean_basis(s):
    if not s:
        return s
    return s.replace("；row_house/pottery_shop/coastal_restaurant 因门廊台阶使拟合退化，改按 bbox 宽 566–568px(=4.0 格菱形) + 目视确认", "")


def main():
    old_cfg = json.load(open(OUT / "r115_visual_fit_backup.json", encoding="utf-8"))
    old_by = {e["id"]: e for e in old_cfg["entries"]}
    cat = json.load(open(ROOT / "Tools" / "r115" / "input" / "catalog_r114.json", encoding="utf-8"))
    ver = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
    meas = json.load(open(OUT / "measure_new.json", encoding="utf-8"))
    ann_new = json.load(open(R116 / "new_annotations.json", encoding="utf-8"))
    orient = json.load(open(OUT / "orientation_final.json", encoding="utf-8"))

    # catalog order (96 non-true) + true by base
    items, order = {}, []
    for x in cat:
        if x["kind"] == "true":
            continue
        if x["id"] not in items:
            items[x["id"]] = x
            order.append(x["id"])
    true_by_base = {}
    for x in cat:
        if x["kind"] == "true":
            base = x["id"][:-5] if x["id"].endswith("_True") else x["id"]
            true_by_base[base] = x
    assert len(order) == 96, len(order)
    assert len(true_by_base) == 48, len(true_by_base)

    # new-art tag tables
    tag_row, tag_target, tag_meta, id_tags = {}, {}, {}, {}
    for b in "ABCD":
        for it in ver["batches"][b]["files"]:
            tag = tag_of(b, it)
            tag_row[tag] = meas[tag]
            tag_target[tag] = it["target"]
            tag_meta[tag] = dict(batch=b, o=it.get("o", 0), v=it.get("v", ""))
            id_tags.setdefault(it["id"], []).append(tag)
    NEW_IDS = list(id_tags.keys())
    assert len(NEW_IDS) == 27 and len(tag_row) == 53, (len(NEW_IDS), len(tag_row))
    for nid in NEW_IDS:
        assert nid in old_by, nid

    entries_new = {}
    ann_assets = []
    for nid in NEW_IDS:
        x = items[nid]
        tags = id_tags[nid]
        o0_tags = [t for t in tags if tag_meta[t]["o"] == 0 and tag_meta[t]["v"] == ""]
        o1_tags = [t for t in tags if tag_meta[t]["o"] == 1 and tag_meta[t]["v"] == ""]
        assert len(o0_tags) == 1, (nid, o0_tags)
        r0tag = o0_tags[0]
        r0 = tag_row[r0tag]
        wl, hl = r0["logical"]
        blank_flags = []
        for t in tags:
            for fl in tag_row[t]["blank_flags"]:
                if fl not in blank_flags:
                    blank_flags.append(fl)
        any_occ = any(bool(tag_row[t]["occ"]) for t in tags)
        if nid == "well":
            cls = "well"
            poly0 = rect_poly(r0["design_rect"])
        elif nid == "bench":
            cls = "bench"
            poly0 = [tuple(q) for q in r0["sub"]["feet"]]
        elif nid in ("r60_flower_cart", "r60_vegetable_stall"):
            cls = "building_open"
            poly0 = [tuple(q) for q in r0["plot_quad"]]
        else:
            cls = "building"
            poly0 = [tuple(q) for q in r0["plot_quad"]]
        iou_min = IOU_MIN_BY_CLS[cls]
        rule = RULE_BY_CLS[cls]
        m0 = metrics_for(poly0, wl, hl, iou_min)
        has_sprite_o1 = len(o1_tags) == 1
        if has_sprite_o1:
            r1tag = o1_tags[0]
            r1 = tag_row[r1tag]
            wl1, hl1 = r1["logical"]
            if nid == "well":
                poly1 = rect_poly(r1["design_rect"])
            elif nid == "bench":
                poly1 = None
            else:
                poly1 = [tuple(q) for q in r1["plot_quad"]]
            m1 = metrics_for(poly1, wl1, hl1, iou_min) if poly1 is not None else None
        elif nid == "bench":
            # R55Orientable flipX mirrors raw hull: logical footprints swap to 1x2
            wl1, hl1 = hl, wl
            poly1 = poly0
            m1 = metrics_for(transpose_poly(poly0), wl1, hl1, iou_min)
            has_sprite_o1 = True
            r1 = None
        else:
            wl1, hl1 = wl, hl
            poly1 = None
            m1 = m0
            r1 = None
            r1tag = None

        status = "needs_design_decision" if blank_flags else "passed"
        if not passes(m0, cls):
            raise AssertionError("new art fails own rule: %s %s" % (nid, m0))
        if m1 is not None and not passes(m1, cls):
            raise AssertionError("new art o1 fails own rule: %s %s" % (nid, m1))
        note = ""
        if blank_flags:
            note = "待调查：纯铺装空白底板 — " + "；".join(blank_flags)
        basis0 = ann_new[r0tag]["basis"]
        e = dict(
            id=nid, name=dec_name(x["name"]), category=x["category"], kind=x["kind"], cls=cls, status=status,
            note=note, origin="R116_new", needsRedraw=False,
            logicalW=wl, logicalH=hl,
            rawW=round(m0["W"], 4), rawH=round(m0["D"], 4),
            rawU0=round(m0["u0"], 4), rawV0=round(m0["v0"], 4), rawU1=round(m0["u1"], 4), rawV1=round(m0["v1"], 4),
            scale=1.0, dx=0.0, dy=0.0,
            logicalW1=wl1, logicalH1=hl1,
            rawW1=round(m1["W"], 4) if (m1 is not None and r1 is not None) else 0.0,
            rawH1=round(m1["D"], 4) if (m1 is not None and r1 is not None) else 0.0,
            rawU01=round(m1["u0"], 4) if (m1 is not None and r1 is not None) else 0.0,
            rawV01=round(m1["v0"], 4) if (m1 is not None and r1 is not None) else 0.0,
            rawU11=round(m1["u1"], 4) if (m1 is not None and r1 is not None) else 0.0,
            rawV11=round(m1["v1"], 4) if (m1 is not None and r1 is not None) else 0.0,
            scale1=1.0, dx1=0.0, dy1=0.0,
            groundShape=("poly" if cls == "bench" else ("rect" if cls in ("building", "building_open", "well") else "poly")),
            groundW=round(m0["W"], 4), groundD=round(m0["D"], 4),
            groundCenterU=round(m0["cu"], 4), groundCenterV=round(m0["cv"], 4),
            overhangNote="",
            basis=basis0, confidence=ann_new[r0tag]["conf"], occlusion=(1 if any_occ else 0),
            groundPoly0=[round(float(c), 4) for q in poly0 for c in q],
            groundPoly1=[round(float(c), 4) for q in (poly1 if poly1 is not None else poly0) for c in q],
            rule=rule,
            werr=round(m0["werr"], 4), derr=round(m0["derr"], 4), centerErr=round(m0["center"], 3),
            overflow=round(m0["max_overflow"], 3), iou=round(m0["iou"], 4), iouMin=round(iou_min, 3),
            fixedW=round(m0["W"], 3), fixedD=round(m0["D"], 3),
            werr1=round(m1["werr"], 4), derr1=round(m1["derr"], 4), centerErr1=round(m1["center"], 3),
            overflow1=round(m1["max_overflow"], 3), iou1=round(m1["iou"], 4), iouMin1=round(iou_min, 3),
            fixedW1=round(m1["W"], 3), fixedD1=round(m1["D"], 3),
        )
        entries_new[nid] = e

        # annotation docs for every sprite of this id
        for t in tags:
            r = tag_row[t]
            meta = tag_meta[t]
            sub = r.get("sub") or {}
            ann_assets.append(dict(
                uid=t, id=nid, batch=meta["batch"], orientation=meta["o"], variant=meta["v"],
                file=tag_target[t], logical=r["logical"], logicalW=r["logical"][0], logicalH=r["logical"][1],
                designKind=r["design_kind"], body=r["body"], compound=r["compound"],
                plotQuad=r["plot_quad"], plotRect=r["plot_rect"], designRect=r["design_rect"],
                bodyMetrics=r["body"], compoundMetrics=r["compound"], plotMetrics=r["plot"], designMetrics=r["design"],
                bodyFill=r["body_fill"], compoundFill=r["compound_fill"],
                margins=r["margins"], plainMargins=r["plain_margins"], blankFlags=r["blank_flags"],
                sub=sub, fence=r.get("fence"),
                occurrence=dict(present=bool(r["occ"]), note=("标注备注：后侧/局部被遮挡（目视估计）" if r["occ"] else "无遮挡推测")),
                confidence=r["conf"], basis=r["basis"],
                wallAngle=r["angle"], orientationAudit=orient.get(t, {}),
            ))

    # ---- retained 69 entries + loophole fixes
    R3_STALE = "；row_house/pottery_shop/coastal_restaurant 因门廊台阶使拟合退化，改按 bbox 宽 566–568px(=4.0 格菱形) + 目视确认"
    entries = []
    for cid in order:
        if cid in entries_new:
            entries.append(entries_new[cid])
            continue
        e = deepcopy(old_by[cid])
        e["origin"] = "R115_retained"
        e["basis"] = clean_basis(e.get("basis", ""))
        e["note"] = (e.get("note") or "").replace(R3_STALE, "")
        if cid == "big_tree":
            raw = entry_poly(e, 0)
            s, du, dv = 1.0, 0.45, 0.34
            _, dx, dy = to_world(s, du, dv)
            m = metrics_for(transform_poly(raw, s, du, dv), 2, 2, 0.0)
            e.update(
                cls="tree", status="fixed_and_passed", rule="tree_trunk_rule", needsRedraw=False,
                scale=s, dx=dx, dy=dy, scale1=s, dx1=dx, dy1=dy, iouMin=0.0, iouMin1=0.0,
                rawW=round(m["W"] / s, 4) if False else e["rawW"], rawH=e["rawH"],
                groundShape="circle",
                werr=round(m["werr"], 4), derr=round(m["derr"], 4), centerErr=round(m["center"], 3),
                overflow=round(m["max_overflow"], 3), iou=round(m["iou"], 4),
                fixedW=round(m["W"], 3), fixedD=round(m["D"], 3),
                werr1=round(m["werr"], 4), derr1=round(m["derr"], 4), centerErr1=round(m["center"], 3),
                overflow1=round(m["max_overflow"], 3), iou1=round(m["iou"], 4),
                fixedW1=round(m["W"], 3), fixedD1=round(m["D"], 3),
                note="R11.6 工程修复：树干接触圆 (中心(-0.03,0.08) 半径0.42) 经 du=0.45,dv=0.34 平移后落入 2×2 格；树冠外伸允许（树规则不再自动通过）",
            )
            assert passes(m, "tree"), m
        elif cid == "lamp":
            raw = entry_poly(e, 0)
            m = metrics_for(raw, 1, 1, 0.0)
            st = "passed" if passes(m, "lamp") else "needs_redraw"
            e.update(
                cls="lamp", status=st, rule="lamp_base_rule", needsRedraw=(st == "needs_redraw"),
                scale=1.0, dx=0.0, dy=0.0, scale1=1.0, dx1=0.0, dy1=0.0, iouMin=0.0, iouMin1=0.0,
                groundShape="circle",
                werr=round(m["werr"], 4), derr=round(m["derr"], 4), centerErr=round(m["center"], 3),
                overflow=round(m["max_overflow"], 3), iou=round(m["iou"], 4),
                fixedW=round(m["W"], 3), fixedD=round(m["D"], 3),
                werr1=round(m["werr"], 4), derr1=round(m["derr"], 4), centerErr1=round(m["center"], 3),
                overflow1=round(m["max_overflow"], 3), iou1=round(m["iou"], 4),
                fixedW1=round(m["W"], 3), fixedD1=round(m["D"], 3),
                note="路灯规则：灯杆底座圆直径 0.58 格 (0.3–1.0)，溢出 0.14 ≤ 0.15；灯头外伸允许（路灯规则不再自动通过）",
            )
        if cid == "r61_wisteria_trellis":
            e["occlusion"] = 1
            if "后立柱" not in (e.get("note") or ""):
                e["note"] = ((e.get("note") or "") + "；后立柱被花串遮挡，位置为目视推测（遮挡推测，occlusion=True）").strip("；")
        entries.append(e)

    by_id = {e["id"]: e for e in entries}
    assert len(entries) == 96 and len(by_id) == 96

    # ---- global assertions (R11.6 loophole fixes enforced in runtime config)
    stats = dict(passed=0, fixed_and_passed=0, needs_redraw=0, needs_design_decision=0, missing_art=0, uncertain=0)
    for e in entries:
        stats[e["status"]] = stats.get(e["status"], 0) + 1
        cls = e["cls"]
        assert cls != "placeholder", e["id"]
        for o in (0, 1):
            s = e["scale1"] if o == 1 else e["scale"]
            assert s <= MAX_UPSCALE + 1e-6, (e["id"], o, s)
        non_pass = e["status"] not in ("passed", "fixed_and_passed")
        if non_pass:
            assert is_identity(e, 0) and is_identity(e, 1), ("non-pass entry has non-identity runtime fit", e["id"])
        if e["status"] == "passed":
            assert is_identity(e, 0) and is_identity(e, 1), ("passed entry must be identity", e["id"])
        if e["status"] == "fixed_and_passed":
            assert not (is_identity(e, 0) and is_identity(e, 1)), ("fixed entry has no fit", e["id"])
        e["needsRedraw"] = (e["status"] == "needs_redraw")
        # runtime rendered metrics must agree with entry metrics (what BuildSpecTests checks)
        for o in (0, 1):
            if o == 1 and e["rawW1"] == 0 and e["groundPoly1"] == e["groundPoly0"]:
                continue
            m = rendered_metrics_from_entry(e, o)
            ok = passes(m, cls)
            if e["status"] in ("passed", "fixed_and_passed"):
                assert ok, (e["id"], o, m, e["status"])
                ew = e["werr1"] if o == 1 else e["werr"]
                ed = e["derr1"] if o == 1 else e["derr"]
                ec = e["centerErr1"] if o == 1 else e["centerErr"]
                eo = e["overflow1"] if o == 1 else e["overflow"]
                ei = e["iou1"] if o == 1 else e["iou"]
                assert abs(m["werr"] - ew) < 0.006 and abs(m["derr"] - ed) < 0.006, (e["id"], o, "werr")
                assert abs(m["center"] - ec) < 0.006 and abs(m["max_overflow"] - eo) < 0.006, (e["id"], o, "center/ov")
                assert abs(m["iou"] - ei) < 0.03, (e["id"], o, "iou", m["iou"], ei)
            elif e["status"] == "needs_redraw":
                assert not ok, ("needs_redraw should fail rule", e["id"], o)
    if "bench" in entries_new:
        eb = entries_new["bench"]
        mb = rendered_metrics_from_entry(eb, 1, flip=True)
        assert abs(mb["werr"] - eb["werr1"]) < 0.006 and abs(mb["derr"] - eb["derr1"]) < 0.006 and abs(mb["center"] - eb["centerErr1"]) < 0.006, mb
        assert abs(mb["iou"] - eb["iou1"]) < 0.03 and passes(mb, "bench"), mb
        assert eb["logicalW1"] == 1 and eb["logicalH1"] == 2, eb
    if "big_tree" in by_id:
        # verify the entry is non-identity and passes tree rule (checked above); double-check shift values
        assert abs(by_id["big_tree"]["dx"] - 0.015556) < 1e-5 and abs(by_id["big_tree"]["dy"] - 0.055861) < 1e-5, by_id["big_tree"]

    # ---- runtime visual_fit.json
    cfg = dict(schema=2,
               note="R11.6 建筑视觉拟合：27 项新美术恒等运行时参数（scale=1,dx=dy=0），69 项保留资源沿用 R11.5 校准并修复树/路灯规则、遮挡标记与空白底板状态；非通过状态一律恒等运行时参数。",
               entries=entries)
    RES.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(parents=True, exist_ok=True)
    with open(RES / "visual_fit.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=1)
        f.write("\n")
    with open(OUT / "R116_visual_fit.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=1)
        f.write("\n")

    # ---- ground annotations json (new art detailed + retained summary)
    ann_doc = dict(
        schema="r116-ground-annotations-1",
        note="R11.6 新图独立标注（不读取目标网格生成轮廓，不复用 R11.5 旧图标注）：body/compound 为目视像素标注矩形，plotQuad 为独立 paving-to-wall 前沿拟合得到的设计用地四边形；单位=格，锚点 (0,0) 为占地前角 (600,1150)，x=600+(u-v)*70.710678, y=1150-(u+v)*35.355339。",
        assets=ann_assets,
        retainedR115=[dict(id=e["id"], rule=e.get("rule", ""), groundShape=e.get("groundShape", ""),
                           groundPoly0=e.get("groundPoly0"), groundPoly1=e.get("groundPoly1"),
                           basis=e.get("basis", ""), confidence=e.get("confidence", ""), occlusion=e.get("occlusion", 0))
                      for e in entries if e["id"] not in entries_new],
    )
    with open(OUT / "R116_ground_annotations.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(ann_doc, f, ensure_ascii=False, indent=1)
        f.write("\n")

    # ---- dynamic catalog enumeration (144 items x states) -> manifest + footprint audit
    def orient_cn(tag_uid):
        o = orient.get(tag_uid)
        if not o:
            return ("不适用（保留旧图，未在本轮重测朝向）", "", "")
        st = o.get("status", "")
        if str(tag_uid).startswith("C_bench"):
            return (st, 2.02, o.get("note", ""))
        fv = o.get("front_verdict", "")
        lv = o.get("left_verdict", "")
        dev = []
        if o.get("front_angle_deg") is not None and fv == "aligned":
            dev.append(abs(o["front_angle_deg"]))
        if o.get("left_angle_deg") is not None and lv == "aligned":
            dev.append(abs(o["left_angle_deg"]))
        ang = round(max(dev), 2) if dev else ""
        return (st, ang, o.get("note", ""))

    def state_metrics_new(nid, o, v):
        tags = id_tags[nid]
        want_v = "" if v == 0 else ("v%d" % v)
        cand = [t for t in tags if tag_meta[t]["o"] == o and tag_meta[t]["v"] == want_v]
        if not cand and o == 1 and nid == "bench":
            return None
        if not cand:
            return None
        r = tag_row[cand[0]]
        return r

    manifest_rows, audit_rows = [], []
    for x in cat:
        cid = x["id"]
        is_true = x["kind"] == "true"
        base = cid[:-5] if is_true and cid.endswith("_True") else cid
        if is_true and base not in items:
            continue
        bx = items[base]
        e = by_id[base]
        states = states_for(base, bx)
        for (o, v) in states:
            orient_tag = None
            if base in id_tags:
                tags = id_tags[base]
                want_v = "" if v == 0 else ("v%d" % v)
                for t in tags:
                    if tag_meta[t]["o"] == o and tag_meta[t]["v"] == want_v:
                        orient_tag = t
                        break
                if orient_tag is None and base == "bench" and o == 1:
                    orient_tag = [t for t in tags if tag_meta[t]["o"] == 0][0]
            if base in entries_new:
                src = "R116_new"
                if base in id_tags:
                    want_v = "" if v == 0 else ("v%d" % v)
                    cand = [t for t in id_tags[base] if tag_meta[t]["o"] == o and tag_meta[t]["v"] == want_v]
                    sprite = tag_target[cand[0]] if cand else tag_target[[t for t in id_tags[base] if tag_meta[t]["o"] == 0][0]]
                else:
                    sprite = ""
                m = None
                if orient_tag is not None:
                    r = tag_row[orient_tag]
                    if base == "bench" and o == 1:
                        wl_, hl_ = e["logicalW1"], e["logicalH1"]
                        pm = metrics_for(transpose_poly([tuple(q) for q in r["sub"]["feet"]]), wl_, hl_, e["iouMin1"])
                        m = dict(W=pm["W"], D=pm["D"], werr=pm["werr"], derr=pm["derr"], center=pm["center"], overflow=pm["max_overflow"], iou=pm["iou"])
                        plot_m = m
                    else:
                        m = dict(W=r["design"]["W"], D=r["design"]["D"], werr=r["design"]["werr"], derr=r["design"]["derr"],
                                 center=r["design"]["center_offset"], overflow=r["design"]["max_overflow"], iou=r["design"]["iou"])
                        plot_m = r["plot"]
                    row_o = r
                else:
                    m = None
                    plot_m = None
                    row_o = tag_row[orient_tag] if orient_tag else None
                body_fill = row_o["body_fill"] if row_o else ""
                compound_fill = row_o["compound_fill"] if row_o else ""
                blanks = "；".join(row_o["blank_flags"]) if row_o else ""
                sub = (row_o or {}).get("sub") or {}
                sub_kind = sub.get("kind", "")
                sub_ov = sub.get("metrics", {}).get("max_overflow", "") if sub.get("metrics") else ""
                if sub_kind == "bench":
                    sub_ov = 0.0
                sub_inset = ""
                if sub.get("inset"):
                    sub_inset = min(sub["inset"].values())
                occ = e.get("occlusion", 0)
                basis = row_o["basis"] if row_o else e["basis"]
                conf = row_o["conf"] if row_o else e["confidence"]
                ostatus, oang, onote = orient_cn(orient_tag) if orient_tag else ("不适用", "", "")
            else:
                src = "R115_retained"
                sprite = old_sprite_file(base, bx, o, v)
                m = None
                body_fill = compound_fill = blanks = sub_kind = sub_ov = sub_inset = ""
                occ = e.get("occlusion", 0)
                basis = e.get("basis", "")
                conf = e.get("confidence", "")
                ostatus, oang, onote = "不适用（保留旧图，未在本轮重测朝向）", "", ""

            fp = R56_fp(base, bx, o)
            if base in entries_new and base == "bench" and o == 1:
                fp = (e["logicalH"], e["logicalW"])
            ew = e["logicalW1"] if o == 1 else e["logicalW"]
            eh = e["logicalH1"] if o == 1 else e["logicalH"]
            werr = e["werr1"] if o == 1 else e["werr"]
            derr = e["derr1"] if o == 1 else e["derr"]
            cerr = e["centerErr1"] if o == 1 else e["centerErr"]
            ovf = e["overflow1"] if o == 1 else e["overflow"]
            iou = e["iou1"] if o == 1 else e["iou"]
            ioumin = e["iouMin1"] if o == 1 else e["iouMin"]
            if o == 1 and e["rawW1"] == 0 and e["groundPoly1"] == e["groundPoly0"] and not (base in entries_new and base == "bench"):
                werr, derr, cerr, ovf, iou, ioumin = e["werr"], e["derr"], e["centerErr"], e["overflow"], e["iou"], e["iouMin"]
            s_rt = e["scale1"] if o == 1 else e["scale"]
            dx_rt = e["dx1"] if o == 1 else e["dx"]
            dy_rt = e["dy1"] if o == 1 else e["dy"]
            rid = base + ("_True" if is_true else "")
            mode = "NG+" if is_true else "normal"
            mf = dict(W=ew, D=eh, werr=werr, derr=derr, center=cerr, overflow=ovf, iou=iou)
            if m:
                mf.update(W=m["W"], D=m["D"], werr=m["werr"], derr=m["derr"], center=m["center"], overflow=m["overflow"], iou=m["iou"])
            fp_cn = CN_STATUS.get(e["status"], e["status"])
            final_cn = fp_cn
            if e["status"] == "needs_design_decision":
                final_cn = "需要设计决定"
            elif ostatus.startswith("部分边无法可靠测量") or ostatus.startswith("无法可靠测量"):
                final_cn = "无法可靠测量"
            manifest_rows.append(dict(
                resource_id=rid, base_id=base, display_id=rid, is_true=("yes" if is_true else "no"), mode=mode,
                kind=bx["kind"], category=bx.get("category", ""), name=dec_name(e.get("name", "") or x.get("name", "") or ""),
                orientation=o, variant=("v%d" % v) if bx.get("source") == "R56" else "",
                sprite_path=sprite, logical_w=ew, logical_h=eh,
                runtime_scale=s_rt, dx=dx_rt, dy=dy_rt,
                cls=e["cls"], rule=e.get("rule", ""), access_status="已接入",
                footprint_status=fp_cn, orientation_status=ostatus, orientation_angle_dev_deg=oang,
                day10_status="", final_status=final_cn,
                measured_w=round(mf["W"], 3), measured_d=round(mf["D"], 3),
                width_err=round(mf["werr"], 4), depth_err=round(mf["derr"], 4),
                center_offset=round(mf["center"], 3), max_overflow=round(mf["overflow"], 3), iou=round(mf["iou"], 4),
                source=src, screenshot="",
            ))
            audit_rows.append(dict(
                resource_id=rid, base_id=base, mode=mode, orientation=o,
                variant=("v%d" % v) if bx.get("source") == "R56" else "",
                sprite_path=sprite, logical_w=ew, logical_h=eh, cls=e["cls"], rule=e.get("rule", ""),
                status=e["status"], status_cn=fp_cn, scale=s_rt, dx=dx_rt, dy=dy_rt,
                raw_w=e["rawW"], raw_d=e["rawH"], fixed_w=round(mf["W"], 3), fixed_d=round(mf["D"], 3),
                width_err=round(mf["werr"], 4), depth_err=round(mf["derr"], 4), center_offset=round(mf["center"], 3),
                max_overflow=round(mf["overflow"], 3), iou=round(mf["iou"], 4), iou_min=ioumin,
                body_fill=body_fill, compound_fill=compound_fill,
                sub_kind=sub_kind, sub_overflow=sub_ov, sub_inset_min=sub_inset,
                blank_flags=blanks, basis=basis, confidence=conf, occlusion=occ,
                orientation_status=ostatus, orientation_angle_dev_deg=oang, orientation_note=onote,
                source=src, screenshot="",
            ))

    # optional day10 merge
    d10_path = OUT / "day10_audit.json"
    d10 = {}
    if d10_path.exists():
        d10 = {r["id"]: r for r in json.load(open(d10_path, encoding="utf-8"))["items"]}
    for r in manifest_rows:
        base = r["base_id"]
        if base in d10:
            r["day10_status"] = d10[base].get("status_cn", "")
        elif base in entries_new:
            r["day10_status"] = "无需损伤表现"
        else:
            r["day10_status"] = "不适用（保留旧图）"

    # ---- write csvs
    def write_csv(path, rows):
        cols = list(rows[0].keys())
        with open(path, "w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, fieldnames=cols)
            w.writeheader()
            for r in rows:
                w.writerow(r)

    write_csv(OUT / "R116_asset_manifest.csv", manifest_rows)
    write_csv(OUT / "R116_footprint_audit.csv", audit_rows)

    # ---- rework csv (blank-base design decisions + Day10 art remakes)
    rework = []
    for nid in NEW_IDS:
        e = entries_new[nid]
        if e["status"] == "needs_design_decision":
            rework.append(dict(
                id=nid, batch=tag_meta[[t for t in id_tags[nid] if tag_meta[t]["o"] == 0][0]]["batch"],
                issue_type="空白底板待调查", status_cn="需要设计决定",
                evidence=e["note"], current_art=tag_target[[t for t in id_tags[nid] if tag_meta[t]["o"] == 0][0]],
                required_change="缩小或取消无功能纯铺装底板，使主体/庭院/入口占据设计用地；若留白有设计用途请在 manifest 中说明",
                rework_dir="R11.6_美术返修输入/" + nid,
            ))
        if nid in d10 and d10[nid].get("needs_remake") == "yes":
            rework.append(dict(
                id=nid, batch=tag_meta[[t for t in id_tags[nid] if tag_meta[t]["o"] == 0][0]]["batch"],
                issue_type="第十日损伤/倒塌/废墟素材不匹配", status_cn="第十日仍需处理",
                evidence=d10[nid].get("evidence", ""), current_art=tag_target[[t for t in id_tags[nid] if tag_meta[t]["o"] == 0][0]],
                required_change=d10[nid].get("required_change", ""),
                rework_dir="R11.6_美术返修输入/" + nid,
            ))
    if rework:
        write_csv(OUT / "R116_art_rework.csv", rework)

    # ---- summary
    manifest_states = len(manifest_rows)
    item_counts = {}
    for r in manifest_rows:
        if r["mode"] == "normal":
            item_counts[r["base_id"]] = item_counts.get(r["base_id"], 0) + 1
    summary = dict(
        schema="r116-summary-1",
        catalog_items_total=len(cat),
        catalog_items_normal=sum(1 for x in cat if x["kind"] != "true"),
        catalog_items_true=sum(1 for x in cat if x["kind"] == "true"),
        manifest_state_rows=manifest_states,
        manifest_normal_state_rows=sum(1 for r in manifest_rows if r["mode"] == "normal"),
        manifest_true_state_rows=sum(1 for r in manifest_rows if r["mode"] == "NG+"),
        audit_rows=len(audit_rows),
        new_ids=len(NEW_IDS),
        new_sprites=len(tag_row),
        new_by_status={k: sum(1 for nid in NEW_IDS if entries_new[nid]["status"] == k) for k in ("passed", "needs_design_decision", "needs_redraw")},
        new_ids_by_status={k: sorted(nid for nid in NEW_IDS if entries_new[nid]["status"] == k) for k in ("passed", "needs_design_decision", "needs_redraw")},
        entry_status_counts=stats,
        max_runtime_scale=max(max(e["scale"], e["scale1"]) for e in entries),
        non_identity_entries=sorted(e["id"] for e in entries if not (is_identity(e, 0) and is_identity(e, 1))),
        identity_entries_count=sum(1 for e in entries if is_identity(e, 0) and is_identity(e, 1)),
        occlusion_entries=sorted(e["id"] for e in entries if e.get("occlusion")),
        rework_rows=len(rework),
        rework_needs_design_decision=sum(1 for r in rework if r["status_cn"] == "需要设计决定"),
        rework_day10=sum(1 for r in rework if r["status_cn"] == "第十日仍需处理"),
        orientation_counts={},
        day10_counts={},
    )
    for r in manifest_rows:
        if r["mode"] != "normal":
            continue
        os_ = r["orientation_status"]
        summary["orientation_counts"][os_] = summary["orientation_counts"].get(os_, 0) + 1
        ds = r["day10_status"]
        if ds and r["base_id"] in entries_new:
            summary["day10_counts"][ds] = summary["day10_counts"].get(ds, 0) + 1
    with open(OUT / "summary.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: summary[k] for k in ("catalog_items_total", "manifest_state_rows", "manifest_normal_state_rows", "manifest_true_state_rows", "audit_rows", "new_ids", "new_sprites", "new_by_status", "entry_status_counts", "max_runtime_scale", "identity_entries_count", "occlusion_entries", "rework_rows")}, ensure_ascii=False))


def R56_fp(cid, x, o):
    kind = x["kind"]
    w, h = x["defW"], x["defH"]
    swap = False
    if kind == "r61" and x.get("swap"):
        swap = True
    if cid in ("r59_white_stone_cottage", "bench"):
        swap = True
    if swap and o == 1:
        return (h, w)
    return (w, h)


if __name__ == "__main__":
    main()
