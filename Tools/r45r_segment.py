# -*- coding: utf-8 -*-
"""R45-R R0 v2 分割辅助：颜色采样、候选遮罩、放大裁切检查。"""
import json
import os
import sys

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")

SAMPLES = [
    ("water_deep", 120, 120), ("water_deep2", 1200, 300), ("water_deep3", 1100, 1000),
    ("water_shallow", 200, 600), ("water_shallow2", 1150, 700), ("water_shallow3", 700, 1000),
    ("foam1", 300, 880), ("foam2", 560, 910), ("foam3", 870, 830),
    ("sand1", 350, 800), ("sand2", 450, 860), ("sand3", 320, 740),
    ("grass1", 600, 600), ("grass2", 700, 500), ("grass3", 450, 650),
    ("rock1", 500, 260), ("rock2", 900, 300), ("rock3", 1000, 420),
    ("veg1", 600, 120), ("veg2", 330, 330), ("veg3", 980, 330),
    ("rock_offshore", 680, 900), ("rock_front_a", 730, 810), ("rock_front_b", 880, 790),
    ("foam_r1", 1080, 670), ("foam_r2", 1020, 710), ("foam_r3", 960, 750),
    ("foam_r4", 900, 790), ("foam_r5", 850, 820),
    ("edge_r1", 1085, 655), ("edge_r2", 1025, 695), ("edge_r3", 965, 735),
    ("edge_r4", 905, 775), ("edge_r5", 855, 805),
    ("foam_b1", 300, 870), ("foam_b2", 380, 920), ("foam_b3", 460, 950), ("foam_b4", 540, 965),
    ("sand_dry1", 350, 800), ("sand_dry2", 450, 860),
]


def load():
    data = np.fromfile(SRC, dtype=np.uint8)
    return cv2.imdecode(data, cv2.IMREAD_COLOR)


def sample():
    bgr = load()
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
    for name, x, y in SAMPLES:
        r = 5
        hp = hsv[y - r:y + r + 1, x - r:x + r + 1].reshape(-1, 3)
        bp = bgr[y - r:y + r + 1, x - r:x + r + 1].reshape(-1, 3)
        h = np.median(hp, axis=0).astype(int)
        b = np.median(bp, axis=0).astype(int)
        print(f"{name:14s} HSV=({h[0]:3d},{h[1]:3d},{h[2]:3d}) "
              f"RGB=({b[2]:3d},{b[1]:3d},{b[0]:3d})")


