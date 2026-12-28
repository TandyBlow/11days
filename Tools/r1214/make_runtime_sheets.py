# -*- coding: utf-8 -*-
"""Build labeled contact sheets from r1214_shots four-state / group PNGs."""
import argparse, re
from collections import defaultdict
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
STATES = ["normal", "damaged", "critical", "ruin"]


def tile(path, size):
    im = Image.open(path).convert("RGB")
    im.thumbnail((size, size), Image.LANCZOS)
    bg = Image.new("RGB", (size, size), (24, 26, 30))
    bg.paste(im, ((size - im.width) // 2, (size - im.height) // 2))
    return bg


def sheet(items, out, size=360, cols=4):
    rows = (len(items) + cols - 1) // cols
    lab_h = 24
    img = Image.new("RGB", (cols * size, rows * (size + lab_h)), (30, 32, 36))
    d = ImageDraw.Draw(img)
    for i, (lab, p) in enumerate(items):
        x = (i % cols) * size; y = (i // cols) * (size + lab_h)
        img.paste(tile(p, size), (x, y))
        d.text((x + 4, y + size + 4), lab, fill=(230, 232, 236))
    out.parent.mkdir(parents=True, exist_ok=True)
    img.save(out, quality=88)
    print("wrote", out, len(items))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    base = Path(a.base); out = Path(a.out)
    for shots_dir in sorted(base.rglob("shots")):
        if not shots_dir.is_dir():
            continue
        tag = "_".join(shots_dir.relative_to(base).parts[:-1]) or shots_dir.parent.name
        for mode in ("fourstates", "true"):
            md = shots_dir / mode
            if not md.exists():
                continue
            by = defaultdict(dict)
            for p in md.glob("*.png"):
                m = re.match(r"(.+)_(normal|damaged|critical|ruin)\.png$", p.name)
                if m:
                    by[m.group(1)][m.group(2)] = p
            for label, states in sorted(by.items()):
                items = [(st, states[st]) for st in STATES if st in states]
                if items:
                    sheet(items, out / ("%s_%s_%s.jpg" % (tag, mode, label)), size=360, cols=4)
        gd = shots_dir / "group"
        if not gd.exists():
            continue
        by = defaultdict(dict)
        for p in gd.glob("*.png"):
            m = re.match(r"(.+)_(0_1667|0_800|3_050)\.png$", p.name)
            if m:
                by[m.group(1)][m.group(2)] = p
        for gname, frames in sorted(by.items()):
            items = [(k, frames[k]) for k in ("0_1667", "0_800", "3_050") if k in frames]
            if items:
                sheet(items, out / ("%s_group_%s.jpg" % (tag, gname)), size=480, cols=3)


if __name__ == "__main__":
    main()
