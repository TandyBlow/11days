# -*- coding: utf-8 -*-
"""Evidence sheets for Phase C: four-state door masks over normal art and R73 overlay comparison."""
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out/evidence"
OUT.mkdir(parents=True, exist_ok=True)
MASKS = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house"
R73 = ROOT / "Assets/StreamingAssets/Day10R7/R73"
NORMAL = json.load(open(ROOT / "Tools/r1212/out/evidence_normal_map.json", encoding="utf-8")) if (ROOT / "Tools/r1212/out/evidence_normal_map.json").exists() else {
    "base_r54_green_house": ("Assets/Resources/R54/Sprites/r54_green_house_6x6.png", None),
    "base_ta_resident_02": ("Assets/Art/TownArt/Sprite_Resident_02_01.png", None),
    "base_ta_resident_03": ("Assets/Art/TownArt/Sprite_Resident_03_01.png", None),
    "base_ta_resident_04": ("Assets/Art/TownArt/Sprite_Resident_04_01.png", None),
    "r59_color_terrace": ("Assets/Resources/R59/Sprites/r59_color_terrace_o{}.png", 0),
    "r59_flower_vine_cabin": ("Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o{}.png", 0),
    "r59_white_stone_cottage": ("Assets/Resources/R59/Sprites/r59_white_stone_cottage_o{}.png", 0),
}


def load(p):
    im = cv2.imread(str(p), cv2.IMREAD_UNCHANGED)
    if im is None:
        return None
    if im.shape[2] == 4:
        im = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA)
    else:
        im = cv2.cvtColor(im, cv2.COLOR_BGR2RGBA)
    return im


def fit(im, size=360, bg=(34, 36, 40)):
    h, w = im.shape[:2]
    s = min(size / w, size / h)
    nw, nh = max(1, int(w * s)), max(1, int(h * s))
    rs = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
    canvas = np.zeros((size, size, 4), np.uint8)
    canvas[:, :, :3] = bg
    canvas[:, :, 3] = 255
    x, y = (size - nw) // 2, (size - nh) // 2
    a = rs[:, :, 3:4].astype(np.float32) / 255.0
    canvas[y:y + nh, x:x + nw, :3] = (rs[:, :, :3] * a + canvas[y:y + nh, x:x + nw, :3] * (1 - a)).astype(np.uint8)
    return canvas


