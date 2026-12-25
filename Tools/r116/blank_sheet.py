# -*- coding: utf-8 -*-
"""Blank-base margin review sheet: grid + body(magenta) + compound(cyan)."""
import json, sys
from pathlib import Path
import cv2, numpy as np
from PIL import Image
ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "blank"; OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678; HALF = 35.355339
def tag_of(b, it):
    return ("%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))) if (b == "B" and it.get("v")) else ("%s_%s_o%s" % (b, it["id"], it.get("o", 0)))
def uvpx(u, v): return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF
def render(it, ann, size=860):
    im = Image.open(it["src"]).convert("RGBA"); bg = Image.new("RGB", (1200, 1200), (250, 250, 250)); bg.paste(im, (0, 0), im)
    w, d = it["w"], it["d"]
    xs = [uvpx(u, v)[0] for u, v in ((0, 0), (w, 0), (w, d), (0, d))]
    ys = [uvpx(u, v)[1] for u, v in ((0, 0), (w, 0), (w, d), (0, d))]
    x0 = int(max(0, min(xs) - 20)); x1 = int(min(1200, max(xs) + 20)); y0 = int(max(0, min(ys) - 150)); y1 = int(min(1200, max(ys) + 20))
    crop = bg.crop((x0, y0, x1, y1)); cw, ch = crop.size; sc = size / float(max(cw, ch))
    out = crop.resize((int(cw * sc), int(ch * sc)), Image.LANCZOS)
    canvas = Image.new("RGB", (out.size[0], out.size[1] + 22), (255, 255, 255)); canvas.paste(out, (0, 22))
    def T(x, y): return (int((x - x0) * sc), int(22 + (y - y0) * sc))
    dr = cv2.cvtColor(np.array(canvas), cv2.COLOR_RGB2BGR)
    for k in range(0, w + 1):
        cv2.line(dr, T(*uvpx(k, 0)), T(*uvpx(k, d)), (230, 60, 60), 2 if k in (0, w) else 1, cv2.LINE_AA)
    for k in range(0, d + 1):
        cv2.line(dr, T(*uvpx(0, k)), T(*uvpx(w, k)), (60, 100, 230), 2 if k in (0, d) else 1, cv2.LINE_AA)
    for name, col in (("compound", (255, 220, 0)), ("body", (255, 0, 255))):
        r = ann.get(name) or ann["body"]
        poly = [T(*uvpx(u, v)) for u, v in ((r[0], r[1]), (r[2], r[1]), (r[2], r[3]), (r[0], r[3]))]
        cv2.polylines(dr, [np.array(poly, np.int32).reshape(-1, 1, 2)], True, col, 3, cv2.LINE_AA)
    cv2.putText(dr, "%s %dx%d  y=compound m=body" % (tag_of(it["batch"], it), w, d), (6, 17), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    return dr
def main():
    want = sys.argv[1:]
    tiles = []
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); it["batch"] = b; tag = tag_of(b, it)
            if want and not any(tag in w or w in tag for w in want): continue
            tiles.append(render(it, ANN[tag]))
    per = 4
    for i in range(0, len(tiles), per):
        grp = tiles[i:i + per]; H = max(g.shape[0] for g in grp); W = max(g.shape[1] for g in grp)
        sheet = np.full((2 * H + 10, 2 * W + 5, 3), 255, np.uint8)
        for j, g in enumerate(grp):
            r, c = divmod(j, 2); sheet[r * (H + 10):r * (H + 10) + g.shape[0], c * (W + 5):c * (W + 5) + g.shape[1]] = g
        p = OUT / ("blank_%02d.jpg" % (i // per + 1)); cv2.imwrite(str(p), sheet, [cv2.IMWRITE_JPEG_QUALITY, 88]); print(p.name, len(grp))
if __name__ == "__main__": main()
