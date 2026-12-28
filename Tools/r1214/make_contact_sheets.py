# -*- coding: utf-8 -*-
"""R12.1.4 contact sheets: formal static endpoints vs candidate key frames for seven buildings."""
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1214/inputs"
OUT = ROOT / "_r1214/audit/contacts"
ART01 = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
ARTROOT = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
RIDS = ["bakery", "garden_cabin", "stall", "apartment", "stone_house", "stilt_house", "row_house"]


def on_gray(p, size=216):
    im = Image.open(p).convert("RGBA").resize((size, size), Image.LANCZOS)
    bg = Image.new("RGBA", (size, size), (92, 96, 104, 255))
    bg.alpha_composite(im)
    return bg.convert("RGB")


def sheet(rid, batch, frames, formal_dmg, formal_ruin, path):
    keys = ["static_damaged", 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32]
    # pick 16 cells: endpoints + 7 key schedule frames
    picks = [("FORMAL damaged", formal_dmg), ("f1 0001", 0), ("f11 0011", 1), ("f17 0017", 3), ("f23 0023", 5), ("f29 0029", 7),
             ("f41 0041", 11), ("f59 0059", 17), ("f77 0077", 23), ("f89 0089", 26), ("f101 0101", 29), ("f109 0109", 30),
             ("f133 0133", 31), ("f174 0174", 32), ("FORMAL ruin", formal_ruin), ("f174 cand", 32)]
    cols, cell, label_h = 4, 216, 20
    rows = (len(picks) + cols - 1) // cols
    img = Image.new("RGB", (cols * cell, rows * (cell + label_h)), (30, 32, 36))
    d = ImageDraw.Draw(img)
    for i, (lab, item) in enumerate(picks):
        x = (i % cols) * cell; y = (i // cols) * (cell + label_h)
        if isinstance(item, int):
            p = INP / batch / "Art03" / frames[item]["file"]
            tile = on_gray(p)
            lab = lab + " t=" + str(round(frames[item]["t"], 3))
        else:
            tile = on_gray(ARTROOT / item)
        img.paste(tile, (x, y))
        d.text((x + 4, y + cell + 3), lab, fill=(230, 232, 236))
    path.parent.mkdir(parents=True, exist_ok=True)
    img.save(path, quality=88)


def main():
    art = json.loads(ART01.read_text(encoding="utf-8-sig"))
    for rid in RIDS:
        batch = "A" if rid in ("bakery", "garden_cabin", "stall") else "B"
        cand = json.loads((INP / batch / "candidate.json").read_text(encoding="utf-8-sig"))
        frames = cand["sequences"][rid]["SE"]["frames"]
        st = art["buildings"][rid]["states"]["SE"]
        sheet(rid, batch, frames, st["damaged"], st["ruin"], OUT / (rid + ".jpg"))
        print("wrote", rid)


if __name__ == "__main__":
    main()
