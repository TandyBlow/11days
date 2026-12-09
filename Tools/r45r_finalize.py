# -*- coding: utf-8 -*-
"""R45-R R0 v2：从已检查的分割结果生成细线路径、SVG 与遮罩。"""
import json
import os
import sys

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")


def load():
    data = np.fromfile(SRC, dtype=np.uint8)
    return cv2.imdecode(data, cv2.IMREAD_COLOR)


def largest_contour(mask):
    cnts, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    return max(cnts, key=cv2.contourArea)


def smooth_closed(pts, k=5):
    arr = np.asarray(pts, np.float64)
    n = len(arr)
    pad = np.vstack([arr[-k:], arr, arr[:k]])
    ker = np.ones(2 * k + 1) / (2 * k + 1)
    x = np.convolve(pad[:, 0], ker, "same")[k:k + n]
    y = np.convolve(pad[:, 1], ker, "same")[k:k + n]
    return np.stack([x, y], 1)


def simplify(pts, eps=0.8):
    return cv2.approxPolyDP(pts.astype(np.float32).reshape(-1, 1, 2), eps, True).reshape(-1, 2)


def smooth_open(pts, k=2):
    if len(pts) < 3:
        return pts
    ker = np.ones(2 * k + 1) / (2 * k + 1)
    pad = np.vstack([pts[:k][::-1], pts, pts[-k:][::-1]])
    x = np.convolve(pad[:, 0], ker, "valid")
    y = np.convolve(pad[:, 1], ker, "valid")
    return np.stack([x, y], 1)


def build_island():
    land = cv2.imread(os.path.join(V2, "mask_land.png"), cv2.IMREAD_GRAYSCALE)
    pts = largest_contour(land).reshape(-1, 2)
    path = simplify(smooth_closed(pts, 5), 0.8)
    with open(os.path.join(V2, "island_smoothed.json"), "w", encoding="utf-8") as f:
        json.dump(path.tolist(), f)
    vis = load()
    cv2.polylines(vis, [path.astype(np.int32)], True, (255, 0, 255), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(V2, "outline_preview.png"), vis)
    print("island points:", len(path))
    for label, idx in (("minx", int(np.argmin(path[:, 0]))), ("maxx", int(np.argmax(path[:, 0]))),
                       ("miny", int(np.argmin(path[:, 1]))), ("maxy", int(np.argmax(path[:, 1])))):
        print(label, idx, path[idx].tolist())


def build_sand(tag=""):
    mask = cv2.imread(os.path.join(V2, f"mask_sand{tag}.png"), cv2.IMREAD_GRAYSCALE)
    pts = largest_contour(mask).reshape(-1, 2)
    path = simplify(smooth_closed(pts, 5), 0.8)
    with open(os.path.join(V2, f"sand_smoothed{tag}.json"), "w", encoding="utf-8") as f:
        json.dump(path.tolist(), f)
    print("sand points:", len(path))
    for label, idx in (("minx", int(np.argmin(path[:, 0]))), ("maxx", int(np.argmax(path[:, 0]))),
                       ("miny", int(np.argmin(path[:, 1]))), ("maxy", int(np.argmax(path[:, 1])))):
        print(label, idx, path[idx].tolist())


def snap():
    bgr = load()
    v = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)[..., 2].astype(np.float32)
    with open(os.path.join(V2, "island_smoothed.json"), encoding="utf-8") as f:
        path = np.asarray(json.load(f), np.float64)
    n = len(path)
    center = path.mean(0)
    out = path.copy()
    excl = np.zeros(n, bool)
    for i in range(n):
        p = path[i]
        if p[0] >= 1130 and p[1] <= 645:
            excl[i] = True
            continue
        in_right = 730 <= p[0] <= 1200 and 540 <= p[1] <= 1010
        in_stack = 615 <= p[0] <= 760 and 850 <= p[1] <= 1010
        if not (in_right or in_stack):
            continue
        t = path[(i + 1) % n] - path[(i - 1) % n]
        ln = np.linalg.norm(t)
        if ln < 1e-6:
            continue
        t /= ln
        nrm = np.array([-t[1], t[0]])
        if np.dot(center - p, nrm) < 0:
            nrm = -nrm
        best_s, best_drop = 0.0, 0.0
        for s in np.arange(-6, 46, 0.5):
            q0 = p + nrm * (s - 2.0)
            q1 = p + nrm * (s + 2.0)
            x0, y0 = int(round(q0[0])), int(round(q0[1]))
            x1, y1 = int(round(q1[0])), int(round(q1[1]))
            if not (0 <= x0 < v.shape[1] and 0 <= y0 < v.shape[0] and
                    0 <= x1 < v.shape[1] and 0 <= y1 < v.shape[0]):
                continue
            drop = float(v[y0, x0] - v[y1, x1])
            if drop > best_drop:
                best_drop, best_s = drop, s
        if best_drop > 12:
            out[i] = p + nrm * best_s
    sm = smooth_closed(out, 4)
    sm[excl] = path[excl]
    with open(os.path.join(V2, "island_snapped.json"), "w", encoding="utf-8") as f:
        json.dump(sm.tolist(), f)
    vis = load()
    cv2.polylines(vis, [sm.astype(np.int32)], True, (255, 0, 255), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(V2, "outline_snapped_preview.png"), vis)
    print("snapped points saved", len(sm))


