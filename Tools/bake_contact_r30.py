# -*- coding: utf-8 -*-
"""Bake a 5 px contact line into the bottom edge of building sprites.

The shader outline and runtime ring cannot follow a painted 2:1 base, so the
only reliable contact cue is inside the texture: darken the lowest opaque
band along the silhouette, using the alpha edge below as the base line.
Originals are copied to ArtSource/Backup/r30_contact/ first.
"""
import os
import shutil
import sys

from PIL import Image, ImageChops

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
BACKUP = os.path.join(ROOT, "ArtSource", "Backup", "r30_contact")

NAMES = [
    "Resident_01_final", "Resident_02_final", "Resident_03_final",
    "Resident_04_final", "Resident_05_final", "Resident_07_final",
    "Shop_1", "Shop_2", "Shop_3", "Shop_4", "Shop_5", "Shop_6",
    "Decoration_01", "Decoration_02", "Decoration_03", "Tower",
]

BAND = 5          # px above the alpha edge
STRENGTH = 0.55   # dark blend at the edge
INK = (26, 20, 15)


def bake(path):
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    alpha = im.getchannel("A")
    solid = alpha.point(lambda v: 255 if v >= 128 else 0)

    mask = Image.new("L", (w, h), 0)
    for k in range(1, BAND + 1):
        shifted = Image.new("L", (w, h), 0)
        shifted.paste(solid, (0, k))
        below_clear = ImageChops.multiply(solid, ImageChops.invert(shifted))
        weight = int((1.0 - (k - 1) / float(BAND)) * 255)
        band = below_clear.point(lambda v, wt=weight: wt if v else 0)
        mask = ImageChops.lighter(mask, band)

    mask = mask.point(lambda v: int(v * STRENGTH))
    ink = Image.new("RGB", (w, h), INK)
    rgb = Image.composite(ink, im.convert("RGB"), mask)
    out = rgb.convert("RGBA")
    out.putalpha(alpha)
    return out


def main():
    os.makedirs(BACKUP, exist_ok=True)
    names = sys.argv[1:] if len(sys.argv) > 1 else NAMES
    for name in names:
        path = os.path.join(SPRITES, name + ".png")
        if not os.path.exists(path):
            print("missing", name)
            continue
        backup = os.path.join(BACKUP, name + ".png")
        if not os.path.exists(backup):
            shutil.copy2(path, backup)
        im = bake(path)
        im.save(path)
        print("baked", name, im.size)


if __name__ == "__main__":
    main()
