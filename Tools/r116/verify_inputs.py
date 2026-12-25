# -*- coding: utf-8 -*-
"""R11.6: verify the four ChatGPT art batches and extract archives into local _r116/input."""
import hashlib, json, os, re, shutil, sys, zipfile
from pathlib import Path
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
G = Path(r"G:/我的云端硬盘/11days-review/02_开发任务")
WORK = ROOT / "_r116" / "input"
BATCH = {
    "A": G / "R11.6-A_住宅重绘_20261225",
    "B": G / "R11.6-B_商铺重绘_20261225",
    "C": G / "R11.6-C_长椅重绘_20261225",
    "D": G / "R11.6-D_八项建筑补绘_20261225",
}
ZIPS = {"B": "R116B_shops.zip", "D": "R116D.zip"}


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def safe_extract(zpath, dest):
    dest.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(zpath) as z:
        bad = z.testzip()
        for info in z.infolist():
            name = info.filename.replace("\\", "/")
            if name.startswith("/") or ".." in name.split("/") or re.match(r"^[A-Za-z]:", name):
                raise RuntimeError("unsafe zip entry: " + name)
            target = dest / name
            if info.is_dir():
                target.mkdir(parents=True, exist_ok=True)
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            with z.open(info) as src, open(target, "wb") as out:
                shutil.copyfileobj(src, out)
    return bad


