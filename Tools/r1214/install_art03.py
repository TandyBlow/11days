# -*- coding: utf-8 -*-
"""R12.1.4 incremental install of A/B Art03 sequences; align first + ruin-hold frames to formal static."""
import csv, hashlib, json, shutil, uuid
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1214/inputs"
OUT = ROOT / "_r1214/out"
BACKUP = ROOT / "_r1214/backup_art03"
ART03 = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
ART01 = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
MAN = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
ARTMAN = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
UUID_NS = uuid.uuid5(uuid.NAMESPACE_URL, "11days-r1214")
RIDS = ["bakery", "garden_cabin", "stall", "apartment", "stone_house", "stilt_house", "row_house"]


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
    if im is None:
        raise RuntimeError("decode failed " + str(path))
    if im.shape[2] == 3:
        im = cv2.cvtColor(im, cv2.COLOR_BGR2BGRA)
    rgba = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA).astype(np.float32)
    a = rgba[:, :, 3:4] / 255.0
    pm = np.concatenate([rgba[:, :, :3] * a, rgba[:, :, 3:4]], axis=2)
    w = cv2.resize(pm, (648, 648), interpolation=cv2.INTER_LANCZOS4)
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    return np.rint(np.clip(np.concatenate([rgb, alpha], axis=2), 0, 255)).astype(np.uint8)


def diff_stats(a, b):
    d = np.abs(a.astype(np.int16) - b.astype(np.int16))
    return {"mean_abs": round(float(d.mean()), 4), "max": int(d.max()),
            "px_gt8": int((d.max(axis=2) > 8).sum()), "px_gt24": int((d.max(axis=2) > 24).sum())}


