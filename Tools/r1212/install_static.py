# -*- coding: utf-8 -*-
"""Install accepted A/B damage/ruin assets into Art01 and update art01_manifest.json."""
import csv, hashlib, json, os, shutil, uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out"
DEST = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_destruction/destroy"
MANIFEST = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
BACKUP = OUT / "backup_before_install"
INPUTS = ROOT / "_r1212_work/inputs/extracted"

BASE_SIZES = {
    "harbor_hut": [4, 4], "garden_cabin": [6, 6], "stone_house": [4, 6], "stilt_house": [4, 4],
    "courtyard_house": [8, 8], "row_house": [8, 4], "villa": [8, 8], "apartment": [6, 6],
    "stall": [2, 2], "bakery": [6, 6], "grocery": [4, 4], "fish_shop": [4, 6], "flower_shop": [4, 4],
    "cafe": [6, 6], "pottery_shop": [6, 4], "coastal_restaurant": [8, 6],
}
SKIN_BASE = {
    "r59_fisher_cottage": "harbor_hut", "r59_shell_cottage": "harbor_hut",
    "r59_flower_vine_cabin": "garden_cabin", "r59_hydrangea_house": "garden_cabin", "r59_color_terrace": "garden_cabin",
    "r59_white_stone_cottage": "stone_house",
    "r59_duplex_house": "courtyard_house", "r59_lemon_courtyard": "courtyard_house",
    "r59_grape_courtyard": "courtyard_house", "r59_sunflower_farmhouse": "courtyard_house",
    "r59_wisteria_villa": "villa", "r59_knight_manor": "villa", "r59_rose_manor": "villa", "r59_seaview_mansion": "villa",
    "r59_corner_apartment": "apartment", "r59_sea_breeze_apartment": "apartment",
    "r60_fish_stall": "stall", "r60_flower_cart": "stall", "r60_lemonade_cart": "stall", "r60_vegetable_stall": "stall",
    "r60_ice_cream": "bakery", "r60_dessert_house": "bakery",
    "r60_barber": "grocery", "r60_shell_souvenir": "grocery", "r60_tailor": "grocery",
    "r60_clock_shop": "pottery_shop", "r60_instrument_shop": "pottery_shop",
    "r60_herbalist": "cafe", "r60_pottery": "cafe", "r60_wine_bar": "cafe", "r60_carpenter": "cafe",
    "r60_seafood_restaurant": "coastal_restaurant",
}
RID_SIZE = dict(BASE_SIZES)
for k, b in SKIN_BASE.items():
    RID_SIZE[k] = BASE_SIZES[b]
for b in ("fish_shop", "flower_shop", "cafe", "grocery"):
    for v in range(3):
        RID_SIZE[f"r56_{b}_v{v}"] = BASE_SIZES[b]

NEW_BASES = {
    "harbor_hut": ("house", "海港小屋"), "garden_cabin": ("house", "花园木屋"),
    "stone_house": ("house", "石屋"), "stilt_house": ("house", "高脚屋"),
    "row_house": ("house", "联排住宅"), "villa": ("house", "别墅"),
    "apartment": ("house", "公寓"), "pottery_shop": ("shop", "陶器店"),
    "coastal_restaurant": ("shop", "海滨餐厅"), "stall": ("shop", "摊位"), "bakery": ("shop", "面包店"),
}

# input sprite name (no .png) -> (rid, dir)
SPRITE_MAP = {}
def add(name, rid, dirs):
    SPRITE_MAP[name] = (rid, dirs)
for d, o in (("o0", "SE"), ("o1", "SW")):
    add("cafe_v2_" + d, "r56_cafe_v2", o)
    add("cafe_v0_" + d, "r56_cafe_v0", o)
    add("cafe_v1_" + d, "r56_cafe_v1", o)
    for v in range(3):
        add(f"flower_shop_v{v}_{d}", f"r56_flower_shop_v{v}", o)
        add(f"fish_shop_v{v}_{d}", f"r56_fish_shop_v{v}", o)
    for rid in ("r59_white_stone_cottage", "r60_clock_shop", "r60_instrument_shop", "r60_fish_stall",
                "r60_seafood_restaurant", "r59_color_terrace", "r59_flower_vine_cabin", "r60_dessert_house",
                "r60_flower_cart", "r60_ice_cream", "r60_lemonade_cart", "r60_vegetable_stall", "r60_wine_bar"):
        add(rid + "_" + d, rid, o)
