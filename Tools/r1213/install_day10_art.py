# -*- coding: utf-8 -*-
"""R12.1.3 install 23 static rework assets, 8 R73 state sets, warp04 door/mask fix; backup old files."""
import csv
import hashlib
import json
import os
import shutil
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213" / "ext_day10"
AUDIT = ROOT / "_r1213" / "audit" / "static" / "R1213_static_audit.csv"
BACKUP = ROOT / "_r1213" / "backup_day10_r1213"
DEST = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_destruction/destroy"
MANIFEST = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
WORLD_MAN = ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json"
WORLD_PNG = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house"
R73_JSON = ROOT / "Assets/StreamingAssets/Day10R7/R73/houses.json"
R73_PNG = ROOT / "Assets/StreamingAssets/Day10R7/R73/houses"
OUT = ROOT / "_r1213" / "out"
OUT.mkdir(parents=True, exist_ok=True)

# sprite stem -> (rid, dir for o0, dir for o1)
SPRITE_RID = {
    "apartment": ("apartment", "SE"),
    "bakery": ("bakery", "SE"),
    "cafe_v1": ("r56_cafe_v1", "SE"),
    "coastal_restaurant": ("coastal_restaurant", "SE"),
    "fish_shop_v1": ("r56_fish_shop_v1", "SE"),
    "fish_shop_v2": ("r56_fish_shop_v2", "SE"),
    "garden_cabin": ("garden_cabin", "SE"),
    "pottery_shop": ("pottery_shop", "SE"),
    "r59_color_terrace": ("r59_color_terrace", "SE"),
    "r60_flower_cart": ("r60_flower_cart", "SE"),
    "r60_vegetable_stall": ("r60_vegetable_stall", "SE"),
    "row_house": ("row_house", "SE"),
    "stall": ("stall", "SE"),
    "stilt_house": ("stilt_house", "SE"),
    "stone_house": ("stone_house", "SE"),
}
R73_KEYS = {
    2: "r59_white_stone_cottage", 3: "r59_flower_vine_cabin", 10: "r59_color_terrace",
    18: "base_r54_green_house", 20: "base_ta_resident_02", 21: "base_r53_warp04",
    22: "base_ta_resident_03", 23: "base_ta_resident_04",
}
STATES6 = ["warn", "hit1", "leak1", "hit2", "leak2", "open"]


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def backup(rel):
    src = ROOT / rel
    if not src.exists():
        return
    dst = BACKUP / rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    if not dst.exists():
        shutil.copy2(src, dst)


