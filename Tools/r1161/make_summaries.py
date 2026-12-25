# -*- coding: utf-8 -*-
"""R11.6.1: rebuild runs/_all.json from per-run _run.json; collapse10 and battle7 CSVs."""
import csv
import glob
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RUNS = os.path.join(ROOT, "_r1161", "runs")
OUT = os.path.join(HERE, "out")


def main():
    allr = {}
    for p in glob.glob(os.path.join(RUNS, "*", "_run.json")):
        try:
            r = json.load(open(p, encoding="utf-8-sig"))
        except Exception as e:
            print("bad", p, e)
            continue
        allr[r["name"]] = r
    ordered = sorted(allr.values(), key=lambda r: r.get("time", ""))
    json.dump(ordered, open(os.path.join(RUNS, "_all.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("runs", len(ordered))

    crows = []
    for p in sorted(glob.glob(os.path.join(RUNS, "collapse_show_r1161*"))):
        name = os.path.basename(p)
        rj = os.path.join(p, "result_r7_r8.json")
        if not os.path.exists(rj):
            continue
        d = json.load(open(rj, encoding="utf-8-sig"))
        run = allr.get(name, {})
        fails = [c for c in d.get("checks", []) if not c.startswith("PASS")]
        crows.append({"run": name, "pass": d.get("pass"), "fail": d.get("fail"),
                      "elapsed_s": d.get("elapsed_seconds"), "seconds": run.get("seconds"),
                      "rc": run.get("rc"), "real_unchanged": run.get("real_unchanged"),
                      "fails": " | ".join(fails)[:300]})
    if crows:
        with open(os.path.join(OUT, "R1161_collapse10.csv"), "w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, fieldnames=list(crows[0].keys()))
            w.writeheader()
            w.writerows(crows)
    print("collapse rows", len(crows))

    brows = []
    for p in sorted(glob.glob(os.path.join(RUNS, "b7_*"))):
        name = os.path.basename(p)
        rp = os.path.join(p, "r7_battle_report.json")
        if not os.path.exists(rp):
            continue
        d = json.load(open(rp, encoding="utf-8-sig"))
        a1 = d.get("art01") or {}
        a3 = d.get("art03") or {}
        res = json.load(open(os.path.join(p, "result_r7_town.json"), encoding="utf-8-sig")) if os.path.exists(os.path.join(p, "result_r7_town.json")) else {}
        run = allr.get(name, {})
        brows.append({
            "town": name, "outcome": d.get("outcome"), "ending": d.get("ending"),
            "ending_scheme": d.get("ending_scheme"), "duration_s": d.get("durationSeconds"),
            "real_seconds": d.get("realSeconds"), "fountain_hp": d.get("fountainHp"),
            "fountain_max_hp": d.get("fountainMaxHp"), "fountain_destroyed": d.get("fountainDestroyed"),
            "buildings_total": d.get("buildingsTotal"), "destroyed": d.get("buildingsDestroyed"),
            "survived": d.get("buildingsSurvived"), "heart_destroyed": d.get("heartDestroyed"),
            "art01_bound": a1.get("bound"), "art01_unbound": a1.get("unbound"),
            "runtime_missing_keys": ",".join(a1.get("runtimeMissingKeys") or []),
            "art03_loaded": a3.get("loadedTextures"), "art03_loads": a3.get("totalLoads"),
            "pass": res.get("pass"), "fail": res.get("fail"), "rc": run.get("rc"),
            "real_unchanged": run.get("real_unchanged"),
        })
    if brows:
        with open(os.path.join(OUT, "R1161_battle7.csv"), "w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, fieldnames=list(brows[0].keys()))
            w.writeheader()
            w.writerows(brows)
    print("battle7 rows", len(brows))


if __name__ == "__main__":
    main()
