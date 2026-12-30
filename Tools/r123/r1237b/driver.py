# -*- coding: utf-8 -*-
"""R12.3.7-B verification driver. Usage: python driver.py [--only phase1,phase2,...] [--force]"""
import argparse, hashlib, io, json, os, shutil, subprocess, sys
try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

ROOT = r"D:\others\TapTapGameJam\11days_r123"
EXE = os.path.join(ROOT, "Builds", "Windows_Unity6", "第十一日.exe")
V = os.path.join(ROOT, "_r1237bverify")
RUN = os.path.join(ROOT, "Tools", "r123", "r1237", "run.py")
SEEDS = os.path.join(V, "seeds")
SAVES = os.path.join(V, "saves")
CASES = os.path.join(V, "cases")
FRAMES = os.path.join(V, "frames")
REAL_SAVE = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日\savegame.json")
SEED_DAY2 = os.path.join(ROOT, "Builds", "Windows_Unity6", "R1237试玩存档", "_seed", "savegame.json")
SEED_DAY9_V4 = os.path.join(ROOT, "Tools", "r117", "seeds", "organic_day9", "savegame.json")
SUMMARY = os.path.join(V, "summary.json")


def sha(path):
    if not os.path.exists(path):
        return ""
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def load_json(path):
    if not os.path.exists(path):
        return None
    try:
        return json.loads(io.open(path, encoding="utf-8-sig").read())
    except Exception:
        raw = io.open(path, encoding="utf-8-sig", errors="replace").read()
        raw = "".join(c if c >= " " or c in "\n\r\t" else " " for c in raw)
        try:
            return json.loads(raw)
        except Exception:
            return None


def save_summary():
    io.open(SUMMARY, "w", encoding="utf-8").write(json.dumps(SUMMARY_DATA, ensure_ascii=False, indent=1))


SUMMARY_DATA = load_json(SUMMARY) or {"runs": {}}


def run(scen, root=None, save_dir=None, save_src=None, extra=None, timeout=420, w=1600, h=900, rtw=None, rth=None,
        keep_save=False, keep_out=False, tag=None):
    root = root or V
    rtw = rtw or w
    rth = rth or h
    if not keep_out and os.path.isdir(os.path.join(root, scen)):
        shutil.rmtree(os.path.join(root, scen), ignore_errors=True)
    cmd = [sys.executable, RUN, "--exe", EXE, "--root", root, "--timeout", str(timeout),
           "--w", str(w), "--h", str(h), "--rtw", str(rtw), "--rth", str(rth)]
    if save_dir:
        cmd += ["--save-dir", save_dir]
    if save_src:
        cmd += ["--save-src", save_src]
    if keep_save:
        cmd += ["--keep-save"]
    if keep_out:
        cmd += ["--keep-out"]
    cmd += [scen]
    if extra:
        cmd += list(extra)
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    res_path = os.path.join(root, scen, "result_%s.json" % scen)
    res = load_json(res_path)
    info = {"tag": tag or scen, "root": root, "out": os.path.join(root, scen), "save": save_dir or os.path.join(root, "saves", scen),
            "pass": (res or {}).get("pass"), "fail": (res or {}).get("fail"),
            "elapsed": (res or {}).get("elapsed_seconds"),
            "fails": [c for c in (res or {}).get("checks", []) if c.startswith("FAIL")][:12],
            "rc": p.returncode}
    SUMMARY_DATA["runs"][info["tag"]] = info
    save_summary()
    print(json.dumps({k: info[k] for k in ("tag", "pass", "fail", "elapsed")}, ensure_ascii=False), flush=True)
    for f in info["fails"]:
        print("   " + f, flush=True)
    if res is None:
        print("   NO RESULT rc=%s stderr=%s" % (p.returncode, (p.stderr or "")[-300:]), flush=True)
    return info


def prep_case(name, files):
    """files: {relpath_in_savedir: src_path_or_text}"""
    croot = os.path.join(CASES, name)
    sdir = os.path.join(croot, "saves", "r1237b_load")
    if os.path.isdir(croot):
        shutil.rmtree(croot, ignore_errors=True)
    os.makedirs(sdir, exist_ok=True)
    for fn, src in files.items():
        dst = os.path.join(sdir, fn)
        if isinstance(src, bytes):
            open(dst, "wb").write(src)
        elif src.startswith("TEXT::"):
            io.open(dst, "w", encoding="utf-8", newline="\n").write(src[6:])
        else:
            shutil.copyfile(src, dst)
    return croot, sdir


def phase_seeds():
    os.makedirs(SEEDS, exist_ok=True)
    os.makedirs(SAVES, exist_ok=True)
    for dst, src in [(os.path.join(SEEDS, "seed_day2_v5.json"), SEED_DAY2), (os.path.join(SEEDS, "seed_day9_v4.json"), SEED_DAY9_V4)]:
        if not os.path.exists(dst):
            shutil.copyfile(src, dst)
    for p in [os.path.join(SEEDS, "seed_day2_v5.json"), os.path.join(SEEDS, "seed_day9_v4.json")]:
        j = load_json(p)
        print(os.path.basename(p), "version", (j or {}).get("version"), "day", (j or {}).get("day"), "cp", (j or {}).get("checkpoint"),
              "resume", (j or {}).get("resumeDay"), "sha", sha(p)[:12])


