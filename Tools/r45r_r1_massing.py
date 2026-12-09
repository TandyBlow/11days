# -*- coding: utf-8 -*-
"""R1：概念相机投影 + 多组三维体块假设（平面布局、剖面、Blender 规格）。"""
import json
import math
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
R45 = os.path.join(ROOT, "ArtSource", "R45R")
V2 = os.path.join(R45, "01_analysis", "v2")
V3 = os.path.join(R45, "01_analysis", "v3")
CAM = os.path.join(R45, "02_camera")
SPEC = os.path.join(R45, "04_whitebox")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R1")
os.makedirs(SPEC, exist_ok=True)
os.makedirs(EVID, exist_ok=True)

with open(os.path.join(CAM, "concept_camera.json"), encoding="utf-8") as f:
    CAMJ = json.load(f)
A = math.radians(CAMJ["nominal"]["azimuth_deg"])
E = math.radians(CAMJ["nominal"]["elevation_deg"])
S = 100.0

R = np.array([math.cos(A), -math.sin(A), 0.0])
U = np.array([-math.sin(A) * math.sin(E), -math.cos(A) * math.sin(E), math.cos(E)])
FV = np.array([-math.sin(A) * math.cos(E), -math.cos(A) * math.cos(E), -math.sin(E)])


def unproject(pts, z):
    pts = np.asarray(pts, np.float64)
    a = pts[:, 0] / S
    b = -pts[:, 1] / S
    t = (b * math.cos(E) - z) / math.sin(E)
    return np.stack([a * R[0] + b * U[0] + t * FV[0],
                     a * R[1] + b * U[1] + t * FV[1]], axis=1)


def unproject3(sx, sy, z):
    a = sx / S
    b = -sy / S
    t = (b * math.cos(E) - z) / math.sin(E)
    return a * R + b * U + t * FV


