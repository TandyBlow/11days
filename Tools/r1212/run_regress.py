# -*- coding: utf-8 -*-
"""R12.1.2 Release regression runs: R11.7.1 fixtures, R12.1 day9, R12.1.1 seeds, NG+ tail, perf baseline."""
import json, shutil, subprocess, sys, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / "_r1212/regress"
NEW = ROOT / "Builds/Windows_Unity6/第十一日.exe"
OLD = ROOT / "Builds/Windows_Unity6_R12.1.1/第十一日.exe"
B = ROOT / "Builds/Windows_Unity6"
SEEDS = {
    "showcase": B / "R11.7.1试玩存档/seed_showcase",
    "r121_day9": B / "R12.1试玩存档/seed_day9",
    "day9": B / "R12.1.1试玩存档/seed_day9",
    "highdensity": B / "R12.1.1试玩存档/seed_highdensity",
    "combos": B / "R12.1.1试玩存档/seed_combos",
    "relocation": B / "R12.1.1试玩存档/seed_relocation",
}


def prep(name, seed=None, ngplus=False):
    out = OUT / name / "out"
    save = OUT / name / "save"
    for d in (out, save):
        if d.exists():
            shutil.rmtree(d)
        d.mkdir(parents=True)
    if seed:
        for f in ("savegame.json", "savegame.json.bak", "ngplus.unlocked", "freebuild_layout.json"):
            src = SEEDS[seed] / f
            if src.exists():
                shutil.copy2(src, save / f)
    if ngplus:
        (save / "ngplus.unlocked").write_text("", encoding="utf-8")
    return out, save


def run(name, scen, args=None, seed=None, timeout=300, exe=NEW, plan=None, ngplus=False, width=1600, height=900):
    out, save = prep(name, seed, ngplus)
    extra = list(args or [])
    if plan is not None:
        pp = out / "plan.json"
        pp.write_text(json.dumps(plan, ensure_ascii=False), encoding="utf-8")
        extra += ["-r7plan", str(pp)]
    cmd = [sys.executable, str(ROOT / "Tools/r1162b/iso_runner.py"), scen,
           "--exe", str(exe), "--out", str(out), "--save", str(save),
           "--width", str(width), "--height", str(height), "--timeout", str(timeout), "--no-mutex"]
    if extra:
        cmd += ["--"] + extra
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    rec = {"name": name, "scenario": scen, "rc": p.returncode, "seconds": round(time.time() - t0, 1)}
    rp = out / ("result_" + scen + ".json")
    if rp.exists():
        r = json.load(open(rp, encoding="utf-8-sig"))
        rec["pass"] = r.get("pass")
        rec["fail"] = r.get("fail")
        rec["checks_total"] = len(r.get("checks") or [])
        rec["fails"] = [c for c in (r.get("checks") or []) if isinstance(c, str) and c.startswith("FAIL")][:12]
    else:
        rec["result_missing"] = True
    for extra_name in ("r8_perf.json", "r1211_verify_seed.json", "r1162_build8.json"):
        fp = out / extra_name
        if fp.exists():
            rec[extra_name] = json.load(open(fp, encoding="utf-8-sig"))
    print(json.dumps(rec, ensure_ascii=False)[:1200], flush=True)
    return rec


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    res = []
    res.append(run("build8_r1171", "r1162_build8", ["-r61formal", "1", "-r72ignorefocus", "-r10ignoreinput",
                                                     "-r1162ids", "stilt_house,garden_cabin,clinic"],
                   seed="showcase", timeout=400))
    res.append(run("day9_town_r121", "r7_town", ["-r61formal", "1", "-r72ignorefocus", "-r10ignoreinput"],
                   seed="r121_day9", timeout=300,
                   plan={"town": "day9check", "mode": "continue", "days": [], "shots": [],
                         "stop": {"type": "day_start", "day": 9}}))
    seeds = [
        ("verify_day9", ["-r1211mode", "day9"], "day9", 120),
        ("verify_highdensity", ["-r1211mode", "highdensity", "-r1211minb", "320"], "highdensity", 120),
        ("verify_combos", ["-r1211mode", "combos", "-r1211comboid", "farm_workshop", "-r1211bid", "pottery_shop",
                           "-r1211x", "32", "-r1211y", "76"], "combos", 120),
        ("verify_relocation", ["-r1211mode", "relocation"], "relocation", 180),
    ]
    for n, a, sd, to in seeds:
        res.append(run(n, "r1211_verify_seed", a, seed=sd, timeout=to))
    res.append(run("ngplus_tail", "r5_tail", ["-r61formal", "1", "-r72ignorefocus", "-r10ignoreinput"],
                   seed="day9", ngplus=True, timeout=600))
    for tag, exe in (("old_r1211", OLD), ("new_r1212", NEW)):
        res.append(run("r8perf_" + tag, "r7_r8", ["-r7Town", "debug_CollapsePerf", "-r8mode", "perf", "-r8ns", "1,4,8,16"],
                       exe=exe, timeout=400))
    (OUT / "regress_summary.json").write_text(json.dumps(res, ensure_ascii=False, indent=1), encoding="utf-8")
    print("done", len(res))


if __name__ == "__main__":
    main()
