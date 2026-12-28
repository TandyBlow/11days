# -*- coding: utf-8 -*-
"""Upload local delivery folder to the Google Drive review dir and verify per-file SHA-256."""
import argparse
import hashlib
import json
import os
import shutil
import sys
import time


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True)
    ap.add_argument("--dst", required=True)
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    src = os.path.abspath(a.src)
    dst = os.path.abspath(a.dst)
    if not os.path.isdir(src):
        print("src missing:", src)
        sys.exit(1)
    if os.path.exists(dst) and os.listdir(dst):
        print("dst exists and non-empty:", dst)
        sys.exit(2)
    sums = {}
    with open(os.path.join(src, "SHA256SUMS.txt"), encoding="utf-8") as f:
        for line in f:
            line = line.rstrip("\n")
            if not line:
                continue
            h, rel = line.split("  ", 1)
            sums[rel] = h
    local_files = {}
    for dp, _, fns in os.walk(src):
        for fn in fns:
            p = os.path.join(dp, fn)
            rel = os.path.relpath(p, src).replace("\\", "/")
            local_files[rel] = (os.path.getsize(p), sha256(p))
    bad_local = [rel for rel, h in sums.items() if rel not in local_files or local_files[rel][1] != h]
    extra = [rel for rel in local_files if rel not in sums and rel != "SHA256SUMS.txt"]
    total = sum(v[0] for v in local_files.values())
    print(json.dumps({"src": src, "dst": dst, "files": len(local_files), "bytes": total,
                      "mb": round(total / 1048576.0, 2), "bad_local": bad_local, "extra": extra}, ensure_ascii=False))
    if bad_local or extra:
        sys.exit(3)
    if a.dry_run:
        return
    t0 = time.time()
    shutil.copytree(src, dst)
    after = {}
    mism = []
    for dp, _, fns in os.walk(dst):
        for fn in fns:
            p = os.path.join(dp, fn)
            rel = os.path.relpath(p, dst).replace("\\", "/")
            after[rel] = (os.path.getsize(p), sha256(p))
    for rel, (sz, h) in local_files.items():
        if rel not in after or after[rel] != (sz, h):
            mism.append(rel)
    report = {"dst": dst, "copied_files": len(after), "bytes": sum(v[0] for v in after.values()),
              "seconds": round(time.time() - t0, 1), "sha_mismatch": mism, "verified": not mism,
              "verify_time": time.strftime("%Y-%m-%d %H:%M:%S")}
    print(json.dumps(report, ensure_ascii=False))
    with open(os.path.join(os.path.dirname(src), "upload_verify.json"), "w", encoding="utf-8") as f:
        json.dump(report, f, ensure_ascii=False, indent=1)
    sys.exit(0 if not mism else 4)


if __name__ == "__main__":
    main()
