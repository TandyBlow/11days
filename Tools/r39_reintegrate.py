# -*- coding: utf-8 -*-
"""Round 39 re-integration: keep the assembled matte (design holes, detached parts), no hole filling."""
from __future__ import annotations

import os
import shutil
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import integrate_r38_redraw as I  # noqa: E402
import r39_matte  # noqa: E402

PLANE = os.path.join(ROOT, "ArtSource", "R38Plane")
MATTE = os.path.join(ROOT, "ArtSource", "R39Planes", "matte")
OUT = os.path.join(ROOT, "ArtSource", "R39Out")

# name: (assembled/repair input, matte builder or None)
JOBS = {
    "Resident_01_final": ("r01_v3_soft.png", "r01"),
    "Resident_02_final": ("r02_v10.png", None),
    "Resident_03_final": ("r03_assembled_filled.png", None),
    "Resident_04_final": ("tower_repaired.png", "r04_stone_house"),
    "Resident_05_final": ("r05_v2_assembled.png", None),
    "Resident_07_final": ("r06_v2_assembled.png", None),
    "Shop_1": ("rshop1_assembled.png", None),
    "Shop_2": ("rshop2_assembled.png", None),
    "Shop_3": ("rshop3_assembled.png", None),
    "Shop_4": ("r04_v3_repaired.png", "r04_fish"),
    "Shop_5": ("rshop5_assembled.png", None),
    "Shop_6": ("rshop6_v3_assembled.png", None),
    "Farmland_00_final": ("farm_assembled.png", None),
    "Tower": ("rtower_assembled.png", None),
}

MATTE_JOBS = {
    "r01": ("Assets/Sprites/Resident_01_final.png", "ArtSource/R38Plane/r01_plan_v2.json"),
    "r04_stone_house": ("Assets/Sprites/Resident_04_final.png", "ArtSource/R38Plane/tower_plan.json"),
}


def ensure_mattes():
    os.makedirs(MATTE, exist_ok=True)
    for key, (sprite, plan) in MATTE_JOBS.items():
        out = os.path.join(MATTE, key + ".png")
        if not os.path.exists(out):
            r39_matte.build(sprite, plan, out)
    fish = os.path.join(MATTE, "r04_fish.png")
    if not os.path.exists(fish):
        Image.open(os.path.join(PLANE, "r04_v3.png")).convert("RGBA").crop((2, 0, 698, 640)).save(fish)


def main():
    ensure_mattes()
    I.OUT = OUT
    names = sys.argv[1:] or list(JOBS)
    for name in names:
        src, matte = JOBS[name]
        matte_path = os.path.join(MATTE, matte + ".png") if matte else None
        I.integrate(name, os.path.join(PLANE, src), target_scale=1.0, matte_path=matte_path)


if __name__ == "__main__":
    main()