def resample(pts, n):
    pts = np.asarray(pts, np.float64)
    d = np.r_[0.0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    if d[-1] <= 1e-9:
        return np.repeat(pts[:1], n, axis=0)
    s = np.linspace(0.0, d[-1], n)
    x = np.interp(s, d, pts[:, 0])
    y = np.interp(s, d, pts[:, 1])
    return np.stack([x, y], axis=1)


def orient(a, b):
    if (np.linalg.norm(a[0] - b[0]) + np.linalg.norm(a[-1] - b[-1])) > \
            (np.linalg.norm(a[0] - b[-1]) + np.linalg.norm(a[-1] - b[0])):
        return b[::-1].copy()
    return b


def ring_norm(ring):
    ring = np.asarray(ring, np.float64)
    a = 0.0
    n = len(ring)
    for i in range(n):
        x1, y1 = ring[i]
        x2, y2 = ring[(i + 1) % n]
        a += x1 * y2 - x2 * y1
    return ring if a > 0 else ring[::-1]


def band(foot, top, foot_z, top_z, n=14):
    f = resample(foot, n)
    t = orient(f, resample(top, n))
    ring = np.vstack([unproject(f, foot_z), unproject(t, top_z)[::-1]])
    return ring_norm(ring)


def split_face(poly):
    pts = np.asarray(poly, np.float64)
    i0, i1 = int(np.argmin(pts[:, 0])), int(np.argmax(pts[:, 0]))
    if i0 > i1:
        i0, i1 = i1, i0
    c1 = np.vstack([pts[i0:i1 + 1]])
    c2 = np.vstack([pts[i1:], pts[:i0 + 1]])
    if len(c1) < 2:
        c1 = np.vstack([c1, pts[i0 + 1:i0 + 2]])
    if len(c2) < 2:
        c2 = np.vstack([c2, pts[i1 + 1:i1 + 2]])
    return (c1, c2) if c1[:, 1].mean() > c2[:, 1].mean() else (c2, c1)


def gap_med(foot, top, n=14):
    f = resample(foot, n)
    t = orient(f, resample(top, n))
    return float(np.median(f[:, 1] - t[:, 1]))


def load(name):
    with open(os.path.join(V3 if name.endswith("raw.json") else V2, name), encoding="utf-8") as f:
        return json.load(f)


raw = load("regions_v3_raw.json")
island = np.asarray(load("island_final.json"), np.float64)
beach = load("beach_final.json")
faces = {r["id"]: np.asarray(r["points"], np.float64) for r in raw["rock_faces"]}
lines = {l["id"]: np.asarray(l["points"], np.float64) for l in raw["lines"]}

north_foot = lines["north_bottom"]
north_top = lines["north_top"]
tower_foot = lines["tower_bottom"]
tower_top = lines["tower_top"]
b_foot, b_top = split_face(faces["east_boulders"])
west_foot = np.array([[218, 392], [207, 425], [206, 460], [207, 500], [212, 528],
                      [222, 545], [210, 575], [218, 640], [230, 660]], np.float64)
west_top = np.array([[268, 398], [248, 430], [240, 460], [240, 510], [252, 530],
                     [240, 542], [270, 555], [305, 588]], np.float64)

G_n = gap_med(north_foot, north_top)
G_t = gap_med(tower_foot, tower_top)
G_b = gap_med(b_foot, b_top)
print("gaps px  north %.1f  tower %.1f  boulders %.1f" % (G_n, G_t, G_b))

HYP = {
    "h1": {"desc": "概念相机读法：近垂直崖面，东塔与东岩分开，西北/西侧各自成体",
           "k": "cos", "r": 0.25, "t_vill": 0.35, "h_west": 1.9, "west_r": 0.25,
           "north_benches": 1, "merge_east": False},
    "h2": {"desc": "游戏压缩读法（竖向因子 0.5）：同平面结构，高度放大 1.5-1.7 倍",
           "k": "squash", "r": 0.25, "t_vill": 0.6, "h_west": 3.2, "west_r": 0.25,
           "north_benches": 1, "merge_east": False},
    "h3": {"desc": "缓坡读法：北壁两级台坎、西坡大退距",
           "k": "cos", "r": 0.25, "t_vill": 0.35, "h_west": 1.5, "west_r": 0.7,
           "north_benches": 2, "merge_east": False},
}


def face_height(gap, r, k_eff):
    return gap / (S * (k_eff + r * math.sin(E)))


def sil_height(p, H):
    """按该段轮廓实际所处的（剪影）高度选取反投影高度。"""
    x, y = p
    if y >= 620:
        return 0.0
    if x >= 940:
        if y >= 430:
            return H["boulders"]
        if y >= 260:
            return H["tower"]
        return H["north"]
    if x <= 640:
        return H["north"] if y <= 300 else H["west"]
    return H["north"] if y <= 300 else 0.35 * H["north"]


def base_ring(cfg, t_vill, z_north_top, z_tower_top, z_b_top):
    H = {"west": cfg["h_west"], "north": z_north_top, "tower": z_tower_top, "boulders": z_b_top}
    zraw = np.array([sil_height(p, H) for p in island])
    k = 9
    zt = np.r_[zraw[-k:], zraw, zraw[:k]]
    zs = np.convolve(zt, np.ones(k) / k, mode="same")[k:-k]
    mask = island[:, 1] >= 620
    if not (mask.any() and (~mask).any()):
        return ring_norm(unproject(island, zs))
    start = int(np.argmax(~mask))
    order = np.r_[np.arange(start, len(island)), np.arange(0, start)]
    isl_r, zr, m_r = island[order], zs[order], mask[order]
    T = np.where(m_r)[0]
    i0, i1 = int(T[0]), int(T[-1])
    keep = np.vstack([isl_r[:i0], isl_r[i1 + 1:]])
    zkeep = np.r_[zr[:i0], zr[i1 + 1:]]
    gr = unproject(np.asarray(beach["grass_line"], float), 0.12)
    if (np.linalg.norm(gr[0] - keep[-1]) + np.linalg.norm(gr[-1] - keep[0])) > \
            (np.linalg.norm(gr[-1] - keep[-1]) + np.linalg.norm(gr[0] - keep[0])):
        gr = gr[::-1]
    return ring_norm(np.vstack([unproject(keep, zkeep), gr]))


def build(hkey):
    cfg = HYP[hkey]
    k_eff = math.cos(E) if cfg["k"] == "cos" else 0.5
    r = cfg["r"]
    h_n = face_height(G_n, r, k_eff)
    h_t = face_height(G_t, r, k_eff)
    h_b = face_height(G_b, r, k_eff)
    t_vill = cfg["t_vill"]
    z_north_top = t_vill + h_n
    z_tower_top = t_vill + h_t
    z_b_top = 0.2 + h_b

    plan_base = base_ring(cfg, t_vill, z_north_top, z_tower_top, z_b_top)

    masses = [{"name": "slab_island", "poly": plan_base.round(3).tolist(),
               "z0": 0.0, "z1": round(t_vill, 3)}]
    masses.append({"name": "beach_slab",
                   "poly": band(np.asarray(beach["waterline"], float), np.asarray(beach["grass_line"], float),
                                0.0, 0.12).round(3).tolist(),
                   "z0": 0.0, "z1": 0.12})
    # 崖面可见海岸线是崖顶剪影：按崖顶高度反投影；台顶边线也按同一高度
    masses.append({"name": "west_flank",
                   "poly": band(west_foot, west_top, cfg["h_west"], cfg["h_west"]).round(3).tolist(),
                   "z0": 0.0, "z1": round(cfg["h_west"], 3)})

    if cfg["north_benches"] == 1:
        masses.append({"name": "north_wall", "poly": band(north_foot, north_top, t_vill, z_north_top).round(3).tolist(),
                       "z0": round(t_vill, 3), "z1": round(z_north_top, 3)})
    else:
        mid = resample(north_foot, 14) + resample(north_top, 14)
        mid = mid / 2.0
        h1 = 0.45 * h_n
        masses.append({"name": "north_bench_low",
                       "poly": band(north_foot, mid, t_vill, t_vill + h1).round(3).tolist(),
                       "z0": round(t_vill, 3), "z1": round(t_vill + h1, 3)})
        masses.append({"name": "north_bench_up",
                       "poly": band(mid, north_top, t_vill + h1, z_north_top).round(3).tolist(),
                       "z0": round(t_vill + h1, 3), "z1": round(z_north_top, 3)})

    if cfg["merge_east"]:
        foot_m = np.vstack([tower_foot, b_foot[1:]])
        top_m = np.vstack([tower_top, b_top[1:]])
        z_m = max(z_tower_top, z_b_top)
        masses.append({"name": "east_mass", "poly": band(foot_m, top_m, t_vill, z_m).round(3).tolist(),
                       "z0": round(t_vill, 3), "z1": round(z_m, 3)})
    else:
        masses.append({"name": "east_tower", "poly": band(tower_foot, tower_top, t_vill, z_tower_top).round(3).tolist(),
                       "z0": round(t_vill, 3), "z1": round(z_tower_top, 3)})
        masses.append({"name": "east_boulders", "poly": band(b_foot, b_top, 0.2, z_b_top).round(3).tolist(),
                       "z0": 0.2, "z1": round(z_b_top, 3)})

    return {"hyp": hkey, "desc": cfg["desc"], "params": {
        "k_eff": round(k_eff, 4), "setback_ratio": r, "t_vill": t_vill,
        "h_north": round(h_n, 3), "h_tower": round(h_t, 3), "h_boulders": round(h_b, 3),
        "h_west": cfg["h_west"],
        "screen_gaps_px": {"north": round(G_n, 1), "tower": round(G_t, 1), "boulders": round(G_b, 1)}},
        "masses": masses, "plan_base": plan_base.round(3).tolist()}


def plan_plot(spec, path):
    pc = np.asarray(spec["plan_base"])
    x0, x1 = pc[:, 0].min() - 1, pc[:, 0].max() + 1
    y0, y1 = pc[:, 1].min() - 1, pc[:, 1].max() + 1
    sc = 70.0
    W, H = int((x1 - x0) * sc), int((y1 - y0) * sc)
    img = np.full((H, W, 3), 245, np.uint8)

    def to_px(pts):
        pts = np.asarray(pts, np.float64)
        return np.stack([(pts[:, 0] - x0) * sc, H - (pts[:, 1] - y0) * sc], axis=1).astype(np.int32)

    cv2.fillPoly(img, [to_px(pc)], (225, 235, 240))
    zmax = max(m["z1"] for m in spec["masses"]) or 1.0
    for m in spec["masses"]:
        if m["name"] == "slab_island":
            continue
        g = int(210 - 150 * (m["z1"] / zmax))
        cv2.fillPoly(img, [to_px(m["poly"])], (g, g, g))
        cv2.polylines(img, [to_px(m["poly"])], True, (40, 40, 40), 1)
        c = np.asarray(m["poly"]).mean(axis=0)
        cv2.putText(img, "%s z=%.1f" % (m["name"], m["z1"]),
                    (int((c[0] - x0) * sc) - 20, H - int((c[1] - y0) * sc)),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.45, (20, 20, 20), 1, cv2.LINE_AA)
    cv2.putText(img, "%s top view  (%.1f x %.1f units)" % (spec["hyp"], x1 - x0, y1 - y0),
                (12, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(path, img)


def profiles(spec, path):
    masses = [m for m in spec["masses"]]
    pc = np.asarray(spec["plan_base"])
    cx, cy = pc[:, 0].mean(), pc[:, 1].mean()
    D = np.array([math.sin(A), math.cos(A)]) * -1.0
    L = np.array([math.cos(A), -math.sin(A)])
    s = np.linspace(-8, 8, 321)
    zmax = max(m["z1"] for m in masses) + 0.4
    CW, CH = 900, 320
    img = np.full((CH * 2 + 30, CW, 3), 250, np.uint8)
    for row, (axis, name) in enumerate(((D, "section along camera depth"), (L, "section across (lateral)"))):
        pts = np.stack([cx + s * axis[0], cy + s * axis[1]], axis=1)
        zz = np.zeros(len(s))
        for m in masses:
            poly = np.asarray(m["poly"], np.int32)
            for i, p in enumerate(pts):
                if cv2.pointPolygonTest(poly, (float(p[0]), float(p[1])), False) >= 0:
                    zz[i] = max(zz[i], m["z1"])
        top = row * (CH + 15)
        for i in range(len(s) - 1):
            xa = int((s[i] + 8) / 16 * (CW - 40)) + 20
            xb = int((s[i + 1] + 8) / 16 * (CW - 40)) + 20
            ya = int(top + CH - 30 - zz[i] / zmax * (CH - 60))
            yb = int(top + CH - 30 - zz[i + 1] / zmax * (CH - 60))
            cv2.line(img, (xa, ya), (xb, yb), (60, 60, 60), 2)
            cv2.line(img, (xa, top + CH - 30), (xa, ya), (215, 215, 215), 1)
        cv2.line(img, (20, top + CH - 30), (CW - 20, top + CH - 30), (120, 120, 120), 1)
        cv2.putText(img, "%s top: %s  (vertical 0..%.1f units, no exaggeration)" % (spec["hyp"], name, zmax),
                    (20, top + 22), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(path, img)


def views_for(spec):
    pc = np.asarray(spec["plan_base"])
    x0, x1 = pc[:, 0].min(), pc[:, 0].max()
    y0, y1 = pc[:, 1].min(), pc[:, 1].max()
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    Wc = unproject3(674.0, 583.5, 1.4)
    res_top = [1348, 900]
    scale_top = max(x1 - x0, (y1 - y0) * res_top[0] / res_top[1]) * 1.12
    D2 = np.array([math.sin(A), math.cos(A)])
    L2 = np.array([math.cos(A), -math.sin(A)])
    rel = pc - np.array([cx, cy])
    span_lat = float(np.ptp(rel @ L2))
    span_dep = float(np.ptp(rel @ D2))
    res_side = [1348, 900]
    scale_side = max(span_dep, 6.0 * res_side[0] / res_side[1]) * 1.12
    return {
        "concept": {"location": (Wc - FV * 40).round(3).tolist(), "target": Wc.round(3).tolist(),
                    "ortho_scale": 13.48, "res": [1348, 1167], "top": False},
        "top": {"location": [round(cx, 3), round(cy, 3), 40.0], "target": [round(cx, 3), round(cy, 3), 0.0],
                "ortho_scale": round(scale_top, 2), "res": res_top, "top": True},
        "side": {"location": [round(cx + R[0] * 40, 3), round(cy + R[1] * 40, 3), round(2.0, 3)],
                 "target": [round(cx, 3), round(cy, 3), 1.0],
                 "ortho_scale": round(scale_side, 2), "res": res_side, "top": False},
    }


def main():
    for hkey in ("h1", "h2", "h3"):
        spec = build(hkey)
        spec["camera_nominal"] = CAMJ["nominal"]
        spec["views"] = views_for(spec)
        with open(os.path.join(SPEC, "hyp_%s.json" % hkey), "w", encoding="utf-8") as f:
            json.dump(spec, f, ensure_ascii=False, indent=1)
        plan_plot(spec, os.path.join(EVID, "plan_%s.png" % hkey))
        profiles(spec, os.path.join(EVID, "profile_%s.png" % hkey))
        print(hkey, spec["params"])
        for m in spec["masses"]:
            b = np.asarray(m["poly"])
            print("  %-14s z %.2f..%.2f  poly %3d  bbox x %.1f..%.1f y %.1f..%.1f" %
                  (m["name"], m["z0"], m["z1"], len(m["poly"]),
                   b[:, 0].min(), b[:, 0].max(), b[:, 1].min(), b[:, 1].max()))


if __name__ == "__main__":
    main()
