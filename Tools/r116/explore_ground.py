# -*- coding: utf-8 -*-
"""Explore ground-plane segmentation of new R11.6 sprites (paving vs building body)."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "ground"
OUT.mkdir(parents=True, exist_ok=True)


def entries():
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            yield b, it


def px_to_uv(x, y):
    u = ((x - 600.0) / 70.710678 + (1150.0 - y) / 35.355339) / 2.0
    v = ((1150.0 - y) / 35.355339 - (x - 600.0) / 70.710678) / 2.0
    return u, v


def uv_to_px(u, v):
    return 600.0 + (u - v) * 70.710678, 1150.0 - (u + v) * 35.355339


def analyze(it, tag):
    im = Image.open(it["src"]).convert("RGBA")
    a = np.array(im)
    rgb = a[:, :, :3].astype(np.float32)
    alpha = a[:, :, 3]
    opaque = alpha >= 128
    ys, xs = np.where(opaque)
    # projected silhouette bounds (alpha>=128)
    u = ((xs - 600.0) / 70.710678 + (1150.0 - ys) / 35.355339) / 2.0
    v = ((1150.0 - ys) / 35.355339 - (xs - 600.0) / 70.710678) / 2.0
    sil = dict(umin=float(u.min()), umax=float(u.max()), vmin=float(v.min()), vmax=float(v.max()))
    # sample bottom corner color region
    # crop ground region: (u,v) in [-0.6, w+0.6] x [-0.6, d+0.6]
    w, d = it["w"], it["d"]
    pts = [uv_to_px(uu, vv) for uu, vv in ((-0.5, -0.5), (w + 0.5, -0.5), (w + 0.5, d + 0.5), (-0.5, d + 0.5))]
    xs_p = [p[0] for p in pts]; ys_p = [p[1] for p in pts]
    x0, x1 = int(max(0, min(xs_p))), int(min(1200, max(xs_p)))
    y0, y1 = int(max(0, min(ys_p))), int(min(1200, max(ys_p)))
    vis = im.convert("RGB").copy()
    dr = cv2.cvtColor(np.array(vis), cv2.COLOR_RGB2BGR)
    # draw grid lines every 0.5 cell inside crop
    for k in np.arange(0, w + 0.001, 0.5):
        p0 = uv_to_px(k, 0); p1 = uv_to_px(k, d)
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])), (255, 60, 60), 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.001, 0.5):
        p0 = uv_to_px(0, k); p1 = uv_to_px(w, k)
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])), (60, 160, 255), 1, cv2.LINE_AA)
    # alpha contour outline
    cnts, _ = cv2.findContours((opaque.astype(np.uint8) * 255), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    cv2.drawContours(dr, cnts, -1, (0, 0, 255), 1, cv2.LINE_AA)
    crop = dr[max(0, y0 - 20):min(1200, y1 + 20), max(0, x0 - 20):min(1200, x1 + 20)]
    # upscale for viewing
    h, wd = crop.shape[:2]
    scale = min(2.0, 1000.0 / max(h, wd))
    crop = cv2.resize(crop, (int(wd * scale), int(h * scale)), interpolation=cv2.INTER_CUBIC)
    cv2.imwrite(str(OUT / (tag + ".jpg")), crop, [cv2.IMWRITE_JPEG_QUALITY, 90])
    return dict(sil=sil, crop=[int(x0), int(y0), int(x1), int(y1)])


def main():
    tags = sys.argv[1:]
    allit = list(entries())
    report = {}
    for b, it in allit:
        tag = "%s_%s_%s" % (b, it["id"], it.get("o", "0") if it.get("o", "") != "" else "0")
        if b == "B" and (it.get("v") or "") != "":
            tag += "_" + it["v"]
        tag = tag.replace(".png", "")
        if tags and not any(t in tag for t in tags):
            continue
        report[tag] = analyze(it, tag)
    json.dump(report, open(ROOT / "_r116" / "inspect" / "ground_bbox.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("wrote", len(report), "ground inspections")


if __name__ == "__main__":
    main()
