# -*- coding: utf-8 -*-
"""Overlay fitted wall-edge lines on zoomed sprite crops to verify flagged angles."""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "angleflag"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678; HALF = 35.355339


def tag_of(b, it):
    if b == "B" and it.get("v"):
        return "%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))
    return "%s_%s_o%s" % (b, it["id"], it.get("o", 0))


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def render(it, ann, fl, ll, size=900):
    im = Image.open(it["src"]).convert("RGBA")
    alpha = np.array(im)[:, :, 3]
    w, d = it["w"], it["d"]
    u0, v0, u1, v1 = ann["body"]
    # crop focused on body footprint
    cx = [uv_to_px(u, v) for u, v in ((u0 - 0.6, v0 - 0.6), (u1 + 0.6, v0 - 0.6), (u1 + 0.6, v1 + 0.6), (u0 - 0.6, v1 + 0.6))]
    x0 = int(max(0, min(p[0] for p in cx))); x1 = int(min(1200, max(p[0] for p in cx)))
    y0 = int(max(0, min(p[1] for p in cx) - 140)); y1 = int(min(1200, max(p[1] for p in cx) + 60))
    bg = Image.new("RGB", (1200, 1200), (250, 250, 250)); bg.paste(im, (0, 0), im)
    crop = bg.crop((x0, y0, x1, y1)); cw, ch = crop.size
    sc = size / float(max(cw, ch))
    out = crop.resize((int(cw * sc), int(ch * sc)), Image.LANCZOS)
    canvas = Image.new("RGB", (out.size[0], out.size[1] + 22), (255, 255, 255)); canvas.paste(out, (0, 22))
    def T(x, y): return (int((x - x0) * sc), int(22 + (y - y0) * sc))
    dr = cv2.cvtColor(np.array(canvas), cv2.COLOR_RGB2BGR)
    for k in np.arange(0, w + 0.01, 0.5):
        p0 = T(*uv_to_px(k, 0)); p1 = T(*uv_to_px(k, d))
        major = abs(k - round(k)) < 1e-6
        cv2.line(dr, p0, p1, (230, 40, 40) if major else (255, 175, 175), 2 if major else 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.01, 0.5):
        p0 = T(*uv_to_px(0, k)); p1 = T(*uv_to_px(w, k))
        major = abs(k - round(k)) < 1e-6
        cv2.line(dr, p0, p1, (40, 90, 230) if major else (175, 205, 255), 2 if major else 1, cv2.LINE_AA)
    for k in np.arange(0, w + 0.01, 0.5):
        p = T(*uv_to_px(k, 0)); cv2.putText(dr, "%g" % k, (p[0] - 8, p[1] + 18), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 190), 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.01, 0.5):
        p = T(*uv_to_px(0, k)); cv2.putText(dr, "%g" % k, (p[0] - 18, p[1] + 5), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (150, 60, 0), 1, cv2.LINE_AA)
    # annotated body rect
    poly = [T(*uv_to_px(u, v)) for u, v in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
    cv2.polylines(dr, [np.array(poly, np.int32).reshape(-1, 1, 2)], True, (255, 0, 255), 3, cv2.LINE_AA)
    # fitted lines
    if fl:
        a = math.radians(fl["angle_deg"]); dd = 0.9
        p0 = T(*uv_to_px(u0 + 0.15, v0 + math.tan(a) * (u0 + 0.15 - u0))); p1 = T(*uv_to_px(u1 - 0.15, v0 + math.tan(a) * (u1 - 0.15 - u0)))
        cv2.line(dr, p0, p1, (255, 255, 0), 2, cv2.LINE_AA)
    if ll:
        b = math.radians(ll["angle_deg"])
        p0 = T(*uv_to_px(u0 + math.tan(b) * (v0 + 0.15 - v0), v0 + 0.15)); p1 = T(*uv_to_px(u0 + math.tan(b) * (v1 - 0.15 - v0), v1 - 0.15))
        cv2.line(dr, p0, p1, (0, 255, 255), 2, cv2.LINE_AA)
    cv2.putText(dr, "%s  F=%s  L=%s" % (tag_of(it["batch"], it), fl["angle_deg"] if fl else None, ll["angle_deg"] if ll else None),
                (6, 17), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    return dr


def main():
    import subprocess
    # reuse probe_angle3 results by importing its functions
    sys.path.insert(0, str(ROOT / "Tools" / "r116"))
    import importlib.util
    spec = importlib.util.spec_from_file_location("pa3", str(ROOT / "Tools" / "r116" / "_probe_angle3.py"))
    pa3 = importlib.util.module_from_spec(spec); spec.loader.exec_module(pa3)
    want = sys.argv[1:]
    tiles = []
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); it["batch"] = b
            tag = tag_of(b, it)
            if want and not any(tag == w for w in want): continue
            a = ANN[tag]
            strict = not (b == "D" or it["id"] in ("r59_color_terrace", "r59_flower_vine_cabin", "r59_white_stone_cottage", "row_house", "stone_house"))
            fr, lf = pa3.run(it, a["body"], strict)
            tiles.append((tag, render(it, a, fr, lf)))
    per = 4
    for i in range(0, len(tiles), per):
        grp = tiles[i:i + per]
        H = max(g.shape[0] for _, g in grp); W = max(g.shape[1] for _, g in grp)
        sheet = np.full((2 * H + 10, 2 * W + 5, 3), 255, np.uint8)
        for j, (_, g) in enumerate(grp):
            r, c = divmod(j, 2)
            sheet[r * (H + 10):r * (H + 10) + g.shape[0], c * (W + 5):c * (W + 5) + g.shape[1]] = g
        p = OUT / ("flag_%02d.jpg" % (i // per + 1))
        cv2.imwrite(str(p), sheet, [cv2.IMWRITE_JPEG_QUALITY, 88])
        print(p.name, [t for t, _ in grp])


if __name__ == "__main__":
    main()
