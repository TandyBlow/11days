# -*- coding: utf-8 -*-
"""Install the Round 39 unified building library (14/14 iso-verified) into Assets/Sprites.

Backs up sprites, metas and prefabs first; --revert restores them byte-for-byte.
Usage: python Tools/install_r39_assets.py [--revert]
"""
from __future__ import annotations

import os
import re
import shutil
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R39Final")
BACKUP = os.path.join(ROOT, "ArtSource", "InstallBackup")
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
PREFABS = os.path.join(ROOT, "Assets", "Prefabs", "Buildings")
PPU = 100.1
NAMES = [
    "Resident_01_final", "Resident_02_final", "Resident_03_final", "Resident_04_final",
    "Resident_05_final", "Resident_07_final", "Shop_1", "Shop_2", "Shop_3", "Shop_4",
    "Shop_5", "Shop_6", "Farmland_00_final", "Tower",
]
PREFAB_OF = {n: n for n in NAMES}
PREFAB_OF["Tower"] = "Decoration_04"


def patch_bubble(text: str, new_y: float):
    parts = re.split(r"(?m)^(--- !u!\d+ &-?\d+\n)", text)
    go_id = None
    for i in range(1, len(parts) - 1, 2):
        if parts[i].startswith("--- !u!1 "):
            m = re.search(r"m_Name: ([^\r\n]+)", parts[i + 1])
            if m and m.group(1).strip() == "InteractionBubble":
                go_id = re.search(r"&(-?\d+)", parts[i]).group(1)
                break
    if go_id is None:
        return None
    for i in range(1, len(parts) - 1, 2):
        if not parts[i].startswith("--- !u!4 "):
            continue
        if not re.search(r"m_GameObject: \{fileID: " + go_id + r"\}", parts[i + 1]):
            continue
        m2 = re.search(r"(m_LocalPosition: \{x: 0, y: )([\d.-]+)(, z: 0\})", parts[i + 1])
        if not m2:
            return None
        parts[i + 1] = parts[i + 1][:m2.start()] + m2.group(1) + ("%.4f" % new_y) + m2.group(3) + parts[i + 1][m2.end():]
        return "".join(parts)
    return None


def backup(path: str, kind: str) -> None:
    dst = os.path.join(BACKUP, kind, os.path.basename(path))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if not os.path.exists(dst):
        shutil.copy2(path, dst)


def install() -> None:
    for kind in ("sprites", "metas", "prefabs"):
        os.makedirs(os.path.join(BACKUP, kind), exist_ok=True)
    for name in NAMES:
        png = os.path.join(SPRITES, name + ".png")
        meta = png + ".meta"
        prefab = os.path.join(PREFABS, PREFAB_OF[name] + ".prefab")
        backup(png, "sprites")
        backup(meta, "metas")
        if os.path.exists(prefab):
            backup(prefab, "prefabs")
        m = open(meta, encoding="utf-8").read()
        m = re.sub(r"spritePixelsToUnits: [\d.]+", "spritePixelsToUnits: %.4f" % PPU, m)
        open(meta, "w", encoding="utf-8", newline="").write(m)
        src_png = os.path.join(SRC, "Farmland_00_final_trim.png" if name == "Farmland_00_final" else name + ".png")
        shutil.copy2(src_png, png)
        if not os.path.exists(prefab):
            print("WARN no prefab", prefab)
            continue
        raw = open(prefab, "rb").read()
        crlf = b"\r\n" in raw
        text = raw.decode("utf-8").replace("\r\n", "\n")
        im = np.asarray(Image.open(png).convert("RGBA"))
        top = im.shape[0] - int(np.nonzero(im[..., 3] > 128)[0].min())
        new_y = top / PPU + 0.28
        patched = patch_bubble(text, new_y)
        if patched is None:
            print("WARN bubble not patched", prefab)
            continue
        out = patched.replace("\n", "\r\n") if crlf else patched
        open(prefab, "wb").write(out.encode("utf-8"))
        print("installed %-20s ppu=%.1f bubble_y=%.3f" % (name, PPU, new_y))
    meta = os.path.join(SPRITES, "Tower.png.meta")
    text = open(meta, encoding="utf-8").read()
    text = re.sub(r"spritePivot: \{x: [\d.]+, y: [\d.]+\}", "spritePivot: {x: 0.5, y: 0}", text)
    open(meta, "w", encoding="utf-8", newline="").write(text)
    print("Tower pivot 0.5/0; done")


def revert() -> None:
    for name in NAMES:
        for kind, fname in (("sprites", name + ".png"), ("metas", name + ".png.meta"),
                            ("prefabs", PREFAB_OF[name] + ".prefab")):
            src = os.path.join(BACKUP, kind, fname)
            if not os.path.exists(src):
                print("missing backup", src)
                continue
            dst = os.path.join(PREFABS if kind == "prefabs" else SPRITES, fname)
            shutil.copy2(src, dst)
    print("reverted", len(NAMES), "sprites/metas/prefabs from", BACKUP)


if __name__ == "__main__":
    if "--revert" in sys.argv[1:]:
        revert()
    else:
        install()
