# -*- coding: utf-8 -*-
"""R45-R R0 v2：拆分沙滩水线/草沙线并拼装最终岛体轮廓。"""
import json
import os
import sys

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")


def load_json(name):
    with open(os.path.join(V2, name), encoding="utf-8") as f:
        return np.asarray(json.load(f), np.float64)


def nearest_index(path, xy):
    d = np.linalg.norm(path - np.asarray(xy, np.float64), axis=1)
    return int(np.argmin(d))


def sand_arcs(tag=""):
    sand = load_json(f"sand_smoothed{tag}.json")
    li = int(np.argmin(sand[:, 0]))
    ri = int(np.argmax(sand[:, 0]))
    n = len(sand)
    idx1 = [(li + i) % n for i in range((ri - li) % n + 1)]
    idx2 = [(ri + i) % n for i in range((li - ri) % n + 1)]
    arc1 = sand[idx1]
    arc2 = sand[idx2]
    seaward, landward = (arc1, arc2) if arc1[:, 1].mean() > arc2[:, 1].mean() else (arc2, arc1)
    data = {
        "left_index": li, "right_index": ri,
        "left_point": sand[li].tolist(), "right_point": sand[ri].tolist(),
        "waterline": seaward.tolist(),
        "grass_line": landward.tolist(),
        "waterline_mean_y": float(seaward[:, 1].mean()),
        "grass_mean_y": float(landward[:, 1].mean()),
    }
    with open(os.path.join(V2, f"beach_arcs{tag}.json"), "w", encoding="utf-8") as f:
        json.dump(data, f)
    print("left", data["left_point"], "right", data["right_point"])
    print("waterline pts", len(seaward), "end", seaward[-1].tolist(), "grass pts", len(landward))
    print("waterline mean y", round(data["waterline_mean_y"], 1), "grass mean y", round(data["grass_mean_y"], 1))


def preview_beach():
    bgr = cv2.imdecode(np.fromfile(SRC, np.uint8), cv2.IMREAD_COLOR)
    with open(os.path.join(V2, "beach_arcs.json"), encoding="utf-8") as f:
        data = json.load(f)
    for key, color in (("waterline", (255, 128, 0)), ("grass_line", (0, 255, 0))):
        pts = np.asarray(data[key], np.int32).reshape(-1, 1, 2)
        cv2.polylines(bgr, [pts], False, color, 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(V2, "beach_lines_preview.png"), bgr)
    print("beach_lines_preview.png")


def zoom_beach(x0, y0, x1, y1, scale, out, arcs_name="beach_arcs.json"):
    bgr = cv2.imdecode(np.fromfile(SRC, np.uint8), cv2.IMREAD_COLOR)
    big = cv2.resize(bgr[y0:y1, x0:x1], None, fx=scale, fy=scale, interpolation=cv2.INTER_NEAREST)
    with open(os.path.join(V2, arcs_name), encoding="utf-8") as f:
        data = json.load(f)
    for key, color in (("waterline", (255, 128, 0)), ("grass_line", (0, 255, 0))):
        pts = np.asarray(data[key], np.float64)
        sp = np.stack([(pts[:, 0] - x0) * scale, (pts[:, 1] - y0) * scale], 1).astype(np.int32)
        cv2.polylines(big, [sp], False, color, 2, cv2.LINE_AA)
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
    mode = sys.argv[1] if len(sys.argv) > 1 else "arcs"
    if mode == "arcs":
        sand_arcs("")
    elif mode == "arcs60":
        sand_arcs("60")
    elif mode == "arcs85":
        sand_arcs("85")
    elif mode == "preview":
        preview_beach()
    elif mode == "zoom":
        zoom_beach(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]),
                   float(sys.argv[6]), sys.argv[7],
                   sys.argv[8] if len(sys.argv) > 8 else "beach_arcs.json")
    else:
        raise SystemExit("arcs|arcs60|preview|zoom")
