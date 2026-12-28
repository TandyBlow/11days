# -*- coding: utf-8 -*-
"""R12.1.4 runtime regression + A/B/C stills and collapse groups on isolated desktops."""
import argparse, json, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ISO = ROOT / "Tools/r1162b/iso_runner.py"
EXE = ROOT / "Builds/Windows_Unity6/第十一日.exe"
OUT = ROOT / "_r1214/run/regress"
SAVES = ROOT / "_r1214/run/regress_saves"
NS = "0,road,23,44,0"
C_KEYS = "r56_fish_shop_v0#SE,r56_cafe_v0#SE,r56_flower_shop_v0#SE,coastal_restaurant#SE,pottery_shop#SE"
AB_KEYS = "bakery#SE,garden_cabin#SE,stall#SE,apartment#SE,stone_house#SE,stilt_house#SE,row_house#SE"
STRESS16 = ("r56_fish_shop_v0#SE,r56_cafe_v0#SE,r56_flower_shop_v0#SE,coastal_restaurant#SE,pottery_shop#SE,"
            "garden_cabin#SE,stone_house#SE,stilt_house#SE,r53_courtyard_house#SE,r53_courtyard_house#SE_B,"
            "r53_courtyard_house#SW,row_house#SE,apartment#SE,stall#SE,bakery#SE,r60_tailor#SE")


def case(name, scenario, fixture="", args=None, timeout=300, width=1600, height=900, shotdir=False, seed=""):
    return {"name": name, "scenario": scenario, "fixture": fixture, "args": args or [],
            "timeout": timeout, "width": width, "height": height, "shotdir": shotdir, "seed": seed}


CASES = [
    case("c_audit", "r1214_c", "test_r1212_inspect", timeout=360),
    case("r1212_g", "r1212_g", "test_r1212_inspect", timeout=360),
    case("r1213_day10", "r1213_day10", "test_r1213_houses", timeout=240),
    case("r1213_houses", "r1213_houses", "test_r1213_town", timeout=300, shotdir=True),
    case("r1213_shots", "r1213_shots", "test_r1213_houses", timeout=300, shotdir=True),
    case("r1213_dense", "r1213_dense", "test_r1213_town", timeout=300, shotdir=True),
    case("r1211_plan", "r1211_plan", timeout=240, seed="seed_relocation"),
    case("r1211_perf", "r1211_perf", timeout=300, seed="seed_relocation"),
    case("r73_gallery", "r7_r73_gallery", timeout=240, width=1920, height=1080),
    case("shots_c", "r1214_shots", "test_r1212_inspect",
         ["-r1214mode", "fourstates", "-r1214keys", C_KEYS], timeout=300, shotdir=True),
    case("shots_ab", "r1214_shots", "test_r1212_inspect",
         ["-r1214mode", "fourstates", "-r1214keys", AB_KEYS], timeout=360, shotdir=True),
    case("group_c", "r1214_shots", "test_r1212_inspect",
         ["-r1214mode", "group", "-r1214keys", C_KEYS, "-r1214groupname", "I_c_group"], timeout=240, shotdir=True),
    case("group_j", "r1214_shots", "test_r1212_inspect",
         ["-r1214mode", "group", "-r1214keys", "bakery#SE,garden_cabin#SE,stall#SE", "-r1214groupname", "J_ab_group"], timeout=240, shotdir=True),
    case("group_16", "r1214_shots", "test_r1212_inspect",
         ["-r1214mode", "group", "-r1214keys", STRESS16, "-r1214groupname", "stress16"], timeout=300, shotdir=True),
    case("shots_f_town", "r1214_shots", "formal_residential_dense",
         ["-r1214mode", "town"], timeout=240, shotdir=True),
    case("shots_g_true", "r1214_shots", "test_r1212_inspect",
         ["-r1214mode", "true"], timeout=300, shotdir=True),
]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--tag", default="")
    a = ap.parse_args()
    tag = a.tag or time.strftime("%H%M%S")
    base = OUT / tag
    base.mkdir(parents=True, exist_ok=True)
    want = set(x.strip() for x in a.only.split(",") if x.strip())
    results = []
    for c in CASES:
        if want and c["name"] not in want:
            continue
        out = base / c["name"]
        save = SAVES / tag / c["name"]
        if c.get("seed"):
            if save.exists():
                shutil.rmtree(save)
            src = ROOT / "Builds/Windows_Unity6_R12.1.3/R12.1.3试玩存档" / c["seed"]
            if src.exists():
                shutil.copytree(src, save)
        cmd = [sys.executable, str(ISO), c["scenario"], "--exe", str(EXE), "--out", str(out), "--save", str(save),
               "--width", str(c["width"]), "--height", str(c["height"]), "--timeout", str(c["timeout"]), "--no-mutex", "--"]
        if c["fixture"]:
            cmd += ["-r7Town", c["fixture"]]
        if c["shotdir"]:
            cmd += ["-r1214shotdir", str(out / "shots"), "-r1213shots", str(out / "shots")]
        cmd += c["args"]
        t0 = time.time()
        p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=c["timeout"] + 120)
        runp = out / "_run.json"
        run = json.loads(runp.read_text(encoding="utf-8-sig")) if runp.exists() else None
        rec = {"name": c["name"], "scenario": c["scenario"], "rc": p.returncode, "seconds": round(time.time() - t0, 1),
               "result": run.get("result") if run else None, "fails": run.get("fails") if run else (p.stdout + p.stderr)[-400:],
               "real_unchanged": run.get("real_unchanged") if run else None}
        results.append(rec)
        print(json.dumps(rec, ensure_ascii=False), flush=True)
    (base / "summary.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    bad = [r["name"] for r in results if r["rc"] != 0 or not r["result"] or r["result"].get("fail") != 0 or not r["real_unchanged"]]
    print("BAD", bad, flush=True)


if __name__ == "__main__":
    main()
