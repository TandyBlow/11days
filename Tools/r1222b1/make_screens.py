# -*- coding: utf-8 -*-
"""Pick representative screenshots from r1222b1 runs; convert in-game PNG to WebP."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

SAMPLE_SHOTS = ["full9_day1_town.png", "full9_day9_town.png", "full9_day10_battle.png"]
PROBE_SHOTS = ["full9_04_town_day1.png", "full9_03b_tutorial_catalog.png", "full9_03c_tutorial_road.png"]
MAXSIDE = 1600


def to_webp(src, dst, quality=85):
    from PIL import Image
    im = Image.open(src).convert("RGB")
    if max(im.size) > MAXSIDE:
        im.thumbnail((MAXSIDE, MAXSIDE))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    im.save(dst, "WEBP", quality=quality, method=4)
    return dst


def main():
    out = os.path.join(L.DOCS, "screens")
    os.makedirs(out, exist_ok=True)
    made = []
    for n in ("B_plan_01", "B_plan_02", "C_plan_01", "C_plan_02"):
        od = os.path.join(L.RAW, "real", n, "out")
        for fn in SAMPLE_SHOTS:
            src = os.path.join(od, fn)
            if not os.path.exists(src):
                continue
            dst = os.path.join(out, "%s_%s.webp" % (n, fn[len("full9_"):-4]))
            to_webp(src, dst)
            made.append(dst)
    pdir = os.path.join(L.RAW, "probe_06", "out")
    for fn in PROBE_SHOTS:
        src = os.path.join(pdir, fn)
        if not os.path.exists(src):
            continue
        dst = os.path.join(out, "probe_06_%s.webp" % fn[len("full9_"):-4])
        to_webp(src, dst)
        made.append(dst)
    print("screens:", len(made), "total_bytes:", sum(os.path.getsize(p) for p in made))


if __name__ == "__main__":
    main()
