# -*- coding: utf-8 -*-
"""Audit inserted door masks, world manifest and R73 door/overlay alignment."""
import csv, hashlib, json, math
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out"
MASK_DIR = ROOT / "_r1212_work/inputs/extracted/Doors/masks"
WORLD_PNG = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house"
WORLD_MAN = ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json"
R73_DIR = ROOT / "Assets/StreamingAssets/Day10R7/R73"
R73_JSON = R73_DIR / "houses.json"
COMPS = json.load(open(ROOT / "_r1212_work/doors_components.json", encoding="utf-8"))

NORMAL = {
    "base_r54_green_house": ("Assets/Resources/R54/Sprites/r54_green_house_6x6.png", None),
    "base_ta_resident_02": ("Assets/Art/TownArt/Sprite_Resident_02_01.png", None),
    "base_ta_resident_03": ("Assets/Art/TownArt/Sprite_Resident_03_01.png", None),
    "base_ta_resident_04": ("Assets/Art/TownArt/Sprite_Resident_04_01.png", None),
    "r59_color_terrace": ("Assets/Resources/R59/Sprites/r59_color_terrace_o{}.png", 0),
    "r59_flower_vine_cabin": ("Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o{}.png", 0),
    "r59_white_stone_cottage": ("Assets/Resources/R59/Sprites/r59_white_stone_cottage_o{}.png", 0),
}


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def load(p):
    im = cv2.imread(str(p), cv2.IMREAD_UNCHANGED)
    if im is None:
        return None
    if im.shape[2] == 4:
        return cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA)
    return cv2.cvtColor(im, cv2.COLOR_BGR2RGBA)


def bbox(m):
    ys, xs = np.where(m)
    if len(xs) == 0:
        return None, 0
    return [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())], int(len(xs))


def iou(a, b):
    inter = np.logical_and(a, b).sum()
    uni = np.logical_or(a, b).sum()
    return float(inter) / float(uni) if uni else 0.0


def normal_art(key, side):
    spec = NORMAL.get(key)
    if not spec:
        return None
    tmpl, o = spec
    if o is None:
        p = ROOT / tmpl
    else:
        p = ROOT / tmpl.format(1 if side == "SW" else 0)
    return p if p.exists() else None


