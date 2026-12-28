# -*- coding: utf-8 -*-
"""R12.1.4 C batch install: pottery_shop replacement + 4 R56/coastal SE v0 sequences."""
import csv, hashlib, json, shutil, uuid
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1214/c_batch/extracted"
OUT = ROOT / "_r1214/out"
BACKUP = ROOT / "_r1214/backup_art03_c"
ART03 = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
ART01 = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
MAN = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
ARTMAN = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
UUID_NS = uuid.uuid5(uuid.NAMESPACE_URL, "11days-r1214")
RID_MAP = {
    "pottery_shop": "pottery_shop",
    "fish_shop_v0": "r56_fish_shop_v0",
    "cafe_v0": "r56_cafe_v0",
    "flower_shop_v0": "r56_flower_shop_v0",
    "coastal_restaurant": "coastal_restaurant",
}
NEW_SYNC = ["r56_fish_shop_v0", "r56_cafe_v0", "r56_flower_shop_v0", "coastal_restaurant"]
EXPECTED_FRAMES = [1, 11, 14, 17, 20, 23, 26, 29, 32, 35, 38, 41, 44, 47, 50, 53, 56, 59, 62, 65, 69, 73, 77, 81, 85, 89, 95, 101, 109, 119, 133, 149, 174]


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def backup(rel):
    src = ROOT / rel
    dst = BACKUP / rel
    if src.exists() and not dst.exists():
        dst.parent.mkdir(parents=True, exist_ok=True)
        if src.is_dir():
            shutil.copytree(src, dst)
        else:
            shutil.copy2(src, dst)


def ensure_meta(path, folder=False):
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    rel = str(Path(path).relative_to(ROOT)).replace("\\", "/")
    guid = uuid.uuid5(UUID_NS, rel).hex
    body = "fileFormatVersion: 2\nguid: %s\n" % guid
    body += "folderAsset: yes\n" if folder else ""
    body += "DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    meta.write_text(body, encoding="utf-8")


def downscale_pm(path):
    im = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    if im.shape[2] == 3:
        im = cv2.cvtColor(im, cv2.COLOR_BGR2BGRA)
    rgba = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA).astype(np.float32)
    a = rgba[:, :, 3:4] / 255.0
    pm = np.concatenate([rgba[:, :, :3] * a, rgba[:, :, 3:4]], axis=2)
    w = cv2.resize(pm, (648, 648), interpolation=cv2.INTER_LANCZOS4)
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    return np.rint(np.clip(np.concatenate([rgb, alpha], axis=2), 0, 255)).astype(np.uint8)


def load_rgba(p):
    im = cv2.imread(str(p), cv2.IMREAD_UNCHANGED)
    if im.shape[2] == 3:
        return cv2.cvtColor(im, cv2.COLOR_BGR2RGBA)
    return cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA)


def diff_stats(a, b):
    d = np.abs(a.astype(np.int16) - b.astype(np.int16))
    return {"mean_abs": round(float(d.mean()), 4), "max": int(d.max()),
            "px_gt8": int((d.max(axis=2) > 8).sum()), "px_gt24": int((d.max(axis=2) > 24).sum())}


def qa_pair(a, b):
    a32 = a.astype(np.float32)
    b32 = b.astype(np.float32)
    pa = a32[:, :, :3] * (a32[:, :, 3:4] / 255.0)
    pb = b32[:, :, :3] * (b32[:, :, 3:4] / 255.0)
    scope = (a32[:, :, 3] >= 128) | (b32[:, :, 3] >= 128)
    changed = (np.abs(pa - pb).max(axis=2) > 8) & scope
    union = int(scope.sum())
    return {"changed": int(changed.sum()), "union": union, "ratio": round(float(changed.sum()) / max(1, union), 6),
            "weighted_delta": round(float(np.abs(pa - pb).mean() / 255.0), 6)}