def main():
    rows = []
    import csv
    for r in csv.DictReader(open(ROOT / "_r1212_work/inputs/extracted/Doors/masks.csv", encoding="utf-8-sig")):
        rows.append((r["overlay_key"], r["side"]))
    # unique keys x sides in manifest order
    combos = sorted(set(rows), key=lambda k: (k[0], k[1]))
    cell = 360
    states = ["normal", "warn", "open", "empty"]
    W = cell * len(states) + 150
    H = cell * len(combos) + 30
    sheet = Image.new("RGB", (W, H), (24, 25, 28))
    dr = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    except Exception:
        font = ImageFont.load_default()
    for c, st in enumerate(states):
        dr.text((150 + c * cell + 12, 4), {"normal": "正常", "warn": "预警遮罩", "open": "开门遮罩", "empty": "空屋遮罩"}[st], fill=(240, 240, 240), font=font)
    for ri, (key, side) in enumerate(combos):
        y0 = 30 + ri * cell
        dr.text((8, y0 + cell // 2 - 12), key + "\n" + side, fill=(230, 230, 230), font=font)
        tmpl, o = NORMAL.get(key, (None, None))
        if tmpl:
            npth = ROOT / (tmpl.format(1 if side == "SW" else 0) if o is not None else tmpl)
            nim = load(npth) if npth.exists() else None
        else:
            nim = None
        if nim is not None:
            nd = fit(nim, cell)
        else:
            nd = np.zeros((cell, cell, 4), np.uint8); nd[:, :, :3] = (34, 36, 40); nd[:, :, 3] = 255
        sheet.paste(Image.fromarray(nd[:, :, :3]), (150, y0))
        for c, st in enumerate(("warn", "open", "empty"), 1):
            m = load(MASKS / f"d10_house_{key}_{st}_{side}_000.png")
            if m is None:
                continue
            m = cv2.resize(m, (cell, cell), interpolation=cv2.INTER_AREA)
            a = m[:, :, 3:4].astype(np.float32) / 255.0
            over = (m[:, :, :3].astype(np.float32) * a + nd[:, :, :3].astype(np.float32) * (1 - a)).astype(np.uint8)
            comp = np.concatenate([over, np.full((cell, cell, 1), 255, np.uint8)], axis=2)
            sheet.paste(Image.fromarray(comp[:, :, :3]), (150 + c * cell, y0))
    out = OUT / "doors_four_state_compare.jpg"
    sheet.save(out, quality=88)
    print("wrote", out.relative_to(ROOT), sheet.size, "combos", len(combos))

    # R73 open overlay vs new door open mask, for keys with R73 layers
    r73 = json.load(open(R73 / "houses.json", encoding="utf-8"))
    keys = json.load(open(ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json", encoding="utf-8"))["houses"]
    rw = []
    for key, h in r73["houses"].items():
        if key not in keys:
            continue
        idx = h.get("idx", 0)
        op = R73 / "houses" / f"{idx:02d}" / "open.png"
        if not op.exists():
            continue
        m = load(MASKS / f"d10_house_{key}_open_SE_000.png")
        if m is None:
            continue
        rw.append((key, h, load(op), m))
    if rw:
        sw = 520
        sheet2 = Image.new("RGB", (sw * 3 + 20, sw * len(rw) + 20), (24, 25, 28))
        d2 = ImageDraw.Draw(sheet2)
        tmpls = ["matching normal", "new door open mask", "R73 open overlay (placed)"]
        for ri, (key, h, om, mm) in enumerate(rw):
            tmpl, o = NORMAL.get(key, (None, None))
            nim = load(ROOT / tmpl) if tmpl and o is None else None
            if nim is None:
                nim = np.zeros((1200, 1200, 4), np.uint8); nim[:, :, :3] = 34; nim[:, :, 3] = 255
            base = fit(nim, sw)
            da = np.zeros((1200, 1200), np.float32)
            x, y, w, hh = [int(round(float(v))) for v in h.get("states", {}).get("open", [0, 0, 0, 0])]
            oh, ow = om.shape[:2]
            x0, y0, x1, y1 = max(0, x), max(0, y), min(1200, x + ow), min(1200, y + oh)
            if x1 > x0 and y1 > y0:
                sub = om[y0 - y:y1 - y, x0 - x:x1 - x]
                da[y0:y1, x0:x1] = sub[:, :, 3].astype(np.float32) / 255.0
            ov = np.zeros((1200, 1200, 4), np.uint8)
            ov[:, :, 0] = 255; ov[:, :, 1] = 90; ov[:, :, 2] = 60; ov[:, :, 3] = (da * 255).astype(np.uint8)
            r_ov = fit(ov, sw, bg=(10, 10, 10))
            mk = fit(mm, sw, bg=(10, 10, 10))
            d2.text((10, 8 + ri * sw), key + "  idx " + str(idx), fill=(240, 240, 240), font=font)
            sheet2.paste(Image.fromarray(base[:, :, :3]), (10, ri * sw + 26))
            sheet2.paste(Image.fromarray(mk[:, :, :3]), (sw + 15, ri * sw + 26))
            sheet2.paste(Image.fromarray(r_ov[:, :, :3]), (sw * 2 + 20, ri * sw + 26))
        out2 = OUT / "r73_open_vs_door_mask.jpg"
        sheet2.save(out2, quality=88)
        print("wrote", out2.relative_to(ROOT), sheet2.size, "r73 rows", len(rw))


if __name__ == "__main__":
    main()
