# -*- coding: utf-8 -*-
"""R12.1.4: safely extract Art03 A/B zips into separate staging folders and list contents."""
import hashlib, json, sys, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = {
    "A": Path(r"G:/我的云端硬盘/11days-review/02_开发任务/第十日_Blender倒塌动画_A批_面包坊花园小屋路边摊_20261228/Day10_A_Art03.zip"),
    "B": Path(r"G:/我的云端硬盘/11days-review/02_开发任务/第十日_Blender倒塌动画_B批_公寓石屋高脚屋联排住宅_20261228/Day10_B_Art03.zip"),
}
OUT = ROOT / "_r1214/inputs"

def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()

def safe_extract(zf, dst):
    base = dst.resolve()
    for info in zf.infolist():
        name = info.filename.replace("\\", "/")
        if name.startswith("/") or ".." in name.split("/"):
            raise SystemExit("unsafe zip path: " + name)
        target = (dst / name).resolve()
        if base not in target.parents and target != base:
            raise SystemExit("zip escape: " + name)
        zf.extract(info, dst)

def main():
    meta = {}
    for key, zp in SRC.items():
        dst = OUT / key
        if dst.exists():
            import shutil; shutil.rmtree(dst)
        dst.mkdir(parents=True)
        with zipfile.ZipFile(zp) as zf:
            safe_extract(zf, dst)
            names = zf.namelist()
        meta[key] = {"zip": str(zp), "bytes": zp.stat().st_size, "sha256": sha(zp), "entries": len(names), "dst": str(dst)}
        print(key, meta[key])
    (OUT / "zips.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")

if __name__ == "__main__":
    main()
