# -*- coding: utf-8 -*-
"""SHA-256 manifest for a local delivery folder."""
import argparse, hashlib, json
from pathlib import Path


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    a = ap.parse_args()
    root = Path(a.root)
    files = []
    for p in sorted(root.rglob("*")):
        if not p.is_file() or p.name in ("MANIFEST.json", "文件清单.txt"):
            continue
        files.append({"path": str(p.relative_to(root)).replace("\\", "/"), "bytes": p.stat().st_size, "sha256": sha(p)})
    out = {"schema": "r1214-delivery-manifest-1", "root": root.name, "file_count": len(files),
           "total_bytes": sum(f["bytes"] for f in files), "files": files}
    (root / "MANIFEST.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    lines = ["文件\t字节\tSHA-256"]
    for f in files:
        lines.append("%s\t%d\t%s" % (f["path"], f["bytes"], f["sha256"]))
    (root / "文件清单.txt").write_text("\n".join(lines) + "\n", encoding="utf-8-sig")
    print(json.dumps({"files": len(files), "total_bytes": out["total_bytes"], "MiB": round(out["total_bytes"] / 1048576, 2)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
