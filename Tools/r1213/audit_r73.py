# -*- coding: utf-8 -*-
"""Independent R73 6-state/door audit for the 8 reworked houses (installed vs backup)."""
import csv
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
R73_DIR = ROOT / "Assets/StreamingAssets/Day10R7/R73"
BACK_DIR = ROOT / "_r1213/backup_day10_r1213/Assets/StreamingAssets/Day10R7/R73"
WORLD = ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json"
ART = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house"
OUT = ROOT / "_r1213/audit/r73"
STATES = ["warn", "hit1", "leak1", "hit2", "leak2", "open"]
KEYS = ["base_r53_warp04", "base_ta_resident_03", "base_ta_resident_04", "r59_white_stone_cottage",
        "base_r54_green_house", "r59_flower_vine_cabin", "r59_color_terrace", "base_ta_resident_02"]


def load_json(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


def alpha_mask(im):
    a = np.array(im.convert("RGBA"))
    return a, a[:, :, 3] >= 128


def components(mask):
    n, lab, stats, cent = cv2.connectedComponentsWithStats(mask.astype(np.uint8), 8)
    out = []
    for i in range(1, n):
        x, y, w, h, area = stats[i]
        if area < 20:
            continue
        out.append({"x0": int(x), "y0": int(y), "x1": int(x + w), "y1": int(y + h), "area": int(area),
                    "cx": float(cent[i][0]), "cy": float(cent[i][1])})
    out.sort(key=lambda c: c["cx"])
    return out


def overlay_canvas(states, idx, state, root_dir):
    rx, ry, rw, rh = [int(round(float(v))) for v in states[state]]
    p = root_dir / "houses" / f"{idx:02d}" / f"{state}.png"
    if not p.exists():
        return None, None, None
    im = Image.open(p).convert("RGBA")
    a = np.array(im)
    al = a[:, :, 3] >= 128
    canvas = np.zeros((1200, 1200), dtype=bool)
    x0, y0 = max(0, rx), max(0, ry)
    x1, y1 = min(1200, rx + al.shape[1]), min(1200, ry + al.shape[0])
    if x1 > x0 and y1 > y0:
        canvas[y0:y1, x0:x1] = al[y0 - ry:y1 - ry, x0 - rx:x1 - rx]
    return im, canvas, (rx, ry, rw, rh)


def measure_key(key, h, world_sockets, root_dir, art_open):
    idx = int(h["idx"])
    aa, aa_mask = art_open
    comps = components(aa_mask)
    doors = h.get("doors") or []
    door_rows = []
    total_cov = {}
    for st in STATES:
        im, canvas, rect = overlay_canvas(h["states"], idx, st, root_dir)
        if im is None:
            door_rows.append({"state": st, "missing": True})
            continue
        dims_ok = im.size == (int(round(float(h["states"][st][2]))), int(round(float(h["states"][st][3]))))
        cov_all = float((aa_mask & canvas).sum()) / max(1, int(aa_mask.sum()))
        total_cov[st] = {"dims_ok": dims_ok, "coverage_of_art01_open": round(cov_all, 4),
                         "alpha_px": int((np.array(im)[:, :, 3] >= 128).sum()), "rect": [int(round(float(v))) for v in h["states"][st]]}
    for di, (dx, dy, dw) in enumerate(doors):
        xc, bottom = dx * 1200.0, (1.0 - dy) * 1200.0
        half = dw * 1200.0 * 0.5
        # choose nearest component by x center and bottom distance, independent of external boxes
        cand = [c for c in comps if abs(c["cx"] - xc) <= max(half * 1.8, 18) and abs(c["y1"] - bottom) <= 30]
        if not cand:
            door_rows.append({"key": key, "idx": idx, "door": di, "x": dx, "y": dy, "w": dw, "matched": False,
                              "coverage_open": 0.0, "total_px": 0})
            continue
        c = min(cand, key=lambda q: abs(q["cx"] - xc) + abs(q["y1"] - bottom) * 0.3)
        comp_mask = np.zeros_like(aa_mask)
        comp_mask[c["y0"]:c["y1"], c["x0"]:c["x1"]] = aa_mask[c["y0"]:c["y1"], c["x0"]:c["x1"]]
        total = int(comp_mask.sum())
        row = {"key": key, "idx": idx, "door": di, "x": dx, "y": dy, "w": dw,
               "box": [c["x0"], c["y0"], c["x1"], c["y1"]], "total_px": total, "matched": True}
        for st in STATES:
            _, canvas, _ = overlay_canvas(h["states"], idx, st, root_dir)
            if canvas is None:
                row["coverage_" + st] = 0.0
                continue
            row["coverage_" + st] = round(float((comp_mask & canvas).sum()) / max(1, total), 4)
        # body containment + world socket sanity
        row["in_body"] = bool(h["body"][0] <= xc <= h["body"][2] and h["body"][1] <= bottom <= h["body"][3])
        row["flow_offset_px"] = round(float(np.hypot(h["flow"][0] - xc, h["flow"][1] - bottom)), 1)
        door_rows.append(row)
    for d, s in world_sockets.items():
        sock = s.get("doors") or []
        flip = d == "SW"
        want = [[round(1.0 - a, 6) if flip else a, b, c] for a, b, c in doors]
        # match canonical order for all doors (tolerant)
        order_ok = len(sock) == len(want) and all(abs(sock[i][0] - want[i][0]) < 1e-4 and abs(sock[i][1] - want[i][1]) < 1e-4 for i in range(len(want)))
        door_rows.append({"key": key, "idx": idx, "world_dir": d, "world_doors": sock, "world_order_ok": order_ok,
                          "world_doors_count": len(sock), "doors_count": len(doors)})
    return comps, total_cov, door_rows


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    inst = load_json(R73_DIR / "houses.json")["houses"]
    old = load_json(BACK_DIR / "houses.json")["houses"]
    world = load_json(WORLD)["houses"]
    rows = []
    key_rows = []
    for key in KEYS:
        h = inst[key]
        idx = int(h["idx"])
        art_p = ART / f"d10_house_{key}_open_SE_000.png"
        art_im = Image.open(art_p).convert("RGBA")
        if art_im.size != (1200, 1200):
            art_im = art_im.resize((1200, 1200), Image.LANCZOS)
        art_open = alpha_mask(art_im)
        comps, covs, drows = measure_key(key, h, world[key]["sockets"], R73_DIR, art_open)
        old_cov = None
        old_open = None
        if key in old:
            oh = old[key]
            _, old_canvas, _ = overlay_canvas(oh["states"], int(oh["idx"]), "open", BACK_DIR)
            if old_canvas is not None:
                old_cov = round(float((art_open[1] & old_canvas).sum()) / max(1, int(art_open[1].sum())), 4)
            op = BACK_DIR / "houses" / f"{int(oh['idx']):02d}" / "open.png"
            if op.exists():
                old_open = Image.open(op).convert("RGBA")
        new_open = Image.open(R73_DIR / "houses" / f"{idx:02d}" / "open.png").convert("RGBA")
        key_rows.append({"key": key, "idx": idx, "doors": len(h.get("doors") or []), "components": len(comps),
                         "states": covs, "old_open_coverage": old_cov,
                         "new_open_coverage": covs.get("open", {}).get("coverage_of_art01_open"),
                         "normal_sprite": art_p.name})
        for r in drows:
            rows.append(r)
        # evidence sheet: 6 states + art01 open + door boxes
        tiles = []
        for st in STATES:
            im = Image.open(R73_DIR / "houses" / f"{idx:02d}" / f"{st}.png").convert("RGBA")
            bg = Image.new("RGBA", (1200, 1200), (30, 32, 42, 255))
            bg.alpha_composite(im, (int(round(float(h["states"][st][0]))), int(round(float(h["states"][st][1])))))
            tiles.append((st, bg.convert("RGB")))
        bg = Image.new("RGBA", (1200, 1200), (30, 32, 42, 255))
        ao = Image.new("RGBA", (1200, 1200), (0, 0, 0, 0))
        ao.paste(art_im, (0, 0))
        bg.alpha_composite(ao)
        tiles.append(("art01_open_mask", bg.convert("RGB")))
        bg2 = Image.new("RGBA", (1200, 1200), (30, 32, 42, 255))
        bg2.alpha_composite(Image.open(R73_DIR / "houses" / f"{idx:02d}" / "open.png").convert("RGBA"), (int(round(float(h["states"]["open"][0]))), int(round(float(h["states"]["open"][1])))))
        dr = ImageDraw.Draw(bg2)
        for r in drows:
            if r.get("matched"):
                dr.rectangle(r["box"], outline=(255, 60, 60, 255), width=4)
        tiles.append(("open+door_boxes", bg2.convert("RGB")))
        tw, th, cols = 360, 360, 4
        sheet = Image.new("RGB", (tw * cols, th * 2), (18, 18, 22))
        d = ImageDraw.Draw(sheet)
        for i, (label, im) in enumerate(tiles):
            x, y = (i % cols) * tw, (i // cols) * th
            sheet.paste(im.resize((tw, th), Image.LANCZOS), (x, y))
            d.rectangle([x + 2, y + 2, x + 180, y + 20], fill=(0, 0, 0))
            d.text((x + 6, y + 5), label, fill=(255, 255, 255))
        sheet.save(OUT / f"{idx:02d}_{key}_sheet.jpg", quality=90)
        if old_open is not None:
            comp = Image.new("RGB", (tw * 2, th), (18, 18, 22))
            for j, im in enumerate([old_open, new_open]):
                c = Image.new("RGBA", (1200, 1200), (30, 32, 42, 255))
                c.alpha_composite(im, (int(round(float(h["states"]["open"][0]))), int(round(float(h["states"]["open"][1])))))
                comp.paste(c.convert("RGB").resize((tw, th), Image.LANCZOS), (j * tw, 0))
            comp.save(OUT / f"{idx:02d}_{key}_old_vs_new_open.jpg", quality=90)
        print(key, "doors", len(h.get("doors") or []), "comps", len(comps), "old", old_cov, "new", covs.get("open"))
    with open(OUT / "R1213_r73_door_audit.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=sorted({k for r in rows for k in r.keys()}, key=str))
        w.writeheader()
        for r in rows:
            out = {}
            for k, v in r.items():
                out[k] = json.dumps(v, ensure_ascii=False) if isinstance(v, (list, dict)) else v
            w.writerow(out)
    rec = {"schema": "r1213-r73-audit-1", "keys": key_rows, "door_rows": rows,
           "old_source": str(BACK_DIR.relative_to(ROOT)).replace("\\", "/")}
    (OUT / "R1213_r73_audit.json").write_text(json.dumps(rec, ensure_ascii=False, indent=2), encoding="utf-8")
    ok = True
    for kr in key_rows:
        for d in [r for r in rows if r.get("key") == kr["key"] and "door" in r]:
            if not d.get("matched") or d.get("coverage_open", 0) < 0.95 or not d.get("in_body", False):
                ok = False
                print("FAIL_DOOR", kr["key"], d)
        for wd in [r for r in rows if r.get("key") == kr["key"] and "world_dir" in r]:
            if not wd.get("world_order_ok") or wd["world_doors_count"] != wd["doors_count"]:
                ok = False
                print("FAIL_SOCKET", kr["key"], wd)
        if kr["components"] < kr["doors"]:
            ok = False
            print("FAIL_COMP", kr["key"])
    print("R73_AUDIT_OK" if ok else "R73_AUDIT_FAIL")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
