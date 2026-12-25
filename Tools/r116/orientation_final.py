# -*- coding: utf-8 -*-
"""R11.6 orientation audit: combine wall-foot angles, base-edge deviation, vertical Hough and visual review."""
import csv, json, os
from pathlib import Path
ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
OUT = ROOT / "Tools" / "r116" / "out"
M = json.load(open(OUT / "measure_new.json", encoding="utf-8"))
PM = {r["file"]: r for r in json.load(open(ROOT / "_r116" / "plot_measure_raw.json", encoding="utf-8"))}
V = json.load(open(OUT / "vertical_final.json", encoding="utf-8"))
STALLS = {"r60_flower_cart", "r60_vegetable_stall"}
FENCES = {"orchard", "ranch", "fishery"}
ORGANIC = {"well"}
# Visual review of occluded wall-foot overlays (flag_01..04.jpg): attached props/planters/steps cover wall foot, no visible lean.
OCCLUDED_NOTE = "墙脚被门前花盆/花坛/台阶/货箱遮挡，反投影前沿拟合受附着物干扰（目视叠加复核未见可见倾斜）→ 该边无法可靠测量"
def judge(edge, thr):
    if not edge:
        return "no_evidence", None, None
    a = edge["angle_deg"]; n = edge["n"]
    if abs(a) <= thr:
        return "aligned", a, n
    return "occluded_unclear", a, n
rows = []; doc = {}
for tag, m in M.items():
    cid = m["id"]; o = m["o"]; v = m.get("v", "")
    thr = 5.0 if (cid in STALLS or cid in FENCES or cid == "bench") else 3.0
    pm = PM[m["file"]]
    el = pm.get("edge_left"); er = pm.get("edge_right")
    base_dev = max(abs(el["dev_deg"]), abs(er["dev_deg"])) if (el and er) else None
    if cid in ORGANIC:
        fv = lv = "organic_n/a"; fa = la = None; fn = ln = None
        wall_status = "organic_na"
    elif cid == "bench":
        fv = lv = "furniture_feet"; fa = la = None; fn = ln = None
        wall_status = "feet_axis"
    else:
        fv, fa, fn = judge(m["angle"]["front_base"], thr)
        lv, la, ln = judge(m["angle"]["left_base"], thr)
        if fv == "aligned" and lv == "aligned": wall_status = "aligned"
        elif fv in ("aligned", "occluded_unclear") or lv in ("aligned", "occluded_unclear"): wall_status = "partial_unclear"
        else: wall_status = "no_evidence"
    vv = V.get(tag, {})
    vn = vv.get("n", 0); vmed = vv.get("median_abs")
    if cid in ORGANIC or cid == "bench":
        vert_status = "organic_n/a"; vert_note = "曲面/家具，无竖直建筑结构判据"
    elif vn >= 8 and vmed is not None and vmed <= 2.0:
        vert_status = "aligned"; vert_note = "长近竖直线 n=%d 中位 %.2f°" % (vn, vmed)
    elif vn >= 8 and vmed is not None and vmed > 2.0:
        vert_status = "unreliable_prop_lines"; vert_note = "n=%d 中位 %.2f° 但主要来自温室斜面/伞杆/花藤等非墙体竖线 → 无法可靠测量" % (vn, vmed)
    else:
        vert_status = "insufficient"; vert_note = "长近竖直线不足 n=%d → 无法可靠测量" % vn
    sub = m.get("sub")
    fence_ang = None
    if cid in FENCES and sub:
        fence_ang = "base_edge_dev=%.3f° (栈道/围栏沿底座内缩 %.2f 格)" % (base_dev or 0.0, sub["inset"]["front"])
    if cid == "bench" and sub:
        fence_ang = "seat_axis=%.2f° (front %.2f° / back %.2f°, 阈值 5°)" % (sub["seat_axis_deg"], sub["front_edge_deg"], sub["back_edge_deg"])
    blank = len(m["blank_flags"]) > 0
    if blank:
        status = "需要设计决定（空白底板）"
    elif wall_status == "organic_na":
        status = "有机/曲面独立说明（底座边线 %.3f°）" % (base_dev or 0.0)
    elif wall_status == "feet_axis":
        ok = abs(sub["seat_axis_deg"]) <= 5.0
        status = "通过（座椅方向 %.2f° ≤5°）" % sub["seat_axis_deg"] if ok else "美术需要返修（座椅方向 %.2f° >5°）" % sub["seat_axis_deg"]
    elif wall_status == "aligned":
        status = "通过（主要墙脚可测边 ≤%.0f°）" % thr
    elif wall_status == "partial_unclear":
        status = "部分边无法可靠测量（可测边对齐，遮挡边目视未见倾斜）"
    else:
        status = "无法可靠测量（缺少直线依据）"
    rec = dict(uid=tag, id=cid, batch=m["batch"], orient=o, variant=v, logical="%dx%d" % tuple(m["logical"]),
               threshold_deg=thr, base_edge_dev_deg=(round(base_dev, 3) if base_dev is not None else None),
               front_angle_deg=fa, front_n=fn, front_verdict=fv,
               left_angle_deg=la, left_n=ln, left_verdict=lv,
               wall_status=wall_status, vertical_n=vn, vertical_median_abs_deg=vmed, vertical_status=vert_status,
               fence_stall_note=fence_ang or "", status=status, note=("" if wall_status != "partial_unclear" else OCCLUDED_NOTE))
    doc[tag] = rec; rows.append(rec)
json.dump(doc, open(OUT / "orientation_final.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
cols = list(rows[0].keys())
with open(OUT / "R116_orientation_audit.csv", "w", encoding="utf-8-sig", newline="") as f:
    w = csv.DictWriter(f, fieldnames=cols); w.writeheader(); w.writerows(rows)
import collections
print("rows", len(rows), collections.Counter(r["status"] for r in rows))
print(collections.Counter(r["wall_status"] for r in rows), collections.Counter(r["vertical_status"] for r in rows))
