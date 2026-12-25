# -*- coding: utf-8 -*-
"""R11.6 asset import: copy 53 PNGs to runtime paths (keep metas), D metas, icons/thumbs from new art."""
import hashlib, json, os, re, shutil, uuid
from pathlib import Path
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
NEW_IDS = ["stone_house", "row_house", "r59_flower_vine_cabin", "r59_color_terrace", "r59_white_stone_cottage",
           "fish_shop", "flower_shop", "cafe", "pottery_shop", "coastal_restaurant", "r60_flower_cart", "r60_vegetable_stall",
           "r60_ice_cream", "r60_dessert_house", "r60_clock_shop", "r60_instrument_shop", "r60_wine_bar", "r60_seafood_restaurant",
           "bench", "well", "apartment", "clock_tower", "ranch", "orchard", "fishery", "clinic", "market"]
BASE_ENTRY = {  # id -> sprite used for icon
    "r59_flower_vine_cabin": "Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o0.png",
    "r59_color_terrace": "Assets/Resources/R59/Sprites/r59_color_terrace_o0.png",
    "r59_white_stone_cottage": "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o0.png",
    "r60_flower_cart": "Assets/Resources/R60/Sprites/r60_flower_cart_o0_np.png",
    "r60_vegetable_stall": "Assets/Resources/R60/Sprites/r60_vegetable_stall_o0_np.png",
    "r60_ice_cream": "Assets/Resources/R60/Sprites/r60_ice_cream_o0.png",
    "r60_dessert_house": "Assets/Resources/R60/Sprites/r60_dessert_house_o0.png",
    "r60_clock_shop": "Assets/Resources/R60/Sprites/r60_clock_shop_o0.png",
    "r60_instrument_shop": "Assets/Resources/R60/Sprites/r60_instrument_shop_o0.png",
    "r60_wine_bar": "Assets/Resources/R60/Sprites/r60_wine_bar_o0.png",
    "r60_seafood_restaurant": "Assets/Resources/R60/Sprites/r60_seafood_restaurant_o0.png",
    "fish_shop": "Assets/Resources/R56/Sprites/r56_fish_shop_v0_o0.png",
    "flower_shop": "Assets/Resources/R56/Sprites/r56_flower_shop_v0_o0.png",
    "cafe": "Assets/Resources/R56/Sprites/r56_cafe_v0_o0.png",
    "bench": "Assets/Resources/R55/Sprites/r55_bench_2x1.png",
    "stone_house": "Assets/Art/TownArt/Sprite_Resident_03_01.png",
    "row_house": "Assets/Art/TownArt/Sprite_Resident_04_01.png",
    "pottery_shop": "Assets/Art/TownArt/Sprite_Commercial_05_01.png",
    "coastal_restaurant": "Assets/Art/TownArt/Sprite_Commercial_06_01.png",
    "well": "Assets/Resources/R116/Sprites/well.png",
    "apartment": "Assets/Resources/R116/Sprites/apartment.png",
    "clock_tower": "Assets/Resources/R116/Sprites/clock_tower.png",
    "ranch": "Assets/Resources/R116/Sprites/ranch.png",
    "orchard": "Assets/Resources/R116/Sprites/orchard.png",
    "fishery": "Assets/Resources/R116/Sprites/fishery.png",
    "clinic": "Assets/Resources/R116/Sprites/clinic.png",
    "market": "Assets/Resources/R116/Sprites/market.png",
}
ICON_NAME = {"bench": "r55_bench_2x1", "fish_shop": "r56_fish_shop", "flower_shop": "r56_flower_shop", "cafe": "r56_cafe"}
THUMB_IDS = {"stone_house", "row_house", "fish_shop", "flower_shop", "cafe", "pottery_shop", "coastal_restaurant", "bench",
             "well", "apartment", "clock_tower", "ranch", "orchard", "fishery", "clinic", "market"}
