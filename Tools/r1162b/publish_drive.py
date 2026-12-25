# -*- coding: utf-8 -*-
"""Copy the staged review package to the Google Drive task directory and verify size/count/hashes."""
import hashlib, json, os, shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DRIVE_ROOT = Path(r"G:/我的云端硬盘/11days-review/02_开发任务")


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def tree(base):
    out = {}
    for dp, _, fs in os.walk(base):
        for f in fs:
            p = Path(dp) / f
            out[str(p.relative_to(base)).replace("\\", "/")] = (p.stat().st_size, sha(p))
    return out


def main():
    tag = sys.argv[1]
    stage = ROOT / "_r1162b/deliver" / ("R11.6.2-B_建筑与经营审查_" + tag)
    if not stage.exists():
        raise SystemExit("stage missing: %s" % stage)
    dst = DRIVE_ROOT / stage.name
    if dst.exists():
        raise SystemExit("drive target exists, refusing overwrite: %s" % dst)
    shutil.copytree(stage, dst)
    a = tree(stage)
    b = tree(dst)
    missing = [k for k in a if k not in b]
    bad = [k for k in a if k in b and a[k] != b[k]]
    extra = [k for k in b if k not in a]
    print(json.dumps({"stage": str(stage), "drive": str(dst), "files_src": len(a), "files_dst": len(b),
                      "bytes_src": sum(v[0] for v in a.values()), "bytes_dst": sum(v[0] for v in b.values()),
                      "missing": missing, "mismatch": bad[:10], "extra": extra[:10], "verified": not missing and not bad and not extra},
                     ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
