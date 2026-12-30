# -*- coding: utf-8 -*-
"""R12.3.5 cafe v2 construction frames: verify pack, measure, install, regress 34 other groups."""
import argparse
import csv
import hashlib
import io
import json
import os
import shutil
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CFG = os.path.join(ROOT, "Assets", "Resources", "R123", "construction_config.json")
INSTALL_DIR = os.path.join(ROOT, "Assets", "Resources", "R123", "Construction", "cafe")
COMPLETED = {
    "o0": os.path.join(ROOT, "Assets", "Resources", "R56", "Sprites", "r56_cafe_v2_o0.png"),
    "o1": os.path.join(ROOT, "Assets", "Resources", "R56", "Sprites", "r56_cafe_v2_o1.png"),
}
PRESERVE = [
    "Assets/Resources/R56/Sprites/r56_cafe_v2_o0.png",
    "Assets/Resources/R56/Sprites/r56_cafe_v2_o1.png",
    "Assets/Resources/R56/Prefabs/r56_cafe.prefab",
    "Assets/Resources/R56/Buildings/r56_cafe.asset",
    "Assets/Data/EconomyR3/cafe.asset",
    "Assets/Resources/EconomyR3/r2_rec_config.json",
]


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def verify_pack(pack_dir):
    sums = os.path.join(pack_dir, "SHA256SUMS.txt")
    checked = []
    bad = []
    for line in open(sums, encoding="utf-8"):
        line = line.strip()
        if not line:
            continue
        h, rel = line.split(None, 1)
        rel = rel.strip()
        if rel.startswith("./"):
            rel = rel[2:]
        p = os.path.join(pack_dir, rel)
        ok = os.path.exists(p) and sha256(p) == h
        checked.append({"file": rel, "sha256_expected": h, "ok": ok})
        if not ok:
            bad.append(rel)
    sources_ok = []
    with open(os.path.join(pack_dir, "sources.csv"), encoding="utf-8") as f:
        for row in csv.DictReader(f):
            key = row["resource"]
            orient = key[-2:]
            project_png = COMPLETED[orient]
            actual = sha256(project_png)
            ref_sha = sha256(os.path.join(pack_dir, key, "04_reference.png"))
            ok = actual == row["sha256"] == ref_sha
            sources_ok.append({"resource": key, "project": project_png, "project_sha256": actual,
                               "sources_sha256": row["sha256"], "pack_ref_sha256": ref_sha,
                               "match": ok})
            if not ok:
                bad.append(key)
    return {"manifest_files": checked, "sources": sources_ok, "bad": bad, "ok": len(bad) == 0}