TEMPLATE_SPRITE_META = ROOT / "Assets/Resources/R59/Sprites/r59_color_terrace_o0.png.meta"
TEMPLATE_ICON_META = ROOT / "Assets/Resources/TownIcons/r59_color_terrace.png.meta"
TEMPLATE_THUMB_META = ROOT / "Assets/Resources/MobileUIR5/Thumbs/cafe.png.meta"

def sha(p):
    return hashlib.sha256(open(p, "rb").read()).hexdigest()
def new_meta(template, dst):
    t = template.read_text(encoding="utf-8")
    t = re.sub(r"guid: [0-9a-f]{32}", "guid: " + uuid.uuid4().hex, t, count=1)
    Path(dst).write_text(t, encoding="utf-8", newline="\n")
def make_icon(src, dst, size=256):
    im = Image.open(src).convert("RGBA")
    a = im.split()[3].point(lambda v: 255 if v > 8 else 0)
    bb = a.getbbox()
    crop = im.crop(bb) if bb else im
    w, h = crop.size; sc = (size - 8) / float(max(w, h))
    nw, nh = max(1, int(round(w * sc))), max(1, int(round(h * sc)))
    crop = crop.resize((nw, nh), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(crop, ((size - nw) // 2, (size - nh) // 2), crop)
    out.save(dst)

def main():
    manifest = []
    files = []
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            files.append((b, it))
    copied = 0
    for b, it in files:
        src = Path(it["src"]); dst = ROOT / it["target"]
        dst.parent.mkdir(parents=True, exist_ok=True)
        before = sha(dst) if dst.exists() else None
        had_meta = (dst.with_name(dst.name + ".meta")).exists()
        shutil.copyfile(src, dst)
        copied += 1
        if not had_meta:
            new_meta(TEMPLATE_SPRITE_META, str(dst) + ".meta")
        manifest.append(dict(id=it["id"], batch=b, variant=it.get("v", "") or "", orient=it.get("o", 0), src=str(src), target=it["target"],
                             sha256=sha(dst), sha_before=before, meta_kept=had_meta, logical="%dx%d" % (it["w"], it["d"])))
    # new np stalls replace legacy padded versions too (no old art left for these ids)
    extra = []
    for name in ("r60_flower_cart_o0.png", "r60_flower_cart_o1.png", "r60_vegetable_stall_o0.png", "r60_vegetable_stall_o1.png"):
        src = ROOT / "Assets/Resources/R60/Sprites" / name.replace(".png", "_np.png")
        dst = ROOT / "Assets/Resources/R60/Sprites" / name
        shutil.copyfile(src, dst)
        extra.append(dict(id=name.split("_o")[0], target=str(dst.relative_to(ROOT)).replace("\\", "/"), sha256=sha(dst), note="同步覆盖旧外沿铺地版，保持无旧图残留"))
    # icons / thumbs
    icons = []
    for cid in NEW_IDS:
        src = ROOT / BASE_ENTRY[cid]
        iname = ICON_NAME.get(cid, cid)
        dst = ROOT / "Assets/Resources/TownIcons" / (iname + ".png")
        existed = dst.exists()
        make_icon(src, dst)
        if not existed:
            new_meta(TEMPLATE_ICON_META, str(dst) + ".meta")
        icons.append(dict(id=cid, target=str(dst.relative_to(ROOT)).replace("\\", "/"), existed=existed))
        if cid in THUMB_IDS:
            tdst = ROOT / "Assets/Resources/MobileUIR5/Thumbs" / (cid + ".png")
            texisted = tdst.exists()
            make_icon(src, tdst)
            if not texisted:
                new_meta(TEMPLATE_THUMB_META, str(tdst) + ".meta")
            icons.append(dict(id=cid, target=str(tdst.relative_to(ROOT)).replace("\\", "/"), existed=texisted, kind="thumb"))
    json.dump(dict(copied=copied, files=manifest, extra=extra, icons=icons), open(ROOT / "_r116" / "import_result.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("copied", copied, "extra", len(extra), "icons/thumbs", len(icons))

if __name__ == "__main__":
    main()
