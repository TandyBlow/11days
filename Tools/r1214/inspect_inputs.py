# -*- coding: utf-8 -*-
"""Summarize Art03 A/B candidate.json, verify per-frame hashes, compare with formal manifests."""
import hashlib, json, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1214/inputs"
ART01 = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
COL = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
ARTROOT = ROOT / "Assets/StreamingAssets/Day10R7/Art01"

def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""): h.update(b)
    return h.hexdigest()

art = json.loads(ART01.read_text(encoding="utf-8-sig"))
col = json.loads(COL.read_text(encoding="utf-8-sig"))
print("FORMAL collapse seqs:", sorted((r, d, len(s.get("frames", []))) for r, ds in col.get("sequences", {}).items() for d, s in ds.items()))
for batch in ("A", "B"):
    cand = json.loads((INP / batch / "candidate.json").read_text(encoding="utf-8-sig"))
    print("\n== BATCH", batch, "top keys", list(cand.keys()))
    for rid, dirs in cand["sequences"].items():
        for d, s in dirs.items():
            frames = s["frames"]
            bad = [f["file"] for f in frames if sha(INP / batch / "Art03" / f["file"]) != f["sha256"]]
            times = [(f["frame"], round(f["t"], 4), round(f["duration"], 4)) for f in frames]
            print(f"\n-- {rid}#{d}: n={len(frames)} dur={s.get('durationSeconds')} ppu={s.get('ppu')} pivot={s.get('pivot')} keys={sorted(s.keys())}")
            print("   sync:", s.get("sync"), "note:", s.get("note"), "official:", s.get("official"))
            print("   hash_mismatch:", bad)
            print("   schedule:", times[:6], "...", times[-4:])
            print("   formal art:", rid, "->", {k: v for k, v in (art["buildings"].get(rid, {}).get("states", {}) or {}).items() if k == "SE"})
            print("   formal seq exists:", rid in col.get("sequences", {}) and d in col["sequences"][rid])
print("\nQA A inputs.txt:"); print((INP / "A/QA/inputs.txt").read_text(encoding="utf-8-sig")[:2000])
print("\nQA B sources.csv:"); print((INP / "B/QA/sources.csv").read_text(encoding="utf-8-sig")[:2000])
