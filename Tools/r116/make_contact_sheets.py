# -*- coding: utf-8 -*-
"""Build review contact sheets of the 53 new sprites on a checker backdrop for manual inspection."""
import json, math, os
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
WORK = ROOT / "_r116"
OUT = WORK / "inspect"
VER = json.load(open(WORK / "input_verify.json", encoding="utf-8"))
COLS = 4
CELL = 420
LABEL = 26


def checker(w, h, s=20):
    im = Image.new("RGB", (w, h), (210, 210, 210))
    d = ImageDraw.Draw(im)
    for y in range(0, h, s):
        for x in range(0, w, s):
            if (x // s + y // s) % 2 == 0:
                d.rectangle([x, y, x + s - 1, y + s - 1], fill=(185, 185, 185))
    return im


def sheet(batch, files, name):
    rows = math.ceil(len(files) / COLS)
    W = COLS * CELL
    H = rows * (CELL + LABEL)
    canvas = checker(W, H)
    d = ImageDraw.Draw(canvas)
    for i, it in enumerate(files):
        x = (i % COLS) * CELL
        y = (i // COLS) * (CELL + LABEL)
        im = Image.open(it["src"]).convert("RGBA").resize((CELL, CELL), Image.LANCZOS)
        bg = checker(CELL, CELL)
        bg.paste(im, (0, 0), im)
        canvas.paste(bg, (x, y + LABEL))
        # target diamond guide (u 0..w, v 0..d)
        w, dd = it["w"], it["d"]
        pts = []
        for (u, v) in ((0, 0), (w, 0), (w, dd), (0, dd)):
            px = 600 + (u - v) * 70.710678
            py = 1150 - (u + v) * 35.355339
            pts.append((x + px * CELL / 1200.0, y + LABEL + py * CELL / 1200.0))
        d.line(pts + [pts[0]], fill=(255, 40, 40), width=2)
        d.text((x + 4, y + 5), "%s %s o%s %dx%d" % (batch, it["id"], it.get("o", "-"), w, dd), fill=(20, 20, 20))
    canvas.save(OUT / name, quality=88)
    print("sheet", OUT / name, canvas.size)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for b in ("A", "B", "C", "D"):
        fs = VER["batches"][b]["files"]
        for i in range(0, len(fs), 12):
            sheet(b, fs[i:i + 12], "sheet_%s_%02d.jpg" % (b, i // 12))


if __name__ == "__main__":
    main()
