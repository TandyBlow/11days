# -*- coding: utf-8 -*-
"""R45-R R0 v2：拼装岛体轮廓与沙滩边界，输出 SVG / PNG 遮罩 / 细线叠加。"""
import json
import os
import sys

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")


def load():
    return cv2.imdecode(np.fromfile(SRC, np.uint8), cv2.IMREAD_COLOR)


def load_json(name):
    with open(os.path.join(V2, name), encoding="utf-8") as f:
        return np.asarray(json.load(f), np.float64)


def save_json(name, obj):
    with open(os.path.join(V2, name), "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False)


def nearest_index(path, xy):
    return int(np.argmin(np.linalg.norm(path - np.asarray(xy, np.float64), axis=1)))


def arc_indices(n, i, j):
    return list(range(i, j + 1)) if i <= j else list(range(i, n)) + list(range(0, j + 1))


def median_smooth(pts, k=3):
    if len(pts) < 3:
        return pts
    pad = np.vstack([pts[:k][::-1], pts, pts[-k:][::-1]])
    out = np.empty_like(pts)
    for i in range(len(pts)):
        out[i] = np.median(pad[i:i + 2 * k + 1], axis=0)
    return out


def smooth_open(pts, k=2):
    if len(pts) < 3:
        return pts
    ker = np.ones(2 * k + 1) / (2 * k + 1)
    pad = np.vstack([pts[:k][::-1], pts, pts[-k:][::-1]])
    x = np.convolve(pad[:, 0], ker, "valid")
    y = np.convolve(pad[:, 1], ker, "valid")
    return np.stack([x, y], 1)


def resample_open(pts, step=2.0):
    d = np.r_[0.0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    total = d[-1]
    if total < step * 3:
        return pts
    s = np.r_[np.arange(0.0, total, step), total]
    x = np.interp(s, d, pts[:, 0])
    y = np.interp(s, d, pts[:, 1])
    return np.stack([x, y], 1)


def smooth_line(pts):
    r = resample_open(median_smooth(pts, 3), 2.0)
    r = smooth_open(r, 3)
    return cv2.approxPolyDP(r.astype(np.float32).reshape(-1, 1, 2), 0.4, False).reshape(-1, 2)


ROCK_EDGE = np.array([
    [682, 967], [686, 972], [690, 978], [694, 984], [698, 989],
    [702, 992], [706, 991], [710, 987], [716, 982], [722, 976],
    [728, 971], [733, 966], [738, 960], [743, 954], [747, 948],
    [751, 942], [754, 935], [755, 928], [756, 921],
], np.float64)

ROCK_FACE = np.array([
    [681, 967], [678, 956], [674, 944], [670, 931], [665, 917],
    [661, 905], [660, 895],
], np.float64)


def assemble():
    isl = load_json("island_canopy.json").copy()

    arcs85 = json.load(open(os.path.join(V2, "beach_arcs85.json"), encoding="utf-8"))
    wl = np.asarray(arcs85["waterline"], np.float64)
    A = np.asarray(arcs85["left_point"], np.float64)
    if np.linalg.norm(wl[0] - A) > np.linalg.norm(wl[-1] - A):
        wl = wl[::-1]
    ic = nearest_index(wl, ROCK_EDGE[0])
    wl_beach = smooth_line(wl[:ic + 1])

    arcs20 = json.load(open(os.path.join(V2, "beach_arcs.json"), encoding="utf-8"))
    gl = np.asarray(arcs20["grass_line"], np.float64)
    A20 = np.asarray(arcs20["left_point"], np.float64)
    if np.linalg.norm(gl[0] - A20) > np.linalg.norm(gl[-1] - A20):
        gl = gl[::-1]
    ig = nearest_index(gl, ROCK_FACE[-1])
    gl_beach = smooth_line(gl[:ig + 1])

    ia = nearest_index(isl, A)
    id_ = nearest_index(isl, ROCK_EDGE[-1])
    n = len(isl)
    arc1 = isl[arc_indices(n, ia, id_)]
    arc2 = isl[arc_indices(n, id_, ia)]
    keep = arc1 if len(arc1) >= len(arc2) else arc2
    if np.linalg.norm(keep[0] - isl[id_]) > np.linalg.norm(keep[-1] - isl[id_]):
        keep = keep[::-1]
    loop = np.vstack([keep, wl_beach[1:], ROCK_EDGE[1:]])
    n0 = len(keep)
    if n0 >= 4:
        loop[n0 - 2:n0 + 2] = smooth_open(loop[n0 - 2:n0 + 2], 1)
    loop = np.vstack([loop, loop[0]])

    beach_poly = np.vstack([wl_beach, ROCK_FACE[1:], gl_beach[::-1]])
    beach_poly = smooth_open(beach_poly, 1)

    save_json("island_final.json", loop.tolist())
    save_json("beach_final.json", {
        "waterline": wl_beach.tolist(),
        "grass_line": gl_beach.tolist(),
        "polygon": beach_poly.tolist(),
        "stack_junction": {"waterline": wl_beach[-1].tolist(), "grass": gl_beach[-1].tolist()},
    })
    regions = {
        "image": "00_source/concept.png",
        "method": "3x/4x/6x zoom, color segmentation proposal, brightness-edge snap, visual check",
        "regions": [
            {"id": "island_outline", "type": "outline", "closed": True,
             "points": np.round(loop, 1).tolist(),
             "certainty": "visible land/water edge; cliff and rock ±3 px; canopy organic edge ±4 px; waterline behind the front rock occluded"},
            {"id": "beach", "type": "beach", "closed": True,
             "points": np.round(beach_poly, 1).tolist(),
             "certainty": "waterline follows the wet-sand/foam contact ±3 px (±5 at the sand lobe and rock base); grass line fuzzy ±5 px"},
        ],
        "lines": [
            {"id": "beach_waterline", "points": np.round(wl_beach, 1).tolist(),
             "certainty": "visible wet-sand/foam contact; ±3 px"},
            {"id": "beach_grass_line", "points": np.round(gl_beach, 1).tolist(),
             "certainty": "fuzzy color boundary; ±5 px"},
            {"id": "front_rock_silhouette", "points": np.round(ROCK_EDGE, 1).tolist(),
             "certainty": "visible rock/water edge ±3 px; terrain waterline behind it occluded, not drawn"},
        ],
        "notes": [
            "Front rock connects to the land at its top; not an offshore rock.",
            "Island line follows the rock's visible silhouette; the terrain waterline behind it is occluded.",
            "Beach waterline includes the wet-sand strip; the fuzzy base at the rock is +-5 px.",
            "Right-coast foam band excluded; line runs on the land side of the foam.",
            "Island outline is the visible silhouette including cliff and vegetation height; it is not a top-down terrain boundary. R1 must separate visible outline, true waterline, rock geometry and vegetation silhouette.",
        ],
    }
    save_json("regions_v2.json", regions)
    print("island points", len(loop), "beach waterline", len(wl_beach), "grass", len(gl_beach))


def render():
    bgr = load()
    isl = load_json("island_final.json")
    beach = json.load(open(os.path.join(V2, "beach_final.json"), encoding="utf-8"))
    wl = np.asarray(beach["waterline"])
    gl = np.asarray(beach["grass_line"])
    poly = np.asarray(beach["polygon"])

    thin = bgr.copy()
    cv2.polylines(thin, [isl.astype(np.int32)], False, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.polylines(thin, [wl.astype(np.int32)], False, (255, 128, 0), 1, cv2.LINE_AA)
    cv2.polylines(thin, [gl.astype(np.int32)], False, (0, 160, 0), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(V2, "final_thin.png"), thin)

    fill = bgr.copy()
    lay = fill.copy()
    cv2.fillPoly(lay, [poly.astype(np.int32)], (255, 210, 120))
    fill = cv2.addWeighted(lay, 0.30, fill, 0.70, 0)
    cv2.polylines(fill, [isl.astype(np.int32)], False, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.polylines(fill, [wl.astype(np.int32)], False, (255, 128, 0), 1, cv2.LINE_AA)
    cv2.polylines(fill, [gl.astype(np.int32)], False, (0, 160, 0), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(V2, "final_fill.png"), fill)

    imask = np.zeros(bgr.shape[:2], np.uint8)
    cv2.fillPoly(imask, [isl.astype(np.int32)], 255)
    cv2.imwrite(os.path.join(V2, "mask_island_final.png"), imask)
    bmask = np.zeros(bgr.shape[:2], np.uint8)
    cv2.fillPoly(bmask, [poly.astype(np.int32)], 255)
    cv2.imwrite(os.path.join(V2, "mask_beach_final.png"), bmask)

    def svg_path(pts, closed):
        d = "M " + " L ".join(f"{x:.1f} {y:.1f}" for x, y in pts)
        return d + (" Z" if closed else "")

    svg = [
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1348 1167" width="1348" height="1167">',
        f'<path d="{svg_path(isl, False)}" fill="none" stroke="#000000" stroke-width="1"/>',
        f'<path d="{svg_path(wl, False)}" fill="none" stroke="#ff8000" stroke-width="1"/>',
        f'<path d="{svg_path(gl, False)}" fill="none" stroke="#00a000" stroke-width="1"/>',
        '</svg>',
    ]
    with open(os.path.join(V2, "r0_v2.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("rendered final_thin.png, final_fill.png, masks, r0_v2.svg")


def zoom(x0, y0, x1, y1, scale, out):
    bgr = load()
    big = cv2.resize(bgr[y0:y1, x0:x1], None, fx=scale, fy=scale, interpolation=cv2.INTER_NEAREST)
    isl = load_json("island_final.json")
    beach = json.load(open(os.path.join(V2, "beach_final.json"), encoding="utf-8"))
    for pts, color in ((isl, (0, 0, 0)),
                       (np.asarray(beach["waterline"]), (255, 128, 0)),
                       (np.asarray(beach["grass_line"]), (0, 160, 0))):
        p = np.asarray(pts, np.float64)
        sp = np.stack([(p[:, 0] - x0) * scale, (p[:, 1] - y0) * scale], 1).astype(np.int32)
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
    mode = sys.argv[1] if len(sys.argv) > 1 else "assemble"
    if mode == "assemble":
        assemble()
    elif mode == "render":
        render()
    elif mode == "zoom":
        zoom(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]),
             float(sys.argv[6]), sys.argv[7])
    else:
        raise SystemExit("assemble|render|zoom")
