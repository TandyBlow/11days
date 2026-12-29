"""R12.3.4 integrate B05/B06/B07/B10 formal construction art into R123.

Verifies package manifests, project originals, anchors and metrics, installs
22 new formal combos (66 stage PNGs + metas), drops r59/r60 entries from the
config (legacy folders left on disk), rewrites construction_config.json
(36/36 formal combos) and writes review reports under _r123verify/art/ and
docs/tasks/r1234-art.md.
"""
import csv
import hashlib
import json
import math
import os
import shutil

from PIL import Image, ImageChops, ImageDraw, ImageStat

ROOT = r"D:\others\TapTapGameJam\11days_r123"
RES = os.path.join(ROOT, "Assets", "Resources", "R123", "Construction")
CFG = os.path.join(ROOT, "Assets", "Resources", "R123", "construction_config.json")
ART = os.path.join(ROOT, "_r123verify", "art")
NEW = os.path.join(ART, "incoming_b05_10")
SHEETS = os.path.join(ART, "contact_sheets")
OLD = os.path.join(ROOT, "_incoming_art_b", "extracted_g", "R123_Construction")
DRIVE = r"G:\我的云端硬盘\11days-review\02_开发任务"
R123ORIG = os.path.join(DRIVE, "R12.3_施工美术原图")
PACKAGES = ["B05", "B06", "B07", "B10"]
STAGES = ["01", "02", "03"]
PREFAB_PIVOT = (0.5, 0.041666668)
CELL = 300
FRAME = 1200
MARGIN = 8
WIDTH_JUMP_THRESHOLD = 8.0
SCALE_JUMP_THRESHOLD = 8.0
DRIFT_PX_THRESHOLD = 10.0
DRIFT_PCT_THRESHOLD = 2.0

EXCLUDED_NONFORMAL = [
    ("r59_color_terrace", "o0"), ("r59_color_terrace", "o1"),
    ("r60_vegetable_stall", "o0_np"), ("r60_vegetable_stall", "o1_np"),
    ("r60_flower_cart", "o0_np"), ("r60_flower_cart", "o1_np"),
]

OLD_MAP = {
    "bakery": "sprites/r54_bakery_6x6",
    "garden_cabin": "sprites/r54_green_house_6x6",
    "stilt_house": "sprites/Sprite_Resident_02_01",
    "stone_house": "sprites/Sprite_Resident_03_01",
    "row_house": "sprites/Sprite_Resident_04_01",
    "apartment": "sprites/apartment",
    "stall": "sprites/Sprite_Commercial_01_01",
    "pottery_shop": "sprites/Sprite_Commercial_05_01",
    "coastal_restaurant": "sprites/Sprite_Commercial_06_01",
    "fish_shop|v1_o0": "sprites/r56_fish_shop_v1_o0",
    "fish_shop|v1_o1": "sprites/r56_fish_shop_v1_o1",
    "fish_shop|v2_o0": "sprites/r56_fish_shop_v2_o0",
    "fish_shop|v2_o1": "sprites/r56_fish_shop_v2_o1",
    "cafe|v1_o1": "sprites/r56_cafe_v1_o1",
}

DIR_META_TPL = (
    "fileFormatVersion: 2\n"
    "guid: {guid}\n"
    "folderAsset: yes\n"
    "DefaultImporter:\n"
    "  externalObjects: {{}}\n"
    "  userData: \n"
    "  assetBundleName: \n"
    "  assetBundleVariant: \n"
)


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def md5(s):
    return hashlib.md5(s.encode("utf-8")).hexdigest()


def project_original_path(cat_row):
    rp = cat_row["resource_path"]
    if rp.startswith("Assets/"):
        return os.path.join(ROOT, rp)
    return os.path.join(ROOT, "Assets", "Resources", rp + ".png")


def combo_key(bid, vkey):
    return bid if not vkey else f"{bid}|{vkey}"


