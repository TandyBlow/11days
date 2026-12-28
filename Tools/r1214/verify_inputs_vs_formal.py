# -*- coding: utf-8 -*-
"""Verify Art03 A/B sources, frame hashes and relation to formal R12.1.3 static art."""
import csv, hashlib, json
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1214/inputs"
ART01 = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
ARTROOT = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
LOG = ROOT / "_r1213/out/R1213_day10_install_log.csv"

def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""): h.update(b)
    return h.hexdigest()

art = json.loads(ART01.read_text(encoding="utf-8-sig"))
log = list(csv.DictReader(open(LOG, encoding="utf-8-sig")))
changed = {}
for r in log:
    changed.setdefault(r["rid"], []).append((r["state"], r["dir"], r["old_sha256"][:12], r["new_sha256"][:12]))
print("R1213 changed rids:", sorted(changed))
for rid in ["bakery","garden_cabin","stall","apartment","stone_house","stilt_house","row_house"]:
    print(" ", rid, changed.get(rid, "no R1213 change"))
print("\nFormal hashes vs candidate endpoints:")
for batch in ("A","B"):
    cand = json.loads((INP/batch/"candidate.json").read_text(encoding="utf-8-sig"))
    for rid, dirs in cand["sequences"].items():
        for d, s in dirs.items():
            first = INP/batch/"Art03"/s["frames"][0]["file"]
            last = INP/batch/"Art03"/s["frames"][-1]["file"]
            states = art["buildings"][rid]["states"][d]
            for st, fp in (("damaged", first), ("ruin", last)):
                rel = states.get(st)
                formal = ARTROOT / rel if rel else None
                print(f"{rid}#{d} {st}: cand={sha(fp)[:12]} formal={sha(formal)[:12] if formal and formal.exists() else 'MISSING'} equal={formal and formal.exists() and sha(fp)==sha(formal)} rel={rel}")
            # duplicates
            hs = {}
            for f in s["frames"]:
                hs.setdefault(f["sha256"], []).append(f["frame"])
            print("   duplicate hash groups:", {k[:8]: v for k,v in hs.items() if len(v)>1})
print("\nQA B sources vs formal:")
for r in csv.DictReader(open(INP/"B/QA/sources.csv", encoding="utf-8-sig")):
    rid = r["rid"]; kind = "damaged" if "damage" in r["source"] else "ruin"
    rel = art["buildings"][rid]["states"]["SE"].get(kind)
    formal = ARTROOT/rel if rel else None
    print(rid, r["source"], "src", r["sha256"][:12], "final", r["final_source_sha"][:12], "formal", sha(formal)[:12] if formal and formal.exists() else "MISSING",
          "formal==src", formal and formal.exists() and sha(formal)==r["sha256"], "formal==final", formal and formal.exists() and sha(formal)==r["final_source_sha"])
