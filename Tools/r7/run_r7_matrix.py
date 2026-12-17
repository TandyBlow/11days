# -*- coding: utf-8 -*-
"""Run the R7 Release verification matrix through run_fix_scenario.py (isolated saves)."""
import argparse
import json
import os
import shutil
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RUNNER = os.path.join(ROOT, "Tools", "r6fix", "run_fix_scenario.py")
EXE = os.path.join(ROOT, "Builds", "Windows_R7", "第十一日.exe")
OUT = os.path.join(ROOT, "_r7verify", "final")
NO_MUTEX = False

# name, scenario, width, height, timeout, extra args
FIXTURES = [
    ("battle_full9", "r7_battle", 1920, 1080, 260, ["-r7Town", "formal_natural_full9", "-r7Expect", "victory", "-r7ExpectEnding", "good", "-r7ExpectTitle", "好结局"]),
    ("battle_full9_input", "r7_battle", 1920, 1080, 300, ["-r7Town", "formal_natural_full9", "-r7inputtest", "-r7Expect", "victory", "-r7ExpectEnding", "good", "-r7ExpectTitle", "好结局"]),
    ("battle_natural_management", "r7_battle", 1920, 1080, 260, ["-r7Town", "formal_natural_management", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_dense", "r7_battle", 1920, 1080, 220, ["-r7Town", "formal_residential_dense", "-r7Speed", "2", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_peripheral", "r7_battle", 1920, 1080, 220, ["-r7Town", "formal_peripheral_residential", "-r7Speed", "2", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_commerce", "r7_battle", 1920, 1080, 220, ["-r7Town", "formal_commerce_first", "-r7Speed", "2", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_beautify", "r7_battle", 1920, 1080, 220, ["-r7Town", "formal_decoration_beautify", "-r7Speed", "2", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_town60", "r7_battle", 1920, 1080, 220, ["-r7Town", "debug_Town60", "-r7Speed", "2", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_town100", "r7_battle", 1920, 1080, 360, ["-r7Town", "debug_Town100", "-r7Speed", "3", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_test_empty", "r7_battle", 1920, 1080, 160, ["-r7Town", "test_empty_zero_pop", "-r7Speed", "2", "-r7Expect", "empty", "-r7ExpectEnding", "none"]),
    ("battle_test_no_road", "r7_battle", 1920, 1080, 160, ["-r7Town", "test_blocked_no_road", "-r7Speed", "2", "-r7Expect", "blocked", "-r7ExpectEnding", "none"]),
    ("battle_test_entry_blocked", "r7_battle", 1920, 1080, 220, ["-r7Town", "test_entry_blocked", "-r7Speed", "2", "-r7Expect", "victory", "-r7ExpectEnding", "good", "-r7ExpectTitle", "好结局"]),
    ("battle_test_zero_defense", "r7_battle", 1920, 1080, 200, ["-r7Town", "test_zero_defense", "-r7Speed", "2", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"]),
    ("battle_test_ngplus_heart", "r7_battle", 1920, 1080, 260, ["-r7Town", "test_ngplus_heart_management", "-r7Speed", "2", "-r7Expect", "victory", "-r7ExpectEnding", "true", "-r7ExpectTitle", "真结局"]),
    ("battle_full9_debug", "r7_battle", 1920, 1080, 260, ["-r7Town", "formal_natural_full9", "-r7debug", "-r7Speed", "2", "-r7Expect", "victory", "-r7ExpectEnding", "good", "-r7ExpectTitle", "好结局"]),
]

RESOLUTIONS = [
    ("res_1920x1080", 1920, 1080),
    ("res_2340x1080", 2340, 1080),
    ("res_2400x1080", 2400, 1080),
    ("res_2560x1080", 2560, 1080),
    ("res_1440x1080", 1440, 1080),
]

LEGACY = [
    ("legacy_good", "r6_ending", 1920, 1080, 300, ["-legacyDay10", "-r6ending", "good"]),
    ("legacy_bad", "r6_ending", 1920, 1080, 300, ["-legacyDay10", "-r6ending", "bad"]),
    ("legacy_true", "r6_ending", 1920, 1080, 420, ["-legacyDay10", "-r6ending", "true"]),
]

REGRESS = [
    ("r61_place", "r61_place", 1920, 1080, 600, ["-freebuild", "-r61"]),
    ("r6_badsave", "r6_badsave", 1920, 1080, 300, []),
    ("r6_ending_good", "r6_ending", 1920, 1080, 300, ["-r6ending", "good"]),
    ("r7_day9_export", "r7_day9_export", 1920, 1080, 420, []),
]


def run_one(name, scenario, w, h, timeout, extra, exe):
    out = os.path.join(OUT, name)
    save = os.path.join(ROOT, "_r7verify", "final_saves", name)
    fresh = True
    if scenario == "r6_badsave":
        src = os.path.join(ROOT, "_r6verify", "save_badsave")
        save = os.path.join(ROOT, "_r7verify", "final_saves", "_seed_r6_badsave")
        if os.path.isdir(save):
            shutil.rmtree(save)
        shutil.copytree(src, save)
        fresh = False
    cmd = [sys.executable, RUNNER, scenario, "--exe", exe, "--out", out, "--save", save,
           "--width", str(w), "--height", str(h), "--timeout", str(timeout)]
    if fresh:
        cmd.append("--fresh-save")
    if NO_MUTEX:
        cmd.append("--no-mutex")
    cmd += ["--"] + extra
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True)
    dt = time.time() - t0
    runj = {}
    try:
        runj = json.load(open(os.path.join(out, "_run.json"), encoding="utf-8"))
    except Exception as e:
        runj = {"error": str(e), "stdout": p.stdout.decode("utf-8", "replace")[-500:], "stderr": p.stderr.decode("utf-8", "replace")[-500:]}
    ok = p.returncode == 0 and (runj.get("result") or {}).get("fail") == 0 and runj.get("real_unchanged") is True and runj.get("rc") == 0
    rec = {"name": name, "scenario": scenario, "w": w, "h": h, "extra": extra, "seconds": round(dt, 1),
           "ok": ok, "pass": (runj.get("result") or {}).get("pass"), "fail": (runj.get("result") or {}).get("fail"),
           "rc": runj.get("rc"), "real_unchanged": runj.get("real_unchanged"), "fails": runj.get("fails")}
    print(json.dumps(rec, ensure_ascii=False), flush=True)
    return rec


def main():
    global OUT
    ap = argparse.ArgumentParser()
    ap.add_argument("--group", required=True, choices=["fixtures", "resolutions", "legacy", "regress", "all", "only"])
    ap.add_argument("--only", default="")
    ap.add_argument("--exe", default=EXE)
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--no-mutex", action="store_true")
    a = ap.parse_args()
    global NO_MUTEX
    NO_MUTEX = a.no_mutex
    OUT = os.path.abspath(a.out)
    os.makedirs(OUT, exist_ok=True)
    jobs = []
    if a.group in ("fixtures", "all"):
        jobs += FIXTURES
    if a.group in ("resolutions", "all"):
        for name, w, h in RESOLUTIONS:
            jobs.append((name, "r7_battle", w, h, 220, ["-r7Town", "formal_natural_full9", "-r7Speed", "3",
                         "-r7Expect", "victory", "-r7ExpectEnding", "good", "-r7ExpectTitle", "好结局"]))
    if a.group in ("legacy", "all"):
        jobs += LEGACY
    if a.group in ("regress", "all"):
        jobs += REGRESS
    if a.group == "only":
        jobs = [j for j in FIXTURES + LEGACY + REGRESS if j[0] == a.only]
    results = []
    summ = os.path.join(OUT, "matrix_summary.json")
    done = set()
    if os.path.exists(summ):
        try:
            done = {x["name"] for x in json.load(open(summ, encoding="utf-8")) if x.get("ok")}
        except Exception:
            done = set()
    for (name, scenario, w, h, timeout, extra) in jobs:
        if name in done:
            print(json.dumps({"name": name, "skipped": "done"}, ensure_ascii=False), flush=True)
            continue
        results.append(run_one(name, scenario, w, h, timeout, extra, a.exe))
        old = []
        if os.path.exists(summ):
            try:
                old = json.load(open(summ, encoding="utf-8"))
            except Exception:
                old = []
        old = [x for x in old if x.get("name") != name] + [results[-1]]
        json.dump(old, open(summ, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    bad = [r["name"] for r in results if not r["ok"]]
    print("DONE", len(results), "ok", len(results) - len(bad), "bad", bad, flush=True)
    sys.exit(0 if not bad else 1)


if __name__ == "__main__":
    main()