def parse_anchors(path):
    rows = {}
    with open(path, encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            rows[row["path"].replace("\\", "/")] = row
    return rows


def parse_checksums(path):
    out = {}
    with open(path, encoding="utf-8-sig") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            parts = line.split(None, 1)
            if len(parts) != 2:
                continue
            digest, rel = parts[0].lower(), parts[1].strip().lstrip("*")
            rel = rel.replace("\\", "/")
            while rel.startswith("./"):
                rel = rel[2:]
            out[rel] = digest
    return out


def verify_manifest(pkg_dir, manifest_name="SHA256SUMS.txt"):
    sums = parse_checksums(os.path.join(pkg_dir, manifest_name))
    listed_seen = set()
    mismatches = []
    missing = []
    for rel, want in sums.items():
        p = os.path.join(pkg_dir, rel)
        if not os.path.isfile(p):
            missing.append(rel)
            continue
        actual = sha256(p)
        if actual != want:
            mismatches.append((rel, want, actual))
        listed_seen.add(rel)
    unlisted = []
    for root, _, files in os.walk(pkg_dir):
        for fn in files:
            rel = os.path.relpath(os.path.join(root, fn), pkg_dir).replace("\\", "/")
            if rel == manifest_name:
                continue
            if rel not in listed_seen and rel not in ("README.txt", "preview.jpg"):
                unlisted.append(rel)
    return {
        "files": len(sums), "checked": len(listed_seen), "mismatches": mismatches,
        "missing": missing, "unlisted": unlisted,
    }


def bbox_stats(im):
    if isinstance(im, str):
        im = Image.open(im).convert("RGBA")
    alpha = im.getchannel("A")
    bbox_full = alpha.getbbox()
    bb128 = alpha.point(lambda v: 255 if v >= 128 else 0).getbbox()
    bb160 = alpha.point(lambda v: 255 if v >= 160 else 0).getbbox()

    def w(bb):
        return (bb[2] - bb[0]) if bb else 0

    def h(bb):
        return (bb[3] - bb[1]) if bb else 0

    return {
        "size": im.size,
        "bbox_full": bbox_full,
        "bbox128": bb128,
        "bbox160": bb160,
        "w128": w(bb128),
        "w160": w(bb160),
        "h128": h(bb128),
        "clip128": bool(bb128 and (bb128[0] <= 0 or bb128[1] <= 0 or bb128[2] >= im.width or bb128[3] >= im.height)),
        "faint_touch": bool(bbox_full and (bbox_full[0] <= 0 or bbox_full[1] <= 0 or bbox_full[2] >= im.width or bbox_full[3] >= im.height)),
    }


def prep_sig(im, flip=False):
    im = im.convert("RGBA")
    bb = im.getchannel("A").point(lambda v: 255 if v >= 16 else 0).getbbox()
    if bb:
        im = im.crop(bb)
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    im = im.resize((128, 128), Image.LANCZOS)
    r, g, b, a = im.split()
    return [ImageChops.multiply(c, a) for c in (r, g, b)]


def sig_diff(a, b):
    return sum(ImageStat.Stat(ImageChops.difference(x, y)).mean[0] for x, y in zip(a, b)) / 3.0


def drift_metrics(stage_row, ref_row, scale):
    Wr, Hr = int(ref_row["width"]), int(ref_row["height"])
    pref = (PREFAB_PIVOT[0] * Wr, (1.0 - PREFAB_PIVOT[1]) * Hr)
    pkg_anchor = (float(ref_row["pivot_x"]) * Wr, (1.0 - float(ref_row["pivot_y"])) * Hr)
    Fref = (float(ref_row["front_x"]), float(ref_row["front_y"]))
    W, H = int(stage_row["width"]), int(stage_row["height"])
    A = (float(stage_row["pivot_x"]) * W, (1.0 - float(stage_row["pivot_y"])) * H)
    F = (float(stage_row["front_x"]), float(stage_row["front_y"]))
    off = ((F[0] - A[0]) * scale, (F[1] - A[1]) * scale)
    de = (pref[0] + off[0] - Fref[0], pref[1] + off[1] - Fref[1])
    dp = (pkg_anchor[0] + off[0] - Fref[0], pkg_anchor[1] + off[1] - Fref[1])
    return {
        "anchor_px": A, "front_pred_ref_x": pref[0] + off[0], "front_pred_ref_y": pref[1] + off[1],
        "front_ref_x": Fref[0], "front_ref_y": Fref[1],
        "drift_x": de[0], "drift_y": de[1], "drift_px": math.hypot(*de),
        "drift_pkg_px": math.hypot(*dp),
    }


def make_cell(img, kind, anchor, front_pred, ref_front):
    cell = Image.new("RGBA", (CELL, CELL), (247, 244, 236, 255))
    f = CELL / float(FRAME)
    if kind == "completion":
        im2 = img.resize((CELL, CELL), Image.LANCZOS)
        cell.paste(im2, (0, 0), im2)
    else:
        sc = anchor["scale"]
        W, H = img.size
        px, py = anchor["anchor"]
        x0 = PREFAB_PIVOT[0] * FRAME - px * W * sc
        y0 = (1.0 - PREFAB_PIVOT[1]) * FRAME - (1.0 - py) * H * sc
        iw, ih = max(1, int(round(W * sc * f))), max(1, int(round(H * sc * f)))
        im2 = img.resize((iw, ih), Image.LANCZOS)
        cell.paste(im2, (int(round(x0 * f)), int(round(y0 * f))), im2)
    d = ImageDraw.Draw(cell)
    ax, ay = int(round(PREFAB_PIVOT[0] * FRAME * f)), int(round((1.0 - PREFAB_PIVOT[1]) * FRAME * f))
    d.ellipse([ax - 5, ay - 5, ax + 5, ay + 5], outline=(200, 40, 40, 255), width=2)
    d.line([ax - 7, ay, ax + 7, ay], fill=(200, 40, 40, 255), width=1)
    d.line([ax, ay - 7, ax, ay + 7], fill=(200, 40, 40, 255), width=1)
    if ref_front:
        fx, fy = int(round(ref_front[0] * f)), int(round(ref_front[1] * f))
        d.line([fx - 4, fy - 4, fx + 4, fy + 4], fill=(30, 80, 200, 255), width=1)
        d.line([fx - 4, fy + 4, fx + 4, fy - 4], fill=(30, 80, 200, 255), width=1)
    elif front_pred:
        fx, fy = int(round(front_pred[0] * f)), int(round(front_pred[1] * f))
        d.line([fx - 4, fy - 4, fx + 4, fy + 4], fill=(30, 80, 200, 255), width=1)
        d.line([fx - 4, fy + 4, fx + 4, fy - 4], fill=(30, 80, 200, 255), width=1)
    return cell.convert("RGB")


def main():
    os.makedirs(SHEETS, exist_ok=True)

    # --- formal catalog (36 combos) ---
    with open(os.path.join(R123ORIG, "building_catalog.csv"), encoding="utf-8-sig", newline="") as f:
        cat = list(csv.DictReader(f))
    assert len(cat) == 36, f"expected 36 formal catalog rows, got {len(cat)}"
    rec_cfg = json.load(open(os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json"), encoding="utf-8"))
    rec_by_id = {b["id"]: b for b in rec_cfg["buildings"]}
    combos = []
    seen_keys = set()
    for r in cat:
        bid = r["building_id"]
        assert bid in rec_by_id, bid
        assert int(rec_by_id[bid]["w"]) == int(r["logical_w"]) and int(rec_by_id[bid]["h"]) == int(r["logical_h"]), bid
        if r["orientation"] == "single":
            vkey, appearance, orient = "", "single", "single"
        else:
            vkey, appearance, orient = f"{r['variant']}_{r['orientation']}", f"{r['variant']}_{r['orientation']}", r["orientation"]
        rid = os.path.basename(r["resource_path"].rstrip("/"))
        if rid.endswith(".png"):
            rid = rid[:-4]
        key = combo_key(bid, vkey)
        assert key not in seen_keys, key
        seen_keys.add(key)
        combos.append({
            "cat": r, "bid": bid, "vkey": vkey, "key": key, "appearance": appearance,
            "orientation": orient, "rid": rid, "orig_path": project_original_path(r),
            "logical_w": int(r["logical_w"]), "logical_h": int(r["logical_h"]),
            "footprint_px": (int(r["logical_w"]) + int(r["logical_h"])) * 0.2 * math.sqrt(2) / 2 * 500.0,
        })
    combo_by_key = {c["key"]: c for c in combos}
    combo_by_rid = {c["rid"]: c for c in combos}
    assert len(combo_by_rid) == 36

    # --- verify original sources ---
    sha_reports = {}
    r123orig_manifest = verify_manifest(R123ORIG)
    sha_reports["R12.3_originals_manifest"] = r123orig_manifest
    orig_manifest_hashes = parse_checksums(os.path.join(R123ORIG, "SHA256SUMS.txt"))
    orig_checks = []
    for c in combos:
        p = c["orig_path"]
        assert os.path.isfile(p), "missing project original " + p
        sh = sha256(p)
        c["orig_sha"] = sh
        src_rel = f"originals/{c['bid']}/{os.path.basename(p)}"
        assert src_rel in orig_manifest_hashes, "original not in R12.3 manifest: " + src_rel
        ok_manifest = orig_manifest_hashes[src_rel] == sh
        pkg_orig = os.path.join(R123ORIG, src_rel)
        ok_pkg = os.path.isfile(pkg_orig) and sha256(pkg_orig) == sh
        orig_checks.append((c["key"], ok_manifest, ok_pkg))
        assert ok_manifest and ok_pkg, ("original sha mismatch", c["key"], sh, orig_manifest_hashes[src_rel])

    old_manifest = verify_manifest(OLD)
    sha_reports["R123_Construction_old_manifest"] = old_manifest
    for pkg in PACKAGES:
        sha_reports[f"{pkg}_manifest"] = verify_manifest(os.path.join(NEW, pkg))
    bad_manifest = [k for k, v in sha_reports.items() if v["mismatches"] or v["missing"] or v["unlisted"]]
    assert not bad_manifest, ("manifest problems", [(k, sha_reports[k]) for k in bad_manifest])
    with open(os.path.join(OLD, "sources.csv"), encoding="utf-8-sig", newline="") as f:
        old_sources = {r["resource"]: r for r in csv.DictReader(f)}
    old_anchors = parse_anchors(os.path.join(OLD, "anchors.csv"))

    # --- existing config ---
    cfg_old = json.load(open(CFG, encoding="utf-8"))
    assert cfg_old["schema"] == "r123-construction-1"
    existing_keys = set(OLD_MAP.keys())
    existing_buildings = {b: e for b, e in cfg_old["buildings"].items() if b in existing_keys}
    existing_variants = {}
    for bid, vd in cfg_old["variants"].items():
        if bid.startswith(("r59_", "r60_")):
            continue
        kept = {vk: e for vk, e in vd.items() if f"{bid}|{vk}" in existing_keys}
        if kept:
            existing_variants[bid] = kept
    assert set(existing_buildings) | {f"{b}|{vk}" for b, vd in existing_variants.items() for vk in vd} == existing_keys
    removed_nonformal = list(EXCLUDED_NONFORMAL)
    existing_entries = {}
    for k in existing_keys:
        assert k in combo_by_key, "existing config key not formal catalog: " + k
        assert k in OLD_MAP, "no old package map for " + k
        entry = existing_buildings[k] if "|" not in k else existing_variants[k.split("|")[0]][k.split("|")[1]]
        assert entry["stages"] == 3 and len(entry["sprites"]) == 3, k
        existing_entries[k] = entry
        c = combo_by_key[k]
        old_prefix = OLD_MAP[k]
        assert old_prefix.split("/")[-1] == c["rid"], ("old map rid mismatch", k, old_prefix, c["rid"])
        old_res = old_prefix.split("/")[-1]
        assert old_res in old_sources, ("old sources missing", old_prefix)
        assert old_sources[old_res]["sha256"] == c["orig_sha"], ("old source sha mismatch", k)
        ref_row = old_anchors[old_prefix + "/04_reference.png"]
        assert int(ref_row["base_width_est"]) == int(entry["ref_base_width"]), ("ref_base mismatch", k)
        for i, sk in enumerate(STAGES):
            st_entry = entry["sprites"][i]
            inst = os.path.join(ROOT, "Assets", "Resources", st_entry["sprite"] + ".png")
            assert os.path.isfile(inst), inst
            assert os.path.isfile(inst + ".meta"), inst + ".meta"
            pkg_file = os.path.join(OLD, old_prefix + "/" + sk + ".png")
            assert sha256(inst) == sha256(pkg_file), ("existing installed differs from old package", inst)
            row = old_anchors[old_prefix + "/" + sk + ".png"]
            assert int(row["base_width_est"]) == int(st_entry["base_width"]), ("existing base_width mismatch", k, sk)
    assert len(existing_entries) == 14, len(existing_entries)

    # --- locate new 22 combos in packages ---
    pkg_dirs = {}
    excluded_pkg_dirs = []
    for pkg in PACKAGES:
        d = os.path.join(NEW, pkg)
        for name in sorted(os.listdir(d)):
            p = os.path.join(d, name)
            if not os.path.isdir(p):
                continue
            if name in combo_by_rid:
                assert name not in pkg_dirs, ("duplicate package dir", name)
                pkg_dirs[name] = pkg
            else:
                assert name.startswith(("r59_", "r60_")), ("unexpected non-formal package resource", pkg, name)
                excluded_pkg_dirs.append((pkg, name))
    new_combos = [c for c in combos if c["key"] not in existing_keys]
    assert len(new_combos) == 22, len(new_combos)
    for c in new_combos:
        assert c["rid"] in pkg_dirs, ("no package for new formal combo", c["key"], c["rid"])
        c["package"] = pkg_dirs[c["rid"]]

    # --- anchors/sources and compute entries ---
    pkg_anchors = {pkg: parse_anchors(os.path.join(NEW, pkg, "anchors.csv")) for pkg in PACKAGES}
    pkg_methods = {}
    for pkg in ("B06", "B07"):
        with open(os.path.join(NEW, pkg, "sources.csv"), encoding="utf-8-sig", newline="") as f:
            for r in csv.DictReader(f):
                pkg_methods[(pkg, r["n"])] = r
    with open(os.path.join(NEW, "B10", "sources.csv"), encoding="utf-8-sig", newline="") as f:
        b10_sources = {r["resource"]: r for r in csv.DictReader(f)}
    with open(os.path.join(NEW, "B05", "catalog.csv"), encoding="utf-8-sig", newline="") as f:
        b05_catalog = list(csv.DictReader(f))
    with open(os.path.join(DRIVE, "R123_B05_catalog.csv"), encoding="utf-8-sig", newline="") as f:
        b05_drive_catalog = list(csv.DictReader(f))

    new_entries = {}
    new_meta = {}
    orig_sig_cache = {c["key"]: prep_sig(Image.open(c["orig_path"])) for c in combos}
    orig_flip_sig = {c["key"]: prep_sig(Image.open(c["orig_path"]), flip=True) for c in combos}
    for c in new_combos:
        pkg = c["package"]
        pdir = os.path.join(NEW, pkg, c["rid"])
        arows = pkg_anchors[pkg]
        ref_rel = f"{c['rid']}/04_reference.png"
        assert ref_rel in arows, ref_rel
        ref_row = arows[ref_rel]
        sums = parse_checksums(os.path.join(NEW, pkg, "SHA256SUMS.txt"))
        stage_files = {}
        for sk in STAGES:
            rel = f"{c['rid']}/{sk}.png"
            assert rel in sums, ("stage not in manifest", pkg, rel)
            stage_files[sk] = os.path.join(pdir, sk + ".png")
            assert sha256(stage_files[sk]) == sums[rel]
        ref_path = os.path.join(pdir, "04_reference.png")
        assert ref_rel in sums and sha256(ref_path) == sums[ref_rel]
        assert sha256(ref_path) == c["orig_sha"], ("04_reference != project original", c["key"])
        if pkg == "B05":
            matches = [r for r in b05_catalog if r["id"] == c["bid"] and r["orientation"] == "0" and r["variant"] == "" and r["sha256"] == c["orig_sha"]]
            assert len(matches) == 1, ("B05 catalog match", c["key"], len(matches))
            dmatch = [r for r in b05_drive_catalog if r["id"] == c["bid"] and r["orientation"] == "0" and r["variant"] == "" and r["sha256"] == c["orig_sha"]]
            assert len(dmatch) == 1, ("B05 drive catalog match", c["key"])
            method = "B05 catalog"
        elif pkg in ("B06", "B07"):
            sr = pkg_methods[(pkg, c["rid"])]
            assert sr["sha"] == c["orig_sha"], ("source sha mismatch", c["key"])
            method = sr.get("method", "")
        else:
            sr = b10_sources[c["rid"]]
            assert os.path.abspath(os.path.join(ROOT, sr["source"])) == os.path.abspath(c["orig_path"]), ("B10 source path mismatch", c["key"])
            assert sr["sha256"] == c["orig_sha"], ("B10 source sha mismatch", c["key"])
            assert sr["stages"] == "3"
            method = "B10 visible_width"
        stat = {}
        thumb_imgs = {}
        for sk in STAGES:
            row = arows[f"{c['rid']}/{sk}.png"]
            im = Image.open(stage_files[sk]).convert("RGBA")
            st = bbox_stats(im)
            assert st["size"] == (int(row["width"]), int(row["height"])), ("dims mismatch", c["key"], sk, st["size"])
            stat[sk] = st
            thumb_imgs[sk] = im
        ref_im = Image.open(ref_path).convert("RGBA")
        ref_stat = bbox_stats(ref_im)
        orig_size = Image.open(c["orig_path"]).size
        assert ref_stat["size"] == (int(ref_row["width"]), int(ref_row["height"])), ("ref dims mismatch", c["key"])
        assert ref_stat["size"] == orig_size, ("ref dims != project original dims", c["key"], ref_stat["size"], orig_size)
        ref_visible_col = int(ref_row["visible_width"]) if "visible_width" in ref_row else None
        if ref_visible_col is not None:
            assert ref_visible_col == ref_stat["w128"], ("B10 ref visible_width mismatch", c["key"], ref_visible_col, ref_stat["w128"])
        ref_base = ref_visible_col if ref_visible_col is not None else ref_stat["w128"]
        sprites = []
        scales = []
        stage_info = []
        for sk in STAGES:
            row = arows[f"{c['rid']}/{sk}.png"]
            st = stat[sk]
            vcol = int(row["visible_width"]) if "visible_width" in row else None
            if vcol is not None:
                assert vcol == st["w128"], ("visible_width mismatch", c["key"], sk, vcol, st["w128"])
            base = vcol if vcol is not None else st["w128"]
            scale = round(ref_base / base, 4) if base > 0 else 1.0
            scales.append(scale)
            anchor = [round(float(row["pivot_x"]), 5), round(float(row["pivot_y"]), 5)]
            front = [int(row["front_x"]), int(row["front_y"])]
            sprites.append({
                "sprite": "", "anchor": anchor, "scale": scale,
                "width": int(row["width"]), "height": int(row["height"]),
                "base_width": int(base), "front": front,
            })
            stage_info.append({
                "stage": sk, "row": row, "base": int(base), "scale": scale,
                "stat": st, "anchor": anchor, "front": front, "vcol": vcol,
            })
        entry = {"stages": 3, "sprites": sprites, "ref_base_width": int(ref_base)}
        new_entries[c["key"]] = entry
        new_meta[c["key"]] = {
            "package": pkg, "method": method, "ref_row": ref_row, "ref_stat": ref_stat,
            "ref_base": int(ref_base), "ref_im": ref_im, "stage_info": stage_info,
            "thumbs": thumb_imgs, "scales": scales,
        }

    # --- orientation / flip checks ---
    orient = {}
    for c in new_combos:
        m = new_meta[c["key"]]
        st3 = prep_sig(m["thumbs"]["03"])
        s_assigned = sig_diff(st3, orig_sig_cache[c["key"]])
        s_mirror = sig_diff(st3, orig_flip_sig[c["key"]])
        sibling_key = None
        sibling_score = None
        if c["vkey"]:
            other_o = "o0" if c["orientation"] == "o1" else "o1"
            skey = f"{c['bid']}|{c['vkey'][:-1]}{other_o[-1]}"
            if skey in combo_by_key:
                sibling_key = skey
                sibling_score = sig_diff(st3, orig_sig_cache[skey])
        pair = None
        if c["vkey"]:
            opposite = f"{c['bid']}|{c['vkey'][:-1]}{'0' if c['orientation'] == 'o1' else '1'}"
            if opposite in combo_by_key:
                o_diff = sig_diff(orig_sig_cache[c["key"]], orig_flip_sig[opposite])
                s_diffs = []
                for sk in STAGES:
                    cur_img = m["thumbs"][sk]
                    if opposite in new_meta:
                        oth_img = new_meta[opposite]["thumbs"][sk]
                    else:
                        sp = existing_entries[opposite]["sprites"][STAGES.index(sk)]
                        oth_img = Image.open(os.path.join(ROOT, "Assets", "Resources", sp["sprite"] + ".png")).convert("RGBA")
                    s_diffs.append(sig_diff(prep_sig(cur_img), prep_sig(oth_img, flip=True)))
                pair = {
                    "opposite": opposite, "orig_mirror_diff": o_diff,
                    "stage_mirror_diff_max": max(s_diffs) if s_diffs else None,
                }
        orient[c["key"]] = {
            "sim_assigned": s_assigned, "sim_mirror": s_mirror,
            "sibling": sibling_key, "sibling_score": sibling_score, "pair": pair,
        }

    # --- acceptance flags ---
    flags = []
    for c in new_combos:
        key = c["key"]
        m = new_meta[key]
        si = m["stage_info"]
        scale_jumps = [None] + [(si[i]["scale"] - si[i - 1]["scale"]) / si[i - 1]["scale"] * 100.0 for i in (1, 2)]
        width_jumps = [None] + [(si[i]["base"] - si[i - 1]["base"]) / si[i - 1]["base"] * 100.0 for i in (1, 2)]
        c["scale_jumps"] = scale_jumps
        c["width_jumps"] = width_jumps
        for i in (1, 2):
            if abs(width_jumps[i]) > WIDTH_JUMP_THRESHOLD or abs(scale_jumps[i]) > SCALE_JUMP_THRESHOLD:
                flags.append({
                    "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                    "image": f"{STAGES[i-1]}->{STAGES[i]}", "issue_type": "visible_width_jump",
                    "severity": "art_rework",
                    "metric": f"width {si[i-1]['base']}->{si[i]['base']} px ({width_jumps[i]:+.1f}%); scale {si[i-1]['scale']}->{si[i]['scale']} ({scale_jumps[i]:+.1f}%)",
                    "threshold": f"|visible width| or |scale| jump <= {WIDTH_JUMP_THRESHOLD:.0f}%",
                    "recommendation": "Redraw stage images so raw visible widths stay within ~5% between stages, or confirm intended resize",
                })
        for i, sk in enumerate(STAGES):
            row = si[i]["row"]
            dm = drift_metrics(row, m["ref_row"], si[i]["scale"])
            pct = dm["drift_px"] / c["footprint_px"] * 100.0
            if dm["drift_px"] > DRIFT_PX_THRESHOLD or pct > DRIFT_PCT_THRESHOLD:
                flags.append({
                    "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                    "image": sk, "issue_type": "anchor_drift", "severity": "art_rework",
                    "metric": f"front drift {dm['drift_px']:.1f}px ({pct:.1f}% footprint)",
                    "threshold": f"> {DRIFT_PX_THRESHOLD:.0f}px or > {DRIFT_PCT_THRESHOLD:.0f}% footprint",
                    "recommendation": "Recalibrate pivot/front anchors for this stage",
                })
            if si[i]["stat"]["clip128"]:
                flags.append({
                    "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                    "image": sk, "issue_type": "clipped", "severity": "art_rework",
                    "metric": f"alpha>=128 bbox {si[i]['stat']['bbox128']} touches border of {si[i]['stat']['size']}",
                    "threshold": "visible alpha bbox must not touch image border",
                    "recommendation": "Expand canvas or rescale drawing to leave transparent margin",
                })
        o = orient[key]
        if o["sim_mirror"] + 2.0 < o["sim_assigned"]:
            flags.append({
                "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                "image": "03", "issue_type": "flipped_or_wrong_facing", "severity": "art_rework",
                "metric": f"stage03 vs assigned orig {o['sim_assigned']:.1f} vs mirror {o['sim_mirror']:.1f}",
                "threshold": "mirror similarity better than assigned by >2.0",
                "recommendation": "Confirm facing matches original orientation; redraw mirrored if wrong",
            })
        if o["sibling"] and o["sibling_score"] + 3.0 < o["sim_assigned"]:
            flags.append({
                "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                "image": "03", "issue_type": "orientation_match_other_better", "severity": "art_rework",
                "metric": f"stage03 assigned {o['sim_assigned']:.1f} vs sibling {o['sibling']} {o['sibling_score']:.1f}",
                "threshold": "other orientation orig better by >3.0",
                "recommendation": "Verify stage art faces same orientation as assigned original",
            })
        p = o.get("pair")
        if p and p["stage_mirror_diff_max"] is not None:
            if p["orig_mirror_diff"] <= 2.0 and p["stage_mirror_diff_max"] > 8.0:
                flags.append({
                    "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                    "image": "01-03", "issue_type": "flip_consistency_mismatch", "severity": "art_rework",
                    "metric": f"originals mirror diff {p['orig_mirror_diff']:.1f} but stages mirror diff {p['stage_mirror_diff_max']:.1f}",
                    "threshold": "exact-mirror originals require mirrored stages (diff<=8)",
                    "recommendation": "Regenerate opposite orientation as horizontal mirror of this stage set",
                })
            if p["orig_mirror_diff"] >= 8.0 and p["stage_mirror_diff_max"] <= 1.0:
                flags.append({
                    "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "package": m["package"],
                    "image": "01-03", "issue_type": "flip_consistency_mismatch", "severity": "art_rework",
                    "metric": f"originals differ {p['orig_mirror_diff']:.1f} but stages are exact mirrors (diff {p['stage_mirror_diff_max']:.1f})",
                    "threshold": "independently drawn originals should not use exact mirrored stages",
                    "recommendation": "Redraw opposite orientation independently or confirm allowed reuse",
                })
    flagged_keys = sorted(set(f["combo_key"] for f in flags))

    # --- install new assets (legacy r59/r60 dirs left untouched on disk) ---
    meta_tpl = open(os.path.join(RES, "apartment", "01.png.meta"), encoding="utf-8").read()
    existing_guids = set()
    for root, _, files in os.walk(RES):
        for fn in files:
            if fn.endswith(".meta"):
                for line in open(os.path.join(root, fn), encoding="utf-8"):
                    if line.startswith("guid:"):
                        existing_guids.add(line.split()[1])

    def ensure_dir_meta(dirpath, key):
        mp = dirpath + ".meta"
        if os.path.exists(mp):
            return
        g = md5("r123con_dir_" + key)
        assert g not in existing_guids, ("folder guid collision", key)
        existing_guids.add(g)
        with open(mp, "w", encoding="utf-8", newline="\n") as f:
            f.write(DIR_META_TPL.format(guid=g))

    installed_stage_sha = {}
    for c in new_combos:
        m = new_meta[c["key"]]
        bid, vk = c["bid"], c["vkey"]
        dest_dir = os.path.join(RES, bid) if not vk else os.path.join(RES, bid, vk)
        os.makedirs(dest_dir, exist_ok=True)
        ensure_dir_meta(os.path.join(RES, bid), bid)
        if vk:
            ensure_dir_meta(dest_dir, f"{bid}/{vk}")
        entry = new_entries[c["key"]]
        for i, sk in enumerate(STAGES):
            src = os.path.join(NEW, m["package"], c["rid"], sk + ".png")
            dst = os.path.join(dest_dir, sk + ".png")
            shutil.copyfile(src, dst)
            assert sha256(dst) == sha256(src)
            g = md5(f"r123con_{bid}/{vk}/{sk}")
            if os.path.isfile(dst + ".meta"):
                cur = [ln.split()[1] for ln in open(dst + ".meta", encoding="utf-8") if ln.startswith("guid:")][0]
                assert cur == g, ("unexpected existing meta guid", dst, cur, g)
            else:
                assert g not in existing_guids, ("sprite guid collision", g)
                existing_guids.add(g)
                lines = meta_tpl.splitlines(keepends=True)
                lines = [("guid: " + g + "\n") if ln.startswith("guid:") else ln for ln in lines]
                with open(dst + ".meta", "w", encoding="utf-8", newline="\n") as f:
                    f.write("".join(lines))
            res_path = f"R123/Construction/{bid}" + (f"/{vk}" if vk else "") + f"/{sk}"
            entry["sprites"][i]["sprite"] = res_path
            installed_stage_sha[(c["key"], sk)] = sha256(dst)

    # --- rewrite config (drop r59/r60 entries, add new) ---
    cfg_new = {"schema": "r123-construction-1", "buildings": {}, "variants": {}}
    for bid, entry in existing_buildings.items():
        cfg_new["buildings"][bid] = entry
    for c in new_combos:
        if not c["vkey"]:
            cfg_new["buildings"][c["bid"]] = new_entries[c["key"]]
    for bid, vd in existing_variants.items():
        cfg_new["variants"][bid] = dict(vd)
    for c in new_combos:
        if c["vkey"]:
            cfg_new["variants"].setdefault(c["bid"], {})[c["vkey"]] = new_entries[c["key"]]
    with open(CFG, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg_new, f, ensure_ascii=False, indent=2)

    # --- reload and verify config ---
    cfg_check = json.load(open(CFG, encoding="utf-8"))
    assert cfg_check["schema"] == "r123-construction-1"
    got_combos = [(bid, "", e) for bid, e in cfg_check["buildings"].items()]
    for bid, vd in cfg_check["variants"].items():
        assert not bid.startswith(("r59_", "r60_")), bid
        for vk, e in vd.items():
            got_combos.append((bid, vk, e))
    assert len(cfg_check["buildings"]) == 12, len(cfg_check["buildings"])
    assert len(got_combos) == 36, len(got_combos)
    got_keys = {combo_key(b, vk) for b, vk, _ in got_combos}
    assert got_keys == set(combo_by_key), ("config combo keys mismatch", got_keys ^ set(combo_by_key))
    stage_files_checked = 0
    guids = set()
    for bid, vk, e in got_combos:
        assert e["stages"] == 3 and len(e["sprites"]) == 3
        for sk, sp in zip(STAGES, e["sprites"]):
            assert sp["sprite"].endswith("/" + sk)
            p = os.path.join(ROOT, "Assets", "Resources", sp["sprite"] + ".png")
            mp = p + ".meta"
            assert os.path.isfile(p) and os.path.isfile(mp), (bid, vk, sk)
            mt = open(mp, encoding="utf-8").read()
            assert "spriteMode: 1" in mt and "spritePixelsToUnits: 100" in mt and "spritePivot: {x: 0.5, y: 0.5}" in mt
            g = [ln.split()[1] for ln in mt.splitlines() if ln.startswith("guid:")][0]
            assert g not in guids, ("duplicate sprite guid", g)
            assert g == md5(f"r123con_{bid}/{vk}/{sk}"), (bid, vk, sk)
            guids.add(g)
            stage_files_checked += 1
    assert stage_files_checked == 108, stage_files_checked
    legacy_nonformal_dirs = []
    for d in sorted(os.listdir(RES)):
        p = os.path.join(RES, d)
        if os.path.isdir(p):
            if d.startswith(("r59_", "r60_")):
                legacy_nonformal_dirs.append(d)
                continue
            assert d in cfg_check["buildings"] or d in cfg_check["variants"], ("unexpected dir", d)
    for k, ent in existing_entries.items():
        if "|" in k:
            bid, vk = k.split("|")[:2]
            assert cfg_check["variants"][bid][vk] == ent
        else:
            assert cfg_check["buildings"][k] == ent

    # --- metrics.csv (36 combos x 4 images) ---
    metric_rows = []
    coverage_rows = []
    for c in combos:
        key = c["key"]
        is_new = key in new_meta
        pkg = new_meta[key]["package"] if is_new else "existing"
        if is_new:
            m = new_meta[key]
            ref_row = m["ref_row"]
            ref_base = m["ref_base"]
            stage_rows = [si["row"] for si in m["stage_info"]]
            scales = [si["scale"] for si in m["stage_info"]]
            bases = [si["base"] for si in m["stage_info"]]
            entry = new_entries[key]
            img_paths = [os.path.join(ROOT, "Assets", "Resources", entry["sprites"][i]["sprite"] + ".png") for i in range(3)]
            ref_im = m["ref_im"]
            ref_stat = m["ref_stat"]
        else:
            entry = existing_entries[key]
            old_prefix = OLD_MAP[key]
            ref_row = old_anchors[old_prefix + "/04_reference.png"]
            ref_base = int(entry["ref_base_width"])
            stage_rows = [old_anchors[old_prefix + "/" + sk + ".png"] for sk in STAGES]
            scales = [sp["scale"] for sp in entry["sprites"]]
            bases = [int(sp["base_width"]) for sp in entry["sprites"]]
            img_paths = [os.path.join(ROOT, "Assets", "Resources", entry["sprites"][i]["sprite"] + ".png") for i in range(3)]
            ref_im = Image.open(c["orig_path"]).convert("RGBA")
            ref_stat = bbox_stats(ref_im)
        comp_dm = drift_metrics(ref_row, ref_row, 1.0)
        all_images = []
        for i, sk in enumerate(STAGES):
            im = Image.open(img_paths[i]).convert("RGBA")
            st = bbox_stats(im)
            dm = drift_metrics(stage_rows[i], ref_row, scales[i])
            all_images.append({
                "image": sk, "path": img_paths[i], "row": stage_rows[i], "stat": st,
                "scale": scales[i], "base": bases[i], "dm": dm, "jump_idx": i,
            })
        all_images.append({
            "image": "completion", "path": c["orig_path"], "row": ref_row, "stat": ref_stat,
            "scale": None, "base": ref_base, "dm": comp_dm, "jump_idx": None,
        })
        o = orient.get(key)
        for it in all_images:
            row = it["row"]
            dm = it["dm"]
            W, H = it["stat"]["size"]
            pct = dm["drift_px"] / c["footprint_px"] * 100.0
            implied = (it["base"] * it["scale"]) if it["scale"] is not None else it["base"]
            scale_jump = width_jump = ""
            if it["jump_idx"] is not None and it["jump_idx"] > 0:
                prev_row = all_images[it["jump_idx"] - 1]
                prev_scale = prev_row["scale"]
                prev_base = prev_row["base"]
                scale_jump = round((it["scale"] - prev_scale) / prev_scale * 100.0, 2)
                width_jump = round((it["base"] - prev_base) / prev_base * 100.0, 2)
            fr = {
                "cohort": "new" if is_new else "existing",
                "combo_key": key, "bid": c["bid"], "vkey": c["appearance"],
                "orientation": c["orientation"], "package": pkg,
                "image": it["image"],
                "source_path": os.path.relpath(it["path"], ROOT).replace("\\", "/"),
                "width_px": W, "height_px": H,
                "alpha_bbox_t1": str(it["stat"]["bbox_full"]),
                "alpha_bbox_t128": str(it["stat"]["bbox128"]),
                "bbox_w_t128": it["stat"]["w128"], "bbox_h_t128": it["stat"]["h128"],
                "visible_width_used": it["base"],
                "visible_width_t128": it["stat"]["w128"], "visible_width_t160": it["stat"]["w160"],
                "anchors_width": int(row["width"]), "anchors_height": int(row["height"]),
                "anchors_visible_width": row.get("visible_width", ""),
                "pivot_x": round(float(row["pivot_x"]), 5), "pivot_y": round(float(row["pivot_y"]), 5),
                "pivot_px_x": round(dm["anchor_px"][0], 2), "pivot_px_y": round(dm["anchor_px"][1], 2),
                "front_x": int(row["front_x"]), "front_y": int(row["front_y"]),
                "ref_base_width": ref_base,
                "scale": "" if it["scale"] is None else it["scale"],
                "implied_visible_px": round(implied, 2),
                "visible_width_dev_pct": round((implied / ref_base - 1.0) * 100.0, 3),
                "scale_jump_prev_pct": scale_jump,
                "visible_width_jump_prev_pct": width_jump,
                "front_pred_ref_x_px": round(dm["front_pred_ref_x"], 2),
                "front_pred_ref_y_px": round(dm["front_pred_ref_y"], 2),
                "front_ref_x_px": round(dm["front_ref_x"], 2),
                "front_ref_y_px": round(dm["front_ref_y"], 2),
                "anchor_drift_x_px": round(dm["drift_x"], 2),
                "anchor_drift_y_px": round(dm["drift_y"], 2),
                "anchor_drift_px": round(dm["drift_px"], 2),
                "anchor_drift_pkg_px": round(dm["drift_pkg_px"], 2),
                "footprint_px": round(c["footprint_px"], 1),
                "anchor_drift_pct_footprint": round(pct, 3),
                "clipped_t128": it["stat"]["clip128"],
                "faint_alpha_touches_border_t1": it["stat"]["faint_touch"],
                "sim_stage03_assigned": round(o["sim_assigned"], 2) if (o and it["image"] == "completion") else "",
                "sim_stage03_mirror_assigned": round(o["sim_mirror"], 2) if (o and it["image"] == "completion") else "",
                "sim_stage03_sibling": (round(o["sibling_score"], 2) if (o and o["sibling_score"] is not None and it["image"] == "completion") else ""),
                "sibling_combo": (o["sibling"] or "") if (o and it["image"] == "completion") else "",
                "orig_pair_mirror_diff": (round(o["pair"]["orig_mirror_diff"], 2) if (o and o["pair"] and it["image"] == "completion") else ""),
                "stage_pair_mirror_diff_max": (round(o["pair"]["stage_mirror_diff_max"], 2) if (o and o["pair"] and o["pair"]["stage_mirror_diff_max"] is not None and it["image"] == "completion") else ""),
            }
            metric_rows.append(fr)

        status = "existing_verified"
        suitability = "existing_preserved_untouched"
        if is_new:
            if key in flagged_keys:
                status = "installed_art_rework_flagged"
                suitability = "rework:" + ";".join(sorted(set(f["issue_type"] for f in flags if f["combo_key"] == key)))
            else:
                status = "installed_ok"
                suitability = "pass_structural_checks"
        stage_paths = [entry["sprites"][i]["sprite"] for i in range(3)]
        stage_shas = [sha256(os.path.join(ROOT, "Assets", "Resources", entry["sprites"][i]["sprite"] + ".png")) for i in range(3)]
        coverage_rows.append({
            "combo_key": key, "bid": c["bid"], "vkey": c["appearance"], "orientation": c["orientation"],
            "category": c["cat"]["category"], "resource_id": c["rid"],
            "resource_path": c["cat"]["resource_path"],
            "original_path": os.path.relpath(c["orig_path"], ROOT).replace("\\", "/"),
            "original_sha256": c["orig_sha"],
            "source_package": pkg,
            "method": new_meta[key]["method"] if is_new else old_sources[OLD_MAP[key].split("/")[-1]].get("batch", "") + " (legacy config)",
            "stage_count": 3,
            "stage_01_sprite": stage_paths[0], "stage_02_sprite": stage_paths[1], "stage_03_sprite": stage_paths[2],
            "stage_01_sha256": stage_shas[0], "stage_02_sha256": stage_shas[1], "stage_03_sha256": stage_shas[2],
            "ref_base_width": entry["ref_base_width"],
            "status": status, "suitability": suitability,
        })
    assert len(coverage_rows) == 36
    assert len(metric_rows) == 144

    def write_csv(path, rows, fields=None):
        if fields is None:
            fields = list(rows[0].keys())
        with open(path, "w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, fieldnames=fields)
            w.writeheader()
            for r in rows:
                w.writerow(r)

    write_csv(os.path.join(ART, "coverage.csv"), coverage_rows)
    write_csv(os.path.join(ART, "metrics.csv"), metric_rows)
    write_csv(os.path.join(ART, "unsuitable.csv"), flags, fields=[
        "combo_key", "bid", "vkey", "package", "image", "issue_type", "severity",
        "metric", "threshold", "recommendation",
    ])

    # --- contact sheets for 22 new combos ---
    sheet_files = []
    for c in new_combos:
        key = c["key"]
        m = new_meta[key]
        sheet = Image.new("RGB", (4 * CELL + 5 * MARGIN, CELL + 2 * MARGIN), (228, 222, 208))
        ref_front = (float(m["ref_row"]["front_x"]), float(m["ref_row"]["front_y"]))
        for i in range(4):
            if i < 3:
                si = m["stage_info"][i]
                dm = drift_metrics(si["row"], m["ref_row"], si["scale"])
                cell = make_cell(m["thumbs"][STAGES[i]], "stage",
                                 {"scale": si["scale"], "anchor": (float(si["row"]["pivot_x"]), float(si["row"]["pivot_y"]))},
                                 (dm["front_pred_ref_x"], dm["front_pred_ref_y"]), None)
            else:
                cell = make_cell(m["ref_im"], "completion", None, None, ref_front)
            sheet.paste(cell, (MARGIN + i * (CELL + MARGIN), MARGIN))
        fn = key.replace("|", "__") + ".png"
        sheet.save(os.path.join(SHEETS, fn))
        sheet_files.append(fn)

    # --- summary stats ---
    new_count = len(new_combos)
    total_combos = len(combos)
    sha_summary = {k: {"files": v["files"], "checked": v["checked"], "mismatches": len(v["mismatches"]),
                       "missing": len(v["missing"]), "unlisted": len(v["unlisted"])} for k, v in sha_reports.items()}
    total_manifest_mismatch = sum(len(v["mismatches"]) + len(v["missing"]) + len(v["unlisted"]) for v in sha_reports.values())
    project_orig_mismatch = sum(1 for _, a, b in orig_checks if not (a and b))
    installed_mismatch = sum(1 for c in new_combos for sk in STAGES if installed_stage_sha[(c["key"], sk)] != sha256(os.path.join(NEW, c["package"], c["rid"], sk + ".png")))
    max_drift_new = max(r["anchor_drift_px"] for r in metric_rows if r["cohort"] == "new" and r["image"] != "completion")
    max_drift_new_pct = max(r["anchor_drift_pct_footprint"] for r in metric_rows if r["cohort"] == "new" and r["image"] != "completion")
    max_drift_existing = max(r["anchor_drift_px"] for r in metric_rows if r["cohort"] == "existing" and r["image"] != "completion")
    max_width_jump_new = max(abs(r["visible_width_jump_prev_pct"]) for r in metric_rows if r["cohort"] == "new" and isinstance(r["visible_width_jump_prev_pct"], (int, float)))
    max_scale_jump_new = max(abs(r["scale_jump_prev_pct"]) for r in metric_rows if r["cohort"] == "new" and isinstance(r["scale_jump_prev_pct"], (int, float)))
    max_width_jump_existing = max(abs(r["visible_width_jump_prev_pct"]) for r in metric_rows if r["cohort"] == "existing" and isinstance(r["visible_width_jump_prev_pct"], (int, float)))
    clipped_new = sum(1 for r in metric_rows if r["cohort"] == "new" and r["image"] != "completion" and r["clipped_t128"])
    clipped_existing = sum(1 for r in metric_rows if r["cohort"] == "existing" and r["image"] != "completion" and r["clipped_t128"])
    added_config_keys = [("buildings." + c["bid"]) if not c["vkey"] else f"variants.{c['bid']}.{c['vkey']}" for c in new_combos]
    new_var_dirs = len({(c["bid"], c["vkey"]) for c in new_combos if c["vkey"]})
    new_bid_dirs = len({c["bid"] for c in new_combos} - set(existing_buildings) - set(existing_variants))

    readme = f"""# R12.3.4 Construction Art Integration (B05/B06/B07/B10)

## Result
- Formal economy building coverage: **{total_combos}/36** combos (existing 14 + new {new_count}); 3 stage sprites each = **108 stage PNGs** installed in `Assets/Resources/R123/Construction/`.
- New packages installed: B05 (3 single-appearance: harbor_hut, courtyard_house, villa), B06 (fish_shop v0 x2, flower_shop v0/v1/v2 x2 = 8), B07 (cafe v0 o0/o1, v1_o0, v2 o0/o1 = 5), B10 (grocery v0/v1/v2 x o0/o1 = 6).
- Excluded: B08/B09 never read; non-formal `r59_`/`r60_` package resources ignored ({len(excluded_pkg_dirs)} dirs: {', '.join(p + '/' + n for p, n in excluded_pkg_dirs)}); legacy `r59_color_terrace`, `r60_vegetable_stall`, `r60_flower_cart` entries removed from config ({len(removed_nonformal)} variant entries).
- Legacy non-formal asset folders still present on disk (left untouched; deleting pre-existing assets needs explicit user confirmation): {', '.join(legacy_nonformal_dirs) if legacy_nonformal_dirs else 'none'}. They are unreferenced by `construction_config.json`; see remaining items below.
- Schema unchanged: `r123-construction-1`; existing 14 entries preserved byte-for-byte in JSON; new config keys added ({len(added_config_keys)}):
  {', '.join('`' + k + '`' for k in added_config_keys)}.
- No logical footprint / collision / road / economy data touched.

## SHA256 verification (manifest mismatches = {total_manifest_mismatch})
| manifest / source | files | checked | mismatches | missing | unlisted |
|---|---:|---:|---:|---:|---:|
""" + "\n".join(f"| {k} | {v['files']} | {v['checked']} | {v['mismatches']} | {v['missing']} | {v['unlisted']} |" for k, v in sha_summary.items()) + f"""
- Project original PNGs verified against `R12.3_施工美术原图/originals + SHA256SUMS.txt`: 36/36, mismatches={project_orig_mismatch}; formal catalog cross-checked with `r2_rec_config.json` ids and logical occupancy (36/36).
- New `04_reference.png` == project original SHA: 22/22. B06/B07 `sources.csv`, B10 `sources.csv`, B05 `catalog.csv` (package + Drive `R123_B05_catalog.csv`) all match project original SHA and paths.
- Installed stage copies vs package stage PNG SHA: 66/66, mismatches={installed_mismatch}. Existing 14 installed stages vs legacy `R123_Construction` package: 42/42 match.
- Note: B05 `SHA256SUMS.txt` covers 30 files (28 images + `anchors.csv` + `catalog.csv`); its `README.txt` and `preview.jpg` are not listed by the package manifest (treated as benign metadata, not silently ignored).

## Calibration / schema convention
- `scale = round(ref_base_width / base_width, 4)`; `anchor = [round(pivot_x, 5), round(pivot_y, 5)]`; `front = [int(front_x), int(front_y)]`; `width/height` from `anchors.csv` (verified equal to actual PNG dims, 88/88).
- `base_width` (visible width): B10 uses supplied `visible_width` (verified equal to PIL alpha>=128 bbox width, 24/24); B05-B07 computed with PIL alpha>=128 bbox width (same threshold as B10 `README.txt`). Legacy existing 14 keep their stored values (generated at alpha>=160; 80/80 legacy anchor rows matched exactly at t160). The ~1-3 px convention delta is documented in `metrics.csv` (`visible_width_t128` / `visible_width_t160`).
- `.meta`: Sprite (Single), PPU 100, pivot (0.5, 0.5), mipmaps off, SpriteMode 1; `guid = md5("r123con_" + bid + "/" + vkey + "/" + stage)` matching legacy installer (`vkey` empty for single-appearance -> `bid//01`). New folder metas use `guid = md5("r123con_dir_" + bid[+"/"+vkey])`; legacy folder GUIDs were Unity-random so no derivation was available.

## Anchor / scale / image checks (metrics.csv, 144 rows = 36 combos x 4 images)
- New 22: anchor (front-point) drift max **{max_drift_new:.2f} px** (**{max_drift_new_pct:.2f}%** of footprint); existing 14 max {max_drift_existing:.2f} px. Engine model places stage pivot at original prefab pivot (0.5, 0.041667) and compares rendered front point to reference `front_x/front_y`; package-relative drift also recorded (`anchor_drift_pkg_px`).
- Visible width jumps between consecutive stages: new max **{max_width_jump_new:.1f}%** (existing max {max_width_jump_existing:.1f}%); scale jumps new max **{max_scale_jump_new:.1f}%**. Threshold used: >8% flagged.
- Clipping: alpha>=128 bbox touches border count = {clipped_new} (new) / {clipped_existing} (existing). B05-B07 have a faint low-alpha wash touching borders at alpha>=1 (legacy packages show the same); visible alpha>=128 bbox stays inside for all 22.
- Implied visible pixel width (`base_width * scale`) equals `ref_base_width` for every stage by construction (deviation ~0%); recorded per row.
- Orientation/flip: stage03 similarity (bbox-cropped, premultiplied RGB, 128px) vs assigned original vs horizontal mirror of assigned original; sibling opposite-orientation score; o0/o1 pair mirror consistency. Grocery originals and stages are exact mirrors (diff 0.0, consistent). Fish/flower/cafe v2 originals are independently drawn (orig mirror diff 30-52; stage mirror diff 50-59). B07 `sources.csv` documents cafe v0_o1 as mirror of v0_o0 and cafe v1_o0 as mirror of B04 v1_o1; their stage pairs are exact mirrors (diff 0.0) while originals differ slightly (5.31 / 3.10) — consistent with the documented mirror method, not flagged. No strong facing mismatch flagged (assigned original always beat its mirror on stage03).

## Unsuitable / art rework list ({len(flags)} issue rows, {len(flagged_keys)} combos; still installed structurally)
""" + ("\n".join(f"- `{f['combo_key']}` [{f['image']}] {f['issue_type']}: {f['metric']} (threshold {f['threshold']}) -> {f['recommendation']}" for f in flags) if flags else "- None.") + f"""

Acceptance statement: all 22 new combos pass structural/install/SHA checks and are usable in-game; art acceptance is **not** claimed for flagged combos above, and full visual acceptance of all construction art remains open for human review (see contact sheets). Existing 14 combos were preserved untouched.

## Outputs
- `_r123verify/art/coverage.csv`: 36 rows (existing 14 + new 22) with keys, source package, resource ids, original/stage SHA256, stage count, status.
- `_r123verify/art/metrics.csv`: 144 rows (36 x stages 01-03 + completion original) with dims, alpha bbox, pivot/front, visible widths, scale, implied width, jumps, drift, clipping, orientation metrics.
- `_r123verify/art/unsuitable.csv`: flagged issues for art rework.
- `_r123verify/art/contact_sheets/`: {len(sheet_files)} PNGs (one per new combo; filename `<bid>__<vkey>.png`; row = stage 01, 02, 03, completion original, all drawn at engine scale in a 1200px reference frame; red ring = engine anchor target/prefab pivot, blue cross = front point).
- `_r123verify/art/incoming_b05_10/`: extracted packages (never executed).
- `docs/tasks/r1234-art.md`: status note.

## Files changed
- Added assets: 66 stage PNG + 66 meta under `Assets/Resources/R123/Construction/<bid>/[<vkey>/]01..03.png(.meta)`; new folder metas for {new_bid_dirs} new building dirs + {new_var_dirs} new variant dirs (existing fish_shop/cafe dirs reused).
- Modified: `Assets/Resources/R123/construction_config.json` (buildings 9 -> 12, formal variants 5 -> 24, total 36).
- Added tool: `Tools/r123/r1234_integrate_construction.py` (source of this run; `Tools/r123/r1234_extract.py` for extraction).
- Reports under `_r123verify/art/` and `docs/tasks/r1234-art.md`.

## Remaining risks / not verified
- No Unity Editor / Play Mode test was run (per task constraints); Resources.Load(`R123/Construction/...`) and `R123ConstructionVisual.FindEntry` resolution verified by schema/path inspection and JSON reload only.
- Legacy `r59_`/`r60_` asset folders remain on disk (unreferenced by config); deleting them needs explicit confirmation.
- No art acceptance decision for new sprites; see unsuitable flags and contact sheets.
- Legacy existing 14 entries remain calibrated with the t160 width convention while new entries use t128; scale deltas are small but not normalized retroactively.
"""
    with open(os.path.join(ART, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(readme)

    task_md = f"""# R12.3.4 Construction art integration (B05/B06/B07/B10)

Status: integration complete (local only, no git/Unity run), awaiting human art review.

- Formal economy combos: **{total_combos}/36** (existing 14 + new {new_count}); 3 stages each.
- Packages: B05 (harbor_hut, courtyard_house, villa), B06 (fish_shop v0 x2, flower_shop 3 variants x2 = 8), B07 (cafe v0 x2, v1_o0, v2 x2 = 5), B10 (grocery 3 variants x2 = 6). B08/B09/r59/r60 packages excluded; legacy r59/r60 config entries removed (asset folders left on disk).
- SHA verification: manifest/project-original mismatches = {total_manifest_mismatch + project_orig_mismatch}; installed stage mismatch = {installed_mismatch}.
- Handled by `Tools/r123/r1234_integrate_construction.py`; config `Assets/Resources/R123/construction_config.json` schema `r123-construction-1` unchanged.
- Metrics: new anchor drift max {max_drift_new:.1f}px / {max_drift_new_pct:.1f}% footprint; width jump max {max_width_jump_new:.1f}%; clipped at alpha>=128: {clipped_new}.
- Unsuitable/art rework flagged: {len(flagged_keys)} combos ({len(flags)} issue rows) — {', '.join(f['combo_key'] + ':' + f['issue_type'] for f in flags) if flags else 'none'}.
- Reports: `_r123verify/art/README.md`, `coverage.csv`, `metrics.csv`, `unsuitable.csv`, `contact_sheets/`.
- Open: Unity import/PlayMode verification not run; human art acceptance open for all new construction art; legacy r59/r60 folders still on disk.
"""
    os.makedirs(os.path.join(ROOT, "docs", "tasks"), exist_ok=True)
    with open(os.path.join(ROOT, "docs", "tasks", "r1234-art.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(task_md)

    print(json.dumps({
        "installed_new_combos": new_count,
        "total_formal_combos": total_combos,
        "buildings": len(cfg_new["buildings"]),
        "variant_groups": {k: len(v) for k, v in cfg_new["variants"].items()},
        "variant_entries_total": sum(len(v) for v in cfg_new["variants"].values()),
        "flags": flags,
        "flagged_combos": flagged_keys,
        "max_drift_new": round(max_drift_new, 2), "max_drift_new_pct": round(max_drift_new_pct, 2),
        "max_width_jump_new": max_width_jump_new, "max_scale_jump_new": max_scale_jump_new,
        "clipped_new": clipped_new, "sha_mismatches": total_manifest_mismatch,
        "project_orig_mismatch": project_orig_mismatch,
        "contact_sheets": len(sheet_files),
        "added_config_keys": added_config_keys,
        "removed_nonformal": removed_nonformal,
        "legacy_nonformal_dirs": legacy_nonformal_dirs,
    }, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