def ensure_meta(path):
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    rel = str(path.relative_to(ROOT)).replace(os.sep, "/")
    guid = uuid.uuid5(uuid.NAMESPACE_URL, "11days-r1213:" + rel).hex
    meta.write_text("fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid, encoding="utf-8")


def main():
    BACKUP.mkdir(parents=True, exist_ok=True)
    audit = {r["req_id"]: r for r in csv.DictReader(open(AUDIT, encoding="utf-8-sig"))}
    mapping = [r for r in csv.DictReader(open(EXT / "mapping.csv", encoding="utf-8-sig")) if r["req_id"].startswith("R") and not r["req_id"].startswith("R73") and r["req_id"] != "ANIM-01"]
    bad = [rid for rid, r in audit.items() if r["verdict"] != "passed"]
    if bad:
        raise SystemExit("audit not passed: " + ",".join(bad))
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8-sig"))
    backup("Assets/Resources/Day10R7/art01_manifest.json")
    files_by_path = {r["path"]: r for r in manifest.get("files", [])}
    mp_rows = []
    log_rows = []

    for m in mapping:
        req = m["req_id"]
        rel = m["path"]
        src = EXT / rel
        sprite = Path(rel).stem
        state = m["state"]
        stem = sprite[:-3] if sprite.endswith(("_o0", "_o1")) else sprite
        if stem not in SPRITE_RID:
            raise SystemExit("unmapped sprite " + sprite)
        rid, dir0 = SPRITE_RID[stem]
        direction = "SW" if sprite.endswith("_o1") else dir0
        if req not in audit or audit[req]["verdict"] != "passed":
            raise SystemExit("missing audit pass " + req)
        if sha(src) != m["output_sha256"]:
            raise SystemExit("input sha changed " + req)
        target_states = ["damaged", "critical"] if state == "damage" else ["ruin", "ruin_smolder"]
        b = manifest["buildings"].setdefault(rid, {})
        if "states" not in b:
            b["states"] = {}
        if direction not in b["states"]:
            b["states"][direction] = {}
        for st in target_states:
            fn = f"d10_destroy_{rid}_{st}_{direction}_000.png"
            dst = DEST / fn
            backup(str(dst.relative_to(ROOT)))
            old_sha = sha(dst) if dst.exists() else ""
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dst)
            ensure_meta(dst)
            ref = "assets_destruction/destroy/" + fn
            b["states"][direction][st] = ref
            files_by_path[ref] = {"path": ref, "bytes": dst.stat().st_size, "sha256": sha(dst), "group": "destroy"}
            log_rows.append({"req_id": req, "sprite": sprite, "state": state, "rid": rid, "dir": direction, "target_state": st,
                             "target_file": str(dst.relative_to(ROOT)).replace(os.sep, "/"),
                             "old_sha256": old_sha, "new_sha256": sha(dst)})
        mp_rows.append({
            "req_id": req, "original_file": "_r1213/ext_day10/" + rel,
            "new_file": ";".join(f"Assets/StreamingAssets/Day10R7/Art01/assets_destruction/destroy/d10_destroy_{rid}_{st}_{direction}_000.png" for st in target_states),
            "reference_location": "Assets/Resources/Day10R7/art01_manifest.json#buildings." + rid + ".states." + direction,
            "sha256": m["output_sha256"], "rid": rid, "dir": direction, "states": ";".join(target_states),
            "runtime_resolve_expected": ";".join(f"assets_destruction/destroy/d10_destroy_{rid}_{st}_{direction}_000.png" for st in target_states),
            "integration_status": "installed_vector",
            "runtime_resolve_result": "pending_unity_runtime",
        })

    manifest["files"] = sorted(files_by_path.values(), key=lambda x: x["path"])
    state_images = 0
    for b in manifest["buildings"].values():
        for d, sd in (b.get("states") or {}).items():
            for k, v in sd.items():
                if isinstance(v, str):
                    state_images += 1
    cnt = manifest.setdefault("counts", {})
    cnt["files"] = len(manifest["files"])
    cnt["bytes"] = sum(r["bytes"] for r in manifest["files"])
    cnt["stateImages"] = state_images
    gaps = manifest.setdefault("gaps", [])
    if not any(g.get("item") == "r1213_static_integrated" for g in gaps):
        gaps.append({"type": "art_rework_resolved", "item": "r1213_static_integrated",
                     "note": "R12.1.3 integrated 23 static rework inputs (20 damage shared damaged/critical + 3 ruin shared ruin/ruin_smolder) per mapping.csv after independent audit 23/23 pass."})
    MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")

    # ---- R73 overlays + houses.json merge
    backup("Assets/StreamingAssets/Day10R7/R73/houses.json")
    ext_r73 = json.loads((EXT / "R73/houses.json").read_text(encoding="utf-8-sig"))
    cur_r73 = json.loads(R73_JSON.read_text(encoding="utf-8-sig"))
    houses = cur_r73.setdefault("houses", {})
    for idx, key in R73_KEYS.items():
        src_dir = EXT / "R73" / "houses" / f"{idx:02d}"
        dst_dir = R73_PNG / f"{idx:02d}"
        dst_dir.mkdir(parents=True, exist_ok=True)
        for st in STATES6:
            src = src_dir / (st + ".png")
            if not src.exists():
                raise SystemExit("missing R73 overlay " + str(src))
            dst = dst_dir / (st + ".png")
            backup(str(dst.relative_to(ROOT)))
            shutil.copy2(src, dst)
            ensure_meta(dst)
        if key not in ext_r73["houses"]:
            raise SystemExit("missing ext R73 key " + key)
        houses[key] = ext_r73["houses"][key]
    cur_r73["houses"] = dict(sorted(houses.items(), key=lambda kv: int(kv[1].get("idx", 999))))
    R73_JSON.write_text(json.dumps(cur_r73, ensure_ascii=False, indent=2), encoding="utf-8")

    # ---- warp04 world masks + socket fix (confirmed roof coords; proposed threshold matches courtyard gate)
    backup("Assets/Resources/Day10R7/art01_world_manifest.json")
    world = json.loads(WORLD_MAN.read_text(encoding="utf-8-sig"))
    opt_dir = EXT / "Optional/base_r53_warp04"
    for st in ("warn", "open", "empty"):
        fn = f"d10_house_base_r53_warp04_{st}_SE_000.png"
        src = opt_dir / fn
        dst = WORLD_PNG / fn
        if not src.exists() or not dst.exists():
            raise SystemExit("missing warp04 mask " + fn)
        backup(str(dst.relative_to(ROOT)))
        shutil.copy2(src, dst)
        ensure_meta(dst)
    proposed = json.loads((opt_dir / "sockets_SE.proposed.json").read_text(encoding="utf-8-sig"))
    old_sock = world["houses"]["base_r53_warp04"]["sockets"]["SE"]
    world["houses"]["base_r53_warp04"]["sockets"]["SE"] = proposed
    WORLD_MAN.write_text(json.dumps(world, ensure_ascii=False, indent=2), encoding="utf-8")

    # mapping CSV
    cols = list(mp_rows[0].keys())
    with open(OUT / "R1213_day10_asset_mapping.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=cols); w.writeheader(); w.writerows(mp_rows)
    with open(OUT / "R1213_day10_install_log.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(log_rows[0].keys())); w.writeheader(); w.writerows(log_rows)
    info = {
        "static_inputs": len(mapping), "static_target_files": len(log_rows),
        "r73_keys_installed": sorted(R73_KEYS.keys()), "r73_total_keys": len(cur_r73["houses"]),
        "warp04_old_socket": old_sock, "warp04_new_socket": proposed,
        "manifest_files": cnt["files"], "state_images": cnt["stateImages"],
    }
    (OUT / "R1213_day10_install_summary.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps(info, ensure_ascii=False))


if __name__ == "__main__":
    main()
