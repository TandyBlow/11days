"""Extract and verify the R11.6.2-A input zip into an isolated workspace dir."""
import hashlib
import os
import shutil
import sys
import zipfile

ZIP = r"G:\我的云端硬盘\11days-review\02_开发任务\R11.6.2-A_建筑返修新稿_20261226\R1162A.zip"
OUT = r"D:\others\TapTapGameJam\11days_r117\_r1171\input_r1162a"


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    if os.path.exists(OUT):
        shutil.rmtree(OUT)
    os.makedirs(OUT)
    with zipfile.ZipFile(ZIP) as z:
        for info in z.infolist():
            name = info.filename.replace("\\", "/")
            if name.startswith("/") or ".." in name.split("/") or ":" in name:
                raise SystemExit(f"unsafe member: {name}")
        z.extractall(OUT)
    sums = {}
    with open(os.path.join(OUT, "SHA256SUMS.txt"), encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            h, p = line.split(None, 1)
            sums[p.strip().lstrip("*")] = h.lower()
    bad, missing = [], []
    for p, h in sums.items():
        fp = os.path.join(OUT, p.replace("/", os.sep))
        if not os.path.isfile(fp):
            missing.append(p)
        elif sha256(fp) != h:
            bad.append(p)
    files = []
    for root, _, names in os.walk(OUT):
        for n in names:
            fp = os.path.join(root, n)
            files.append((os.path.relpath(fp, OUT).replace(os.sep, "/"), os.path.getsize(fp)))
    print(f"extracted={len(files)} listed_in_sums={len(sums)} bad={len(bad)} missing={len(missing)}")
    for b in bad:
        print("BAD", b)
    for m in missing:
        print("MISSING", m)
    by_dir = {}
    for p, s in files:
        d = p.split("/")[0] if "/" in p else "."
        by_dir.setdefault(d, [0, 0])
        by_dir[d][0] += 1
        by_dir[d][1] += s
    for d in sorted(by_dir):
        print(f"dir {d}: {by_dir[d][0]} files {by_dir[d][1]} bytes")
    return 0 if not bad and not missing else 1


if __name__ == "__main__":
    sys.exit(main())
