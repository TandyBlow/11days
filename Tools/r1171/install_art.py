# -*- coding: utf-8 -*-
"""R11.7.1: copy accepted R11.6.2-A sprites over runtime targets, keeping .meta/GUID; back up old PNGs."""
import csv, hashlib, json, shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1171/input_r1162a"
OUT = ROOT / "_r1171/out"
BAK = ROOT / "_r1171/old_sprites"
APPLY = "--apply" in sys.argv


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def targets(rel):
    t = [rel]
    if rel.endswith("_np.png"):
        t.append(rel[:-7] + ".png")
    else:
        t.append(rel[:-4] + "_np.png")
    return [x for x in t if (ROOT / x).exists()]


def main():
    BAK.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(open(OUT / "R1171_asset_decisions.csv", encoding="utf-8-sig")))
    rec = []
    for r in rows:
        if not r["decision"].startswith("installed"):
            continue
        s = r["sprite"]
        bucket = "candidate" if r["decision"] and r["status_pack"] == "candidate" else "review"
        src = INP / bucket / (s + ".png")
        for rel in targets(r["baselinePath"]):
            dst = ROOT / rel
            meta = Path(str(dst) + ".meta")
            ok = src.exists() and dst.exists() and meta.exists()
            if not ok:
                print("MISSING", s, rel, src.exists(), dst.exists(), meta.exists())
                continue
            msha = sha(meta)
            guid = [l for l in meta.read_text(encoding="utf-8").splitlines() if l.startswith("guid:")][0]
            if APPLY:
                if not (BAK / dst.name).exists():
                    shutil.copy2(dst, BAK / dst.name)
                shutil.copy2(src, dst)
            rec.append(dict(sprite=s, src=str(src.relative_to(ROOT)), dst=rel, new_sha256=sha(src), old_sha256=sha(BAK / dst.name) if (BAK / dst.name).exists() else sha(dst),
                            guid=guid, meta_sha256=msha, meta_unchanged=(sha(meta) == msha), applied=APPLY))
    json.dump(rec, open(OUT / "R1171_art_install.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("mode", "APPLY" if APPLY else "dry", "files", len(rec), "sprites", len(set(x["sprite"] for x in rec)))
    for x in rec:
        print(" ", x["sprite"], "->", x["dst"].split("/")[-1], x["new_sha256"][:12], "old", x["old_sha256"][:12], x["guid"], "meta_ok", x["meta_unchanged"])


if __name__ == "__main__":
    main()
