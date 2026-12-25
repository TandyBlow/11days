# -*- coding: utf-8 -*-
"""Vertical-structure alignment: long near-vertical Canny/Hough segments inside annotated body rect."""
import json, math
from pathlib import Path
import cv2, numpy as np
from PIL import Image
ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
CELL = 70.710678; HALF = 35.355339
def tag_of(b, it):
    return ("%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))) if (b == "B" and it.get("v")) else ("%s_%s_o%s" % (b, it["id"], it.get("o", 0)))
def px2uv(x, y):
    return (((x - 600.0) / CELL + (1150.0 - y) / HALF) / 2.0, ((1150.0 - y) / HALF - (x - 600.0) / CELL) / 2.0)
def run(it, body):
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    gray = cv2.cvtColor(im[:, :, :3], cv2.COLOR_RGB2GRAY)
    mask = (im[:, :, 3] >= 128).astype(np.uint8) * 255
    edges = cv2.bitwise_and(cv2.Canny(gray, 50, 130), mask)
    lines = cv2.HoughLinesP(edges, 1, np.pi / 360, threshold=30, minLineLength=50, maxLineGap=4)
    devs = []; rows = []
    u0, v0, u1, v1 = body
    if lines is not None:
        for l in lines[:, 0]:
            x1, y1, x2, y2 = [float(t) for t in l]
            dx, dy = x2 - x1, y2 - y1
            L = math.hypot(dx, dy)
            ang = math.degrees(math.atan2(dx, dy))  # 0 = screen vertical
            if not (-12.0 <= ang <= 12.0): continue
            um, vm = px2uv((x1 + x2) / 2, (y1 + y2) / 2)
            if not (u0 - 0.15 <= um <= u1 + 0.15 and v0 - 0.15 <= vm <= v1 + 0.15): continue
            rows.append(dict(deg=round(ang, 2), L=round(L, 1), uv=[round(um, 2), round(vm, 2)]))
            devs.append(abs(ang))
    out = dict(n=len(devs))
    if devs:
        out.update(median_abs=round(float(np.median(devs)), 2), p90_abs=round(float(np.percentile(devs, 90)), 2),
                   max_abs=round(float(max(devs)), 2), segs=sorted(rows, key=lambda r: -r["L"])[:6])
    return out
def main():
    res = {}
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); tag = tag_of(b, it)
            res[tag] = run(it, ANN[tag]["body"])
            r = res[tag]
            print("%-30s n=%-3d med=%s p90=%s max=%s" % (tag, r["n"], r.get("median_abs"), r.get("p90_abs"), r.get("max_abs")))
    json.dump(res, open(ROOT / "Tools" / "r116" / "out" / "vertical_final.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
if __name__ == "__main__": main()