def main():
    report = {"batches": {}, "errors": [], "total_png": 0}
    # clean extracted dirs
    for b in ("B", "D"):
        d = WORK / b
        if d.exists():
            shutil.rmtree(d)
    for b, zname in ZIPS.items():
        zpath = BATCH[b] / zname
        bad = safe_extract(zpath, WORK / b)
        report["batches"].setdefault(b, {})["zip_testzip"] = bad
        report["batches"][b]["zip_sha256"] = sha256(zpath)
        # nested manifest must match outer
        if (WORK / b / "manifest.json").exists():
            same = sha256(WORK / b / "manifest.json") == sha256(BATCH[b] / "manifest.json")
            report["batches"][b]["nested_manifest_match"] = same

    # A: manifest + SHA256SUMS
    a_files = json.load(open(BATCH["A"] / "manifest.json", encoding="utf-8"))["files"]
    sums = {}
    for line in (BATCH["A"] / "SHA256SUMS.txt").read_text(encoding="utf-8-sig").splitlines():
        if line.strip():
            h, n = line.split()
            sums[n] = h
    items = []
    for f in a_files:
        src = BATCH["A"] / f["file"]
        got = sha256(src)
        exp = sums.get(f["file"])
        om = re.search(r"_o(\d)\.png$", f["file"])
        items.append(dict(batch="A", id=f["id"], file=f["file"], src=str(src), target=f["target_path"],
                          w=f["w"], d=f["d"], o=(int(om.group(1)) if om else 0), v="",
                          sha256=got, sha_ok=(got == exp), expected=exp))
    report["batches"]["A"] = dict(files=items, manifest_sha256=sha256(BATCH["A"] / "manifest.json"))

    # C
    c_files = json.load(open(BATCH["C"] / "manifest.json", encoding="utf-8"))["files"]
    items = []
    for f in c_files:
        src = BATCH["C"] / f["file"]
        got = sha256(src)
        items.append(dict(batch="C", id=f["id"], file=f["file"], src=str(src),
                          target="Assets/Resources/R55/Sprites/r55_bench_2x1.png",
                          w=f["w"], d=f["d"], o=0, v="",
                          sha256=got, sha_ok=(got == f["sha256"]), expected=f["sha256"]))
    report["batches"]["C"] = dict(files=items, manifest_sha256=sha256(BATCH["C"] / "manifest.json"))

    # B
    b_files = json.load(open(BATCH["B"] / "manifest.json", encoding="utf-8"))["files"]
    items = []
    for f in b_files:
        src = WORK / "B" / "sprites" / f["file"]
        got = sha256(src) if src.exists() else None
        items.append(dict(batch="B", id=f["id"], file=f["file"], src=str(src), target=f["path"],
                          w=f["w"], d=f["d"], o=f["o"], v=f["v"], sha256=got,
                          sha_ok=(got == f["sha256"]), expected=f["sha256"]))
    report["batches"]["B"]["files"] = items

    # D
    d_files = json.load(open(BATCH["D"] / "manifest.json", encoding="utf-8"))["files"]
    items = []
    for f in d_files:
        src = WORK / "D" / f["file"]
        got = sha256(src) if src.exists() else None
        items.append(dict(batch="D", id=f["id"], file=f["file"], src=str(src),
                          target="Assets/Resources/R116/Sprites/%s.png" % f["id"],
                          w=f["w"], d=f["d"], o=0, v="",
                          sha256=got, sha_ok=(got == f["sha256"]), expected=f["sha256"]))
    report["batches"]["D"]["files"] = items

    # Image + meta inspection
    for b in ("A", "B", "C", "D"):
        for it in report["batches"][b]["files"]:
            p = Path(it["src"])
            try:
                with Image.open(p) as im:
                    it["size"] = list(im.size)
                    it["mode"] = im.mode
                    if im.mode == "RGBA":
                        a = im.getchannel("A")
                        it["alpha_bbox"] = list(a.getbbox()) if a.getbbox() else None
                        ext = a.getextrema()
                        it["alpha_extrema"] = list(ext)
                it["dim_ok"] = it["size"] == [1200, 1200] and it["mode"] == "RGBA" and it.get("alpha_bbox") is not None
            except Exception as e:
                it["dim_ok"] = False
                it["error"] = str(e)
            if not it["dim_ok"]:
                report["errors"].append("bad image %s %s" % (b, it["file"]))
            if not it["sha_ok"]:
                report["errors"].append("sha mismatch %s %s" % (b, it["file"]))
            # existing target + meta
            t = ROOT / it["target"]
            it["target_exists"] = t.exists()
            meta = Path(str(t) + ".meta")
            if meta.exists():
                mt = meta.read_text(encoding="utf-8")
                def g(k):
                    m = re.search(k + r":\s*([^\n]+)", mt)
                    return m.group(1).strip() if m else None
                it["meta"] = dict(guid=g("guid"), spriteMode=g("spriteMode"), pixelsPerUnit=g("spritePixelsToUnits"),
                                  pivot=g("spritePivot"), meshType=g("spriteMeshType"),
                                  alphaIsTransparency=g("alphaIsTransparency"),
                                  mipmaps=bool(re.search(r"enableMipMap:\s*1", mt)),
                                  filterMode=g("filterMode"), compression=g("textureCompression"))
            if b == "A":
                it["sha_old"] = sha256(t) if t.exists() else None
            report["total_png"] += 1

    # B/D inner README match
    for b in ("B", "D"):
        rp = WORK / b / "README.md"
        if rp.exists():
            report["batches"][b]["nested_readme_match"] = sha256(rp) == sha256(BATCH[b] / "README.md")

    # duplicates among target paths
    targets = {}
    for b in ("A", "B", "C", "D"):
        for it in report["batches"][b]["files"]:
            targets.setdefault(it["target"], []).append(b + ":" + it["file"])
    report["target_collisions"] = {k: v for k, v in targets.items() if len(v) > 1}
    report["unique_targets"] = len(targets)

    out = ROOT / "_r116" / "input_verify.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    json.dump(report, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("errors:", report["errors"])
    print("total_png:", report["total_png"], "unique_targets:", report["unique_targets"],
          "collisions:", report["target_collisions"])
    for b in ("A", "B", "C", "D"):
        fs = report["batches"][b]["files"]
        print(b, "files", len(fs), "sha_ok", sum(1 for x in fs if x["sha_ok"]),
              "dim_ok", sum(1 for x in fs if x.get("dim_ok")),
              "target_exists", sum(1 for x in fs if x.get("target_exists")))
        sizes = sorted(set((tuple(x.get("size") or ()), x.get("mode")) for x in fs))
        print("   sizes/modes:", sizes)
        metas = sorted(set(json.dumps(x.get("meta"), ensure_ascii=False, sort_keys=True) for x in fs if x.get("meta")))
        for m in metas[:6]:
            print("   meta:", m)
    print("report ->", out)


if __name__ == "__main__":
    main()
