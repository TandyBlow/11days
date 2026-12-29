"""Extract B05/B06/B07/B10 zips to an isolated dir and print manifests."""
import os
import zipfile

BASE = r"G:\我的云端硬盘\11days-review\02_开发任务"
DST = r"D:\others\TapTapGameJam\11days_r123\_r123verify\art\incoming_b05_10"
BS = chr(92)


def safe_extract(z, dst):
    for name in z.namelist():
        norm = name.replace(BS, "/")
        parts = norm.split("/")
        if name.startswith("/") or ".." in parts or ":" in name:
            raise SystemExit("unsafe " + name)
    z.extractall(dst)


def main():
    if not os.path.exists(DST):
        os.makedirs(DST)
        for n in ["R123_B05.zip", "R123_B06.zip", "R123_B07.zip", "R123_B10.zip"]:
            with zipfile.ZipFile(os.path.join(BASE, n)) as z:
                safe_extract(z, DST)
        print("extracted")
    for d in ["B05", "B06", "B07", "B10"]:
        print("===", d)
        for f in ["README.txt", "anchors.csv", "sources.csv", "SHA256SUMS.txt", "catalog.csv"]:
            p = os.path.join(DST, d, f)
            if os.path.exists(p):
                txt = open(p, encoding="utf-8-sig").read()
                lines = txt.splitlines()
                print("---", f, "lines", len(lines))
                print("\n".join(lines[:14]))


if __name__ == "__main__":
    main()
