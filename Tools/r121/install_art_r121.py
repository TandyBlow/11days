# -*- coding: utf-8 -*-
"""R12.1: install 24 measured sprites over runtime targets, preserving .meta/GUID and backing up old PNGs."""
import csv
import hashlib
import json
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import measure_art as M  # noqa: E402

OUT = HERE / "out"
BAK = ROOT / "_r121_staging/backup/sprites"
APPLY = "--apply" in sys.argv


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def targets_for(rec):
    t = [rec["target_asset"]]
    if rec["resource_id"] == "r60_fish_stall" and t[0].endswith("_np.png"):
        t.append(t[0][:-7] + ".png")
    return t


def guid_of(meta_path):
    for line in Path(meta_path).read_text(encoding="utf-8").splitlines():
        if line.startswith("guid:"):
            return line.split(":", 1)[1].strip()
    return ""


def main():
    meas = json.load(open(OUT / "R121_art_measurement.json", encoding="utf-8"))
    rows = []
    for rec in meas["rows"]:
        sprite = rec["sprite"]
        batch = M.SPECS[sprite][0]
        src = M.src_path(batch, sprite)
        for rel in targets_for(rec):
            dst = ROOT / rel
            meta = Path(str(dst) + ".meta")
            ok = src.exists() and dst.exists() and meta.exists()
            if not ok:
                print("MISSING", sprite, src.exists(), rel, dst.exists(), meta.exists())
                continue
            meta_before = sha(meta)
            guid_before = guid_of(meta)
            old_sha = sha(dst)
            new_sha = sha(src)
            if APPLY:
                bpath = BAK / rel
                bpath.parent.mkdir(parents=True, exist_ok=True)
                if not bpath.exists():
                    shutil.copy2(dst, bpath)
                shutil.copy2(src, dst)
            meta_after = sha(meta) if APPLY else meta_before
            guid_after = guid_of(meta) if APPLY else guid_before
            rows.append({
                "sprite": sprite, "resource_id": rec["resource_id"], "slot": rec["slot"], "target": rel,
                "source": str(src.relative_to(ROOT)).replace("\\", "/"),
                "old_sha256": old_sha, "new_sha256": new_sha, "changed": old_sha != new_sha,
                "guid": guid_before, "guid_after": guid_after, "guid_unchanged": guid_before == guid_after,
                "meta_sha256": meta_before, "meta_unchanged": meta_before == meta_after,
                "applied": APPLY, "twin": rel != rec["target_asset"],
            })
    OUT.mkdir(parents=True, exist_ok=True)
    with open(OUT / "R121_art_install.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    json.dump(rows, open(OUT / "R121_art_install.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    ok = all(r["guid_unchanged"] and r["meta_unchanged"] for r in rows)
    print("mode", "APPLY" if APPLY else "dry", "rows", len(rows), "sprites", len(set(r["sprite"] for r in rows)),
          "unique_targets", len(set(r["target"] for r in rows)), "meta_guid_ok", ok)
    for r in rows:
        print(" ", r["sprite"], "->", r["target"].split("/")[-1], r["old_sha256"][:10], "->", r["new_sha256"][:10],
              r["guid"][:8], "changed", r["changed"], "twin" if r["twin"] else "")


if __name__ == "__main__":
    main()
