# -*- coding: utf-8 -*-
"""R12.1.3 external art rework input pack builder (read-only on existing formal assets)."""
import csv, hashlib, json, math, os, shutil, sys, time, zipfile
from collections import defaultdict
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT_ROOT = ROOT / "_r1213" / "delivery"
TS = time.strftime("%Y%m%d_%H%M")
STAGE = OUT_ROOT / ("R12.1.3_外部美术返修输入_" + TS)
STAGE.mkdir(parents=True, exist_ok=True)
ASSETS = STAGE / "assets"
CARDS = STAGE / "cards"
TEMPLATES = STAGE / "templates"
R73DIR = STAGE / "r73"
ANIM = STAGE / "animation"
SHOTS = STAGE / "screenshots"
for d in (ASSETS, CARDS, TEMPLATES, R73DIR, ANIM, SHOTS):
    d.mkdir(parents=True, exist_ok=True)

R1212 = ROOT / "Tools" / "r1212" / "out"
PRIOR_G = Path(r"G:\我的云端硬盘\11days-review\02_开发任务\R12.1.2_第十日建筑破坏美术整合_20261227_2347")
STATIC_REWORK = PRIOR_G / "11_美术返修输入" / "R1212_static_rework_19.csv"
INP = ROOT / "_r1212_work" / "inputs" / "extracted"
SA = ROOT / "Assets" / "StreamingAssets" / "Day10R7"
RES = ROOT / "Assets" / "Resources"


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def rcsv(p):
    return list(csv.DictReader(open(p, encoding="utf-8-sig")))


def copy_asset(rel_or_abs, subdir="assets"):
    p = Path(rel_or_abs)
    if not p.is_absolute():
        p = ROOT / p
    if not p.exists():
        return ""
    rel = None
    for base in (ROOT, INP, ROOT / "_r1212_work"):
        try:
            rel = p.resolve().relative_to(base.resolve())
            break
        except Exception:
            pass
    if rel is None:
        rel = Path(p.name)
    dest = ASSETS / subdir / rel
    dest.parent.mkdir(parents=True, exist_ok=True)
    if not dest.exists():
        shutil.copy2(p, dest)
    return "assets/" + subdir + "/" + rel.as_posix()


def meta_of(path):
    p = Path(path)
    if not p.is_absolute():
        p = ROOT / p
    mp = Path(str(p) + ".meta")
    out = {"pixels_per_unit": "", "pivot": "", "max_size": ""}
    if mp.exists():
        txt = mp.read_text(encoding="utf-8", errors="ignore")
        for line in txt.splitlines():
            s = line.strip()
            if s.startswith("spritePixelsToUnits:"):
                out["pixels_per_unit"] = s.split(":", 1)[1].strip()
            elif s.startswith("spritePivot:"):
                out["pivot"] = s.split(":", 1)[1].strip()
    return out


def img_info(path):
    p = Path(path)
    if not p.is_absolute():
        p = ROOT / p
    if not p.exists():
        return ""
    im = Image.open(p)
    return "%dx%d %s" % (im.width, im.height, im.mode)


def esc_font(sz):
    for name in ("msyh.ttc", "simhei.ttf", "arial.ttf"):
        try:
            return ImageFont.truetype(name, sz)
        except Exception:
            continue
    return ImageFont.load_default()


F12 = esc_font(15)
F16 = esc_font(18)
F20 = esc_font(22)


