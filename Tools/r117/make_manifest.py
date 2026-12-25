# -*- coding: utf-8 -*-
"""Build or verify MANIFEST.json (sha256 + size) for an R11.7 review package."""
import hashlib, json, os, sys, time
from pathlib import Path


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def main():
    root = Path(sys.argv[1]).resolve()
    verify = "--verify" in sys.argv
    mf = root / "MANIFEST.json"
    files = []
    if verify:
        old = json.loads(mf.read_text(encoding="utf-8"))
        ok = 0
        bad = []
        for ent in old["files"]:
            p = root / ent["path"]
            if not p.exists():
                bad.append([ent["path"], "missing"])
                continue
            h = sha(p)
            if h != ent["sha256"] or p.stat().st_size != ent["size"]:
                bad.append([ent["path"], "hash/size mismatch"])
            else:
                ok += 1
        listed = {e["path"] for e in old["files"]}
        extra = []
        for p in root.rglob("*"):
            if p.is_file() and p.name != "MANIFEST.json":
                rel = p.relative_to(root).as_posix()
                if rel not in listed:
                    extra.append(rel)
        out = {"ok": ok, "bad": bad, "extra": extra, "total_listed": len(old["files"])}
        print(json.dumps(out, ensure_ascii=False, indent=1))
        sys.exit(0 if not bad and not extra else 1)
    for p in sorted(root.rglob("*")):
        if not p.is_file() or p == mf:
            continue
        rel = p.relative_to(root).as_posix()
        files.append({"path": rel, "size": p.stat().st_size, "sha256": sha(p)})
    out = {"schema": "r117-review-manifest-1", "created": time.strftime("%Y-%m-%d %H:%M:%S"),
           "file_count": len(files), "total_bytes": sum(f["size"] for f in files), "files": files}
    mf.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print("manifest", len(files), "files", out["total_bytes"], "bytes", mf)


if __name__ == "__main__":
    main()
