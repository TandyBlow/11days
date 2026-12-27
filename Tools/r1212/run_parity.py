# -*- coding: utf-8 -*-
"""R12.1.2 combat parity: same snapshot + seed on R12.1.1 build and R12.1.2 build."""
import argparse, hashlib, json, subprocess, sys, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / "_r1212/parity"
EXES = {
    "old": ROOT / "Builds/Windows_Unity6_R12.1.1/第十一日.exe",
    "new": ROOT / "Builds/Windows_Unity6/第十一日.exe",
}
FIXTURES = [
    "formal_natural_full9",
    "formal_natural_management",
    "formal_residential_dense",
    "formal_peripheral_residential",
    "formal_commerce_first",
    "formal_decoration_beautify",
    "debug_Town60",
]


def canon(o):
    return json.dumps(o, sort_keys=True, ensure_ascii=False, separators=(",", ":"))


def sha_obj(o):
    return hashlib.sha256(canon(o).encode("utf-8")).hexdigest()


def run_one(build, fx):
    out = OUT / build / fx
    save = OUT / "saves" / build / fx
    cmd = [sys.executable, str(ROOT / "Tools/r1162b/iso_runner.py"), "r7_battle",
           "--exe", str(EXES[build]), "--out", str(out), "--save", str(save),
           "--width", "1600", "--height", "900", "--timeout", "600", "--no-mutex",
           "--", "-r7Town", fx, "-r7Speed", "4"]
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    print(json.dumps({"build": build, "fixture": fx, "rc": p.returncode, "seconds": round(time.time() - t0, 1)}, ensure_ascii=False), flush=True)
    rec = None
    if (out / "r7_scenario_battle.json").exists():
        rep = json.load(open(out / "r7_scenario_battle.json", encoding="utf-8-sig"))
        rec = {k: rep.get(k) for k in ("outcome", "ending", "rawOutcome", "rawEnding", "outcomeReason", "durationSeconds",
                                       "populationRequested", "populationAllocated", "residentsTotal", "reachableResidents",
                                       "strandedResidents", "rescued", "dissipated", "attacksLanded", "buildingsTotal",
                                       "buildingsDestroyed", "buildingsSurvived", "heartBuilt", "heartAlive", "kiraCasts",
                                       "kiraRescued", "waveCount", "events", "seed", "warnings", "blockedHouses")}
        rec["battle_mode"] = "fixture"
        rec["ngplus_unlocked"] = (save / "ngplus.unlocked").exists()
        rec["rc"] = p.returncode
        rec["run_checks"] = [c for c in json.load(open(out / "result_r7_battle.json", encoding="utf-8-sig")).get("checks", []) if c.startswith("FAIL")] if (out / "result_r7_battle.json").exists() else None
    return rec


def compare():
    summary = []
    for fx in FIXTURES:
        o = OUT / "old" / fx / "r7_result.json"
        n = OUT / "new" / fx / "r7_result.json"
        if not o.exists() or not n.exists():
            print("MISSING", fx, o.exists(), n.exists())
            continue
        a = json.load(open(o, encoding="utf-8-sig"))
        b = json.load(open(n, encoding="utf-8-sig"))
        fields = ["events", "samples", "summary", "diagnostics", "buildingInfo", "houseInfo"]
        cmp = {k: sha_obj(a.get(k)) == sha_obj(b.get(k)) for k in fields}
        rep_a = json.load(open(OUT / "old" / fx / "r7_scenario_battle.json", encoding="utf-8-sig"))
        rep_b = json.load(open(OUT / "new" / fx / "r7_scenario_battle.json", encoding="utf-8-sig"))
        keys = ["outcome", "ending", "rawOutcome", "rawEnding", "durationSeconds", "populationRequested", "residentsTotal",
                "reachableResidents", "strandedResidents", "rescued", "dissipated", "attacksLanded", "buildingsTotal",
                "buildingsDestroyed", "buildingsSurvived", "heartBuilt", "heartAlive", "kiraCasts", "kiraRescued", "waveCount", "events", "seed"]
        diffs = [k for k in keys if rep_a.get(k) != rep_b.get(k)]
        # final hp changes are the last per-building events in events
        hp_events = [e for e in (a.get("events") or []) if isinstance(e, dict) and str(e.get("type", "")).find("building") >= 0]
        ev_a = a.get("events") or []
        ev_b = b.get("events") or []
        rec = {"fixture": fx, "result_hash_equal": cmp, "all_result_equal": all(cmp.values()), "battle_diff_keys": diffs,
               "old": {k: rep_a.get(k) for k in ("outcome", "ending", "durationSeconds", "buildingsDestroyed", "events", "seed")},
               "new": {k: rep_b.get(k) for k in ("outcome", "ending", "durationSeconds", "buildingsDestroyed", "events", "seed")},
               "events_count": [len(ev_a), len(ev_b)], "building_events": len(hp_events),
               "old_ngplus": (OUT / "saves/old" / fx / "ngplus.unlocked").exists(),
               "new_ngplus": (OUT / "saves/new" / fx / "ngplus.unlocked").exists()}
        summary.append(rec)
        print(json.dumps(rec, ensure_ascii=False), flush=True)
    (OUT / "parity_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print("ALL_EQUAL", all(r["all_result_equal"] and not r["battle_diff_keys"] for r in summary), len(summary))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("action", choices=["old", "new", "compare", "one"])
    ap.add_argument("--fixture", default="")
    ap.add_argument("--build", default="new")
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if a.action in ("old", "new"):
        fxs = [a.fixture] if a.fixture else FIXTURES
        for fx in fxs:
            run_one(a.action, fx)
    elif a.action == "one":
        print(json.dumps(run_one(a.build, a.fixture), ensure_ascii=False, indent=1))
    else:
        compare()


if __name__ == "__main__":
    main()
