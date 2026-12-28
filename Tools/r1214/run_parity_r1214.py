# -*- coding: utf-8 -*-
"""R12.1.4: 7-town same-seed battle parity against R12.1.3 baseline + normal-battle frame stats."""
import argparse, hashlib, json, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1214/run/parity"
OLD = ROOT / "_r1213/run/parity/new"
EXE = ROOT / "Builds/Windows_Unity6/第十一日.exe"
FIXTURES = [
    "formal_natural_full9", "formal_natural_management", "formal_residential_dense",
    "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify", "debug_Town60",
]
C_RIDS = ["r56_fish_shop_v0", "r56_cafe_v0", "r56_flower_shop_v0", "coastal_restaurant", "pottery_shop"]


def canon(o):
    return json.dumps(o, sort_keys=True, ensure_ascii=False, separators=(",", ":"))


def sha_obj(o):
    return hashlib.sha256(canon(o).encode("utf-8")).hexdigest()


def readj(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


def run_new():
    for fx in FIXTURES:
        out = OUT / "new" / fx
        save = ROOT / "_r1214/run/parity_saves/new" / fx
        cmd = [sys.executable, str(ROOT / "Tools/r1162b/iso_runner.py"), "r7_battle",
               "--exe", str(EXE), "--out", str(out), "--save", str(save),
               "--width", "1600", "--height", "900", "--timeout", "600", "--no-mutex",
               "--", "-r7Town", fx, "-r7Speed", "4"]
        t0 = time.time()
        p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=660)
        print(json.dumps({"parity": "new", "fixture": fx, "rc": p.returncode, "seconds": round(time.time() - t0, 1)}, ensure_ascii=False), flush=True)


def c_presence(fx):
    rep = OUT / "new" / fx / "r7_battle_report.json"
    if not rep.exists():
        return {}
    d = readj(rep)
    out = {}
    for r in d.get("camera_visibility") or []:
        rid = str(r.get("rid") or "")
        for c in C_RIDS:
            if rid == c or rid.startswith(c + "_v"):
                out[rid] = out.get(rid, 0) + 1
    for s in (d.get("art03") or {}).get("sequences") or []:
        k = str(s.get("key") or "")
        rid = k.split("#")[0]
        for c in C_RIDS:
            if rid == c or rid.startswith(c + "_v"):
                if s.get("loaded") or s.get("users"):
                    out["seq_loaded:" + rid] = max(out.get("seq_loaded:" + rid, 0), s.get("loaded") or 0)
    return out


def compare():
    summary = []
    for fx in FIXTURES:
        o = OLD / fx / "r7_result.json"
        n = OUT / "new" / fx / "r7_result.json"
        if not o.exists() or not n.exists():
            print("MISSING", fx, o.exists(), n.exists())
            continue
        a, b = readj(o), readj(n)
        fields = ["events", "samples", "summary", "diagnostics", "buildingInfo", "houseInfo"]
        cmp = {k: sha_obj(a.get(k)) == sha_obj(b.get(k)) for k in fields}
        ra = readj(OLD / fx / "r7_scenario_battle.json")
        rb = readj(OUT / "new" / fx / "r7_scenario_battle.json")
        keys = ["outcome", "ending", "rawOutcome", "rawEnding", "durationSeconds", "populationRequested", "residentsTotal",
                "reachableResidents", "strandedResidents", "rescued", "dissipated", "attacksLanded", "buildingsTotal",
                "buildingsDestroyed", "buildingsSurvived", "heartBuilt", "heartAlive", "kiraCasts", "kiraRescued",
                "waveCount", "events", "seed"]
        diffs = [k for k in keys if ra.get(k) != rb.get(k)]
        po = (ra.get("perf") or {})
        pn = (rb.get("perf") or {})
        rec = {
            "fixture": fx, "result_hash_equal": cmp, "all_result_equal": all(cmp.values()),
            "battle_diff_keys": diffs, "events_count": [len(a.get("events") or []), len(b.get("events") or [])],
            "old": {k: ra.get(k) for k in ("outcome", "ending", "durationSeconds", "buildingsDestroyed", "events", "seed")},
            "new": {k: rb.get(k) for k in ("outcome", "ending", "durationSeconds", "buildingsDestroyed", "events", "seed")},
            "normal_battle_perf": {
                "old_p99_ms": round(float(po.get("p99_ms") or 0), 2), "new_p99_ms": round(float(pn.get("p99_ms") or 0), 2),
                "old_p95_ms": round(float(po.get("p95_ms") or 0), 2), "new_p95_ms": round(float(pn.get("p95_ms") or 0), 2),
                "old_max_ms": round(float(po.get("max_ms") or 0), 2), "new_max_ms": round(float(pn.get("max_ms") or 0), 2),
                "old_over_33ms": po.get("over_33ms"), "new_over_33ms": pn.get("over_33ms"),
                "old_over_100ms": po.get("over_100ms"), "new_over_100ms": pn.get("over_100ms"),
                "old_frames": po.get("frames"), "new_frames": pn.get("frames"),
            },
            "c_rids_present": c_presence(fx),
        }
        summary.append(rec)
        print(json.dumps(rec, ensure_ascii=False), flush=True)
    (OUT / "parity_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    ok = len(summary) == len(FIXTURES) and all(r["all_result_equal"] and not r["battle_diff_keys"] for r in summary)
    print("ALL_EQUAL", ok, len(summary), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("action", choices=["run", "compare", "all"])
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if a.action in ("run", "all"):
        run_new()
    if a.action in ("compare", "all"):
        compare()


if __name__ == "__main__":
    main()