def main():
    rows = list(csv.DictReader(open(ROOT / "_r1212_work/inputs/extracted/Doors/masks.csv", encoding="utf-8-sig")))
    world = json.load(open(WORLD_MAN, encoding="utf-8"))
    door_rows = []
    for r in rows:
        key, side = r["overlay_key"], r["side"]
        na = normal_art(key, side)
        nimg = load(na) if na else None
        nmask = nimg[:, :, 3] >= 64 if nimg is not None else None
        for state in ("warn", "open", "empty"):
            fn = f"d10_house_{key}_{state}_{side}_000.png"
            src = MASK_DIR / fn
            dst = WORLD_PNG / fn
            im = load(dst)
            m = im[:, :, 3] >= 64
            bb, area = bbox(m)
            solid = im[:, :, 3] >= 200
            mean_rgb = [round(float(im[:, :, c][solid].mean()), 1) if solid.any() else "" for c in range(3)]
            comps = sorted(COMPS[key][side], key=lambda c: c["cx"])
            inside = float((m & nmask).sum()) / max(1, area) if nmask is not None else None
            sock = world["houses"][key]["sockets"][side]
            door_rows.append({
                "key": key, "side": side, "state": state, "file": fn, "size": f"{im.shape[1]}x{im.shape[0]}",
                "alpha_max": int(im[:, :, 3].max()), "alpha_area_ge64": area, "bbox": ",".join(map(str, bb)) if bb else "",
                "margin": min(bb[0], bb[1], 1199 - bb[2], 1199 - bb[3]) if bb else "", "mean_rgb_ge200": "/".join(map(str, mean_rgb)),
                "mask_color": {"warn": "red(178,35,37)", "open": "dark(24,15,26)", "empty": "gray(41,36,56)"}[state],
                "components": len(comps), "masks_csv_doors": r["doors"],
                "normal_art": str(na.relative_to(ROOT)).replace("\\", "/") if na else "",
                "alpha_inside_normal_pct": round(inside * 100, 2) if inside is not None else "",
                "input_sha_match": int(sha(src) == sha(dst)), "world_sha256": sha(dst),
                "manifest_doors": len(sock.get("doors", [])), "manifest_primary": ",".join(map(str, sock.get("door", []))),
            })

    # R73 audit
    r73 = json.load(open(R73_JSON, encoding="utf-8"))
    hrows = []
    for key, h in r73["houses"].items():
        idx = h.get("idx", 0)
        states = h.get("states", {})
        missing = [s for s in states if not (R73_DIR / "houses" / f"{idx:02d}" / (s + ".png")).exists()]
        door = h.get("door", [0, 0])
        na = normal_art(key, "SE")
        nimg = load(na) if na else None
        nmask = nimg[:, :, 3] >= 64 if nimg is not None else None
        dx = int(round(door[0] * 1199)); dy = int(round((1.0 - door[1]) * 1199))
        inside = bool(nmask[dy, dx]) if nmask is not None and 0 <= dx < nmask.shape[1] and 0 <= dy < nmask.shape[0] else None
        open_iou = ""
        open_overlap = ""
        if key in COMPS and "SE" in COMPS[key] and nimg is not None:
            op_path = R73_DIR / "houses" / f"{idx:02d}" / "open.png"
            if op_path.exists():
                oim = load(op_path)
                r = h["states"].get("open", [0, 0, 0, 0])
                # align R73 open diff sprite into 1200 canvas rect and compare to door mask open component region
                oa = np.zeros((1200, 1200), np.uint8)
                x, y, w, hh = [int(round(float(v))) for v in r]
                oh, ow = oim.shape[:2]
                x0, y0 = max(0, x), max(0, y)
                x1, y1 = min(1200, x + ow), min(1200, y + oh)
                if x1 > x0 and y1 > y0:
                    oa[y0:y1, x0:x1] = (oim[y0 - y:y1 - y, x0 - x:x1 - x, 3] >= 64).astype(np.uint8) * 255
                mask_open = load(MASK_DIR / f"d10_house_{key}_open_SE_000.png")
                mm = mask_open[:, :, 3] >= 64
                open_overlap = round(float((oa.astype(bool) & mm).sum()) / max(1, int(mm.sum())) * 100, 2)
                open_iou = round(iou(oa.astype(bool), mm), 4)
        door_matches_mask = ""
        if key in COMPS and "SE" in COMPS[key]:
            mc = sorted(COMPS[key]["SE"], key=lambda c: c["cx"])[0]
            door_matches_mask = int(abs(door[0] - mc["cx"]) < 1e-4 and abs(door[1] - mc["yb"]) < 1e-4)
        hrows.append({
            "key": key, "idx": idx, "door_x": door[0], "door_y": door[1], "doorW": h.get("doorW"),
            "doors_count": len(h.get("doors", [])), "flow": ",".join(map(str, h.get("flow", []))),
            "flowScale": h.get("flowScale"), "state_count": len(states), "missing_state_files": ";".join(missing),
            "normal_art": str(na.relative_to(ROOT)).replace("\\", "/") if na else "",
            "door_point_inside_normal_alpha": "" if inside is None else int(inside),
            "r73_open_vs_door_open_mask_iou": open_iou, "r73_open_covers_door_mask_pct": open_overlap,
            "door_matches_doors_se_mask": door_matches_mask,
        })

    # required residence keys from catalog/inventory world keys + R73 gaps
    world_keys = set(world["houses"].keys())
    r73_keys = set(r73["houses"].keys())
    rework = []
    for key in sorted(world_keys - r73_keys):
        rework.append({"key": key, "r73_idx": "", "issue": "missing_r73_key", "detail": "no R73 overlays; falls back to R72 layer",
                       "action": "new hand-painted R73 state overlays needed"})
    for hr in hrows:
        issues = []
        if hr["missing_state_files"]: issues.append("missing_state_files")
        if hr["door_point_inside_normal_alpha"] == 0: issues.append("door_point_outside_normal_alpha")
        if hr["r73_open_covers_door_mask_pct"] != "" and float(hr["r73_open_covers_door_mask_pct"]) < 50:
            issues.append("open_overlay_misaligned_vs_new_door_mask")
        if issues:
            rework.append({"key": hr["key"], "r73_idx": hr["idx"], "issue": ";".join(issues),
                           "detail": f"door_inside={hr['door_point_inside_normal_alpha']} open_cover={hr['r73_open_covers_door_mask_pct']}",
                           "action": "redraw R73 state overlays to current normal art / real door coords"})
    for fn, data in (("R1212_door_mask_audit.csv", door_rows), ("R1212_r73_audit.csv", hrows), ("R1212_r73_rework.csv", rework)):
        if not data:
            data = [{"key": "", "issue": "none"}]
        with open(OUT / fn, "w", newline="", encoding="utf-8-sig") as f:
            w = csv.DictWriter(f, fieldnames=list(data[0].keys())); w.writeheader(); w.writerows(data)
    print("door rows", len(door_rows), "r73 rows", len(hrows), "r73 rework", len(rework))
    for hr in hrows:
        print(hr["key"], "idx", hr["idx"], "door_in", hr["door_point_inside_normal_alpha"], "open_cover", hr["r73_open_covers_door_mask_pct"], "iou", hr["r73_open_vs_door_open_mask_iou"], "mask_match", hr["door_matches_doors_se_mask"])
    print("rework keys", [r["key"] for r in rework])


if __name__ == "__main__":
    main()
