# -*- coding: utf-8 -*-
"""Write MANIFEST.json (path, bytes, sha256) for the staged R12.1.3 package."""
import hashlib, json, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NAME = (ROOT / "_r1213/delivery_final/_current.txt").read_text(encoding="utf-8-sig").strip()
D = ROOT / "_r1213/delivery_final" / NAME


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def main():
    files = []
    total = 0
    for p in sorted(D.rglob("*")):
        if not p.is_file() or p.name == "MANIFEST.json":
            continue
        rel = str(p.relative_to(D)).replace("\\", "/")
        b = p.stat().st_size
        total += b
        files.append({"path": rel, "bytes": b, "sha256": sha(p)})
    out = {"schema": "r1213-manifest-1", "package": NAME, "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
           "file_count": len(files), "total_bytes": total, "total_mib": round(total / 1048576.0, 2), "files": files}
    (D / "MANIFEST.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print("MANIFEST", len(files), "files", out["total_mib"], "MiB")


if __name__ == "__main__":
    main()