def phase_chain():
    sdir = os.path.join(SAVES, "chain")
    if os.path.isdir(sdir):
        shutil.rmtree(sdir, ignore_errors=True)
    os.makedirs(sdir, exist_ok=True)
    run("r1237b_chain", save_dir=sdir, save_src=os.path.join(SEEDS, "seed_day2_v5.json"), timeout=360)
    for d in range(3, 10):
        p = os.path.join(sdir, "savegame.day%d.json" % d)
        if os.path.exists(p):
            shutil.copyfile(p, os.path.join(SEEDS, "savegame.day%d.json" % d))
            j = load_json(p)
            print("day", d, "v", j.get("version"), "cp", j.get("checkpoint"), "c", j.get("completedDay"), "r", j.get("resumeDay"))


def phase_save():
    run("r1237b_save_fault", timeout=300)


def phase_load():
    d2 = os.path.join(SEEDS, "seed_day2_v5.json")
    d3 = os.path.join(SEEDS, "savegame.day3.json")
    d4 = os.path.join(SEEDS, "savegame.day4.json")
    cases = [
        ("main_ok", {"savegame.json": d3}, 3),
        ("main_corrupt_bak_ok", {"savegame.json": "TEXT::{ broken main", "savegame.json.bak": d3}, 3),
        ("main_missing_bak_ok", {"savegame.json.bak": d4}, 4),
    ]
    # r3_corrupt: main parseable but economyR3State broken; bak valid day5
    try:
        j = load_json(d4)
        j["economyR3State"] = "{bad json"
        corrupt_r3_val = json.dumps(j, ensure_ascii=False)
        cases.append(("r3_corrupt_bak_ok", {"savegame.json": "TEXT::" + corrupt_r3_val, "savegame.json.bak": os.path.join(SEEDS, "savegame.day5.json")}, 5))
    except Exception as e:
        print("r3_corrupt prep failed", e)
    cases.append(("both_corrupt", {"savegame.json": "TEXT::{ broken main", "savegame.json.bak": "TEXT::not json at all"}, 0))
    cases.append(("both_corrupt_newgame", {"savegame.json": "TEXT::{ broken main", "savegame.json.bak": "TEXT::not json at all"}, 0))
    for name, files, day in cases:
        croot, sdir = prep_case(name, files)
        extra = ["-r1237bcase", name, "-r1237bexpect", str(day)]
        if name == "r3_corrupt_bak_ok":
            extra += ["-r1237bmenuday", "4"]
        run("r1237b_load", root=croot, save_dir=sdir, keep_save=True,
            extra=extra, timeout=120, tag="load_" + name)


def phase_day10():
    sdir = os.path.join(SAVES, "day10")
    if os.path.isdir(sdir):
        shutil.rmtree(sdir, ignore_errors=True)
    f1 = os.path.join(FRAMES, "day9")
    if os.path.isdir(f1):
        shutil.rmtree(f1, ignore_errors=True)
    run("r7_r1237b_day9", save_dir=sdir, save_src=os.path.join(SEEDS, "seed_day9_v4.json"), timeout=420, w=1280, h=720,
        extra=["-r7", "-r123record", f1, "-r123fps", "30", "-r123q", "72", "-r123max", "260"])
    j1 = load_json(os.path.join(V, "r7_r1237b_day9", "day10_continuous.json"))
    print("  continuous saved keys:", bool(j1), "checkpoint", (j1 or {}).get("town", {}).get("checkpoint_resume"))
    sd = os.path.join(SAVES, "day10", "savegame.json")
    print("  day10 save exists", os.path.exists(sd), "sha", sha(sd)[:16], "size", os.path.getsize(sd) if os.path.exists(sd) else 0)
    f2 = os.path.join(FRAMES, "day10reload")
    if os.path.isdir(f2):
        shutil.rmtree(f2, ignore_errors=True)
    run("r7_r1237b_day10_reload", save_dir=sdir, keep_save=True, timeout=300, w=1280, h=720,
        extra=["-r7", "-r72skip", "15", "-r123record", f2, "-r123fps", "30", "-r123q", "72", "-r123max", "200"])
    j2 = load_json(os.path.join(V, "r7_r1237b_day10_reload", "day10_reload.json"))
    print("  reload saved keys:", bool(j2), "contVisible", (j2 or {}).get("continue_visible"), "savedDay", (j2 or {}).get("saved_day"))


def phase_v4():
    sdir = os.path.join(SAVES, "v4migrate")
    if os.path.isdir(sdir):
        shutil.rmtree(sdir, ignore_errors=True)
    run("r7_r1237b_v4_migrate", save_dir=sdir, save_src=os.path.join(SEEDS, "seed_day9_v4.json"), timeout=180,
        extra=["-r7"], tag="r7_r1237b_v4_migrate")


