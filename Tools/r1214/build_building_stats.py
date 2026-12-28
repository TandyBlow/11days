# -*- coding: utf-8 -*-
"""R12.1.4 per-building appearance/destroyed/in-camera/visible-seconds CSV from r7 camera_visibility."""
import csv, json, sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1214/out"
NATURAL = ROOT / "_r1214/run/full9/r7_battle_report.json"
PARITY = ROOT / "_r1214/run/parity/new"
FIXTURES = [
    "formal_natural_full9", "formal_natural_management", "formal_residential_dense",
    "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify", "debug_Town60",
]
MANIFEST = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"


def readj(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


def rows_from(vis, group, scenario, fixture):
    out = []
    for r in vis or []:
        out.append({
            "sample_group": group, "scenario": scenario, "fixture": fixture,
            "building_index": r.get("index", r.get("building_index", "")), "uid": r.get("uid", ""),
            "rid": r.get("rid", ""), "dir": r.get("dir", ""), "style_id": r.get("styleId", r.get("style_id", "")),
            "base_id": r.get("baseId", r.get("base_id", "")), "rot": r.get("rot", ""),
            "is_true": r.get("isTrue", r.get("is_true", "")), "kind": r.get("kind", ""),
            "seq_key": r.get("seqKey", r.get("seq_key", "")), "seq_variant": r.get("seqVariant", r.get("seq_variant", "")),
            "destroyed": r.get("destroyed", ""), "destroyed_at": r.get("destroyedAt", r.get("destroyed_at", "")),
            "visible_seconds": r.get("visibleSeconds", r.get("visible_seconds", 0)),
            "in_camera_destroyed": r.get("inCameraDestroyed", r.get("in_camera_destroyed", False)),
        })
    return out


def as_bool(v):
    return v is True or str(v).lower() == "true"


def manifest_rids():
    d = readj(MANIFEST)
    rids = set()
    sm = d.get("stateMap") or {}
    for k, v in sm.items():
        rids.add(k)
        if isinstance(v, dict):
            for kk in v.keys():
                if kk not in ("damaged", "critical", "ruin", "ruin_smolder", "doors", "states"):
                    pass
    for k in (d.get("buildings") or {}).keys():
        rids.add(k)
    return sorted(x for x in rids if x and x != "heart_of_sea")


def summarize(rows, all_rids):
    by = defaultdict(lambda: {"appearance": 0, "destroyed": 0, "in_cam": 0, "vis": 0.0, "scenarios": set(), "dirs": set()})
    for r in rows:
        rid = r["rid"]
        if not rid:
            continue
        b = by[rid]
        b["appearance"] += 1
        if as_bool(r["destroyed"]):
            b["destroyed"] += 1
        if as_bool(r["in_camera_destroyed"]):
            b["in_cam"] += 1
        try:
            b["vis"] += float(r["visible_seconds"] or 0)
        except Exception:
            pass
        b["scenarios"].add(r["scenario"])
        if r["dir"]:
            b["dirs"].add(r["dir"])
    out = []
    for rid in sorted(set(list(by.keys()) + list(all_rids))):
        b = by.get(rid)
        if not b:
            out.append({"rid": rid, "appearance_count": 0, "destroyed_count": 0, "destroyed_rate": "",
                        "in_camera_destroyed_count": 0, "visible_seconds_total": 0.0, "visible_seconds_avg": "",
                        "sample_scenarios": "", "dirs_seen": "", "zero_sample_flag": 1,
                        "note": "zero_sample_not_inferred"})
            continue
        a = b["appearance"]
        out.append({"rid": rid, "appearance_count": a, "destroyed_count": b["destroyed"],
                    "destroyed_rate": round(b["destroyed"] / a, 6) if a else "",
                    "in_camera_destroyed_count": b["in_cam"],
                    "visible_seconds_total": round(b["vis"], 3),
                    "visible_seconds_avg": round(b["vis"] / a, 4) if a else "",
                    "sample_scenarios": ";".join(sorted(b["scenarios"])),
                    "dirs_seen": ";".join(sorted(b["dirs"])), "zero_sample_flag": 0, "note": ""})
    return out


def write_csv(path, rows, cols):
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)


