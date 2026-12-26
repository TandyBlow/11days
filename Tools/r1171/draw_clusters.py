# -*- coding: utf-8 -*-
"""Draw strongest LSD structure line clusters (map coords) onto a sprite for reading wall-foot lines."""
import csv, json, math, os, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r1161"))
sys.path.insert(0, str(ROOT / "Tools/r1171"))
import orient_lib as O
import probe_lines as PL

INP = ROOT / "_r1171/input_r1162a"
OUT = ROOT / "_r1171/clusters"
CELL, HALF, AX, AY = 70.710678, 35.355339, 600.0, 1150.0


def uv2px(u, v):
    return AX + (u - v) * CELL, AY - (u + v) * HALF


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = {r["sprite"]: r for r in csv.DictReader(open(INP / "fit.csv", encoding="utf-8"))}
    aud = list(csv.DictReader(open(ROOT / "Tools/r1162b/out/R1162B_建筑方向审计.csv", encoding="utf-8-sig")))
    log = {r["sprite_path"]: (int(r["logical_w"]), int(r["logical_h"])) for r in aud if r["mode"] == "normal"}
    for s in sys.argv[1:]:
        r = rows[s]
        b = "candidate" if r["status"] == "candidate" else "review"
        src = INP / b / (s + ".png")
        im = Image.open(src).convert("RGBA")
        bg = Image.new("RGBA", im.size, (250, 249, 245, 255)); bg.alpha_composite(im)
        dr = ImageDraw.Draw(bg)
        f = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 13)
        segs = O.detect_segments(src, min_len=12)
        for fam, col in (("u", (220, 30, 30)), ("v", (30, 60, 220))):
            cl = PL.clusters(segs, fam)
            for i, (tot, off, ang, s0, s1, n) in enumerate(cl[:5]):
                if fam == "u":
                    a = uv2px(s0, off); c = uv2px(s1, off)
                else:
                    a = uv2px(off, s0); c = uv2px(off, s1)
                w = 4 if i == 0 else (3 if i == 1 else 2)
                dr.line([a, c], fill=col + (255,), width=w)
                dr.text((a[0] + 3, a[1] - 12), "%s%d off=%.2f ang=%+.2f len=%d" % (fam, i, off, ang, tot), font=f, fill=col + (255,))
        w, h = log[r["baselinePath"]]
        dr.polygon([uv2px(0, 0), uv2px(w, 0), uv2px(w, h), uv2px(0, h)], outline=(20, 150, 40, 255), width=2)
        bg.convert("RGB").resize((1000, 1000), Image.LANCZOS).save(OUT / (s + ".jpg"), quality=88)
    print("ok")


if __name__ == "__main__":
    main()
