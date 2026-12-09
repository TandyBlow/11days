# -*- coding: utf-8 -*-
"""R45-R R0 v3：岩壁/岩体/植被/可建设候选的细线、遮罩与 SVG。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")
V3 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v3")

ROCK_LINE = (0, 0, 0)
TOP_LINE = (255, 0, 255)
BOTTOM_LINE = (0, 165, 255)
SEAM_LINE = (42, 42, 165)
BED_LINE = (255, 255, 0)
SLOPE_LINE = (150, 100, 0)
VEG_LINE = (0, 140, 0)
BUILD_LINE = (0, 215, 255)


def load():
    return cv2.imdecode(np.fromfile(SRC, np.uint8), cv2.IMREAD_COLOR)


def load_pts(name):
    with open(os.path.join(V2, name), encoding="utf-8") as f:
        return np.asarray(json.load(f), np.float64)


def main():
    with open(os.path.join(V3, "regions_v3_raw.json"), encoding="utf-8") as f:
        data = json.load(f)
    bgr = load()
    h, w = bgr.shape[:2]
    isl = load_pts("island_final.json")
    beach = json.load(open(os.path.join(V2, "beach_final.json"), encoding="utf-8"))
    wl = np.asarray(beach["waterline"])
    gl = np.asarray(beach["grass_line"])

    thin = bgr.copy()
    fill = bgr.copy()
    layer = fill.copy()

    def poly(pts):
        return np.asarray(pts, np.int32).reshape(-1, 1, 2)

    def dashed(img, pts, color):
        pts = np.asarray(pts, np.float64)
        for i in range(len(pts) - 1):
            p0, p1 = pts[i], pts[i + 1]
            seg = p1 - p0
            ln = np.linalg.norm(seg)
            if ln < 1e-6:
                continue
            u = seg / ln
            s = 0.0
            while s < ln:
                e = min(s + 5.0, ln)
                cv2.line(img, tuple((p0 + u * s).astype(int)), tuple((p0 + u * e).astype(int)),
                         color, 1, cv2.LINE_AA)
                s = e + 3.0

    for r in data["rock_faces"]:
        p = poly(r["points"])
        cv2.fillPoly(layer, [p], (150, 200, 235))
        cv2.polylines(thin, [p], True, ROCK_LINE, 1, cv2.LINE_AA)
    for r in data["vegetation"]:
        p = poly(r["points"])
        cv2.fillPoly(layer, [p], (0, 180, 0))
        cv2.polylines(thin, [p], True, VEG_LINE, 1, cv2.LINE_AA)
    for r in data["buildable"]:
        p = poly(r["points"])
        cv2.fillPoly(layer, [p], (0, 220, 255))
        cv2.polylines(thin, [p], True, BUILD_LINE, 1, cv2.LINE_AA)

    for ln in data["lines"]:
        color = {"rock_top": TOP_LINE, "rock_bottom": BOTTOM_LINE,
                 "seam": SEAM_LINE, "bedding": BED_LINE,
                 "slope_edge": SLOPE_LINE}[ln["kind"]]
        if ln.get("confidence", "observed") == "observed":
            p = np.asarray(ln["points"], np.int32).reshape(-1, 1, 2)
            cv2.polylines(thin, [p], False, color, 1, cv2.LINE_AA)
        else:
            dashed(thin, ln["points"], color)

    cv2.polylines(thin, [isl.astype(np.int32)], False, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.polylines(thin, [wl.astype(np.int32)], False, (255, 128, 0), 1, cv2.LINE_AA)
    cv2.polylines(thin, [gl.astype(np.int32)], False, (0, 160, 0), 1, cv2.LINE_AA)

    fill = cv2.addWeighted(layer, 0.25, fill, 0.75, 0)
    for r in data["rock_faces"] + data["vegetation"] + data["buildable"]:
        p = poly(r["points"])
        cv2.polylines(fill, [p], True, (0, 0, 0) if r in data["rock_faces"] else
                      (VEG_LINE if r in data["vegetation"] else BUILD_LINE), 1, cv2.LINE_AA)
        c = p.mean(axis=0).astype(int)[0]
        cv2.putText(fill, r["id"], (int(c[0]) - 20, int(c[1])), cv2.FONT_HERSHEY_SIMPLEX,
                    0.34, (0, 0, 0), 1, cv2.LINE_AA)
    for ln in data["lines"]:
        color = {"rock_top": TOP_LINE, "rock_bottom": BOTTOM_LINE,
                 "seam": SEAM_LINE, "bedding": BED_LINE,
                 "slope_edge": SLOPE_LINE}[ln["kind"]]
        if ln.get("confidence", "observed") == "observed":
            p = np.asarray(ln["points"], np.int32).reshape(-1, 1, 2)
            cv2.polylines(fill, [p], False, color, 1, cv2.LINE_AA)
        else:
            dashed(fill, ln["points"], color)
    cv2.polylines(fill, [isl.astype(np.int32)], False, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.polylines(fill, [wl.astype(np.int32)], False, (255, 128, 0), 1, cv2.LINE_AA)
    cv2.polylines(fill, [gl.astype(np.int32)], False, (0, 160, 0), 1, cv2.LINE_AA)

    cv2.imwrite(os.path.join(V3, "final_thin_v3.png"), thin)
    cv2.imwrite(os.path.join(V3, "final_fill_v3.png"), fill)

    for key, name in (("rock_faces", "mask_rock.png"),
                      ("vegetation", "mask_veg.png"),
                      ("buildable", "mask_buildable.png")):
        m = np.zeros((h, w), np.uint8)
        for r in data[key]:
            cv2.fillPoly(m, [poly(r["points"])], 255)
        cv2.imwrite(os.path.join(V3, name), m)
        area = int((m > 0).sum())
        print(name, "area", area)

    def svg_path(pts, closed):
        d = "M " + " L ".join(f"{x:.1f} {y:.1f}" for x, y in pts)
        return d + (" Z" if closed else "")

    parts = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">']
    parts.append(f'<path d="{svg_path(isl, False)}" fill="none" stroke="#000000" stroke-width="1"/>')
    parts.append(f'<path d="{svg_path(wl, False)}" fill="none" stroke="#0080ff" stroke-width="1"/>')
    parts.append(f'<path d="{svg_path(gl, False)}" fill="none" stroke="#00a000" stroke-width="1"/>')
    for r in data["rock_faces"]:
        parts.append(f'<path d="{svg_path(r["points"], True)}" fill="none" stroke="#000000" stroke-width="1"/>')
    for r in data["vegetation"]:
        parts.append(f'<path d="{svg_path(r["points"], True)}" fill="none" stroke="#008c00" stroke-width="1"/>')
    for r in data["buildable"]:
        parts.append(f'<path d="{svg_path(r["points"], True)}" fill="none" stroke="#00b4e6" stroke-width="1" stroke-dasharray="6 4"/>')
    for ln in data["lines"]:
        color = {"rock_top": "#ff00ff", "rock_bottom": "#ffa500",
                 "seam": "#a52a2a", "bedding": "#00ffff",
                 "slope_edge": "#006496"}[ln["kind"]]
        dash = '' if ln.get("confidence", "observed") == "observed" else ' stroke-dasharray="6 4"'
        parts.append(f'<path d="{svg_path(ln["points"], False)}" fill="none" stroke="{color}" stroke-width="1"{dash}/>')
    parts.append("</svg>")
    with open(os.path.join(V3, "r0_v3.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(parts))

    out = {
        "image": "00_source/concept.png",
        "meta": data["meta"],
        "rock_faces": [{"id": r["id"], "closed": True, "confidence": r.get("confidence"),
                        "points": [[round(x, 1), round(y, 1)] for x, y in r["points"]],
                        "certainty": r["certainty"]} for r in data["rock_faces"]],
        "lines": [{"id": l["id"], "kind": l["kind"], "confidence": l.get("confidence"),
                   "points": [[round(x, 1), round(y, 1)] for x, y in l["points"]],
                   "certainty": l["certainty"]} for l in data["lines"]],
        "vegetation": [{"id": r["id"], "closed": True, "confidence": r.get("confidence"),
                        "points": [[round(x, 1), round(y, 1)] for x, y in r["points"]],
                        "certainty": r["certainty"]} for r in data["vegetation"]],
        "buildable": [{"id": r["id"], "closed": True, "confidence": r.get("confidence"),
                       "points": [[round(x, 1), round(y, 1)] for x, y in r["points"]],
                       "certainty": r["certainty"]} for r in data["buildable"]],
    }
    with open(os.path.join(V3, "regions_v3.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False)
    print("wrote final_thin_v3.png, final_fill_v3.png, masks, r0_v3.svg, regions_v3.json")


def crop_view(x0, y0, x1, y1, s, out, src="final_thin_v3.png"):
    img = cv2.imdecode(np.fromfile(os.path.join(V3, src), np.uint8), cv2.IMREAD_COLOR)
    big = cv2.resize(img[y0:y1, x0:x1], None, fx=s, fy=s, interpolation=cv2.INTER_NEAREST)
    h, w = big.shape[:2]
    for x in range((x0 // 10) * 10, x1 + 1, 10):
        px = int((x - x0) * s)
        if 0 <= px < w:
            major = (x % 50 == 0)
            cv2.line(big, (px, 0), (px, h - 1), (0, 0, 255) if major else (215, 215, 255), 1)
            if major:
                cv2.putText(big, str(x), (px + 2, 14), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
    for y in range((y0 // 10) * 10, y1 + 1, 10):
        py = int((y - y0) * s)
        if 0 <= py < h:
            major = (y % 50 == 0)
            cv2.line(big, (0, py), (w - 1, py), (0, 0, 255) if major else (215, 215, 255), 1)
            if major:
                cv2.putText(big, str(y), (2, py + 12), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 255), 1, cv2.LINE_AA)
    cv2.imwrite(out, big)
    print(out)


if __name__ == "__main__":
    import sys
    if len(sys.argv) > 1 and sys.argv[1] == "crop":
        crop_view(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]),
                  float(sys.argv[6]), sys.argv[7], sys.argv[8] if len(sys.argv) > 8 else "final_thin_v3.png")
    else:
        main()