def main():
    all_rids = manifest_rids()
    natural_rows = []
    full = readj(NATURAL)
    battle = full.get("battle") if isinstance(full.get("battle"), dict) else full
    vis = battle.get("camera_visibility") if battle else None
    if not vis:
        print("ERROR natural full9 camera_visibility missing", flush=True)
    natural_rows += rows_from(vis, "natural", "full9_natural", "full9_natural")
    hist_rows = []
    for fx in FIXTURES:
        p = PARITY / fx / "r7_battle_report.json"
        if not p.exists():
            print("MISSING parity", fx, flush=True)
            continue
        b = readj(p)
        v = b.get("camera_visibility")
        if not v:
            print("WARN no camera_visibility", fx, flush=True)
        hist_rows += rows_from(v, "historical", "r7_battle_" + fx, fx)
    ep = ROOT / "_r1214/run/e_natural/run/r7_battle_report.json"
    if ep.exists():
        eh = readj(ep)
        hist_rows += rows_from(eh.get("camera_visibility"), "historical", "r7_battle_e_natural_town", "e_natural_town")
    else:
        print("MISSING e_natural battle report", flush=True)
    all_rows = natural_rows + hist_rows
    cols = ["sample_group", "scenario", "fixture", "building_index", "uid", "rid", "dir", "style_id", "base_id",
            "rot", "is_true", "kind", "seq_key", "seq_variant", "destroyed", "destroyed_at", "visible_seconds", "in_camera_destroyed"]
    write_csv(OUT / "R1214_building_samples.csv", all_rows, cols)
    scols = ["rid", "appearance_count", "destroyed_count", "destroyed_rate", "in_camera_destroyed_count",
             "visible_seconds_total", "visible_seconds_avg", "sample_scenarios", "dirs_seen", "zero_sample_flag", "note"]
    write_csv(OUT / "R1214_building_stats_natural.csv", summarize(natural_rows, all_rids), scols)
    write_csv(OUT / "R1214_building_stats_historical.csv", summarize(hist_rows, all_rids), scols)
    write_csv(OUT / "R1214_building_stats_all.csv", summarize(all_rows, all_rids), scols)
    # by rid+dir
    by_dir = defaultdict(list)
    for r in all_rows:
        by_dir[(r["rid"], r["dir"])].append(r)
    drows = []
    for (rid, dr), rs in sorted(by_dir.items()):
        a = len(rs)
        d = sum(1 for r in rs if as_bool(r["destroyed"]))
        ic = sum(1 for r in rs if as_bool(r["in_camera_destroyed"]))
        vs = sum(float(r["visible_seconds"] or 0) for r in rs)
        drows.append({"rid": rid, "dir": dr, "appearance_count": a, "destroyed_count": d, "destroyed_rate": round(d / a, 6),
                      "in_camera_destroyed_count": ic, "visible_seconds_total": round(vs, 3), "visible_seconds_avg": round(vs / a, 4),
                      "sample_scenarios": ";".join(sorted(set(r["scenario"] for r in rs)))})
    write_csv(OUT / "R1214_building_stats_by_dir.csv", drows,
              ["rid", "dir", "appearance_count", "destroyed_count", "destroyed_rate", "in_camera_destroyed_count",
               "visible_seconds_total", "visible_seconds_avg", "sample_scenarios"])
    summary = {"schema": "r1214-building-stats-1", "natural_samples": len(natural_rows), "historical_samples": len(hist_rows),
               "natural_rids": len(set(r["rid"] for r in natural_rows)), "historical_rids": len(set(r["rid"] for r in hist_rows)),
               "manifest_rids": len(all_rids), "natural_scenarios": sorted(set(r["scenario"] for r in natural_rows)),
               "historical_scenarios": sorted(set(r["scenario"] for r in hist_rows)),
               "natural_camera_visibility_present": bool(vis)}
    (OUT / "R1214_building_stats_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
