# -*- coding: utf-8 -*-
"""Compare runtime R58 mask/diagnostics against Python zoning and layout audit results."""
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import SIM, EVAL, REVISED, INPUT, GEN
from zoning import get_zoning

SH = SIM / "shots"
out = {}


def parse_diag(p):
    d = {"species": {}, "placedList": [], "trees": []}
    sec = ""
    for line in p.read_text(encoding="utf-8").splitlines():
        if line.startswith("# placed"):
            sec = "placed"
            continue
        if line.startswith("# trees"):
            sec = "trees"
            continue
        if sec == "placed" and line.startswith("B "):
            parts = line.split()
            d["placedList"].append((parts[1], int(parts[2]), int(parts[3])))
        elif sec == "trees" and line.startswith("T "):
            d["trees"].append(line)
        elif line.startswith("species "):
            k, v = line[8:].split("=", 1)
            d["species"][k] = int(v)
        elif "=" in line:
            for tok in line.split():
                if "=" in tok:
                    k, v = tok.split("=", 1)
                    d[k] = v
    return d


# 1) runtime mask vs python
mask_path = SH / "verify" / "_mask_r58.txt"
if mask_path.exists():
    lines = mask_path.read_text(encoding="utf-8").splitlines()
    rows = [l for l in lines if len(l) == 100 and set(l) <= set("01")]
    z = get_zoning()
    vm = z.valid_mask()
    diff = []
    runtime_n = 0
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            rt = ch == "1"
            py = vm[x][y]
            if rt:
                runtime_n += 1
            if rt != py:
                diff.append((x, y, rt, py))
    meta = {l.split("=")[0]: l.split("=")[1] for l in lines if "=" in l and not set(l) <= set("01") and not l.startswith("#")}
    out["mask"] = {
        "rows": len(rows), "runtimeBuildable": runtime_n, "pythonBuildable": int(sum(sum(1 for v in col if v) for col in vm)),
        "same": len(diff) == 0, "mismatchCount": len(diff), "mismatchSample": diff[:10], "meta": meta,
        "expect4672": runtime_n == 4692,
    }

# 2) strict reject checks
old_audit = json.load(open(EVAL / "old_layout_audit.json", encoding="utf-8"))


def old_vio_count(name):
    if isinstance(old_audit, dict):
        for k, v in old_audit.items():
            if isinstance(v, dict) and v.get("name") == name:
                return len(v.get("violations", []))
            if isinstance(v, list):
                for e in v:
                    if isinstance(e, dict) and e.get("name") == name:
                        return len(e.get("violations", []))
    return None


def layout_count(p):
    return len(json.load(open(p, encoding="utf-8"))["buildings"])


rej = {}
for shot, layout, key in [
    ("reject_town60", INPUT / "r56_town60_mixed.json", "town60_mixed"),
    ("reject_5602", INPUT / "random_5602.json", "random_5602"),
    ("reject_5606", INPUT / "random_5606.json", "random_5606"),
    ("compat_5605_clean", INPUT / "random_5605.json", "random_5605"),
]:
    p = SH / "verify" / ("_diag_" + shot + ".txt")
    if not p.exists():
        rej[shot] = {"missing": True}
        continue
    d = parse_diag(p)
    n = layout_count(layout)
    rej[shot] = {
        "entries": n, "placed": int(d.get("placed", -1)), "lastRejected": int(d.get("r58LastRejected", -1)),
        "expectedViolations": old_vio_count(key), "freeBuild": d.get("freeBuild"), "buildableCells": d.get("buildableCells"),
    }
out["reject"] = rej

# 3) pine compat on revised town60 (home shot diag)
vis = SH / "visual"
if (vis / "_diag_home_r58_town60_rev.txt").exists():
    d = parse_diag(vis / "_diag_home_r58_town60_rev.txt")
    pine_entries = json.load(open(REVISED / "town60_mixed_rev.json", encoding="utf-8"))["buildings"]
    old_pine_src = [(e["gridX"], e["gridY"]) for e in pine_entries if e["buildingName"] == "r55_tree_pine_2x2"]
    round_placed = [(x, y) for n, x, y in d["placedList"] if n == "r58_tree_round_2x2"]
    compat = {
        "oldPineInjected": d.get("pineInjected"),
        "oldPinePlaced": int(d.get("oldPine", -1)),
        "roundCount": d["species"].get("r58_tree_round_2x2", 0),
        "oldPineSourceCoords": sorted(old_pine_src),
        "roundPlacedCoords": sorted(round_placed),
        "allPineCoordsMappedToRound": all(c in round_placed for c in old_pine_src),
        "placed": int(d.get("placed", -1)), "entries": len(pine_entries),
        "lastRejected": int(d.get("r58LastRejected", -1)),
        "treesWithVisual": sum(1 for l in d["trees"] if "visual=True" in l),
        "treesWithShadow": sum(1 for l in d["trees"] if "shadow=True" in l),
        "treesTotal": len(d["trees"]),
        "treeSample": d["trees"][:4],
        "species": d["species"],
        "fountainPrefab": d.get("fountainPrefab", ""),
    }
    out["compat"] = compat

# 4) all visual + seed diags strict check
diags = {}
for folder in ["visual", "seeds", "verify"]:
    for p in sorted((SH / folder).glob("_diag_*.txt")):
        d = parse_diag(p)
        if "placed" in d:
            diags[folder + "/" + p.stem] = {
                "placed": int(d.get("placed", -1)), "rejected": int(d.get("r58LastRejected", -1)),
                "buildableCells": d.get("buildableCells"), "species": d["species"] if folder != "seeds" else None,
            }
out["diags"] = diags
out["allNewLayoutsZeroRejected"] = all(v["rejected"] == 0 for k, v in diags.items() if any(s in k for s in ("_diag_home", "_diag_east_r58", "_diag_trees_r58", "_diag_random_")))
out["seedsRejectedZero"] = all(v["rejected"] == 0 and v["placed"] > 0 for k, v in diags.items() if k.startswith("seeds/"))

# 5) save isolation hash check
out["realSave"] = json.load(open(EVAL / "real_save_hash.json", encoding="utf-8")) if (EVAL / "real_save_hash.json").exists() else None

json.dump(out, open(EVAL / "runtime_check.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(json.dumps({k: out[k] for k in ("mask", "reject", "compat") if k in out}, ensure_ascii=False, indent=1)[:3500])
print("allNewZeroRejected", out["allNewLayoutsZeroRejected"], "seedsZero", out["seedsRejectedZero"])
