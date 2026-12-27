# -*- coding: utf-8 -*-
"""R12.1.3: R12.1.2-vs-R12.1.3 Day10 perf and 7-town combat parity."""
import argparse, hashlib, json, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1213/run"
EXES = {
    "old": ROOT / "Builds/Windows_Unity6_R12.1.2/第十一日.exe",
    "new": ROOT / "Builds/Windows_Unity6/第十一日.exe",
}
FIXTURES = [
    "formal_natural_full9", "formal_natural_management", "formal_residential_dense",
    "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify", "debug_Town60",
]


def canon(o):
    return json.dumps(o, sort_keys=True, ensure_ascii=False, separators=(",", ":"))


def sha_obj(o):
    return hashlib.sha256(canon(o).encode("utf-8")).hexdigest()


def run(cmd, timeout):
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
    return p, round(time.time() - t0, 1)


def perf(which):
    out = OUT / "perf" / which
    save = OUT / "perf_saves" / which
    cmd = [sys.executable, str(ROOT / "Tools/r1162b/iso_runner.py"), "r1212_perf",
           "--exe", str(EXES[which]), "--out", str(out), "--save", str(save),
           "--width", "1600", "--height", "900", "--timeout", "300", "--no-mutex",
           "--", "-r7Town", "test_r1212_inspect"]
    p, sec = run(cmd, 360)
    print(json.dumps({"perf": which, "rc": p.returncode, "seconds": sec}, ensure_ascii=False), flush=True)


def perf_compare():
    rows = []
    for which in ("old", "new"):
        fp = OUT / "perf" / which / "r1212_perf.json"
        if not fp.exists():
            print("MISSING", fp)
            continue
        d = json.loads(fp.read_text(encoding="utf-8-sig"))
        phases = {}
        for ph in d.get("phases", []):
            if "frame_ms" not in ph:
                continue
            phases[ph["label"]] = {
                "targets": ph.get("targets"), "n": ph["frame_ms"].get("n"),
                "avg": ph["frame_ms"].get("avg"), "p50": ph["frame_ms"].get("p50"),
                "p95": ph["frame_ms"].get("p95"), "p99": ph["frame_ms"].get("p99"),
                "max": ph["frame_ms"].get("max"), "over_100": ph["frame_ms"].get("over_100"),
                "over_50": ph["frame_ms"].get("over_50"),
                "runs": ph.get("completed_runs"), "loads": ph.get("loads"),
                "textures": ph.get("textures"), "memory": ph.get("memory"),
            }
        rows.append({"which": which, "fixture": d.get("fixture"), "init_ms": d.get("init_ms"),
                     "total_seconds": d.get("total_seconds"), "cycles": d.get("cycles"),
                     "phases": phases,
                     "run": json.loads((OUT / "perf" / which / "_run.json").read_text(encoding="utf-8-sig"))
                     if (OUT / "perf" / which / "_run.json").exists() else None})
    summary = {
        "schema": "r1213-perf-compare-1",
        "old_build": str(EXES["old"]), "new_build": str(EXES["new"]),
        "old_exe_sha256": hashlib.sha256(EXES["old"].read_bytes()).hexdigest(),
        "new_exe_sha256": hashlib.sha256(EXES["new"].read_bytes()).hexdigest(),
        "runs": rows,
    }
    (OUT / "perf").mkdir(parents=True, exist_ok=True)
    (OUT / "perf" / "perf_compare.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    for r in rows:
        print(r["which"], {k: (v["avg"], v["p99"], v["max"], v["over_100"]) for k, v in r["phases"].items()})
        print(r["which"], "cycles", [(c["cycle"], c["textures"], c["bytes"]) for c in r.get("cycles") or []])


def parity(which):
    for fx in FIXTURES:
        out = OUT / "parity" / which / fx
        save = OUT / "parity_saves" / which / fx
        cmd = [sys.executable, str(ROOT / "Tools/r1162b/iso_runner.py"), "r7_battle",
               "--exe", str(EXES[which]), "--out", str(out), "--save", str(save),
               "--width", "1600", "--height", "900", "--timeout", "600", "--no-mutex",
               "--", "-r7Town", fx, "-r7Speed", "4"]
        p, sec = run(cmd, 660)
        print(json.dumps({"parity": which, "fixture": fx, "rc": p.returncode, "seconds": sec}, ensure_ascii=False), flush=True)


def parity_compare():
    base = OUT / "parity"
    summary = []
    for fx in FIXTURES:
        o = base / "old" / fx / "r7_result.json"
        n = base / "new" / fx / "r7_result.json"
        if not o.exists() or not n.exists():
            print("MISSING", fx, o.exists(), n.exists())
            continue
        a = json.loads(o.read_text(encoding="utf-8-sig"))
        b = json.loads(n.read_text(encoding="utf-8-sig"))
        fields = ["events", "samples", "summary", "diagnostics", "buildingInfo", "houseInfo"]
        cmp = {k: sha_obj(a.get(k)) == sha_obj(b.get(k)) for k in fields}
        ra = json.loads((base / "old" / fx / "r7_scenario_battle.json").read_text(encoding="utf-8-sig"))
        rb = json.loads((base / "new" / fx / "r7_scenario_battle.json").read_text(encoding="utf-8-sig"))
        keys = ["outcome", "ending", "rawOutcome", "rawEnding", "durationSeconds", "populationRequested", "residentsTotal",
                "reachableResidents", "strandedResidents", "rescued", "dissipated", "attacksLanded", "buildingsTotal",
                "buildingsDestroyed", "buildingsSurvived", "heartBuilt", "heartAlive", "kiraCasts", "kiraRescued",
                "waveCount", "events", "seed"]
        diffs = [k for k in keys if ra.get(k) != rb.get(k)]
        rec = {"fixture": fx, "result_hash_equal": cmp, "all_result_equal": all(cmp.values()),
               "battle_diff_keys": diffs, "events_count": [len(a.get("events") or []), len(b.get("events") or [])],
               "old": {k: ra.get(k) for k in ("outcome", "ending", "durationSeconds", "buildingsDestroyed", "events", "seed")},
               "new": {k: rb.get(k) for k in ("outcome", "ending", "durationSeconds", "buildingsDestroyed", "events", "seed")}}
        summary.append(rec)
        print(json.dumps(rec, ensure_ascii=False), flush=True)
    (base / "parity_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    ok = len(summary) == len(FIXTURES) and all(r["all_result_equal"] and not r["battle_diff_keys"] for r in summary)
    print("ALL_EQUAL", ok, len(summary))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("action", choices=["perf-old", "perf-new", "perf-compare", "parity-old", "parity-new", "parity-compare"])
    a = ap.parse_args()
    if a.action == "perf-old": perf("old")
    elif a.action == "perf-new": perf("new")
    elif a.action == "perf-compare": perf_compare()
    elif a.action == "parity-old": parity("old")
    elif a.action == "parity-new": parity("new")
    elif a.action == "parity-compare": parity_compare()


if __name__ == "__main__":
    main()
