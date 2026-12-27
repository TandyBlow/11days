import hashlib
import json
import os
import shutil
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(r"G:\我的云端硬盘\11days-review\02_开发任务\R12.1.3_第十日美术返修_静态住宅与陶艺店_20261228\Day10_R1213.zip")
DST = ROOT / "_r1213" / "ext_day10"


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    if not SRC.exists():
        raise SystemExit("missing zip: " + str(SRC))
    size = SRC.stat().st_size
    if size != 23666434:
        raise SystemExit("unexpected zip size: %d" % size)
    if DST.exists():
        shutil.rmtree(DST)
    DST.mkdir(parents=True)
    entries = []
    with zipfile.ZipFile(SRC) as z:
        bad = z.testzip()
        if bad:
            raise SystemExit("corrupt entry: " + bad)
        for info in z.infolist():
            if info.is_dir():
                continue
            name = info.filename.replace("\\", "/")
            if name.startswith("/") or ".." in name.split("/") or ":" in name:
                raise SystemExit("unsafe path: " + name)
            out = (DST / name).resolve()
            if DST.resolve() not in out.parents:
                raise SystemExit("path escape: " + name)
            out.parent.mkdir(parents=True, exist_ok=True)
            with z.open(info) as src, open(out, "wb") as f:
                shutil.copyfileobj(src, f)
            entries.append({"path": name, "bytes": out.stat().st_size, "sha256": sha256(out)})
    manifest = {
        "zip": str(SRC), "zip_bytes": size, "zip_sha256": sha256(SRC),
        "extracted_files": len(entries), "files": entries,
    }
    (ROOT / "_r1213" / "day10_input_extract.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({"zip_bytes": size, "zip_sha256": manifest["zip_sha256"], "files": len(entries)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
