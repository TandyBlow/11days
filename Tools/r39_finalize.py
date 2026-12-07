# -*- coding: utf-8 -*-
"""Assemble ArtSource/R39Final: R39Out baseline + accepted local FLUX material repairs."""
from __future__ import annotations

import json
import os
import shutil

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R39Out")
INP = os.path.join(ROOT, "ArtSource", "R39Inpaint")
OUT = os.path.join(ROOT, "ArtSource", "R39Final")

ALPHA_FILL = {"Resident_01_final", "Resident_03_final"}  # 按美术评审填充封闭透空
ADOPT = {
    "Resident_01_final": "r39_house_holes_D_s390301.png",
    "Resident_02_final": "r39_hut_deck_D_s390201.png",
    "Resident_03_final": "r39_stone_holes2_D_s390301.png",
    "Shop_4": "r39_fish_stall_D_s390301.png",
    "Resident_04_final": "r39_tower_stone_high2_D_s390301.png",
}


def main():
    os.makedirs(OUT, exist_ok=True)
    manifest = {}
    for f in sorted(os.listdir(BASE)):
        if not f.endswith(".png"):
            continue
        stem = f[:-4]
        src = os.path.join(BASE, f)
        if stem in ADOPT:
            src = os.path.join(INP, ADOPT[stem])
            if not os.path.exists(src):
                raise SystemExit("missing adopted file: " + src)
            a = Image.open(src).convert("RGBA")
            b = Image.open(os.path.join(BASE, f)).convert("RGBA")
            if a.size != b.size:
                raise SystemExit("adopted size %s != baseline %s for %s" % (a.size, b.size, stem))
            if stem not in ALPHA_FILL and not np.array_equal(np.array(a.getchannel("A")), np.array(b.getchannel("A"))):
                raise SystemExit("adopted alpha != baseline alpha for " + stem)
            manifest[stem] = {"file": ADOPT[stem], "source": "R39Inpaint"}
        else:
            manifest[stem] = {"file": f, "source": "R39Out"}
        shutil.copy2(src, os.path.join(OUT, f))
    json.dump(manifest, open(os.path.join(OUT, "manifest.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps(manifest, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