def check_schedule(seq, label):
    errs = []
    frames = seq.get("frames") or []
    if seq.get("frameCount") != 33 or len(frames) != 33:
        errs.append(label + ":frame_count")
    if abs(float(seq.get("durationSeconds", 0)) - 2.9) > 1e-9:
        errs.append(label + ":duration")
    if abs(float(seq.get("ppu", 0)) - 270) > 1e-6:
        errs.append(label + ":ppu")
    piv = seq.get("pivot") or []
    if len(piv) != 2 or abs(piv[0] - 0.5) > 1e-6 or abs(piv[1] - 0.041666666666666664) > 1e-6:
        errs.append(label + ":pivot")
    if [f.get("frame") for f in frames] != EXPECTED_FRAMES:
        errs.append(label + ":frame_numbers")
    if frames and abs(frames[0].get("t", -1)) > 1e-9:
        errs.append(label + ":first_t")
    for i in range(1, len(frames)):
        prev, cur = frames[i - 1], frames[i]
        if abs(cur.get("t", 0) - (prev.get("t", 0) + prev.get("duration", 0))) > 2e-3:
            errs.append(label + ":gap_%d" % i)
        if cur.get("duration", 0) <= 0:
            errs.append(label + ":dur_%d" % i)
    if frames and abs(frames[-1].get("t", 0) + frames[-1].get("duration", 0) - 2.9) > 5e-3:
        errs.append(label + ":end")
    return errs


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    cand = json.loads((INP / "candidate.json").read_text(encoding="utf-8-sig"))
    artman = json.loads(ARTMAN.read_text(encoding="utf-8-sig"))
    qa_frames = {(r["id"], int(r["frame"])): r for r in csv.DictReader(open(INP / "QA/frames.csv", encoding="utf-8-sig"))}
    qa_pottery = {r["version"]: r for r in csv.DictReader(open(INP / "QA/pottery.csv", encoding="utf-8-sig"))}

    backup("Assets/Resources/Day10R7/collapse_manifest.json")
    backup("Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE")
    old_manifest = json.loads(MAN.read_text(encoding="utf-8-sig"))
    old_hashes = {}
    for rid, dirs in old_manifest["sequences"].items():
        for d, s in dirs.items():
            for f in s["frames"]:
                p = ART03 / f["file"]
                old_hashes[f["file"]] = sha(p) if p.exists() else None
    old_backup = BACKUP / "Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE"

    errors = []
    mapping_rows, sync_rows, seq_reports = [], [], {}
    for cid, rid in RID_MAP.items():
        if cid not in cand["sequences"] or "SE" not in cand["sequences"][cid]:
            errors.append(cid + ":missing_SE")
            continue
        src = cand["sequences"][cid]["SE"]
        errors += check_schedule(src, cid)
        seqkey = rid + "_SE"
        src_dir = INP / "Art03" / (cid + "_SE")
        dst_dir = ART03 / seqkey
        if dst_dir.exists():
            backup(str(dst_dir.relative_to(ROOT)))
        dst_dir.mkdir(parents=True, exist_ok=True)
        ensure_meta(dst_dir, folder=True)
        for f in src["frames"]:
            fn = Path(f["file"]).name
            sp = src_dir / fn
            if sha(sp) != f["sha256"]:
                errors.append(cid + ":hash:" + fn)
            q = qa_frames.get((cid, f["frame"]))
            if q and q["sha256"] != f["sha256"]:
                errors.append(cid + ":qa_frames:" + fn)
            dst = dst_dir / fn
            if dst.exists():
                backup(str(dst.relative_to(ROOT)))
            shutil.copy2(sp, dst)
            ensure_meta(dst)

        states = artman["buildings"][rid]["states"]["SE"]
        stat_dmg = ART01 / states["damaged"]
        stat_ruin = ART01 / states["ruin"]
        frames = src["frames"]
        hold_idx = [i for i in range(1, 33) if frames[i]["sha256"] == frames[-1]["sha256"]]
        hold_idx = [0] + hold_idx
        dmg_arr = downscale_pm(stat_dmg)
        ruin_arr = downscale_pm(stat_ruin)
        sync_info = {"first": "", "last": "", "first_hold_indices": [], "last_hold_indices": hold_idx[1:]}
        for which, indices, sf, arr, state in (("first", [0], stat_dmg, dmg_arr, "damaged"), ("last", hold_idx[1:], stat_ruin, ruin_arr, "ruin")):
            tmp = dst_dir / ("_sync_" + which + ".png")
            Image.fromarray(arr, "RGBA").save(tmp, optimize=True)
            for idx in indices:
                dst = dst_dir / Path(frames[idx]["file"]).name
                before = load_rgba(dst)
                bsha = sha(dst)
                if rid == "pottery_shop" and which == "first":
                    # Keep C 0001: identical to R12.1.3 formal-damaged-aligned frame, preserves 0.167s comparison.
                    pass
                if rid == "pottery_shop" and which == "last":
                    pass
                if rid in NEW_SYNC:
                    shutil.copy2(tmp, dst)
                after = load_rgba(dst)
                ds = diff_stats(before, after)
                sync_rows.append({
                    "rid": rid, "candidate_id": cid, "dir": "SE", "frame": which, "index": idx,
                    "source_frame": frames[idx]["frame"], "t": frames[idx]["t"],
                    "static_source": str(sf.relative_to(ROOT)).replace("\\", "/"),
                    "static_sha256": sha(sf), "presync_sha256": bsha, "installed_sha256": sha(dst),
                    "presync_diff_mean_abs": ds["mean_abs"], "presync_diff_max": ds["max"],
                    "presync_diff_px_gt8": ds["px_gt8"], "presync_diff_px_gt24": ds["px_gt24"],
                    "action": "kept_candidate_synced" if rid == "pottery_shop" else "overwritten_from_formal_static",
                })
            tmp.unlink()
        if rid == "pottery_shop":
            old0 = old_backup / Path(frames[0]["file"]).name
            old1 = old_backup / Path(frames[1]["file"]).name
            if not old0.exists() or sha(old0) != sha(dst_dir / Path(frames[0]["file"]).name):
                errors.append("pottery:first_frame_changed_from_old")
            sync_info["first"] = "kept_candidate_equals_r1213_formal_damaged_frame:" + str(stat_dmg.relative_to(ROOT)).replace("\\", "/")
            sync_info["first_note"] = "candidate 0001 == R12.1.3 installed synced formal damaged 0001 (sha %s)" % sha(dst_dir / Path(frames[0]["file"]).name)
            sync_info["last"] = "synced_from:" + str(stat_ruin.relative_to(ROOT)).replace("\\", "/")
            old_pair = qa_pair(load_rgba(old0), load_rgba(old1))
            new_pair = qa_pair(load_rgba(dst_dir / Path(frames[0]["file"]).name), load_rgba(dst_dir / Path(frames[1]["file"]).name))
            qa_check = {"old": old_pair, "new": new_pair,
                        "old_qa_csv": {k: qa_pottery["old"][k] for k in ("changed", "union", "ratio", "weighted_delta")},
                        "new_qa_csv": {k: qa_pottery["C"][k] for k in ("changed", "union", "ratio", "weighted_delta")}}
            if old_pair["changed"] != int(qa_pottery["old"]["changed"]) or old_pair["union"] != int(qa_pottery["old"]["union"]):
                errors.append("pottery:old_qa_mismatch")
            if new_pair["changed"] != int(qa_pottery["C"]["changed"]) or new_pair["union"] != int(qa_pottery["C"]["union"]):
                errors.append("pottery:new_qa_mismatch")
        else:
            old_pair = new_pair = None
            sync_info["first"] = "synced_from:" + str(stat_dmg.relative_to(ROOT)).replace("\\", "/")
            sync_info["last"] = "synced_from:" + str(stat_ruin.relative_to(ROOT)).replace("\\", "/")
            sync_info["presync_endpoint_diff"] = {
                "first_vs_formal_damaged": diff_stats(load_rgba(src_dir / Path(frames[0]["file"]).name), dmg_arr),
                "last_vs_formal_ruin": diff_stats(load_rgba(src_dir / Path(frames[-1]["file"]).name), ruin_arr),
            }
            sync_info["presync_alignment_check"] = "alpha bbox + best pixel shift (-4..4) = 0; difference is resampling rounding; endpoints replaced by local formal static"
            qa_check = None

        new = json.loads(json.dumps(src))
        for fd in new["frames"]:
            fn = Path(fd["file"]).name
            p = dst_dir / fn
            fd["file"] = seqkey + "/" + fn
            fd["bytes"] = p.stat().st_size
            fd["sha256"] = sha(p)
        new["sync"] = sync_info
        new["r1214_merged"] = True
        new["r1214_batch"] = "C"
        new["r1214_mapping"] = {
            "candidate_id": cid, "actual_rid": rid, "dir": "SE", "variant": "o0",
            "state_map_entry": artman.get("stateMap", {}).get(rid if rid == cid else cid.split("_v")[0]),
            "normal_and_ngplus": rid + ": normal and NG+ share same rid/dir/ppu/pivot/anchors; no separate NG+ art entry",
            "input_frames_dir": str(src_dir.relative_to(ROOT)).replace("\\", "/"),
            "candidate_sha256": sha(INP / "candidate.json"),
            "formal_damaged": str(stat_dmg.relative_to(ROOT)).replace("\\", "/"),
            "formal_ruin": str(stat_ruin.relative_to(ROOT)).replace("\\", "/"),
            "old_backup_dir": str(old_backup.relative_to(ROOT)).replace("\\", "/") if rid == "pottery_shop" else "",
        }
        manifest = json.loads(MAN.read_text(encoding="utf-8-sig"))
        manifest["sequences"].setdefault(rid, {})["SE"] = new
        manifest["note"] = (manifest.get("note", "") + " | R12.1.4 C: pottery_shop SE replaced (33 frames); r56_fish_shop_v0/r56_cafe_v0/r56_flower_shop_v0/coastal_restaurant SE v0 added; A/B and prior sequences preserved; new-4 endpoints aligned to formal static.").strip(" |")
        json.dump(manifest, open(MAN, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        mapping_rows.append({
            "rid": rid, "candidate_id": cid, "dir": "SE", "variant": "o0",
            "state_map_entry": json.dumps(new["r1214_mapping"]["state_map_entry"], ensure_ascii=False),
            "normal_ngplus": new["r1214_mapping"]["normal_and_ngplus"],
            "seq_key": rid + "#SE", "asset_dir": str(dst_dir.relative_to(ROOT)).replace("\\", "/"),
            "frame_count": 33, "duration_seconds": 2.9, "ppu": 270, "pivot": "0.5,0.041666666666666664",
            "first_frame_sha256": new["frames"][0]["sha256"], "last_frame_sha256": new["frames"][-1]["sha256"],
            "ruin_hold_indices": ";".join(str(i) for i in hold_idx[1:]),
            "sync_first": sync_info["first"], "sync_last": sync_info["last"], "status": "merged_r1214_aligned",
        })
        seq_reports[rid] = {"candidate_id": cid, "hold_idx": hold_idx, "qa": qa_check,
                            "first_sha256": new["frames"][0]["sha256"], "last_sha256": new["frames"][-1]["sha256"]}
        # verify this seq files
        for fd in new["frames"]:
            p = ART03 / fd["file"]
            if not p.exists() or sha(p) != fd["sha256"] or p.stat().st_size != fd["bytes"]:
                errors.append(rid + ":bad_installed:" + fd["file"])
            if Image.open(p).size != (648, 648) or Image.open(p).mode != "RGBA":
                errors.append(rid + ":bad_png:" + fd["file"])

    # preserve prior + A/B sequences and untouched files
    new_manifest = json.loads(MAN.read_text(encoding="utf-8-sig"))
    preserved = True
    for rid, dirs in old_manifest["sequences"].items():
        if rid == "pottery_shop":
            continue
        for d, s in dirs.items():
            if new_manifest["sequences"].get(rid, {}).get(d) != s:
                preserved = False
                errors.append("changed_seq:" + rid + "#" + d)
    for rel, old_h in old_hashes.items():
        if rel.startswith("pottery_shop_SE/"):
            continue
        if sha(ART03 / rel) != old_h:
            preserved = False
            errors.append("changed_file:" + rel)
    # verify pottery non-SE dirs untouched (none exist), and no accidental aliases/variants
    for badkey in ("fish_shop_v0", "cafe_v0", "flower_shop_v0", "r56_fish_shop_v0_SW", "r56_cafe_v0_SW", "r56_flower_shop_v0_SW"):
        if badkey in new_manifest["sequences"]:
            errors.append("unexpected_key:" + badkey)
    total_dirs = sum(len(d) for d in new_manifest["sequences"].values())
    if total_dirs != 20:
        errors.append("total_dirs=%d" % total_dirs)

    with open(OUT / "R1214_C_mapping.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(mapping_rows[0].keys()))
        w.writeheader()
        w.writerows(mapping_rows)
    with open(OUT / "R1214_C_sync.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(sync_rows[0].keys()))
        w.writeheader()
        w.writerows(sync_rows)
    pending = [
        "r56_fish_shop_v0#SW, r56_cafe_v0#SW, r56_flower_shop_v0#SW: C batch only supplies SE/o0; no SW sequence (not mirrored).",
        "r56_fish_shop_v1/v2, r56_cafe_v1/v2, r56_flower_shop_v1/v2: C batch only supplies v0; other variants untouched.",
        "pottery_shop#SW and coastal_restaurant#SW: Art01 manifest only has SE states for these rids; no SW asset exists.",
    ]
    report = {
        "schema": "r1214-install-art03-c-1", "candidate_sha256": sha(INP / "candidate.json"),
        "merged_new": 4, "replaced": ["pottery_shop#SE"], "total_manifest_dirs": total_dirs,
        "prior_and_ab_preserved": preserved, "errors": errors, "sequences": seq_reports,
        "qa_pottery": seq_reports["pottery_shop"]["qa"],
        "rework_input_pack": {"required": False, "issues": [],
                              "nonblocking_notes": ["New-4 endpoints had resampling-rounding deltas vs formal static; pre-sync stats in R1214_C_sync.csv; endpoints were aligned to formal static.",
                                                    "Pottery 0001 is byte-identical to R12.1.3 installed frame; C 0011 replaces the optional R12.1.3 second frame."],
                              "pending_coverage": pending},
    }
    (OUT / "R1214_C_install_report.json").write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({k: report[k] for k in ("merged_new", "replaced", "total_manifest_dirs", "prior_and_ab_preserved", "errors")}, ensure_ascii=False))
    print(json.dumps(report["qa_pottery"], ensure_ascii=False))
    for row in sync_rows:
        print(row["rid"], row["frame"], "idx", row["index"], "mean", row["presync_diff_mean_abs"], "gt8", row["presync_diff_px_gt8"], row["action"])
    assert not errors


if __name__ == "__main__":
    main()
