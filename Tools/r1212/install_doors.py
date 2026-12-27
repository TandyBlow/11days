# -*- coding: utf-8 -*-
"""Install Doors.zip masks into Art01 world house overlays and update world/R73 door sockets."""
import csv, hashlib, json, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out"
BACKUP = OUT / "backup_before_install"
MASK_DIR = ROOT / "_r1212_work/inputs/extracted/Doors/masks"
WORLD_PNG = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house"
WORLD_MAN = ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json"
R73 = ROOT / "Assets/StreamingAssets/Day10R7/R73/houses.json"
COMPS = json.load(open(ROOT / "_r1212_work/doors_components.json", encoding="utf-8"))


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def backup(rel):
    src = ROOT / rel
    if src.exists():
        dst = BACKUP / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        if not dst.exists():
            shutil.copy2(src, dst)


def main():
    rows = list(csv.DictReader(open(ROOT / "_r1212_work/inputs/extracted/Doors/masks.csv", encoding="utf-8-sig")))
    backup("Assets/Resources/Day10R7/art01_world_manifest.json")
    backup("Assets/StreamingAssets/Day10R7/R73/houses.json")
    world = json.load(open(WORLD_MAN, encoding="utf-8"))
    log = []
    for r in rows:
        key, side = r["overlay_key"], r["side"]
        for state in ("warn", "open", "empty"):
            fn = f"d10_house_{key}_{state}_{side}_000.png"
            src = MASK_DIR / fn
            dst = WORLD_PNG / fn
            assert src.exists(), src
            assert dst.exists(), dst
            backup(str(dst.relative_to(ROOT)))
            old = sha(dst)
            shutil.copy2(src, dst)
            log.append({"key": key, "side": side, "state": state, "input": str(src.relative_to(ROOT)),
                        "target": str(dst.relative_to(ROOT)), "old_sha256": old, "new_sha256": sha(dst)})
        # world sockets: actual image-space coordinates per side
        comps = sorted(COMPS[key][side], key=lambda c: c["cx"])
        doors = [[round(c["cx"], 6), round(c["yb"], 6), round(c["w"] / 1200.0, 6)] for c in comps]
        socks = world["houses"][key].setdefault("sockets", {})
        socks[side] = {"door": [doors[0][0], doors[0][1]], "doorW": doors[0][2], "doors": doors}

    # R73 canonical SE door data (R73 overlays mirror SW from canonical SE)
    r73 = json.load(open(R73, encoding="utf-8"))
    r73_log = []
    for key in ("base_r54_green_house", "base_ta_resident_02", "r59_color_terrace", "r59_flower_vine_cabin", "r59_white_stone_cottage"):
        if key not in r73["houses"]:
            continue
        comps = sorted(COMPS[key]["SE"], key=lambda c: c["cx"])
        doors = [[round(c["cx"], 6), round(c["yb"], 6), round(c["w"] / 1200.0, 6)] for c in comps]
        h = r73["houses"][key]
        old = {"door": h.get("door"), "doorW": h.get("doorW"), "doors": h.get("doors"), "flow": h.get("flow")}
        h["door"] = [doors[0][0], doors[0][1]]
        h["doorW"] = doors[0][2]
        h["doors"] = doors
        h["flow"] = [round(doors[0][0] * 1200.0, 3), round((1.0 - doors[0][1]) * 1200.0, 3)]
        r73_log.append({"key": key, "idx": h.get("idx"), "old": json.dumps(old, ensure_ascii=False),
                        "new_door": json.dumps(h["door"]), "new_doors": json.dumps(h["doors"]),
                        "new_flow": json.dumps(h["flow"]), "flowScale": h.get("flowScale")})

    json.dump(world, open(WORLD_MAN, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    json.dump(r73, open(R73, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    with open(OUT / "R1212_door_install.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(log[0].keys())); w.writeheader(); w.writerows(log)
    with open(OUT / "R1212_r73_door_updates.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(r73_log[0].keys())); w.writeheader(); w.writerows(r73_log)
    comp_rows = []
    for key, sides in COMPS.items():
        for side, cs in sides.items():
            for i, c in enumerate(sorted(cs, key=lambda c: c["cx"])):
                comp_rows.append({"key": key, "side": side, "door_index": i, "cx": round(c["cx"], 6), "yb": round(c["yb"], 6),
                                  "width": round(c["w"] / 1200.0, 6), "px_x": c["x"], "px_y": c["y"], "px_w": c["w"], "px_h": c["h"], "area": c["area"]})
    with open(OUT / "R1212_doors_components.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(comp_rows[0].keys())); w.writeheader(); w.writerows(comp_rows)
    print("world masks", len(log), "r73 keys updated", len(r73_log))


if __name__ == "__main__":
    main()
