# -*- coding: utf-8 -*-
"""Copy the fixed Art02.1 package assets into StreamingAssets and record provenance."""
import hashlib
import json
import os
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = Path(r"G:\我的云端硬盘\11days-review\R7_第十日喷泉保卫战_20261217\Art02.1_角色动画精修_20261217_1745\assets")
DST = ROOT / "Assets/StreamingAssets/Day10R7/Art02"
PROV = ROOT / "Assets/Resources/Day10R7/art02_source.json"
PKG = "R7_第十日喷泉保卫战_20261217/Art02.1_角色动画精修_20261217_1745"


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def main():
    if not SRC.exists():
        raise SystemExit("Art02.1 assets missing: " + str(SRC))
    if DST.exists():
        shutil.rmtree(DST)
    files = []
    total = 0
    for p in sorted(SRC.rglob("*")):
        if not p.is_file():
            continue
        rel = p.relative_to(SRC)
        out = DST / rel
        out.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(p, out)
        files.append(rel.as_posix())
        total += out.stat().st_size
    manifest_sha = sha256(SRC / "manifest.json")
    prov = {
        "schema": "r7-art02-source-1",
        "source": "fixed delivery package (read-only)",
        "drive_package": PKG,
        "source_files": len(files), "bytes": total,
        "manifest_sha256": manifest_sha,
        "unity_path": "Assets/StreamingAssets/Day10R7/Art02",
        "files_sha256_head": {f: sha256(SRC / f) for f in ("manifest.json",)},
        "note": "raw PNGs copied unchanged; runtime loads frames lazily on demand (no Unity texture import/compression)",
    }
    PROV.parent.mkdir(parents=True, exist_ok=True)
    PROV.write_text(json.dumps(prov, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({"files": len(files), "bytes": total, "manifest_sha256": manifest_sha}, ensure_ascii=False))


if __name__ == "__main__":
    main()