def draw_card(out, title, panels):
    # panels: list of (label, PIL image or path or None, note)
    W, H = 480, 420
    n = len(panels)
    im = Image.new("RGB", (W * n, H + 64), (28, 30, 34))
    d = ImageDraw.Draw(im)
    d.text((16, 10), title[:110], fill=(240, 238, 230), font=F20)
    for i, (lab, src, note) in enumerate(panels):
        x0 = i * W
        d.rectangle([x0 + 4, 50, x0 + W - 4, H + 58], outline=(90, 96, 104))
        d.text((x0 + 12, 56), lab, fill=(160, 215, 230), font=F16)
        if src is not None:
            if isinstance(src, (str, Path)):
                pim = Image.open(src).convert("RGBA")
            else:
                pim = src.convert("RGBA")
            ## checkerboard
            bg = Image.new("RGBA", (W - 24, H - 84), (60, 63, 68, 255))
            bd = ImageDraw.Draw(bg)
            for yy in range(0, bg.height, 16):
                for xx in range(0, bg.width, 16):
                    if ((xx // 16) + (yy // 16)) % 2 == 0:
                        bd.rectangle([xx, yy, xx + 15, yy + 15], fill=(76, 79, 85, 255))
            pim.thumbnail((W - 28, H - 88), Image.LANCZOS)
            bg.alpha_composite(pim, ((bg.width - pim.width) // 2, (bg.height - pim.height) // 2))
            im.paste(bg.convert("RGB"), (x0 + 12, 82))
        if note:
            d.text((x0 + 12, H + 22), note[:62], fill=(205, 205, 195), font=F12)
    im.save(out, "PNG")


def foot_quad(w, h, ax=600.0, ay=1150.0, cell=70.71067811865476, half=35.35533905932738):
    return [(ax + cell * (u - v), ay - half * (u + v)) for u, v in ((0, 0), (w, 0), (w, h), (0, h))]


def make_template(rid, dirn, w, h, normal_path, out_base):
    W = H = 1200
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    q = foot_quad(w, h)
    d.polygon(q, fill=(0, 190, 220, 38), outline=(0, 230, 255, 255))
    d.line(q + [q[0]], fill=(0, 230, 255, 255), width=6)
    # anchor & grid
    for u in range(w + 1):
        for v in range(h + 1):
            x, y = 600 + 70.71067811865476 * (u - v), 1150 - 35.35533905932738 * (u + v)
            d.ellipse([x - 4, y - 4, x + 4, y + 4], fill=(0, 230, 255, 255))
    d.line([(540, 1150), (660, 1150)], fill=(255, 230, 0, 255), width=5)
    d.line([(600, 1110), (600, 1190)], fill=(255, 230, 0, 255), width=5)
    # normal silhouette outline / ground contour
    if normal_path and Path(normal_path).exists():
        na = np.array(Image.open(normal_path).convert("RGBA"))
        if na.shape[0] == H and na.shape[1] == W:
            mask = na[..., 3] > 8
            ## bottom envelope per column
            for x in range(W):
                ys = np.where(mask[:, x])[0]
                if len(ys):
                    y = int(ys.max())
                    d.point((x, y), fill=(255, 70, 190, 220))
    d.text((20, 16), f"{rid} {dirn} | target footprint {w}x{h} cells | anchor (600,1150)", fill=(255, 255, 0, 255), font=F16)
    d.text((20, 1160), "cyan = target footprint / logical cells; magenta = normal art ground silhouette; yellow = anchor", fill=(255, 255, 255, 255), font=F12)
    im.save(TEMPLATES / (out_base + "_align_template.png"), "PNG")
    # opaque-ish target silhouette on white for reviewers
    sil = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    if normal_path and Path(normal_path).exists():
        nimg = Image.open(normal_path).convert("RGBA")
        sil.alpha_composite(nimg)
        dd = ImageDraw.Draw(sil)
        dd.line(q + [q[0]], fill=(0, 150, 200, 255), width=8)
    sil.save(TEMPLATES / (out_base + "_normal_silhouette_and_footprint.png"), "PNG")
    return f"templates/{out_base}_align_template.png", f"templates/{out_base}_normal_silhouette_and_footprint.png"


def overlay_footprint(normal_path, w, h, label, out):
    base = Image.open(normal_path).convert("RGBA")
    bg = Image.new("RGBA", base.size, (55, 58, 64, 255))
    bg.alpha_composite(base)
    d = ImageDraw.Draw(bg, "RGBA")
    q = foot_quad(w, h)
    d.polygon(q, fill=(0, 190, 220, 45))
    d.line(q + [q[0]], fill=(0, 240, 255, 255), width=7)
    for u, v in ((0, 0), (w, 0), (w, h), (0, h)):
        x, y = 600 + 70.71067811865476 * (u - v), 1150 - 35.35533905932738 * (u + v)
        d.ellipse([x - 9, y - 9, x + 9, y + 9], fill=(255, 230, 0, 255))
    d.text((16, 14), label, fill=(255, 255, 255, 255), font=F20)
    bg.convert("RGB").save(out, "PNG")


# ---------- load prior manifests ----------
inv = rcsv(R1212 / "R1212_runtime_asset_inventory_after.csv")
missing = rcsv(R1212 / "R1212_missing_after.csv")
static_map = rcsv(R1212 / "R1212_asset_input_map.csv")
rework19 = rcsv(STATIC_REWORK)
r73_audit = rcsv(R1212 / "R1212_r73_audit.csv")
r73_rework = rcsv(R1212 / "R1212_r73_rework.csv")
art01 = json.load(open(RES / "Day10R7" / "art01_manifest.json", encoding="utf-8"))
collapse = json.load(open(RES / "Day10R7" / "collapse_manifest.json", encoding="utf-8"))
houses = json.load(open(SA / "R73" / "houses.json", encoding="utf-8"))["houses"]
world = json.load(open(RES / "Day10R7" / "art01_world_manifest.json", encoding="utf-8"))

# catalog base normal art map
base_norm = {}
for r in inv:
    if r["scope"] in ("catalog:base", "catalog") and r.get("base_id") and r["base_id"] not in base_norm:
        base_norm[r["base_id"]] = {
            "normal": r["art_source"], "w": int(r["data_width"] or 0), "h": int(r["data_height"] or 0),
            "rid": r["resolved_rid"], "world_key": r["world_key"], "r73_key": r["r73_key"],
        }

# Existing formal static destruction files by (rid, dir, state)
existing_destroy = defaultdict(list)
for p in (SA / "Art01" / "assets_destruction" / "destroy").glob("d10_destroy_*_*.png"):
    stem = p.stem[len("d10_destroy_"):]
    parts = stem.rsplit("_", 3)
    if len(parts) == 4:
        rid, state, dirn, _ = parts
        existing_destroy[(rid, dirn, state)].append(p)


def formal_states(rid, dirn):
    out = {}
    for st in ("damaged", "critical", "ruin", "ruin_smolder"):
        fs = existing_destroy.get((rid, dirn, st), [])
        out[st] = sorted(fs)
    return out


def manifest_building(rid):
    return art01["buildings"].get(rid, {})


def ppu_pivot(rid, normal_path):
    b = manifest_building(rid)
    mi = meta_of(normal_path)
    ppu = mi["pixels_per_unit"]
    piv = mi["pivot"]
    if b:
        anc = b.get("anchors", {})
        gp = anc.get("ground")
        if gp:
            piv = "manifest_ground=%s; anchorPx=%s" % (gp, anc.get("anchorPx"))
    return ppu, piv


# ---------- gather static requirements (dedup by rid|dir|state) ----------
reqs = []
by_key = {}
# rejected 19
for r in rework19:
    rid = r["rid"]; dirn = r["dir"]; st = "damage" if r["state"] == "damage" else "ruin"
    key = (rid, dirn, st)
    rk = r["sprite"]
    cand = INP / r["batch"] / r["state"] / (rk if rk.endswith(".png") else rk + ".png")
    if not cand.exists():
        cand = ROOT / "_r1212_work" / "inputs" / "extracted" / r["batch"] / r["state"] / (rk + ".png")
    normal = ROOT / r["formal_normal"]
    entry = by_key.get(key)
    if entry is None:
        entry = {"rid": rid, "dir": dirn, "state": st, "skins": [], "candidates": [], "rejected_rows": []}
        by_key[key] = entry
    entry["candidates"].append({"sprite": rk, "batch": r["batch"], "path": str(cand), "row": r})
    entry["skins"].append(rk)
    entry["rejected_rows"].append(r)

# missing states (24 base/state/dir)
for r in missing:
    rid = r["base_id"]; dirn = r["dir"]; st = "damage" if r["state"] in ("damaged", "critical") else "ruin"
    key = (rid, dirn, st)
    if key not in by_key:
        by_key[key] = {"rid": rid, "dir": dirn, "state": st, "skins": [], "candidates": [], "rejected_rows": [], "missing_only": True}

req_rows = []
req_id_seq = 0
overlap_rows = []
run_shots = {
    "dense": ROOT / "_r1212" / "runs" / "defeat_dense" / "r7_battle_b.png",
    "natural": ROOT / "_r1212" / "captures" / "e_final" / "e_day10_mid.jpg",
    "inspect_damage": ROOT / "_r1212" / "runs" / "inspect_selftest_final2" / "07_damaged.png",
    "inspect_ruin": ROOT / "_r1212" / "runs" / "inspect_selftest_final2" / "09_ruin.png",
    "inspect_collapse": ROOT / "_r1212" / "runs" / "inspect_selftest_final2" / "08_collapse_mid_or_end.png",
}
for k, p in run_shots.items():
    if p.exists():
        copy_asset(p, "screenshots")

for (rid, dirn, st), e in sorted(by_key.items()):
    req_id_seq += 1
    ridn = manifest_building(rid)
    base = base_norm.get(rid)
    if base:
        normal_path = ROOT / base["normal"]; w = base["w"]; h = base["h"]
    else:
        # fallback from rejected row
        row0 = e["rejected_rows"][0] if e["rejected_rows"] else None
        normal_path = ROOT / (row0["formal_normal"] if row0 and row0.get("formal_normal") else "")
        w = int(row0["logical_w"]) if row0 else (ridn.get("anchors", {}).get("footprintCells", [0, 0])[0] if ridn else 0)
        h = int(row0["logical_h"]) if row0 else (ridn.get("anchors", {}).get("footprintCells", [0, 0])[1] if ridn else 0)
    if ridn and "anchors" in ridn and "footprintCells" in ridn["anchors"]:
        w, h = ridn["anchors"]["footprintCells"]
    normal_asset = copy_asset(normal_path, "normal")
    cand_rows = []
    cand_copies = []
    for c in e["candidates"]:
        cp = Path(c["path"])
        ca = copy_asset(cp, "rejected_candidate") if cp.exists() else ""
        cand_copies.append(ca)
        row = c["row"]
        cand_rows.append({
            "sprite": c["sprite"], "batch": c["batch"], "asset": ca, "orig": str(cp),
            "sha256": sha(cp) if cp.exists() else "", "size": img_info(cp),
            "reasons": row.get("reasons", ""), "required_changes": row.get("required_changes", ""),
            "keep_features": row.get("keep_features", ""),
            "metrics": {k: row.get(k, "") for k in ("logical_w", "logical_h", "ground_werr_pct", "ground_derr_pct", "ground_center_err", "ground_overflow", "wall_worst_deg", "ground_front_shift_cells", "ruin_inside_fraction", "ruin_center_err", "ruin_adjacent_major_cells2")},
        })
    fs = formal_states(rid, dirn)
    cur_paths = []
    for state_name in (("damaged", "critical") if st == "damage" else ("ruin", "ruin_smolder")):
        for p in fs.get(state_name, []):
            ca = copy_asset(p, "formal_state")
            cur_paths.append("%s|%s" % (state_name, ca))
    ppu, pivot = ppu_pivot(rid, normal_path)
    base_tpl = f"{rid}_{dirn}"
    tpl, sil = make_template(rid, dirn, w, h, normal_path, base_tpl)
    # candidate preview: use first rejected candidate or first current state
    cand_img = None
    if e["candidates"] and Path(e["candidates"][0]["path"]).exists(): cand_img = e["candidates"][0]["path"]
    elif cur_paths:
        cand_img = ASSETS / "formal_state" / Path(cur_paths[0].split("|", 1)[1][len("assets/formal_state/"):])
    cur_img = None
    if cur_paths:
        cur_img = ASSETS / "formal_state" / Path(cur_paths[0].split("|", 1)[1][len("assets/formal_state/"):])
    ov_path = CARDS / f"R{req_id_seq:02d}_{rid}_{dirn}_{st}_footprint_overlay.png"
    if normal_path.exists():
        overlay_footprint(normal_path, w, h, f"{rid} {dirn} normal / target {w}x{h} cells", ov_path)
    card = CARDS / f"R{req_id_seq:02d}_{rid}_{dirn}_{st}_reference.png"
    draw_card(card, f"R{req_id_seq:02d} {rid} {dirn} {st} ({w}x{h} cells)", [
        ("normal (formal)", normal_path if normal_path.exists() else None, normal_path.name if normal_path.exists() else "missing"),
        ("rejected candidate" if cand_img else "formal current state", cand_img, "candidate from R12.1.2" if cand_img else "none currently"),
        ("current formal damage/ruin", cur_img, "already installed" if cur_img else "MISSING (fallback/dot ruin)"),
        ("footprint overlay", ov_path, "cyan=target footprint, yellow=anchor"),
    ])
    reasons = ";".join(sorted({x["reasons"] for x in cand_rows if x["reasons"]}))
    if not reasons and e.get("missing_only"):
        reasons = "no candidate submitted in R12.1.2; current runtime missing_state -> static fallback / procedural dot ruin"
    required = ";".join(sorted({x["required_changes"] for x in cand_rows if x["required_changes"]})) or "submit new hand-painted watercolor damage/ruin matching formal normal art and target footprint"
    keep = ";".join(sorted({x["keep_features"] for x in cand_rows if x["keep_features"]})) or "keep building identity, silhouette landmarks, roof/window/sign details readable from formal normal art"
    overlaps = []
    if len(e["candidates"]) > 1:
        overlaps.append("multiple candidate orientations/skins: " + ",".join(x["sprite"] for x in e["candidates"]))
    if fs.get("damaged") or fs.get("critical") or fs.get("ruin") or fs.get("ruin_smolder"):
        overlaps.append("partial formal state exists; see current_formal_state")
    for k2, e2 in by_key.items():
        if k2 != (rid, dirn, st) and k2[0] == rid and k2[1] == dirn and any(c["sprite"] in e2["skins"] for c in e["candidates"]):
            overlaps.append(f"same source skin also needs {k2[2]}")
    req_rows.append({
        "req_id": f"R{req_id_seq:02d}", "category": "static_damage_ruin", "subcategory": "rejected_candidate_rework" if e["candidates"] else "missing_no_candidate",
        "rid": rid, "dir": dirn, "appearance_skin": ";".join(sorted(set(e["skins"]))) or rid, "art_state": st,
        "status": "waiting_external_art", "overlaps_with": " | ".join(sorted(set(overlaps))),
        "covers_missing_damage_id": "yes" if (st == "damage" and rid in ("apartment", "bakery", "coastal_restaurant", "garden_cabin", "pottery_shop", "row_house", "stall", "stilt_house", "stone_house")) else "no",
        "covers_missing_ruin_id": "yes" if (st == "ruin" and rid in ("bakery", "garden_cabin", "stall")) else "no",
        "target_logical_w": w, "target_logical_h": h,
        "pixel_size": img_info(normal_path) if normal_path.exists() else "",
        "ppu": ppu, "pivot": pivot,
        "normal_path_original": str(normal_path.relative_to(ROOT)).replace("\\", "/") if normal_path.exists() else "",
        "normal_sha256": sha(normal_path) if normal_path.exists() else "",
        "normal_asset_in_zip": normal_asset,
        "current_formal_state_assets": " | ".join(cur_paths),
        "current_formal_state_note": "present" if cur_paths else "MISSING (runtime fallback / procedural dot ruin)",
        "rejected_candidate_originals": " | ".join(c["path"] for c in e["candidates"]),
        "rejected_candidate_assets": " | ".join(cand_copies),
        "rejected_candidate_sha256": " | ".join(c["sha256"] for c in cand_rows),
        "failure_reasons": reasons,
        "failure_metrics_json": json.dumps([c["metrics"] for c in cand_rows], ensure_ascii=False),
        "allowed_modifications": "proportional scale, integer/subpixel translation, alpha-edge cleanup, redraw of damaged/ruin details; must keep 1200x1200 RGBA straight alpha and anchor (600,1150)",
        "required_changes": required, "keep_features": keep,
        "forbidden_changes": "do not change target footprint, normal art, direction (SE/SW), anchor/pivot, or bake checkerboard/background",
        "footprint_template": tpl, "ground_silhouette_template": sil,
        "reference_card": f"cards/{card.name}", "footprint_overlay": f"cards/{ov_path.name}",
        "runtime_screenshot": "screenshots/" + ("defeat_dense_r7_battle_b.png" if st == "ruin" else "inspect_selftest_final2_07_damaged.png"),
        "runtime_screenshot_note": "representative R12.1.2 Release runtime screenshot (1600x900); not item-specific staged shot",
        "door_wall_reference": ("R73 houses door coords + normal art alpha walls; see r73/ and templates" if rid in ("apartment", "garden_cabin", "row_house", "stilt_house", "stone_house", "bakery") else "current normal art wall/edge reference; footprint overlay + silhouette"),
    })

# copy runtime shot files with stable names
for name, src in [("inspect_selftest_final2_07_damaged.png", run_shots["inspect_damage"]), ("defeat_dense_r7_battle_b.png", run_shots["dense"]), ("e_day10_mid.jpg", run_shots["natural"]), ("inspect_selftest_final2_09_ruin.png", run_shots["inspect_ruin"]), ("inspect_selftest_final2_08_collapse.png", run_shots["inspect_collapse"])]:
    if src.exists():
        shutil.copy2(src, SHOTS / name)

# ---------- R73 requirements ----------
r73_keys = {}
for r in r73_rework:
    k = r["key"]
    r73_keys.setdefault(k, {"key": k, "issues": [], "idx": r.get("r73_idx", "")})
    r73_keys[k]["issues"].append({"type": r["issue"], "detail": r["detail"], "action": r["action"]})
# add low coverage keys from audit
for r in r73_audit:
    k = r["key"]
    cov = r.get("r73_open_covers_door_mask_pct", "")
    iou = r.get("r73_open_vs_door_open_mask_iou", "")
    try:
        cv = float(cov) if cov not in ("", None) else None
    except Exception:
        cv = None
    if cv is not None and cv < 90.0 and k not in r73_keys:
        r73_keys[k] = {"key": k, "issues": [], "idx": r.get("idx", "")}
        r73_keys[k]["issues"].append({"type": "low_open_overlay_coverage", "detail": f"open_cover={cov}%, iou={iou}, door_matches_new_mask={r.get('door_matches_doors_se_mask')}", "action": "redraw/align R73 state overlays to current normal art + real door coords"})
    elif k in r73_keys and cv is not None and cv < 90.0:
        r73_keys[k].setdefault("extra_metrics", []).append({"open_cov_pct": cov, "iou": iou, "door_point_inside_normal_alpha": r.get("door_point_inside_normal_alpha"), "door_matches_new_mask": r.get("door_matches_doors_se_mask")})

r73_rows = []
# mapping from key to index for missing keys from audit + houses json neighbor
def r73_index_of(k):
    for r in r73_audit:
        if r["key"] == k and r.get("idx"):
            return r["idx"]
    for nm, d in houses.items():
        if nm == k:
            return str(d.get("idx", ""))
    return ""

# missing keys mapping: base_r53_warp04 etc -> locate inventory world_key rows
world_by_key = {}
for r in inv:
    if r.get("world_key"):
        world_by_key.setdefault(r["world_key"], r)
r73_seq = 0
for k, info in r73_keys.items():
    r73_seq += 1
    idx = info.get("idx") or r73_index_of(k)
    # normal art: from inventory matching world_key or r73 key or base
    rec = world_by_key.get(k)
    if rec is None:
        for r in inv:
            if r.get("r73_key") == k or r.get("base_id") == k:
                rec = r; break
    normal = ROOT / rec["art_source"] if rec else None
    if normal is None:
        # map known
        mp = {"base_r53_warp04": "Assets/Resources/R53/Sprites/r53_warp04_8x8.png", "base_ta_resident_03": "Assets/Art/TownArt/Sprite_Resident_03_01.png", "base_ta_resident_04": "Assets/Art/TownArt/Sprite_Resident_04_01.png", "base_r54_green_house": "Assets/Resources/R54/Sprites/r54_green_house_6x6.png", "r59_white_stone_cottage": "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o0.png", "r59_flower_vine_cabin": "Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o0.png", "r59_color_terrace": "Assets/Resources/R59/Sprites/r59_color_terrace_o0.png", "base_ta_resident_02": "Assets/Art/TownArt/Sprite_Resident_02_01.png"}
        normal = ROOT / mp.get(k, "")
    normal_asset = copy_asset(normal, "r73_normal") if normal and normal.exists() else ""
    # new door masks from Art01 world manifest or files
    doors = []
    for state in ("warn", "open", "empty"):
        cand_dir = SA / "Art01" / "assets_world" / "house"
        # files named d10_house_{key}_{state}_SE_000.png
        fp = cand_dir / f"d10_house_{k}_{state}_SE_000.png"
        if fp.exists():
            doors.append(copy_asset(fp, "r73_new_door_mask"))
        else:
            doors.append("")
    old_masks = []
    gaze = []
    if idx:
        dnum = str(int(idx)).zfill(2)
        for st in ("warn", "hit1", "hit2", "leak1", "leak2", "open"):
            fp = SA / "R73" / "houses" / dnum / (st + ".png")
            if fp.exists():
                old_masks.append(copy_asset(fp, "r73_old_overlay"))
        for st in ("hit1", "hit2", "leak1", "leak2", "open"):
            fp = SA / "R73" / "houses" / dnum / (st + ".png")
            if fp.exists():
                gaze.append(copy_asset(fp, "r73_gaze_overlay"))
    # composite: normal + old open overlay (if any) + new door mask + flow line + door coords
    comp_path = R73DIR / f"R73_{k}_composite.png"
    if normal and normal.exists():
        base = Image.open(normal).convert("RGBA")
        dd = ImageDraw.Draw(base, "RGBA")
        hd = houses.get(k, {})
        for drow in hd.get("doors", []):
            dx, dy, dw = drow[0] * 1200, (1 - drow[1]) * 1200, drow[2] * 1200
            dd.ellipse([dx - 8, dy - 8, dx + 8, dy + 8], outline=(255, 230, 0, 255), width=4)
            dd.line([dx - dw / 2, dy, dx + dw / 2, dy], fill=(255, 230, 0, 255), width=5)
        if idx and old_masks:
            dnum = str(int(idx)).zfill(2)
            st_rect = hd.get("states", {}).get("open")
            old = Image.open(SA / "R73" / "houses" / dnum / "open.png").convert("RGBA")
            if st_rect:
                l, t, ww, hh = [int(x) for x in st_rect]
                base.alpha_composite(old.resize((ww, hh)), (l, t))
            else:
                base.alpha_composite(old)
        fl = hd.get("flow")
        if fl:
            fx, fy = fl[0], 1200 - fl[1]
            dd.line([(fx - 40, fy), (fx + 40, fy)], fill=(80, 220, 255, 255), width=5)
        nm = SA / "Art01" / "assets_world" / "house" / f"d10_house_{k}_open_SE_000.png"
        if nm.exists():
            mask = Image.open(nm).convert("RGBA")
            if mask.size == base.size:
                arr = np.array(mask)
                arr[..., 0] = 0; arr[..., 1] = 230; arr[..., 2] = 255; arr[..., 3] = np.minimum(arr[..., 3], 150)
                base.alpha_composite(Image.fromarray(arr, "RGBA"))
        base.convert("RGB").save(comp_path, "PNG")
    # panel card
    panels = [("normal (formal)", normal if normal and normal.exists() else None, normal.name if normal else "")]
    old_open = SA / "R73" / "houses" / (str(int(idx)).zfill(2) if idx else "_") / "open.png" if idx else None
    extra = [("new R12.1.2 door mask (open)", SA / "Art01" / "assets_world" / "house" / f"d10_house_{k}_open_SE_000.png"), ("composite old open + door/flow", comp_path)]
    if old_open is not None:
        extra.insert(0, ("old R73 open overlay", old_open))
    for lab, src in extra:
        panels.append((lab, src if src and Path(src).exists() else None, "R73/" + k if "old" in lab else ""))
    card = R73DIR / f"R73_{k}_reference.png"
    draw_card(card, f"R73 {k} idx={idx or '?'} issues={len(info['issues'])}", panels)
    issues_txt = "; ".join(i["type"] + ": " + i["detail"] for i in info["issues"])
    # target door coords
    hd = houses.get(k, {})
    r73_rows.append({
        "req_id": f"R73-{r73_seq:02d}", "category": "r73_gaze", "subcategory": ";".join(sorted({i["type"] for i in info["issues"]})),
        "rid": k, "r73_idx": idx, "dir": "SE", "appearance_skin": k,
        "status": "waiting_external_art", "overlaps_with": info.get("extra_metrics", ""),
        "issues": issues_txt,
        "normal_path_original": str(normal.relative_to(ROOT)).replace("\\", "/") if normal and normal.exists() else "",
        "normal_sha256": sha(normal) if normal and normal.exists() else "",
        "normal_asset_in_zip": normal_asset,
        "old_r73_overlay_assets": " | ".join(old_masks),
        "gaze_overlay_assets": " | ".join(gaze),
        "new_door_masks_assets": " | ".join(doors),
        "flow_layer_source": "R72 FlowAtlas.png atlas + R73 houses.json flow coords",
        "flow_coords_json": json.dumps({"flow": hd.get("flow"), "flowScale": hd.get("flowScale")}, ensure_ascii=False),
        "door_coords_json": json.dumps(hd.get("doors", []), ensure_ascii=False),
        "old_state_rects_json": json.dumps(hd.get("states", {}), ensure_ascii=False),
        "composite_asset": f"r73/{comp_path.name}", "reference_card": f"r73/{card.name}",
        "required_changes": "redraw R73 state overlays aligned to current formal normal art and real door coordinates; keep watercolor paper texture, door frame/window landmarks and all 6 states (warn/hit1/leak1/hit2/leak2/open)",
        "keep_features": "normal art silhouette, roofline, windows, doorway position; Gaze/flow must align with real door thresholds",
        "allowed_modifications": "new/realigned 6-state overlay layer per key at 1200x1200 RGBA or per existing R73 overlay crop contract; update states rect/flow if needed",
        "forbidden_changes": "do not change formal normal residence art, door coords, or R72/R73 gaze timing; do not bake overlays into normal PNG",
        "runtime_screenshot": "screenshots/inspect_selftest_final2_09_ruin.png",
        "runtime_screenshot_note": "representative R12.1.2 Release runtime screenshot; R73 item-specific runtime shot in R12.1.2 package 03_住宅开门与注视/r73_vs_doors.png",
    })

# ---------- pottery animation requirement ----------
pseq = "pottery_shop_SE"
frames = collapse["sequences"]["pottery_shop"]["SE"]["frames"]
frame_paths = []
for idx, fr in enumerate(frames):
    fp = SA / "Art03" / pseq / Path(fr["file"]).name
    if fp.exists():
        frame_paths.append(fp)
# requested first, second, middle, last
sel_idxs = [0, 1, len(frame_paths) // 2, len(frame_paths) - 1]
sel_assets = []
for ii in sel_idxs:
    if 0 <= ii < len(frame_paths):
        sel_assets.append(copy_asset(frame_paths[ii], "pottery_collapse"))
# copy all 33 frame references? package only key frames + list all
pot_card = ANIM / "pottery_shop_SE_collapse_keyframes.png"
panels = [("formal normal", ROOT / "Assets/Art/TownArt/Sprite_Commercial_05_01.png", "1200x1200")]
for lab, ii in zip(["frame 1 (first)", "frame 2 (second)", "frame middle", "frame 33 (last)"], sel_idxs):
    panels.append((lab, frame_paths[ii] if ii < len(frame_paths) else None, Path(frame_paths[ii]).name if ii < len(frame_paths) else ""))
draw_card(pot_card, "pottery_shop SE collapse: first/second/middle/last", panels)
anim_rows = [{
    "req_id": "ANIM-01", "category": "collapse_sequence", "subcategory": "first_frame_damage_source_rejected",
    "rid": "pottery_shop", "dir": "SE", "appearance_skin": "pottery_shop_o0", "art_state": "collapse_first_frame",
    "status": "waiting_external_art",
    "overlaps_with": "R02/R03-like missing pottery_shop damaged/critical + R12.1.2 pottery_shop_o0 rejected candidate",
    "target_logical_w": 6, "target_logical_h": 4,
    "sequence_frames": len(frame_paths), "duration_seconds": 2.9, "frame_size": "648x648 RGBA", "ppu": 270, "pivot": "[0.5, 0.0416667]",
    "normal_path_original": "Assets/Art/TownArt/Sprite_Commercial_05_01.png",
    "normal_sha256": sha(ROOT / "Assets/Art/TownArt/Sprite_Commercial_05_01.png"),
    "current_formal_state_note": "first frame cannot be validated because formal damaged source is missing/rejected; current collapse sequence is installed but frame 1 is keyed off rejected candidate",
    "required_changes": "redraw pottery_shop damaged/critical art (also listed as static req); regenerate collapse sequence frame 1 (and sync any changed frames) so frame1 == new formal damaged image; keep 33 frames / 2.9s and end frame == formal ruin",
    "keep_features": "pottery shop silhouette, roof tiles, display jars/pots, blue-orange sign landmarks; frame continuity and end-frame match",
    "allowed_modifications": "single first-frame replacement or full 33-frame resync after new damage/ruin art; keep manifest durations/hash updated",
    "forbidden_changes": "do not change 33-frame count, 2.9s duration, 648x648 canvas, PPU 270, pivot, or collapse ordering",
    "keyframe_assets": " | ".join(sel_assets),
    "reference_card": f"animation/{pot_card.name}",
    "runtime_screenshot": "screenshots/inspect_selftest_final2_08_collapse.png",
    "runtime_screenshot_note": "representative R12.1.2 isolate collapse shot from inspect selftest; frame 1 itself is the rejected-damage-derived frame",
}]

# ---------- runtime dot ruin fallback rows ----------
ruin_fallback = []
for r in req_rows:
    if r["art_state"] == "ruin" and "MISSING" in r["current_formal_state_note"]:
        ruin_fallback.append({
            "building_id": r["rid"], "dir": r["dir"], "skin": r["appearance_skin"], "requirement_id": r["req_id"],
            "runtime_effect": "Ruins resolve to procedural dot fallback / static fallback when destroyed",
            "observed_in": "full9 formal_natural_full9: MissingRuinCount=19, FallbackRuinCount=19; formal_residential_dense: MissingRuinCount=5, FallbackRuinCount=5",
            "scenes_with_dot_ruin": "formal_natural_full9 (natural full 9 days -> Day10 battle); formal_residential_dense (dense residence battle); any battle containing bakery / garden_cabin / stall when destroyed",
            "runtime_screenshot": "screenshots/e_day10_mid.jpg | screenshots/defeat_dense_r7_battle_b.png",
            "note": "dot fallback only appears for missing ruin state; no cover-up in R12.1.3",
        })
# include the 3 missing ruin IDs even if req row exists (they do)
for rid in ("bakery", "garden_cabin", "stall"):
    if not any(x["building_id"] == rid for x in ruin_fallback):
        ruin_fallback.append({"building_id": rid, "dir": "SE", "skin": rid, "requirement_id": "", "runtime_effect": "procedural dot ruin", "observed_in": "R12.1.2 full9/dense reports", "scenes_with_dot_ruin": "all battles where destroyed", "runtime_screenshot": "", "note": ""})

# ---------- overlap matrix ----------
overlap = []
for r in req_rows:
    overlap.append({"req_id": r["req_id"], "rid": r["rid"], "dir": r["dir"], "state": r["art_state"], "skins": r["appearance_skin"], "status": r["subcategory"], "overlaps": r["overlaps_with"]})

# ---------- output CSV/JSON/MD ----------
def write_csv(path, rows):
    if not rows:
        return
    keys = []
    for r in rows:
        for k in r:
            if k not in keys:
                keys.append(k)
    with open(path, "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=keys, extrasaction="ignore")
        w.writeheader()
        for r in rows: w.writerow(r)

write_csv(STAGE / "R1213_external_art_requirements.csv", req_rows + r73_rows + anim_rows)
write_csv(STAGE / "R1213_static_requirements.csv", req_rows)
write_csv(STAGE / "R1213_r73_requirements.csv", r73_rows)
write_csv(STAGE / "R1213_animation_requirements.csv", anim_rows)
write_csv(STAGE / "R1213_runtime_ruin_fallback.csv", ruin_fallback)
write_csv(STAGE / "R1213_overlap_matrix.csv", overlap)

cov_rows = []
for rid in ("apartment", "bakery", "coastal_restaurant", "garden_cabin", "pottery_shop", "row_house", "stall", "stilt_house", "stone_house"):
    ids = [r["req_id"] for r in req_rows if r["rid"] == rid and r["art_state"] == "damage"]
    cov_rows.append({"missing_kind": "damage/critical", "building_id": rid, "requirement_ids": ",".join(ids), "candidate_state": "rejected candidate exists" if any(r["subcategory"] == "rejected_candidate_rework" for r in req_rows if r["rid"] == rid and r["art_state"] == "damage") else "no candidate submitted"})
for rid in ("bakery", "garden_cabin", "stall"):
    ids = [r["req_id"] for r in req_rows if r["rid"] == rid and r["art_state"] == "ruin"]
    cov_rows.append({"missing_kind": "ruin/ruin_smolder", "building_id": rid, "requirement_ids": ",".join(ids), "candidate_state": "rejected candidate exists" if any(r["subcategory"] == "rejected_candidate_rework" for r in req_rows if r["rid"] == rid and r["art_state"] == "ruin") else "no candidate submitted"})
write_csv(STAGE / "R1213_missing_ids_coverage.csv", cov_rows)

# copy audit evidence files
for f in ("R1212_static_rework_19.csv", "R1212_animation_rework.csv", "R1212_r73_rework.csv"):
    src = PRIOR_G / "11_美术返修输入" / f
    if src.exists(): shutil.copy2(src, STAGE / f)
for f in ("R1212_r73_audit.csv", "R1212_missing_after.csv"):
    src = R1212 / f
    if src.exists(): shutil.copy2(src, STAGE / f)

summary = {
    "generated_at": TS,
    "baseline": "R12.1.2 HEAD 9222e1ab4375464676bb5bd7478a34f9758a2909",
    "static_requirement_rows": len(req_rows),
    "static_rejected_rework_rows": sum(1 for r in req_rows if r["subcategory"] == "rejected_candidate_rework"),
    "static_missing_no_candidate_rows": sum(1 for r in req_rows if r["subcategory"] == "missing_no_candidate"),
    "unique_missing_ids": ["apartment", "bakery", "coastal_restaurant", "garden_cabin", "pottery_shop", "row_house", "stall", "stilt_house", "stone_house"],
    "missing_ruin_ids": ["bakery", "garden_cabin", "stall"],
    "r73_rows": len(r73_rows),
    "animation_rows": len(anim_rows),
    "ruin_fallback_rows": len(ruin_fallback),
    "overlap_rows": len(overlap),
    "notes": ["No formal assets were overwritten.", "All original PNGs copied only into this pack; originals remain local and referenced by SHA-256."],
}
json.dump(summary, open(STAGE / "R1213_external_art_summary.json", "w", encoding="utf-8"), ensure_ascii=False, indent=2)

# manifest inside zip + README
readme = f"""# R12.1.3 外部美术返修输入（独立可用）

- 基线：R12.1.2，commit `9222e1ab4375464676bb5bd7478a34f9758a2909`；生成 {TS}。
- 本目录为独立美术返修输入包：只整理需求与原始输入，不修改正式资源，不提前接入新稿。
- 总需求行：{len(req_rows)} 静态 + {len(r73_rows)} R73 + {len(anim_rows)} 陶器店倒塌首帧 = {len(req_rows)+len(r73_rows)+len(anim_rows)}；另有 {len(ruin_fallback)} 条运行时圆点废墟场景说明。

## 文件入口

- `R1213_external_art_requirements.csv`：总需求表（静态受影响状态、R73、动画首帧合并；每项含失败原因、允许修改、保留特征、模板/卡片/截图相对路径、原图 SHA-256）。
- `R1213_static_requirements.csv` / `R1213_r73_requirements.csv` / `R1213_animation_requirements.csv`：分表。
- `R1213_runtime_ruin_fallback.csv`：所有缺失废墟导致运行时圆点兜底的建筑 ID 与场景。
- `R1213_overlap_matrix.csv`：按真实资源 ID/朝向/外观/状态去重后的重叠关系。
- `R1213_external_art_summary.json`：计数与去重摘要。
- `templates/`：1200×1200 透明对齐模板（青色目标占地格、黄色锚点、洋红正常图接地轮廓）与目标剪影图。
- `cards/`：每项参考卡（正常原画 / 被拒候选 / 当前正式状态 / 占地叠加）；`r73/` 参考卡和合成；`animation/pottery_shop_SE_collapse_keyframes.png` 首帧/第二帧/中间帧/末帧。
- `assets/`：独立复制的正常原画、被拒候选、当前正式受损/废墟、R73 旧叠层/新门洞遮罩、陶器店倒塌关键帧；按 `assets/<类别>/<原路径>` 去重保存。
- `screenshots/`：R12.1.2 实机截图（代表场景；非逐项单独抓取，详见 CSV 的 `runtime_screenshot_note`）。

## 需求范围

1. **19 张被拒绝的静态候选**（A 1 + B 18）：每项均给出候选原图、正常原画、拒因量化、目标占地、模板与修改边界。garden_cabin_o0 同时缺受损与废墟两项。
2. **9 个缺受损状态的建筑 ID**：apartment、bakery、coastal_restaurant、garden_cabin、pottery_shop、row_house、stall、stilt_house、stone_house；其中 7 个与 19 张被拒候选重叠，bakery/stall 尚无任何候选。每个受损候选同时用于 damaged 与 critical 两个正式状态。
3. **3 个缺废墟状态的建筑 ID**：bakery、garden_cabin、stall；garden_cabin 废墟候选被拒，bakery/stall 尚无候选；这三者导致运行时圆点/占位废墟。
4. **R73 共 8 个问题键（去重）**：3 个缺失键（base_r53_warp04、base_ta_resident_03、base_ta_resident_04），2 个明显错位键（r59_white_stone_cottage、base_r54_green_house），3 个覆盖偏低键（r59_flower_vine_cabin、r59_color_terrace、base_ta_resident_02）。每项附带正常住宅、旧 R73 叠层、新门洞遮罩、注视/流动层来源、门洞坐标、合成参考图。
5. **陶器店 SE 倒塌首帧**：当前 33 帧序列 / 2.9s / 648×648 / PPU 270 已接入，但首帧源受损候选被拒；给出一/二/中间/末帧，要求重绘受损后同步首帧并保持末帧=正式废墟。
6. **运行时圆点废墟**：全部来自 bakery / garden_cabin / stall 缺废墟；自然九日流程实测 FallbackRuinCount=19，高密度 5。

## 验收约束（外部提交时）

- 像素尺寸：正常/受损/废墟 1200×1200 RGBA straight alpha；对齐 anchor (600,1150)（左下原点 pivot 约 (0.5, 0.041667)）；倒塌帧 648×648 RGBA。
- 保持原资源路径、朝向和动画顺序；不得改正式正常图、目标占地、R12.1.2 美术验收标准或战斗数值。
- 静态重绘只允许等比缩放、平移、透明边清理与受损/废墟内容重绘；禁止烘焙棋盘格、白边、其他建筑碎片侵入邻格。
- R73 重绘保持 6 状态（warn/hit1/leak1/hit2/leak2/open）语义、watercolor 质感及与真实门洞/注视/流动坐标对齐。
- 提交时附原图 SHA-256 对照与变更说明；如需新候选命名，沿用原 `rid_o0/o1` 约定（o0→SE，o1→SW）。

## 说明与限制

- 本轮未修改、未覆盖任何正式美术、经济、战斗资源；仅整理返修输入。
- 运行截图来自 R12.1.2 Release 现有捕获，不能代替每项独立实机截图；R12.1.2 原交付包 `03_住宅开门与注视/` 提供 R73 对照图。
- 所有输入原图均复制进本包 `assets/`，不依赖本地 D 盘路径。
"""
(STAGE / "README.md").write_text(readme, encoding="utf-8")

# build zip
zip_path = STAGE / "R1213_external_art_inputs.zip"
files = []
for p in sorted(STAGE.rglob("*")):
    if p.is_file() and p.name not in ("MANIFEST.json", zip_path.name):
        files.append(p)
manifest = {"files": [{"path": p.relative_to(STAGE).as_posix(), "bytes": p.stat().st_size, "sha256": sha(p)} for p in files]}
json.dump(manifest, open(STAGE / "MANIFEST.json", "w", encoding="utf-8"), ensure_ascii=False, indent=2)
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for p in files:
        z.write(p, p.relative_to(STAGE).as_posix())
    z.write(STAGE / "MANIFEST.json", "MANIFEST.json")
print(json.dumps({
    "stage": str(STAGE), "zip": str(zip_path), "zip_bytes": zip_path.stat().st_size,
    "files_before_zip": len(files),
    "static": len(req_rows), "rejected": summary["static_rejected_rework_rows"], "missing_only": summary["static_missing_no_candidate_rows"],
    "r73": len(r73_rows), "anim": len(anim_rows), "ruin_fallback": len(ruin_fallback),
}, ensure_ascii=False, indent=2))
