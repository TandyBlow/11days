# -*- coding: utf-8 -*-
"""Copy R11.6.2-A packages A/B/C/D PNGs over existing targets, keeping .meta/GUID."""
import hashlib, json, shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
IN = ROOT / "_r117/art_in"
DRY = "--apply" not in sys.argv


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def pairs():
    out = []
    m = json.load(open(IN / "A/manifest.json", encoding="utf-8"))
    for f in m["files"]:
        out.append((IN / "A" / f["file"], f["target_path"]))
    m = json.load(open(IN / "B/manifest.json", encoding="utf-8"))
    for f in m["files"]:
        out.append((IN / "B/extracted/sprites" / f["file"], f["path"]))
    out.append((IN / "C/r55_bench_2x1.png", "Assets/Resources/R55/Sprites/r55_bench_2x1.png"))
    m = json.load(open(IN / "D/manifest.json", encoding="utf-8"))
    for f in m["files"]:
        out.append((IN / "D/extracted" / f["file"], "Assets/Resources/R116/Sprites/" + f["id"] + ".png"))
    return out


def main():
    rows, bad = [], 0
    for src, rel in pairs():
        dst = ROOT / rel
        meta = Path(str(dst) + ".meta")
        ok = src.exists() and dst.exists() and meta.exists()
        if not ok:
            bad += 1
        rows.append((str(src.relative_to(ROOT)), rel, ok, sha(src) if src.exists() else None))
        if not DRY and ok:
            shutil.copy2(src, dst)
    json.dump([{"src": a, "dst": b, "ok": c, "sha256": d} for a, b, c, d in rows],
              open(ROOT / "_r117/art_install.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("files", len(rows), "missing", bad, "mode", "dry" if DRY else "applied")


if __name__ == "__main__":
    main()
