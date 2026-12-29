"""Install B-batch construction sprites into Resources and build construction_config.json.

Reads extracted R123_Construction, copies 01..03 sprites for the 20 combos,
generates .meta (Sprite single, center pivot, PPU 100), and writes
Assets/Resources/R123/construction_config.json with per-sprite anchors and
scale = ref_base_width / stage_base_width.
"""
import csv
import hashlib
import json
import os
import re
import shutil
import sys

ROOT = r"D:\others\TapTapGameJam\11days_r123"
SRC = os.path.join(ROOT, "_incoming_art_b", "extracted_g", "R123_Construction")
RES = os.path.join(ROOT, "Assets", "Resources", "R123", "Construction")
CFG = os.path.join(ROOT, "Assets", "Resources", "R123", "construction_config.json")
META_TPL = os.path.join(ROOT, "Assets", "Resources", "R56", "Sprites", "r56_cafe_v0_o0.png.meta")

# resource dir -> (building id, variant key) ; variant key "" = single-appearance building
MAP = {
    "r54_bakery_6x6": ("bakery", ""),
    "r54_green_house_6x6": ("garden_cabin", ""),
    "Sprite_Resident_02_01": ("stilt_house", ""),
    "Sprite_Resident_03_01": ("stone_house", ""),
    "Sprite_Resident_04_01": ("row_house", ""),
    "apartment": ("apartment", ""),
    "Sprite_Commercial_01_01": ("stall", ""),
    "Sprite_Commercial_05_01": ("pottery_shop", ""),
    "Sprite_Commercial_06_01": ("coastal_restaurant", ""),
    "r56_fish_shop_v1_o0": ("fish_shop", "v1_o0"),
    "r56_fish_shop_v1_o1": ("fish_shop", "v1_o1"),
    "r56_fish_shop_v2_o0": ("fish_shop", "v2_o0"),
    "r56_fish_shop_v2_o1": ("fish_shop", "v2_o1"),
    "r56_cafe_v1_o1": ("cafe", "v1_o1"),
    # R59/R60 lab assets (not in the 16 formal economy buildings)
    "r59_color_terrace_o0": ("r59_color_terrace", "o0"),
    "r59_color_terrace_o1": ("r59_color_terrace", "o1"),
    "r60_vegetable_stall_o0_np": ("r60_vegetable_stall", "o0_np"),
    "r60_vegetable_stall_o1_np": ("r60_vegetable_stall", "o1_np"),
    "r60_flower_cart_o0_np": ("r60_flower_cart", "o0_np"),
    "r60_flower_cart_o1_np": ("r60_flower_cart", "o1_np"),
}

STAGE_KEYS = ["01", "02", "03"]


def guid_for(key):
    return hashlib.md5(("r123con_" + key).encode("utf-8")).hexdigest()


def main():
    anchors = {}
    with open(os.path.join(SRC, "anchors.csv"), encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            anchors[row["path"].replace("\\", "/")] = row
    meta_tpl = open(META_TPL, encoding="utf-8").read()
    meta_tpl = meta_tpl.replace("spritePivot: {x: 0.5, y: 0.041666668}", "spritePivot: {x: 0.5, y: 0.5}")
    meta_tpl = re.sub(r"enableMipMap: 1", "enableMipMap: 0", meta_tpl, count=1)

    cfg = {"schema": "r123-construction-1", "buildings": {}, "variants": {}}
    missing = []
    for res_name, (bid, vkey) in MAP.items():
        src_dir = os.path.join(SRC, "sprites", res_name)
        if not os.path.isdir(src_dir):
            missing.append(res_name)
            continue
        ref_row = anchors.get(f"sprites/{res_name}/04_reference.png")
        ref_base = float(ref_row["base_width_est"]) if ref_row else 0.0
        stages = []
        for sk in STAGE_KEYS:
            rel = f"sprites/{res_name}/{sk}.png"
            row = anchors.get(rel)
            if row is None:
                raise SystemExit("missing anchor row " + rel)
            dest_dir = os.path.join(RES, bid) if not vkey else os.path.join(RES, bid, vkey)
            os.makedirs(dest_dir, exist_ok=True)
            dst = os.path.join(dest_dir, sk + ".png")
            shutil.copyfile(os.path.join(src_dir, sk + ".png"), dst)
            g = guid_for(f"{bid}/{vkey}/{sk}")
            m = re.sub(r"guid: [0-9a-f]{32}", "guid: " + g, meta_tpl, count=1)
            open(dst + ".meta", "w", encoding="utf-8", newline="\n").write(m)
            res_path = f"R123/Construction/{bid}" + (f"/{vkey}" if vkey else "") + f"/{sk}"
            base = float(row["base_width_est"])
            scale = round(ref_base / base, 4) if base > 0 and ref_base > 0 else 1.0
            stages.append({
                "sprite": res_path,
                "anchor": [round(float(row["pivot_x"]), 5), round(float(row["pivot_y"]), 5)],
                "scale": scale,
                "width": int(row["width"]), "height": int(row["height"]),
                "base_width": int(float(row["base_width_est"])),
                "front": [int(row["front_x"]), int(row["front_y"])],
            })
        entry = {"stages": len(stages), "sprites": stages, "ref_base_width": int(ref_base)}
        if vkey:
            cfg["variants"].setdefault(bid, {})[vkey] = entry
        else:
            cfg["buildings"][bid] = entry
        print("ok", res_name, "->", bid, vkey, [s["scale"] for s in stages])

    if missing:
        print("MISSING", missing)
    os.makedirs(os.path.dirname(CFG), exist_ok=True)
    with open(CFG, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=2)
    print("config", CFG, "buildings", len(cfg["buildings"]), "variant groups", len(cfg["variants"]))


if __name__ == "__main__":
    main()
