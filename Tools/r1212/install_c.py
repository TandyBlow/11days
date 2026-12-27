# -*- coding: utf-8 -*-
"""Install 7 candidate Art03 sequences incrementally, sync first/last frames to installed static art."""
import csv, hashlib, json, shutil, uuid
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out"
BACKUP = OUT / "backup_before_install"
ART03 = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
ART01 = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
MAN = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
ARTMAN = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
C_SRC = ROOT / "_r1212_work/inputs/extracted/C/Art03"
CAND = ROOT / "_r1212_work/inputs/zip/candidate.json"


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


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
    out = np.concatenate([np.clip(rgb, 0, 255), alpha], axis=2)
    return np.rint(out).astype(np.uint8)


def diff_stats(a, b):
    d = np.abs(a.astype(np.int16) - b.astype(np.int16))
    return {"mean_abs": round(float(d.mean()), 4), "max": int(d.max()),
            "changed_gt8": int((d.max(axis=2) > 8).sum())}


def main():
    cand = json.load(open(CAND, encoding="utf-8"))
    manifest = json.load(open(MAN, encoding="utf-8"))
    artman = json.load(open(ARTMAN, encoding="utf-8"))
    backup("Assets/Resources/Day10R7/collapse_manifest.json")

    def static_file(rid, dir_, state):
        b = artman["buildings"].get(rid)
        if not b:
            return None
        sd = b.get("states", {}).get(dir_, {})
        rel = sd.get(state)
        if not isinstance(rel, str):
            return None
        p = ART01 / rel
        return p if p.exists() else None

    sync_log = []
    frame_rows = []
    seqs = manifest.setdefault("sequences", {})
    for rid, dirs in cand["sequences"].items():
        for dir_, src in dirs.items():
            seqkey = rid + "_" + dir_
            dst_dir = ART03 / seqkey
            dst_dir.mkdir(parents=True, exist_ok=True)
            rel_dir = str(dst_dir.relative_to(ROOT))
            for f in src["frames"]:
                fn = Path(f["file"]).name
                dst = dst_dir / fn
                if dst.exists():
                    backup(str(dst.relative_to(ROOT)))
                shutil.copy2(C_SRC / seqkey / fn, dst)
                ensure_meta(dst)
            new = json.loads(json.dumps(src))
            static_dir = dir_
            if dir_.endswith("_B"):
                static_dir = "SE"
            if rid == "r53_courtyard_house":
                static_dir = "SE"
            sync_info = {"first": "", "last": ""}
            for which, idx, state in (("first", 0, "damaged"), ("last", len(new["frames"]) - 1, "ruin")):
                sf = static_file(rid, static_dir, state)
                fd = new["frames"][idx]
                dst = ART03 / seqkey / Path(fd["file"]).name
                before = cv2.imread(str(dst), cv2.IMREAD_UNCHANGED)
                if sf is not None:
                    arr = downscale_pm(sf)
                    Image.fromarray(arr, "RGBA").save(dst, optimize=True)
                    st_new = cv2.imread(str(dst), cv2.IMREAD_UNCHANGED)
                    ds = diff_stats(before, st_new)
                    sync_info[which] = "synced_from:" + str(sf.relative_to(ROOT))
                    sync_log.append({"rid": rid, "dir": dir_, "frame": which, "index": idx, "static_source": str(sf.relative_to(ROOT)),
                                     "old_sha256": sha(Path(BACKUP / str(dst.relative_to(ROOT)))) if (BACKUP / str(dst.relative_to(ROOT))).exists() else "",
                                     "new_sha256": sha(dst), "diff_mean_abs": ds["mean_abs"], "diff_max": ds["max"], "diff_px_gt8": ds["changed_gt8"]})
                else:
                    sync_info[which] = "not_synced:" + ("static_" + state + "_missing" if rid == "pottery_shop" and state == "damaged" else "missing")
                    sync_log.append({"rid": rid, "dir": dir_, "frame": which, "index": idx, "static_source": "",
                                     "old_sha256": sha(Path(BACKUP / str(dst.relative_to(ROOT)))) if (BACKUP / str(dst.relative_to(ROOT))).exists() else "",
                                     "new_sha256": sha(dst), "diff_mean_abs": "", "diff_max": "", "diff_px_gt8": ""})
            # Propagate synced static holds to duplicate start/end hold frames to avoid a last-frame pop.
            holds = {"first": [], "last": []}
            for which, idx in (("first", 0), ("last", len(src["frames"]) - 1)):
                if not sync_info.get(which, "").startswith("synced_from:"):
                    continue
                src_hash = src["frames"][idx]["sha256"]
                sync_png = ART03 / seqkey / Path(src["frames"][idx]["file"]).name
                for j, fd in enumerate(src["frames"]):
                    if j == idx or fd["sha256"] != src_hash:
                        continue
                    dstj = ART03 / seqkey / Path(fd["file"]).name
                    shutil.copy2(sync_png, dstj)
                    holds[which].append(j)
                    sync_log.append({"rid": rid, "dir": dir_, "frame": which + "_hold", "index": j,
                                     "static_source": sync_info[which].split("synced_from:", 1)[1],
                                     "old_sha256": fd["sha256"], "new_sha256": sha(dstj),
                                     "diff_mean_abs": "", "diff_max": "", "diff_px_gt8": ""})
            for fd in new["frames"]:
                p = ART03 / seqkey / Path(fd["file"]).name
                fd["bytes"] = p.stat().st_size
                fd["sha256"] = sha(p)
            sync_info["first_hold_indices"] = holds["first"]
            sync_info["last_hold_indices"] = holds["last"]
            new["sync"] = sync_info
            new["r1212_merged"] = True
            if rid == "pottery_shop" and dir_ == "SE":
                new["firstFrameNote"] = "damage source rejected (needs_art_rework); first frame not synced to installed static damage"
            seqs.setdefault(rid, {})[dir_] = new

    manifest["residenceSequences"] = cand.get("residenceSequences", manifest.get("residenceSequences"))
    note = manifest.get("note", "")
    manifest["note"] = (note + " | R12.1.2: 7 candidate sequences merged incrementally; tailor preserved; first/last synced to installed static art.").strip(" |")
    json.dump(manifest, open(MAN, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    with open(OUT / "R1212_animation_sync.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=list(sync_log[0].keys())); w.writeheader(); w.writerows(sync_log)
    print("merged dirs", sum(len(d) for d in cand["sequences"].values()), "manifest seq dirs", sum(len(d) for d in manifest["sequences"].values()), "sync rows", len(sync_log))


if __name__ == "__main__":
    main()
