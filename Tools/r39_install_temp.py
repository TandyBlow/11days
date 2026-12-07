# -*- coding: utf-8 -*-
"""Round 39 in-game check: copy R39Out over Assets/Sprites and restore from the R38 backup. No git checkout."""
from __future__ import annotations

import os
import re
import shutil
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R39Final")
BACKUP = os.path.join(ROOT, "ArtSource", "InstallBackup", "sprites")
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
META_BACKUP = os.path.join(ROOT, "ArtSource", "R39Research", "Tower.png.meta.orig")
METAS = os.path.join(ROOT, "ArtSource", "InstallBackup", "metas")
PPU = 100.1  # 566px 底座 × prefab lossyScale 0.2 / 1.131 世界宽
NAMES = ["Resident_01_final", "Resident_02_final", "Resident_03_final", "Resident_04_final",
         "Resident_05_final", "Resident_07_final", "Shop_1", "Shop_2", "Shop_3", "Shop_4",
         "Shop_5", "Shop_6", "Farmland_00_final", "Tower"]


def install():
    os.makedirs(os.path.dirname(META_BACKUP), exist_ok=True)
    os.makedirs(METAS, exist_ok=True)
    for n in NAMES:
        mp = os.path.join(SPRITES, n + ".png.meta")
        bp = os.path.join(METAS, n + ".png.meta")
        if not os.path.exists(bp):
            shutil.copy2(mp, bp)
        m = open(mp, encoding="utf-8").read()
        m = re.sub(r"spritePixelsToUnits: [\d.]+", "spritePixelsToUnits: %.4f" % PPU, m)
        open(mp, "w", encoding="utf-8", newline="").write(m)
    meta = os.path.join(SPRITES, "Tower.png.meta")
    if not os.path.exists(META_BACKUP):
        shutil.copy2(meta, META_BACKUP)
    for n in NAMES:
        shutil.copy2(os.path.join(SRC, n + ".png"), os.path.join(SPRITES, n + ".png"))
    text = open(meta, encoding="utf-8").read()
    text = re.sub(r"spritePivot: \{x: [\d.]+, y: [\d.]+\}", "spritePivot: {x: 0.5, y: 0}", text)
    open(meta, "w", encoding="utf-8", newline="").write(text)
    print("installed", len(NAMES), "sprites at PPU", PPU, "; Tower pivot 0.5/0")


def revert():
    for n in NAMES:
        shutil.copy2(os.path.join(BACKUP, n + ".png"), os.path.join(SPRITES, n + ".png"))
        mp = os.path.join(SPRITES, n + ".png.meta")
        bp = os.path.join(METAS, n + ".png.meta")
        if os.path.exists(bp):
            shutil.copy2(bp, mp)
    if os.path.exists(META_BACKUP):
        shutil.copy2(META_BACKUP, os.path.join(SPRITES, "Tower.png.meta"))
    print("reverted", len(NAMES), "sprites, metas and Tower meta")


if __name__ == "__main__":
    if "--revert" in sys.argv:
        revert()
    else:
        install()
