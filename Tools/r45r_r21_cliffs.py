# -*- coding: utf-8 -*-
"""R2.1：各 R0 岩体面统计（范围、高度、法线朝向、面积、体积线索）。"""
import json
import os

import cv2
import numpy as np
from scipy.spatial import ConvexHull

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
V3 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R0", "v3")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R21")


def poly_mask(shape, pts):
    m = np.zeros(shape, np.uint8)
    cv2.fillPoly(m, [np.asarray(pts, np.int32)], 1)
    return m.astype(bool)


def hull_area(X, Y):
    if len(X) < 3:
        return 0.0
    try:
        return float(ConvexHull(np.c_[X, Y]).volume)
    except Exception:
        return 0.0


def main():
    pts = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    nrm = np.load(os.path.join(MOG, "normal.npy")).astype(np.float64)
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    with open(os.path.join(EVID, "..", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    n = np.asarray(meta["plane_camera_coords"]["n"])
    d = float(meta["plane_camera_coords"]["d"])
    e1 = np.asarray(meta["frame_camera_coords"]["e1"])
    e2 = np.asarray(meta["frame_camera_coords"]["e2"])
    with open(os.path.join(V3, "regions_v3.json"), encoding="utf-8") as f:
        v3 = json.load(f)

    h, w = mask.shape
    stats = {}
    for r in v3["rock_faces"]:
        m = poly_mask((h, w), r["points"]) & mask
        ys, xs = np.nonzero(m)
        if len(ys) == 0:
            continue
        P = pts[ys, xs]
        Z = P @ n + d
        X, Y = P @ e1, P @ e2
        N = nrm[ys, xs]
        ref = N[0]
        s = np.where(N @ ref < 0, -1.0, 1.0)[:, None]
        Na = N * s
        mn = np.median(Na, axis=0)
        mn /= max(np.linalg.norm(mn), 1e-9)
        nx, ny, nz = float(mn @ e1), float(mn @ e2), float(mn @ n)
        cam_dir = -P / np.clip(np.linalg.norm(P, axis=1, keepdims=True), 1e-9, None)
        facing = float(np.median(np.sum(Na * cam_dir, axis=1)))
        area = hull_area(X, Y)
        z02, z50, z98 = np.percentile(Z, [2, 50, 98])
        stats[r["id"]] = {
            "kind": "shore_rock" if r["id"].startswith("shore_rock") else "cliff",
            "pixels": int(m.sum()),
            "plan_bbox": [round(float(np.ptp(X)), 3), round(float(np.ptp(Y)), 3)],
            "plan_hull_area": round(area, 3),
            "z_above_water": [round(float(z02), 3), round(float(z50), 3), round(float(z98), 3)],
            "normal_e1_e2_up": [round(nx, 3), round(ny, 3), round(nz, 3)],
            "angle_from_vertical_deg": round(float(np.degrees(np.arccos(np.clip(abs(nz), 0, 1)))), 1),
            "camera_facing_median": round(facing, 3),
            "bbox_volume_proxy": round(area * float(z98 - z02), 3),
        }

    with open(os.path.join(R21, "cliffs_stats.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=1)
    for k, v in stats.items():
        print("%-14s %s bbox=%s z=%s area=%s vol=%s facing=%s" %
              (k, v["kind"], v["plan_bbox"], v["z_above_water"], v["plan_hull_area"],
               v["bbox_volume_proxy"], v["camera_facing_median"]))
    print("wrote cliffs_stats.json")


if __name__ == "__main__":
    main()
