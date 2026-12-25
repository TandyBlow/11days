# -*- coding: utf-8 -*-
"""Feature-envelope probe: tight paving palette, frontier + connected feature stats per sprite."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "frontier"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678; HALF = 35.355339; RES = 0.025; PAD = 0.3


def paving_mask(rgb):
    r = rgb[..., 0].astype(np.int32); g = rgb[..., 1].astype(np.int32); b = rgb[..., 2].astype(np.int32)
    # tight synthetic-paver palette + common shadow tones
    main = (r >= 225) & (r <= 255) & (g >= 185) & (g <= 235) & (b >= 140) & (b <= 200) & (r - g >= 22) & (r - g <= 48) & (g - b >= 25) & (g - b <= 55)
    shade = (r >= 195) & (r <= 232) & (g >= 155) & (g <= 205) & (b >= 105) & (b <= 165) & (r - g >= 25) & (r - g <= 50) & (g - b >= 25) & (g - b <= 50)
    return main | shade


def run(it):
    w, d = it["w"], it["d"]
    us = np.arange(-PAD, w + PAD, RES, dtype=np.float32); vs = np.arange(-PAD, d + PAD, RES, dtype=np.float32)
    U, V = np.meshgrid(us, vs)
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    SX = 600.0 + (U - V) * CELL; SY = 1150.0 - (U + V) * HALF
    s = cv2.remap(im, SX, SY, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    a = s[:, :, 3] >= 128
    pm = paving_mask(s[:, :, :3]) & a
    F = (a & ~pm & (U >= 0.02) & (U <= w - 0.02) & (V >= 0.02) & (V <= d - 0.02)).astype(np.uint8)
    F = cv2.morphologyEx(F, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    F = cv2.morphologyEx(F, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    n, lab, stats, _ = cv2.connectedComponentsWithStats(F, 8)
    keep = np.zeros_like(F)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 10:
            keep[lab == i] = 1
    F = keep
    ys, xs = np.where(F > 0)
    if len(us):
        uu = us[xs]; vv = vs[ys]
        env = [round(float(uu.min()), 2), round(float(vv.min()), 2), round(float(uu.max()), 2), round(float(vv.max()), 2)]
    else:
        env = None
    # frontier (min u per v, min v per u) robust 5% percentile
    front = {}
    if len(xs):
        for name, ax, other in (("u", uu, vv), ("v", vv, uu)):
            pass
    # blank fraction: feature area / inner plot area
    inner = (a & (U >= 0.55) & (U <= w - 0.55) & (V >= 0.55) & (V <= d - 0.55))
    blank_frac = 1.0 - (F.astype(bool) & inner).sum() / max(inner.sum(), 1)
    vis = cv2.cvtColor(s[:, :, :3], cv2.COLOR_RGB2BGR).copy()
    ov = vis.copy()
    ov[F > 0] = (0.4 * vis[F > 0] + 0.6 * np.array([0, 0, 230])).astype(np.uint8)
    if env:
        def XY(u, v):
            return int(round((u + PAD) / RES)), int(round((v + PAD) / RES))
        cv2.rectangle(ov, XY(env[0], env[1]), XY(env[2], env[3]), (255, 0, 255), 2)
    cv2.putText(ov, "%s %s o%s %s %dx%d env=%s blank=%.2f" % (it["batch"], it["id"], it.get("o", 0), it.get("v", ""), w, d, env, blank_frac),
                (4, 16), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (0, 0, 0), 1, cv2.LINE_AA)
    tag = "%s_%s_o%s%s" % (it["batch"], it["id"], it.get("o", 0), ("_" + it["v"]) if (it["batch"] == "B" and it.get("v")) else "")
    cv2.imwrite(str(OUT / (tag + ".jpg")), ov, [cv2.IMWRITE_JPEG_QUALITY, 86])
    return env, round(float(blank_frac), 3)


def main():
    for b in ("A", "B", "C", "D"):
        for f in VER["batches"][b]["files"]:
            it = dict(f); it["batch"] = b
            env, bf = run(it)
            print("%-34s %dx%d env=%-28s blank=%.2f" % (f["file"], f["w"], f["d"], env, bf))


if __name__ == "__main__":
    main()