def snap_canopy():
    bgr = load()
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV).astype(np.float32)
    with open(os.path.join(V2, "island_snapped.json"), encoding="utf-8") as f:
        path = np.asarray(json.load(f), np.float64)
    n = len(path)
    center = path.mean(0)
    out = path.copy()
    hit = np.zeros(n, bool)
    for i in range(n):
        p = path[i]
        if not (540 <= p[0] <= 820 and 30 <= p[1] <= 160):
            continue
        t = path[(i + 1) % n] - path[(i - 1) % n]
        ln = np.linalg.norm(t)
        if ln < 1e-6:
            continue
        t /= ln
        nrm = np.array([-t[1], t[0]])
        if np.dot(center - p, nrm) < 0:
            nrm = -nrm
        for s in np.arange(-4, 24.5, 0.5):
            q0 = p + nrm * (s - 2.0)
            q1 = p + nrm * (s + 2.0)
            x0, y0 = int(round(q0[0])), int(round(q0[1]))
            x1, y1 = int(round(q1[0])), int(round(q1[1]))
            if not (0 <= x0 < bgr.shape[1] and 0 <= y0 < bgr.shape[0] and
                    0 <= x1 < bgr.shape[1] and 0 <= y1 < bgr.shape[0]):
                continue
            hd = float(hsv[y0, x0, 0] - hsv[y1, x1, 0])
            sat = float(hsv[y1, x1, 1])
            if hd > 25 and sat > 80:
                out[i] = p + nrm * s
                hit[i] = True
                break
    idx = np.where(hit)[0]
    if len(idx):
        runs = np.split(idx, np.where(np.diff(idx) > 1)[0] + 1)
        for run in runs:
            if len(run) >= 5:
                out[run[0]:run[-1] + 1] = smooth_open(out[run[0]:run[-1] + 1], 2)
    with open(os.path.join(V2, "island_canopy.json"), "w", encoding="utf-8") as f:
        json.dump(out.tolist(), f)
    print("canopy snapped points:", int(hit.sum()))


def zoomline(x0, y0, x1, y1, scale, out, src_json="island_smoothed.json",
             color=(255, 0, 255)):
    bgr = load()
    big = cv2.resize(bgr[y0:y1, x0:x1], None, fx=scale, fy=scale, interpolation=cv2.INTER_NEAREST)
    with open(os.path.join(V2, src_json), encoding="utf-8") as f:
        path = np.asarray(json.load(f), np.float64)
    pts = np.stack([(path[:, 0] - x0) * scale, (path[:, 1] - y0) * scale], 1).astype(np.int32)
    cv2.polylines(big, [pts], True, color, 2, cv2.LINE_AA)
    h, w = big.shape[:2]
    for x in range((x0 // 10) * 10, x1 + 1, 10):
        px = int((x - x0) * scale)
        if 0 <= px < w:
            major = (x % 50 == 0)
            cv2.line(big, (px, 0), (px, h - 1), (0, 0, 255) if major else (210, 210, 255), 1)
            if major:
                cv2.putText(big, str(x), (px + 2, 14), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
    for y in range((y0 // 10) * 10, y1 + 1, 10):
        py = int((y - y0) * scale)
        if 0 <= py < h:
            major = (y % 50 == 0)
            cv2.line(big, (0, py), (w - 1, py), (0, 0, 255) if major else (210, 210, 255), 1)
            if major:
                cv2.putText(big, str(y), (2, py + 12), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
    cv2.imwrite(out, big)
    print(out)


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "island"
    if mode == "island":
        build_island()
    elif mode == "sand":
        build_sand("")
    elif mode == "sand60":
        build_sand("60")
    elif mode == "sand85":
        build_sand("85")
    elif mode == "snap":
        snap()
    elif mode == "canopy":
        snap_canopy()
    elif mode == "zoomline":
        zoomline(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]),
                 float(sys.argv[6]), sys.argv[7],
                 sys.argv[8] if len(sys.argv) > 8 else "island_smoothed.json")
    else:
        raise SystemExit("island|zoomline")