def phase_tutorial():
    f = os.path.join(FRAMES, "tutorial")
    if os.path.isdir(f):
        shutil.rmtree(f, ignore_errors=True)
    run("r1237b_tutorial_pause", timeout=330, w=1280, h=720,
        extra=["-r123record", f, "-r123fps", "30", "-r123q", "72", "-r123max", "300"])


def phase_icons():
    f = os.path.join(FRAMES, "icons")
    if os.path.isdir(f):
        shutil.rmtree(f, ignore_errors=True)
    run("r1237b_icons", timeout=200, w=1280, h=720, extra=["-r123record", f, "-r123fps", "20", "-r123q", "72", "-r123max", "120"])


def phase_sea():
    f = os.path.join(FRAMES, "sea")
    if os.path.isdir(f):
        shutil.rmtree(f, ignore_errors=True)
    run("r1237b_sea", timeout=260, w=1280, h=720, extra=["-r123record", f, "-r123fps", "30", "-r123q", "72", "-r123max", "120"])


def phase_settings():
    sdir = os.path.join(SAVES, "settings")
    run("r1237b_settings_set", save_dir=sdir, timeout=150)
    run("r1237b_settings_check", save_dir=sdir, keep_save=True, timeout=120)


def phase_water():
    for mode, seed, tag in [("new", None, "water_new"), ("continue", os.path.join(SEEDS, "savegame.day3.json"), "water_continue")]:
        croot = os.path.join(CASES, "water_" + mode)
        sdir = os.path.join(croot, "saves", "r1237b_water")
        if os.path.isdir(croot):
            shutil.rmtree(croot, ignore_errors=True)
        os.makedirs(sdir, exist_ok=True)
        if seed and os.path.exists(seed):
            shutil.copyfile(seed, os.path.join(sdir, "savegame.json"))
        f = os.path.join(FRAMES, "water_" + mode)
        if os.path.isdir(f):
            shutil.rmtree(f, ignore_errors=True)
        run("r1237b_water", root=croot, save_dir=sdir, keep_save=True, timeout=140, w=1280, h=720,
            extra=["-r1237bmode", mode, "-r123record", f, "-r123fps", "30", "-r123q", "72", "-r123max", "60"], tag=tag)


def phase_transitions():
    for d in [3, 4, 5, 6, 7, 8]:
        seed = os.path.join(SEEDS, "savegame.day%d.json" % d)
        if not os.path.exists(seed):
            print("missing seed day", d)
            continue
        name = "trans_day%d" % d
        croot = os.path.join(CASES, name)
        sdir = os.path.join(croot, "saves", "r1237b_transition")
        if os.path.isdir(croot):
            shutil.rmtree(croot, ignore_errors=True)
        os.makedirs(sdir, exist_ok=True)
        shutil.copyfile(seed, os.path.join(sdir, "savegame.json"))
        run("r1237b_transition", root=croot, save_dir=sdir, keep_save=True, timeout=220,
            extra=["-r1237bcase", "day%d" % d], tag="transition_day%d" % d)


def phase_regress():
    run("r1237_time", timeout=160, tag="reg_r1237_time")
    run("r1237_residence", timeout=180, tag="reg_r1237_residence")
    run("r1237_settings", timeout=160, tag="reg_r1237_settings")
    run("r1237_kira", timeout=150, tag="reg_r1237_kira")
    run("r1237_ocean", timeout=180, tag="reg_r1237_ocean")
    sdir = os.path.join(V, "saves", "r1237_save_iso")
    if os.path.isdir(sdir):
        shutil.rmtree(sdir, ignore_errors=True)
    run("r1237_save1", save_dir=sdir, keep_save=True, timeout=150, tag="reg_r1237_save1")
    run("r1237_save2", save_dir=sdir, keep_save=True, timeout=150, tag="reg_r1237_save2")
    run("r1236_click", timeout=240, tag="reg_r1236_click")
    run("r1236_play", save_src=os.path.join(SEEDS, "seed_day2_v5.json"), timeout=200, tag="reg_r1236_play")
    run("r1236_icons", timeout=200, tag="reg_r1236_icons")
    run("r1236_hud", timeout=200, tag="reg_r1236_hud")


PHASES = [
    ("seeds", phase_seeds), ("chain", phase_chain), ("save", phase_save), ("load", phase_load), ("day10", phase_day10),
    ("v4", phase_v4), ("tutorial", phase_tutorial), ("icons", phase_icons), ("sea", phase_sea), ("settings", phase_settings),
    ("water", phase_water), ("transitions", phase_transitions), ("regress", phase_regress),
]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    only = [x.strip() for x in a.only.split(",") if x.strip()]
    real_before = sha(REAL_SAVE)
    io.open(os.path.join(V, "real_save_hash_before.txt"), "w", encoding="utf-8").write(real_before + "\n")
    for name, fn in PHASES:
        if only and name not in only:
            continue
        print("=== phase", name, flush=True)
        fn()
    real_after = sha(REAL_SAVE)
    io.open(os.path.join(V, "real_save_hash_after.txt"), "w", encoding="utf-8").write(real_after + "\n")
    print("REAL SAVE", real_before[:16], "->", real_after[:16], "unchanged=", real_before == real_after, flush=True)


if __name__ == "__main__":
    main()