add("coastal_restaurant_o0", "coastal_restaurant", "SE")
add("courtyard_house_o0", "r53_courtyard_house", "SE")
add("harbor_hut_o0", "harbor_hut", "SE")
add("villa_o0", "villa", "SE")
add("apartment_o0", "apartment", "SE")
add("garden_cabin_o0", "garden_cabin", "SE")
add("pottery_shop_o0", "pottery_shop", "SE")
add("row_house_o0", "row_house", "SE")
add("stilt_house_o0", "stilt_house", "SE")
add("stone_house_o0", "stone_house", "SE")


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def backup(rel):
    src = ROOT / rel
    if src.exists():
        dst = BACKUP / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        if not dst.exists():
            shutil.copy2(src, dst)


def ensure_meta(path):
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    meta.write_text("fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % uuid.uuid4().hex,
                    encoding="utf-8")


def main():
    BACKUP.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(open(OUT / "R1212_art_decisions.csv", encoding="utf-8-sig")))
    manifest = json.load(open(MANIFEST, encoding="utf-8"))
    backup("Assets/Resources/Day10R7/art01_manifest.json")
    for r in manifest.get("files", []):
        p = ROOT / "Assets/StreamingAssets/Day10R7/Art01" / r["path"].replace("assets_destruction/", "assets_destruction/")
        if p.exists():
            backup(str(p.relative_to(ROOT)))
    backup_manifest = json.loads(json.dumps(manifest))

    # inventory normal source per base
    cat = list(csv.DictReader(open(OUT / "inventory_before/R1212_catalog_inventory.csv", encoding="utf-8-sig")))
    base_src = {}
    for c in cat:
        if c["category"] == "base" and c["rot"] == "0":
            base_src[c["base_id"]] = (c["management_guid"], c["management_sprite"])

    input_map = []
    install_log = []
    files_by_path = {r["path"]: r for r in manifest.get("files", [])}

    def record_file(relpath, group="destroy"):
        full = ROOT / "Assets/StreamingAssets/Day10R7/Art01" / relpath
        if not full.exists():
            return
        rel_key = relpath
        files_by_path[rel_key] = {"path": rel_key, "bytes": full.stat().st_size, "sha256": sha(full), "group": group}

    # 1) accepted static files
    for r in rows:
        name = Path(r["sprite"]).stem
        rid, dirs = SPRITE_MAP[name]
        state = r["state"]
        decision = r["decision"]
        accepted = decision in ("passed", "fixed_and_passed")
        installed = []
        if accepted:
            src = ROOT / (r["fixed_file"] if decision == "fixed_and_passed" and r.get("fixed_file") else r["input_file"])
            states = ["damaged", "critical"] if state == "damage" else ["ruin", "ruin_smolder"]
            targets = [(rid, dirs, st) for st in states]
            if rid == "r53_courtyard_house" and dirs == "SE":
                targets += [(rid, "SW", st) for st in states]
            for (trid, tdir, tstate) in targets:
                fn = f"d10_destroy_{trid}_{tstate}_{tdir}_000.png"
                dst = DEST / fn
                rel = str(dst.relative_to(ROOT / "Assets/StreamingAssets/Day10R7/Art01")).replace(os.sep, "/")
                backup(str(dst.relative_to(ROOT)))
                old_sha = sha(dst) if dst.exists() else ""
                shutil.copy2(src, dst)
                ensure_meta(dst)
                record_file(rel)
                b = manifest["buildings"].setdefault(trid, {})
                b.setdefault("states", {}).setdefault(tdir, {})[tstate] = "assets_destruction/" + rel.replace("assets_destruction/", "", 1) if rel.startswith("assets_destruction/") else rel
                installed.append((tstate, tdir, str(dst.relative_to(ROOT)), old_sha, sha(dst)))
                install_log.append({
                    "input_batch": r["batch"], "input_sprite": r["sprite"], "input_state": state, "decision": decision,
                    "rid": trid, "dir": tdir, "target_state": tstate, "source_file": str(src.relative_to(ROOT)).replace(os.sep, "/"),
                    "target_file": str(dst.relative_to(ROOT)).replace(os.sep, "/"), "old_sha256": old_sha, "new_sha256": sha(dst),
                    "fix_scale_render": r.get("fix_scale_render", ""), "fix_du_render": r.get("fix_du_render", ""),
                    "fix_dv_render": r.get("fix_dv_render", ""), "reasons": r.get("reasons", ""),
                })
        input_map.append({
            "batch": r["batch"], "input_sprite": r["sprite"], "input_state": state, "rid": rid, "dir": dirs,
            "decision": decision, "installed": ";".join(f"{s}:{d}" for s, d, _, _, _ in installed) if installed else "",
            "target_files": ";".join(p for _, _, p, _, _ in installed), "reasons": r.get("reasons", ""),
            "basis": r.get("basis", ""), "fixed_file": r.get("fixed_file", ""),
        })

    # 2) new base building entries
    for rid, (kind, cn) in NEW_BASES.items():
        srcpath, srcname = base_src.get(rid, ("", ""))
        srcfull = ROOT / srcpath if srcpath else None
        cur = manifest["buildings"].get(rid)
        states = cur.get("states", {}) if isinstance(cur, dict) else {}
        b = {
            "rid": rid, "kind": kind, "cn": cn, "size": BASE_SIZES[rid],
            "source": srcpath, "sourceSha256": sha(srcfull) if srcfull and srcfull.exists() else "",
            "states": states, "stateOrder": ["intact", "damaged", "critical", "collapse", "ruin", "ruin_smolder"],
            "anchors": {"anchorPx": [600, 1150], "ground": [0.5, 0.041667], "center": [0.5, 0.13], "footprintCells": BASE_SIZES[rid]},
            "features": [], "ruinLine": [], "collapse": {"duration": 0.85, "fps": 12, "frames": 10},
        }
        manifest["buildings"][rid] = b

    # 3) normalize sizes to runtime footprint for all mapped rids
    for rid, b in manifest["buildings"].items():
        if rid in RID_SIZE:
            b["size"] = RID_SIZE[rid]
            an = b.setdefault("anchors", {"anchorPx": [600, 1150], "ground": [0.5, 0.041667], "center": [0.5, 0.13]})
            an["footprintCells"] = RID_SIZE[rid]
            an.setdefault("anchorPx", [600, 1150]); an.setdefault("ground", [0.5, 0.041667]); an.setdefault("center", [0.5, 0.13])
    for rid, (kind, cn) in NEW_BASES.items():
        b = manifest["buildings"][rid]
        if "SE" not in b["states"]:
            b["states"]["SE"] = {}

    # 4) stateMap additions
    sm = manifest["stateMap"]
    for rid in NEW_BASES:
        sm[rid] = rid
    sm["courtyard_house"] = "r53_courtyard_house"
    for base in ("fish_shop", "flower_shop", "cafe", "grocery", "bookstore", "fruit_shop"):
        sm[base] = [f"r56_{base}_v0", f"r56_{base}_v1", f"r56_{base}_v2"]

    # 5) files/counts
    manifest["files"] = sorted(files_by_path.values(), key=lambda x: x["path"])
    cnt = manifest.setdefault("counts", {})
    cnt["buildings"] = len(manifest["buildings"])
    cnt["houses"] = sum(1 for b in manifest["buildings"].values() if b.get("kind") == "house")
    cnt["shops"] = sum(1 for b in manifest["buildings"].values() if b.get("kind") != "house" and b.get("kind") != "heart")
    state_images = 0
    for b in manifest["buildings"].values():
        for d, sd in (b.get("states") or {}).items():
            for k, v in sd.items():
                if isinstance(v, str):
                    state_images += 1
    cnt["stateImages"] = state_images
    cnt["files"] = len(manifest["files"])
    cnt["bytes"] = sum(r["bytes"] for r in manifest["files"])
    manifest["counts"] = cnt
    gaps = manifest.setdefault("gaps", [])
    gaps.append({"type": "art_rework", "item": "r1212_static_rejected", "note": "R12.1.2 19 static assets need redraw; old states kept for existing rids; new base stubs stall/bakery/garden_cabin and rejected states stay missing."})
    manifest["gaps"] = gaps
    with open(MANIFEST, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)

    for fn, cols in (("R1212_static_install.csv", install_log), ("R1212_asset_input_map.csv", input_map)):
        with open(OUT / fn, "w", newline="", encoding="utf-8-sig") as f:
            w = csv.DictWriter(f, fieldnames=list(cols[0].keys())); w.writeheader(); w.writerows(cols)
    print("installed rows", len(install_log), "mapped inputs", len(input_map), "buildings", len(manifest["buildings"]), "stateMap", len(sm))


if __name__ == "__main__":
    main()
