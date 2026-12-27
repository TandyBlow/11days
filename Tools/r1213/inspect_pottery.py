import hashlib
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
cm = json.loads((ROOT / "Assets/Resources/Day10R7/collapse_manifest.json").read_text(encoding="utf-8-sig"))
print("collapse manifest keys", list(cm.keys()), "seqs", len(cm.get("sequences", {})))
print("pottery keys", [k for k in cm.get("sequences", {}) if "pottery" in k])
pot = cm.get("sequences", {}).get("pottery_shop")
print(json.dumps(pot, ensure_ascii=False, indent=1)[:2500])
old_man = json.loads((ROOT / "_r1213/backup_day10_r1213/Assets/Resources/Day10R7/art01_manifest.json").read_text(encoding="utf-8-sig"))
new_man = json.loads((ROOT / "Assets/Resources/Day10R7/art01_manifest.json").read_text(encoding="utf-8-sig"))
from collections import Counter
op = [r["path"] for r in old_man["files"]]
np = [r["path"] for r in new_man["files"]]
print("old files", len(op), "unique", len(set(op)), "dups", [x for x, c in Counter(op).items() if c > 1][:5])
print("new files", len(np), "unique", len(set(np)))
print("old counts", old_man.get("counts"))
print("new counts", new_man.get("counts"))
print("old bytes raw sum", sum(r["bytes"] for r in old_man["files"]), "unique sum", sum({r["path"]: r["bytes"] for r in old_man["files"]}.values()))
print("gap entries", len(new_man.get("gaps", [])), [g.get("item") for g in new_man.get("gaps", [])][-5:])
for p in (ROOT / "_r1213/ext_day10/animation").rglob("*"):
    if p.is_file():
        im = Image.open(p)
        print("EXT anim", p, im.size, im.mode, hashlib.sha256(p.read_bytes()).hexdigest())
for p in (ROOT / "_r1213/ext_day10/Optional").glob("*.png"):
    im = Image.open(p)
    print("EXT opt", p.name, im.size, im.mode, hashlib.sha256(p.read_bytes()).hexdigest())
# existing first frames
if pot:
    for dk, sd in pot.items():
        fr = sd.get("frames", [])
        print("pottery dir", dk, "frames", len(fr), "dur", sd.get("durationSeconds"), "ppu", sd.get("ppu"), "pivot", sd.get("pivot"))
        for i in (0, 1, 2, 3, 10, 20, 32):
            if i < len(fr):
                fp = ROOT / "Assets/StreamingAssets/Day10R7/Art03" / fr[i]["file"]
                print(" ", i, fr[i], "exists", fp.exists(), "sha", hashlib.sha256(fp.read_bytes()).hexdigest()[:16] if fp.exists() else "")