def read_anchors(pack_dir):
    rows = {}
    with open(os.path.join(pack_dir, "anchors.csv"), encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            rows[r["path"]] = r
    return rows


def measure_image(path, anchor_x, anchor_y, scale):
    im = Image.open(path).convert("RGBA")
    W, H = im.size
    al = im.getchannel("A").load()
    xmin = [W] * H
    xmax = [-1] * H
    cnt = [0] * H
    minx, miny, maxx, maxy = W, H, -1, -1
    for y in range(H):
        mn, mx, c = W, -1, 0
        for x in range(W):
            if al[x, y] >= 128:
                c += 1
                if x < mn:
                    mn = x
                if x > mx:
                    mx = x
        if c:
            xmin[y], xmax[y], cnt[y] = mn, mx, c
            if mn < minx: minx = mn
            if mx > maxx: maxx = mx
            if y < miny: miny = y
            if y > maxy: maxy = y
    y0 = int(round(H * 905 / 1200.0))
    band = [y for y in range(y0, H) if cnt[y] > 0]
    base_left = min(xmin[y] for y in band)
    base_right = max(xmax[y] for y in band)
    base_width = base_right - base_left + 1
    fxs = [x for x in range(W) if al[x, maxy] >= 128]
    front_x = sum(fxs) / float(len(fxs))
    front_y = maxy
    txs = [x for x in range(W) if al[x, miny] >= 128]
    ridge_x = sum(txs) / float(len(txs))
    ridge_y = miny
    # wall foot: first row from top whose width reaches the base width
    wall_y = None
    for y in range(miny, maxy + 1):
        if cnt[y] > 0 and (xmax[y] - xmin[y] + 1) >= base_width - 2:
            wall_y = y
            break
    # widest row (awning) and its y
    widest_y = max((y for y in range(H) if cnt[y] > 0), key=lambda y: xmax[y] - xmin[y] + 1)
    widest = xmax[widest_y] - xmin[widest_y] + 1
    ax_px = anchor_x * W
    ay_px = (1.0 - anchor_y) * H
    return {
        "width": W, "height": H, "scale": scale, "anchor_x": anchor_x, "anchor_y": anchor_y,
        "bbox": [minx, miny, maxx, maxy],
        "visible_width_px": maxx - minx + 1, "visible_height_px": maxy - miny + 1,
        "base_left_px": base_left, "base_right_px": base_right, "base_width_px": base_width,
        "front_x_px": round(front_x, 2), "front_y_px": front_y,
        "ridge_x_px": round(ridge_x, 2), "ridge_y_px": ridge_y,
        "wall_foot_y_px": wall_y if wall_y is not None else "",
        "widest_row_y_px": widest_y, "widest_width_px": widest,
        # engine-space: pixels * scale; offsets relative to anchor point, y positive upward
        "engine_visible_width": round((maxx - minx + 1) * scale, 2),
        "engine_visible_height": round((maxy - miny + 1) * scale, 2),
        "engine_base_width": round(base_width * scale, 2),
        "engine_base_left_rel": round((base_left - ax_px) * scale, 2),
        "engine_base_right_rel": round((base_right - ax_px) * scale, 2),
        "engine_front_x_rel": round((front_x - ax_px) * scale, 2),
        "engine_front_y_rel": round((ay_px - front_y) * scale, 2),
        "engine_anchor_y_gap_px": round((ay_px - front_y) * scale, 2),
        "engine_ridge_x_rel": round((ridge_x - ax_px) * scale, 2),
        "engine_ridge_y_rel": round((ay_px - ridge_y) * scale, 2),
        "engine_wall_foot_y_rel": round((ay_px - wall_y) * scale, 2) if wall_y is not None else "",
        "engine_widest_width": round(widest * scale, 2),
        "engine_widest_y_rel": round((ay_px - widest_y) * scale, 2),
        "awning_overhang_per_side_px": round((maxx - minx + 1 - base_width) * scale * 0.5, 2),
    }


def build_config_entries(pack_dir, anchors):
    out = {}
    for orient in ("o0", "o1"):
        ref_key = "r56_cafe_v2_%s/04_reference.png" % orient
        ref_row = anchors[ref_key]
        ref_base = int(ref_row["base_width"])
        sprites = []
        for st in ("01", "02", "03"):
            row = anchors["r56_cafe_v2_%s/%s.png" % (orient, st)]
            base = int(row["base_width"])
            scale = round(ref_base / float(base), 4) if base > 0 else 1.0
            sprites.append({
                "sprite": "R123/Construction/cafe/v2_%s/%s" % (orient, st),
                "anchor": [round(float(row["pivot_x"]), 5), round(float(row["pivot_y"]), 5)],
                "scale": scale,
                "width": int(row["width"]), "height": int(row["height"]),
                "base_width": base,
                "front": [int(row["front_x"]), int(row["front_y"])],
            })
        out["v2_" + orient] = {"stages": 3, "sprites": sprites, "ref_base_width": ref_base}
    return out


def make_sheet(old_dir, pack_dir, out_path, measurements, anchors_by_key, new_entries):
    font = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 20)
    small = ImageFont.truetype(r"C:\Windows\Fonts\arial.ttf", 14)
    cell_w, cell_h = 720, 640
    disp = 0.62
    cols = ["01", "02", "03", "04_reference"]
    rows = [("old", "旧 512 参数"), ("new", "新 1200 参数")]
    header = 70
    sheet = Image.new("RGB", (cell_w * 4, cell_h * 2 + header), (246, 244, 238))
    dr = ImageDraw.Draw(sheet)
    for oi, orient in enumerate(("o0", "o1")):
        pass
    # one sheet per orientation is clearer; this function builds a single orientation
    orient = out_path.split("_")[-1].replace(".png", "")
    for ci, st in enumerate(cols):
        x0 = ci * cell_w
        dr.text((x0 + 12, 8), "%s %s" % (orient, "完成图" if st == "04_reference" else "阶段 " + st), fill=(30, 30, 30), font=font)
        for ri, (cohort, label) in enumerate(rows):
            y0 = header + ri * cell_h
            dr.rectangle([x0 + 2, y0 + 2, x0 + cell_w - 3, y0 + cell_h - 3], outline=(210, 204, 190))
            dr.text((x0 + 10, y0 + 6), label, fill=(70, 70, 70), font=small)
            if cohort == "old" and st == "04_reference":
                continue
            if cohort == "old":
                p = os.path.join(old_dir, "v2_%s" % orient, st + ".png")
                m = measurements[(orient, "old", st)]
            else:
                p = os.path.join(pack_dir, "r56_cafe_v2_%s" % orient, st + ".png")
                m = measurements[(orient, "new", st)]
            im = Image.open(p).convert("RGBA")
            sc = m["scale"] * disp
            nw, nh = max(1, int(round(im.width * sc))), max(1, int(round(im.height * sc)))
            im2 = im.resize((nw, nh), Image.LANCZOS)
            # map front corner pixel to fixed target in cell
            fx = m["front_x_px"] * sc
            fy = m["front_y_px"] * sc
            tx, ty = x0 + cell_w * 0.5, y0 + cell_h - 70
            sheet.paste(im2, (int(round(tx - fx)), int(round(ty - fy))), im2)
            ax = tx - m["front_x_px"] * sc
            ay = ty - m["front_y_px"] * sc
            # guides: visible bbox, base band, front corner, ridge, wall foot
            bx0 = ax + m["bbox"][0] * sc
            bx1 = ax + m["bbox"][2] * sc
            by0 = ay + m["bbox"][1] * sc
            by1 = ay + m["bbox"][3] * sc
            dr.rectangle([bx0, by0, bx1, by1], outline=(40, 120, 200))
            bl = ax + m["base_left_px"] * sc
            br = ax + m["base_right_px"] * sc
            dr.line([bl, ty, br, ty], fill=(200, 40, 40), width=2)
            dr.line([ax + m["base_left_px"] * sc, by1, ax + m["base_left_px"] * sc, by1 + 10], fill=(200, 40, 40))
            dr.line([ax + m["base_right_px"] * sc, by1, ax + m["base_right_px"] * sc, by1 + 10], fill=(200, 40, 40))
            if m["wall_foot_y_px"] != "":
                wy = ay + m["wall_foot_y_px"] * sc
                dr.line([x0 + 10, wy, x0 + cell_w - 10, wy], fill=(30, 160, 80), width=1)
            ry = ay + m["ridge_y_px"] * sc
            dr.line([x0 + 10, ry, x0 + cell_w - 10, ry], fill=(140, 70, 180), width=1)
            dr.ellipse([tx - 4, ty - 4, tx + 4, ty + 4], fill=(255, 140, 0))
            dr.text((x0 + 10, y0 + 28),
                    "vis %.0f body %.0f awning %.1f/侧  front %.1f,%.1f" % (
                        m["engine_visible_width"], m["engine_base_width"],
                        m["awning_overhang_per_side_px"], m["engine_front_x_rel"], m["engine_front_y_rel"]),
                    fill=(40, 40, 40), font=small)
    sheet.save(out_path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--pack-dir", default=r"C:\r1235\work\cafev2\CafeV2")
    ap.add_argument("--backup", default=r"C:\r1235\work\cafe_backup")
    ap.add_argument("--out", default=r"C:\r1235\work\cafe_out")
    ap.add_argument("--apply", action="store_true")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    pack = a.pack_dir
    v = verify_pack(pack)
    print("pack verify ok", v["ok"], "manifest", len(v["manifest_files"]), "bad", v["bad"])
    if not v["ok"]:
        raise SystemExit("pack verification failed")
    anchors = read_anchors(pack)
    new_entries = build_config_entries(pack, anchors)
    old_cfg = json.load(open(CFG, encoding="utf-8"))
    if "cafe" not in old_cfg.get("variants", {}):
        raise SystemExit("construction_config has no cafe variants")
    old_entries = {k: json.loads(json.dumps(old_cfg["variants"]["cafe"].get(k))) for k in ("v2_o0", "v2_o1")}
    old_hash = sha256(CFG)
    preserve_before = {p: sha256(os.path.join(ROOT, p)) for p in PRESERVE}

    # backup old sprites + config
    os.makedirs(a.backup, exist_ok=True)
    if not os.path.exists(os.path.join(a.backup, "construction_config.json")):
        shutil.copy2(CFG, os.path.join(a.backup, "construction_config.json"))
    for orient in ("o0", "o1"):
        d = os.path.join(a.backup, "cafe", "v2_%s" % orient)
        os.makedirs(d, exist_ok=True)
        for st in ("01", "02", "03"):
            dst = os.path.join(d, st + ".png")
            src = os.path.join(INSTALL_DIR, "v2_%s" % orient, st + ".png")
            if not os.path.exists(dst):
                shutil.copy2(src, dst)

    # measurements: old config scales vs new pack scales
    measurements = {}
    rows = []
    for orient in ("o0", "o1"):
        for st in ("01", "02", "03"):
            old_e = old_entries["v2_" + orient]["sprites"][int(st) - 1]
            old_path = os.path.join(INSTALL_DIR, "v2_%s" % orient, st + ".png")
            m_old = measure_image(old_path, float(old_e["anchor"][0]), float(old_e["anchor"][1]), float(old_e["scale"]))
            measurements[(orient, "old", st)] = m_old
            new_e = new_entries["v2_" + orient]["sprites"][int(st) - 1]
            new_path = os.path.join(pack, "r56_cafe_v2_%s" % orient, st + ".png")
            m_new = measure_image(new_path, float(new_e["anchor"][0]), float(new_e["anchor"][1]), float(new_e["scale"]))
            measurements[(orient, "new", st)] = m_new
            for coh, m, path in (("old", m_old, old_path), ("new", m_new, new_path)):
                r = {"orientation": orient, "stage": st, "cohort": coh, "file": path,
                     "sha256": sha256(path)}
                r.update(m)
                rows.append(r)
        ref_path = os.path.join(pack, "r56_cafe_v2_%s" % orient, "04_reference.png")
        ref_row = anchors["r56_cafe_v2_%s/04_reference.png" % orient]
        m_ref = measure_image(ref_path, float(ref_row["pivot_x"]), float(ref_row["pivot_y"]), 1.0)
        measurements[(orient, "new", "04_reference")] = m_ref
        r = {"orientation": orient, "stage": "04_reference", "cohort": "completion", "file": ref_path,
             "sha256": sha256(ref_path)}
        r.update(m_ref)
        rows.append(r)
    fields = ["orientation", "stage", "cohort", "file", "sha256", "width", "height", "scale", "anchor_x", "anchor_y",
              "bbox", "visible_width_px", "visible_height_px", "base_left_px", "base_right_px", "base_width_px",
              "front_x_px", "front_y_px", "ridge_x_px", "ridge_y_px", "wall_foot_y_px", "widest_row_y_px", "widest_width_px",
              "engine_visible_width", "engine_visible_height", "engine_base_width", "engine_base_left_rel", "engine_base_right_rel",
              "engine_front_x_rel", "engine_front_y_rel", "engine_anchor_y_gap_px", "engine_ridge_x_rel", "engine_ridge_y_rel",
              "engine_wall_foot_y_rel", "engine_widest_width", "engine_widest_y_rel", "awning_overhang_per_side_px"]
    with io.open(os.path.join(a.out, "cafe_alignment.csv"), "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        for r in rows:
            rr = dict(r)
            rr["bbox"] = "|".join(str(x) for x in rr["bbox"])
            w.writerow(rr)

    # per-orientation deltas
    deltas = []
    for orient in ("o0", "o1"):
        for st in ("01", "02", "03"):
            o = measurements[(orient, "old", st)]
            n = measurements[(orient, "new", st)]
            ref = measurements[(orient, "new", "04_reference")]
            deltas.append({
                "orientation": orient, "stage": st,
                "old_vis_w": o["engine_visible_width"], "new_vis_w": n["engine_visible_width"], "ref_vis_w": ref["engine_visible_width"],
                "old_body_w": o["engine_base_width"], "new_body_w": n["engine_base_width"], "ref_body_w": ref["engine_base_width"],
                "old_height": o["engine_visible_height"], "new_height": n["engine_visible_height"], "ref_height": ref["engine_visible_height"],
                "old_awning": o["awning_overhang_per_side_px"], "new_awning": n["awning_overhang_per_side_px"], "ref_awning": ref["awning_overhang_per_side_px"],
                "body_vs_ref_pct": round((n["engine_base_width"] / ref["engine_base_width"] - 1.0) * 100.0, 2),
                "new_front_x_rel": n["engine_front_x_rel"], "ref_front_x_rel": ref["engine_front_x_rel"],
                "new_front_y_rel": n["engine_front_y_rel"], "ref_front_y_rel": ref["engine_front_y_rel"],
                "new_ridge_y_rel": n["engine_ridge_y_rel"], "ref_ridge_y_rel": ref["engine_ridge_y_rel"],
                "new_wall_foot_y_rel": n["engine_wall_foot_y_rel"], "ref_wall_foot_y_rel": ref["engine_wall_foot_y_rel"],
                "vis_w_delta_vs_old": round(n["engine_visible_width"] - o["engine_visible_width"], 2),
                "body_w_delta_vs_old": round(n["engine_base_width"] - o["engine_base_width"], 2),
                "height_delta_vs_old": round(n["engine_visible_height"] - o["engine_visible_height"], 2),
            })
    io.open(os.path.join(a.out, "cafe_deltas.json"), "w", encoding="utf-8").write(
        json.dumps({"pack_verify": v, "old_entries": old_entries, "new_entries": new_entries,
                    "deltas": deltas, "old_config_sha256": old_hash}, ensure_ascii=False, indent=1))

    # comparison sheets (old vs new, same camera/engine scale)
    for orient in ("o0", "o1"):
        p = os.path.join(a.out, "cafe_compare_%s.png" % orient)
        make_sheet(os.path.join(a.backup, "cafe"), pack, p, measurements, anchors, new_entries)

    changed = []
    if a.apply:
        for orient in ("o0", "o1"):
            for st in ("01", "02", "03"):
                src = os.path.join(pack, "r56_cafe_v2_%s" % orient, st + ".png")
                dst = os.path.join(INSTALL_DIR, "v2_%s" % orient, st + ".png")
                meta = dst + ".meta"
                meta_before = sha256(meta)
                shutil.copy2(src, dst)
                assert sha256(meta) == meta_before, "meta changed " + meta
                changed.append({"file": os.path.relpath(dst, ROOT).replace("\\", "/"), "sha256": sha256(dst),
                                "meta_sha256": meta_before})
        cfg = json.load(open(CFG, encoding="utf-8"))
        for k in ("v2_o0", "v2_o1"):
            cfg["variants"]["cafe"][k] = new_entries[k]
        with io.open(CFG, "w", encoding="utf-8", newline="\n") as f:
            json.dump(cfg, f, ensure_ascii=False, indent=2)
        print("applied", len(changed), "files; config updated")

    # regression: 34 other groups unchanged + all 36 groups structurally valid
    cfg_after = json.load(open(CFG, encoding="utf-8"))
    groups = []
    for bid, entry in cfg_after.get("buildings", {}).items():
        groups.append((bid, None, entry))
    for bid, vd in cfg_after.get("variants", {}).items():
        for vk, entry in vd.items():
            groups.append((bid, vk, entry))
    if len(groups) != 36:
        print("WARN groups", len(groups))
    reg_rows = []
    for bid, vk, entry in groups:
        key = bid + ("|" + vk if vk else "")
        is_cafe_v2 = bid == "cafe" and vk in ("v2_o0", "v2_o1")
        old_entry = None
        if vk is None:
            old_entry = old_cfg.get("buildings", {}).get(bid)
        else:
            old_entry = old_cfg.get("variants", {}).get(bid, {}).get(vk)
        entry_same = (json.dumps(old_entry, sort_keys=True) == json.dumps(entry, sort_keys=True)) if old_entry is not None else False
        files_ok = True
        file_hashes = []
        for sp in entry.get("sprites", []):
            p = os.path.join(ROOT, "Assets", "Resources", sp["sprite"] + ".png")
            meta = p + ".meta"
            if not (os.path.exists(p) and os.path.exists(meta)):
                files_ok = False
                file_hashes.append({"sprite": sp["sprite"], "png": os.path.exists(p), "meta": os.path.exists(meta)})
            else:
                file_hashes.append({"sprite": sp["sprite"], "sha256": sha256(p)})
        reg_rows.append({"group": key, "is_cafe_v2_changed": is_cafe_v2, "config_unchanged": entry_same,
                         "sprites_ok": files_ok, "stages": len(entry.get("sprites", [])),
                         "anchor_scales_ok": all("anchor" in s and "scale" in s and "base_width" in s for s in entry.get("sprites", []))})
    unchanged_others = [r for r in reg_rows if not r["is_cafe_v2_changed"]]
    preserved_after = {p: sha256(os.path.join(ROOT, p)) for p in PRESERVE}
    preserved_same = {p: preserve_before[p] == preserved_after[p] for p in PRESERVE}
    regression = {
        "groups_total": len(reg_rows),
        "cafe_v2_groups_changed": [r["group"] for r in reg_rows if r["is_cafe_v2_changed"]],
        "other_groups_unchanged": sum(1 for r in unchanged_others if r["config_unchanged"] and r["sprites_ok"] and r["anchor_scales_ok"]),
        "other_groups_total": len(unchanged_others),
        "all_groups_files_ok": all(r["sprites_ok"] and r["anchor_scales_ok"] for r in reg_rows),
        "preserved_files_same": preserved_same,
        "preserved_ok": all(preserved_same.values()),
        "applied_files": changed,
        "config_sha256_before": old_hash,
        "config_sha256_after": sha256(CFG),
        "groups": reg_rows,
    }
    io.open(os.path.join(a.out, "cafe_regression.json"), "w", encoding="utf-8").write(
        json.dumps(regression, ensure_ascii=False, indent=1))
    print("groups", len(reg_rows), "other unchanged", regression["other_groups_unchanged"], "/", regression["other_groups_total"],
          "files_ok", regression["all_groups_files_ok"], "preserved", regression["preserved_ok"])


if __name__ == "__main__":
    main()