def compute_masks():
    bgr = load()
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
    h, s, v = cv2.split(hsv)
    strong = ((h >= 82) & (h <= 125) & (s >= 55) & (v >= 90)).astype(np.uint8)
    near = cv2.dilate(strong, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (41, 41)))
    pale = ((s < 75) & (v >= 185)).astype(np.uint8)
    water = ((strong | (pale & near)) > 0).astype(np.uint8)
    water = cv2.morphologyEx(water, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    water = cv2.morphologyEx(water, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    land = (1 - water).astype(np.uint8)
    n, labels, stats, cents = cv2.connectedComponentsWithStats(land, 8)
    keep = np.zeros_like(land)
    comps = []
    for i in range(1, n):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area < 3000:
            continue
        keep[labels == i] = 1
        comps.append({
            "label": i,
            "area": area,
            "bbox": [int(stats[i, cv2.CC_STAT_LEFT]), int(stats[i, cv2.CC_STAT_TOP]),
                     int(stats[i, cv2.CC_STAT_WIDTH]), int(stats[i, cv2.CC_STAT_HEIGHT])],
        })
    os.makedirs(V2, exist_ok=True)
    cv2.imwrite(os.path.join(V2, "mask_land.png"), keep * 255)
    cv2.imwrite(os.path.join(V2, "mask_water.png"), water * 255)
    with open(os.path.join(V2, "components.json"), "w", encoding="utf-8") as f:
        json.dump(comps, f, indent=2)
    contours, _ = cv2.findContours(keep, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    paths = []
    for c in contours:
        if cv2.contourArea(c) < 3000:
            continue
        approx = cv2.approxPolyDP(c, 1.0, True)
        paths.append([[int(p[0][0]), int(p[0][1])] for p in approx])
    with open(os.path.join(V2, "candidate_paths.json"), "w", encoding="utf-8") as f:
        json.dump(paths, f)
    vis = bgr.copy()
    cv2.drawContours(vis, contours, -1, (255, 0, 255), 1)
    cv2.imwrite(os.path.join(V2, "mask_overlay.png"), vis)
    print("components:", json.dumps(comps))
    print("paths:", len(paths), "points:", [len(p) for p in paths])


def compute_sand(s_min=20, v_min=220, tag=""):
    bgr = load()
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
    h, s, v = cv2.split(hsv)
    rch = bgr[..., 2].astype(np.int16)
    bch = bgr[..., 0].astype(np.int16)
    island = cv2.imread(os.path.join(V2, "mask_land.png"), cv2.IMREAD_GRAYSCALE)
    sand = ((h >= 8) & (h <= 38) & (s >= s_min) & (s <= 175) &
            (v >= v_min) & (rch > bch + 25)).astype(np.uint8)
    sand = cv2.morphologyEx(sand, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    sand = cv2.morphologyEx(sand, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    sand = ((sand > 0) & (island > 127)).astype(np.uint8)
    n, labels, stats, _ = cv2.connectedComponentsWithStats(sand, 8)
    comps = []
    keep = np.zeros_like(sand)
    for i in range(1, n):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area < 500:
            continue
        comps.append({"label": i, "area": area,
                      "bbox": [int(stats[i, 0]), int(stats[i, 1]), int(stats[i, 2]), int(stats[i, 3])]})
        keep[labels == i] = 1
    cv2.imwrite(os.path.join(V2, f"mask_sand{tag}.png"), keep * 255)
    vis = bgr.copy()
    cnts, _ = cv2.findContours(keep, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cv2.drawContours(vis, cnts, -1, (0, 255, 0), 1)
    cv2.imwrite(os.path.join(V2, f"sand{tag}_overlay.png"), vis)
    print("sand components:", json.dumps(comps))


def zoom(x0, y0, x1, y1, scale, out, with_mask=None):
    bgr = load()
    crop = bgr[y0:y1, x0:x1]
    big = cv2.resize(crop, None, fx=scale, fy=scale, interpolation=cv2.INTER_NEAREST)
    layers = []
    if with_mask in ("island", "both"):
        layers.append(("mask_land.png", (255, 0, 255)))
    if with_mask in ("sand", "both"):
        layers.append(("mask_sand.png", (0, 255, 0)))
    for name, color in layers:
        mask_path = os.path.join(V2, name)
        if not os.path.exists(mask_path):
            continue
        mask = cv2.imread(mask_path, cv2.IMREAD_GRAYSCALE)
        m = mask[y0:y1, x0:x1]
        mb = cv2.resize(m, None, fx=scale, fy=scale, interpolation=cv2.INTER_NEAREST)
        cnts, _ = cv2.findContours((mb > 127).astype(np.uint8), cv2.RETR_LIST, cv2.CHAIN_APPROX_NONE)
        cv2.drawContours(big, cnts, -1, color, 2)
    h, w = big.shape[:2]
    for x in range((x0 // 10) * 10, x1 + 1, 10):
        px = int((x - x0) * scale)
        if px < 0 or px >= w:
            continue
        major = (x % 50 == 0)
        col = (0, 0, 255) if major else (210, 210, 255)
        cv2.line(big, (px, 0), (px, h - 1), col, 1)
        if major:
            cv2.putText(big, str(x), (px + 2, 14), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
            cv2.putText(big, str(x), (px + 2, h - 6), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
    for y in range((y0 // 10) * 10, y1 + 1, 10):
        py = int((y - y0) * scale)
        if py < 0 or py >= h:
            continue
        major = (y % 50 == 0)
        col = (0, 0, 255) if major else (210, 210, 255)
        cv2.line(big, (0, py), (w - 1, py), col, 1)
        if major:
            cv2.putText(big, str(y), (2, py + 12), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
            cv2.putText(big, str(y), (w - 46, py + 12), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
    os.makedirs(V2, exist_ok=True)
    cv2.imwrite(out, big)
    print(out)


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "sample"
    if mode == "sample":
        sample()
    elif mode == "mask":
        compute_masks()
    elif mode == "sand":
        compute_sand(20, 220, "")
    elif mode == "sand60":
        compute_sand(60, 220, "60")
    elif mode == "sand85":
        compute_sand(85, 190, "85")
    elif mode == "zoom":
        zoom(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]),
             float(sys.argv[6]), sys.argv[7])
    elif mode in ("maskzoom", "sandzoom", "bothzoom"):
        kind = {"maskzoom": "island", "sandzoom": "sand", "bothzoom": "both"}[mode]
        zoom(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]),
             float(sys.argv[6]), sys.argv[7], with_mask=kind)
    else:
        raise SystemExit("unknown mode")