def load_rgba(p):
    return cv2.cvtColor(cv2.imread(str(p), cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    backup("Assets/Resources/Day10R7/collapse_manifest.json")
    manifest = json.loads(MAN.read_text(encoding="utf-8-sig"))
    artman = json.loads(ARTMAN.read_text(encoding="utf-8-sig"))
    old_seqs = json.loads(json.dumps(manifest["sequences"]))
    old_hashes = {}
    for rid, dirs in old_seqs.items():
        for dir_, s in dirs.items():
            for f in s["frames"]:
                p = ART03 / f["file"]
                old_hashes[f["file"]] = sha(p) if p.exists() else None

    sync_rows, map_rows, post = [], [], {}
    for batch in ("A", "B"):
        cand = json.loads((INP / batch / "candidate.json").read_text(encoding="utf-8-sig"))
        for rid in RIDS:
            if rid not in cand["sequences"]:
                continue
            for dir_, src in cand["sequences"][rid].items():
                assert dir_ == "SE" and src["frameCount"] == 33 and len(src["frames"]) == 33
                assert src["durationSeconds"] == 2.9 and src["ppu"] == 270
                seqkey = rid + "_" + dir_
                src_dir = INP / batch / "Art03" / seqkey
                dst_dir = ART03 / seqkey
                if dst_dir.exists():
                    backup(str(dst_dir.relative_to(ROOT)))
                dst_dir.mkdir(parents=True, exist_ok=True)
                ensure_meta(dst_dir, folder=True)
                for f in src["frames"]:
                    fn = Path(f["file"]).name
                    sp = src_dir / fn
                    assert sha(sp) == f["sha256"], ("input hash mismatch", sp)
                    dst = dst_dir / fn
                    if dst.exists():
                        backup(str(dst.relative_to(ROOT)))
                    shutil.copy2(sp, dst)
                    ensure_meta(dst)

                states = artman["buildings"][rid]["states"][dir_]
                stat_dmg = ART01 / states["damaged"]
                stat_ruin = ART01 / states["ruin"]
                hold_idx = [i for i in range(1, 33) if src["frames"][i]["sha256"] == src["frames"][-1]["sha256"]]
                hold_idx = [0] + hold_idx
                sync_info = {"first": "", "last": ""}
                for which, indices, sf, state in (("first", [0], stat_dmg, "damaged"), ("last", hold_idx[1:], stat_ruin, "ruin")):
                    arr = downscale_pm(sf)
                    tmp = dst_dir / ("_sync_" + which + ".png")
                    Image.fromarray(arr, "RGBA").save(tmp, optimize=True)
                    for idx in indices:
                        dst = dst_dir / Path(src["frames"][idx]["file"]).name
                        before = load_rgba(dst)
                        bsha = sha(dst)
                        if idx == indices[0]:
                            shutil.copy2(tmp, dst)
                            after = load_rgba(dst)
                            ds = diff_stats(before, after)
                        else:
                            shutil.copy2(tmp, dst)
                            ds = {"mean_abs": 0.0, "max": 0, "px_gt8": 0, "px_gt24": 0}
                        kind = which if idx == 0 or (which == "first" and idx == 0) else which + "_hold"
                        sync_rows.append({
                            "rid": rid, "dir": dir_, "frame": kind, "index": idx,
                            "source_frame": src["frames"][idx]["frame"], "t": src["frames"][idx]["t"],
                            "static_source": str(sf.relative_to(ROOT)).replace("\\", "/"),
                            "static_sha256": sha(sf), "old_sha256": bsha, "new_sha256": sha(dst),
                            "diff_mean_abs": ds["mean_abs"], "diff_max": ds["max"],
                            "diff_px_gt8": ds["px_gt8"], "diff_px_gt24": ds["px_gt24"],
                        })
                    tmp.unlink()
                sync_info["first"] = "synced_from:" + str(stat_dmg.relative_to(ROOT)).replace("\\", "/")
                sync_info["last"] = "synced_from:" + str(stat_ruin.relative_to(ROOT)).replace("\\", "/")
                sync_info["first_hold_indices"] = []
                sync_info["last_hold_indices"] = hold_idx[1:]

                new = json.loads(json.dumps(src))
                for fd in new["frames"]:
                    p = ART03 / fd["file"]
                    fd["bytes"] = p.stat().st_size
                    fd["sha256"] = sha(p)
                new["sync"] = sync_info
                new["r1214_merged"] = True
                new["r1214_batch"] = batch
                new["r1214_mapping"] = {
                    "input_frames_dir": str((src_dir).relative_to(ROOT)).replace("\\", "/"),
                    "candidate_sha256": sha(INP / batch / "candidate.json"),
                    "formal_damaged": str(stat_dmg.relative_to(ROOT)).replace("\\", "/"),
                    "formal_ruin": str(stat_ruin.relative_to(ROOT)).replace("\\", "/"),
                }
                manifest["sequences"].setdefault(rid, {})[dir_] = new
                map_rows.append({
                    "rid": rid, "dir": dir_, "seq_key": seqkey, "batch": batch,
                    "input_frames_dir": new["r1214_mapping"]["input_frames_dir"],
                    "asset_dir": str(dst_dir.relative_to(ROOT)).replace("\\", "/"),
                    "frame_count": 33, "duration_seconds": 2.9, "ppu": 270,
                    "formal_damaged": new["r1214_mapping"]["formal_damaged"],
                    "formal_damaged_sha256": sha(stat_dmg),
                    "formal_ruin": new["r1214_mapping"]["formal_ruin"],
                    "formal_ruin_sha256": sha(stat_ruin),
                    "first_frame_sha256": new["frames"][0]["sha256"],
                    "last_frame_sha256": new["frames"][-1]["sha256"],
                    "ruin_hold_indices": ";".join(str(i) for i in hold_idx[1:]),
                    "status": "merged_r1214_aligned",
                })
                post[rid] = {"dir": dir_, "batch": batch, "hold_idx": hold_idx,
                             "first_step": diff_stats(load_rgba(dst_dir / Path(new["frames"][0]["file"]).name),
                                                      load_rgba(dst_dir / Path(new["frames"][1]["file"]).name)),
                             "last_pre_hold": diff_stats(load_rgba(dst_dir / Path(new["frames"][hold_idx[1] - 1]["file"]).name),
                                                         load_rgba(dst_dir / Path(new["frames"][hold_idx[1]]["file"]).name))}

    note = manifest.get("note", "")
    manifest["note"] = (note + " | R12.1.4: A/B Art03 7 sequences (bakery/garden_cabin/stall/apartment/stone_house/stilt_house/row_house SE) merged incrementally; 9 prior sequences preserved; first + ruin-hold frames aligned to formal R12.1.3 static art.").strip(" |")
    json.dump(manifest, open(MAN, "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    # verify prior sequences untouched
    untouched = all(old_hashes[k] == sha(ART03 / k) for k in old_hashes) and \
        all(old_seqs[r][d] == manifest["sequences"][r][d] for r in old_seqs for d in old_seqs[r])
    # verify new sequences on disk
    bad = []
    for rid in RIDS:
        for dir_, s in manifest["sequences"][rid].items():
            for f in s["frames"]:
                p = ART03 / f["file"]
                if not p.exists() or sha(p) != f["sha256"] or p.stat().st_size != f["bytes"]:
                    bad.append(f["file"])
                if Image.open(p).size != (648, 648):
                    bad.append(f["file"] + ":size")
    total_dirs = sum(len(d) for d in manifest["sequences"].values())

    with open(OUT / "R1214_animation_sync.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(sync_rows[0].keys())); w.writeheader(); w.writerows(sync_rows)
    with open(OUT / "R1214_art03_mapping.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(map_rows[0].keys())); w.writeheader(); w.writerows(map_rows)
    report = {"schema": "r1214-install-art03-1", "merged_dirs": len(map_rows), "total_manifest_dirs": total_dirs,
              "prior_dirs_untouched": untouched, "bad_installed_frames": bad,
              "post_sync_first_and_hold_deltas": post,
              "sync_rows": len(sync_rows)}
    (OUT / "R1214_install_art03_report.json").write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({k: report[k] for k in ("merged_dirs", "total_manifest_dirs", "prior_dirs_untouched", "bad_installed_frames", "sync_rows")}, ensure_ascii=False))
    for rid, r in post.items():
        print(rid, "first_step", r["first_step"], "last_pre_hold", r["last_pre_hold"], "holds", r["hold_idx"])
    assert untouched and not bad and total_dirs == 16


if __name__ == "__main__":
    main()
