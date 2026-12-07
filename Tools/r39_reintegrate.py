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
    "Resident_03_final": ("../R39Planes/r03_v4.png", None),  # 由 r39_plan_stone_chimney.py 生成
    "Resident_04_final": ("tower_repaired.png", None),  # 纸色抠图：与旧塔楼像素同帧
    "Resident_05_final": ("r05_v2_assembled.png", None),
    "Resident_07_final": ("r06_v2_assembled.png", None),
    "Shop_1": ("../R39Planes/rshop1_v2.png", None),  # 由 r40_plan_stall_ground.py 生成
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

}


def ensure_mattes():
    import hashlib
    os.makedirs(MATTE, exist_ok=True)
    for key, (sprite, plan) in MATTE_JOBS.items():
        out = os.path.join(MATTE, key + ".png")
        tag = hashlib.md5(open(os.path.join(ROOT, sprite), "rb").read() +
                          open(os.path.join(ROOT, plan), "rb").read()).hexdigest()
        tag_path = out + ".sha"
        if not os.path.exists(out) or not os.path.exists(tag_path) or open(tag_path).read().strip() != tag:
            r39_matte.build(sprite, plan, out)
            open(tag_path, "w").write(tag)
    fish = os.path.join(MATTE, "r04_fish.png")
    if not os.path.exists(fish):
        Image.open(os.path.join(PLANE, "r04_v3.png")).convert("RGBA").crop((2, 0, 698, 640)).save(fish)
    stone = os.path.join(ROOT, "ArtSource", "R39Planes", "r03_v4.png")
    if not os.path.exists(stone):
        import subprocess
        subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "r39_plan_stone_chimney.py")])
    stall = os.path.join(ROOT, "ArtSource", "R39Planes", "rshop1_v2.png")
    if not os.path.exists(stall):
        import subprocess
        subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "r40_plan_stall_ground.py")])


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
