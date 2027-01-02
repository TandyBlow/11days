# -*- coding: utf-8 -*-
"""Run R12.4.3 original-45 regression scenarios sequentially on isolated desktops."""
import argparse, csv, json, os, shutil, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
EXE = os.path.join(ROOT, "Builds", "Windows_Unity6", "第十一日.exe")
RUN = os.path.join(ROOT, "Tools", "r123", "r1237", "run.py")
FIN = os.path.join(ROOT, "_r1243verify", "orig45_final")
SEED_V5 = os.path.join(ROOT, "_r1243verify", "seeds", "r1237_seed_v5.json")
SEED_V4 = os.path.join(ROOT, "Tools", "r117", "seeds", "organic_day9", "savegame.json")
SEED_CONT = os.path.join(ROOT, "_r1243verify", "seeds", "r1242_play_save.json")


def load_res(tag, scenario):
    p = os.path.join(FIN, tag, scenario, "result_%s.json" % scenario)
    if not os.path.exists(p):
        return None
    raw = open(p, encoding="utf-8-sig").read()
    try:
        return json.loads(raw)
    except Exception:
        raw = "".join(c if c >= " " or c in "\n\r\t" else " " for c in raw)
        try:
            return json.loads(raw)
        except Exception:
            return None


def run(tag, scenario, w=1280, h=720, timeout=300, save_src="", save_dir="", keep_save=False, extra=None, rt=True):
    out_root = os.path.join(FIN, tag)
    os.makedirs(out_root, exist_ok=True)
    cmd = [sys.executable, RUN, "--exe", EXE, "--root", out_root, "--timeout", str(timeout),
           "--w", str(w), "--h", str(h)]
    if rt:
        cmd += ["--rtw", str(w), "--rth", str(h)]
    if save_src:
        cmd += ["--save-src", save_src]
    if save_dir:
        cmd += ["--save-dir", save_dir]
    if keep_save:
        cmd += ["--keep-save"]
    cmd.append(scenario)
    if extra:
        cmd += ["--"] + extra
    t0 = time.time()
    log = os.path.join(FIN, "logs", tag + "_" + scenario + ".log")
    os.makedirs(os.path.dirname(log), exist_ok=True)
    with open(log, "w", encoding="utf-8", errors="replace") as lf:
        subprocess.run(cmd, stdout=lf, stderr=subprocess.STDOUT)
    res = load_res(tag, scenario)
    fails = [c for c in (res or {}).get("checks", []) if c.startswith("FAIL")]
    row = {"tag": tag, "scenario": scenario, "pass": (res or {}).get("pass", ""), "fail": (res or {}).get("fail", ""),
           "seconds": round(time.time() - t0, 1), "extra": " ".join(extra or []),
           "fails": " || ".join(fails[:12])}
    print(json.dumps(row, ensure_ascii=False), flush=True)
    rows_path = os.path.join(FIN, "results_" + os.environ.get("R1243_SEC", "all") + ".csv")
    exists = os.path.exists(rows_path)
    with open(rows_path, "a", encoding="utf-8-sig", newline="") as f:
        wr = csv.DictWriter(f, fieldnames=list(row.keys()))
        if not exists:
            wr.writeheader()
        wr.writerow(row)
    return row


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("section")
    ap.add_argument("--out", default="")
    a = ap.parse_args()
    global FIN
    if a.out:
        FIN = a.out
    os.makedirs(FIN, exist_ok=True)
    s = a.section
    if s == "core":
        run("t_new", "r1241_transition", timeout=150, extra=["-r1241mode", "new"])
        run("t_cont", "r1241_transition", timeout=180, save_src=SEED_CONT, extra=["-r1241mode", "continue"])
        for m in ("cold", "mid", "natural"):
            run("skip_" + m, "r1241_skip", timeout=180, extra=["-r1241skipmode", m])
        run("shadows", "r1241_shadows", timeout=150)
        run("tutpause", "r1237b_tutorial_pause", w=1600, h=900, timeout=720)
        run("settings", "r1237_settings", timeout=300)
        run("set_set", "r1237b_settings_set", timeout=180)
        src_save = os.path.join(FIN, "set_set", "saves", "r1237b_settings_set")
        dst_save = os.path.join(FIN, "set_check", "saves", "r1237b_settings_check")
        if os.path.isdir(src_save):
            os.makedirs(dst_save, exist_ok=True)
            for f in os.listdir(src_save):
                if f.startswith("savegame") or f.endswith(".json"):
                    shutil.copyfile(os.path.join(src_save, f), os.path.join(dst_save, f))
        run("set_check", "r1237b_settings_check", timeout=180, keep_save=True)
        run("seams", "r123_seams", timeout=300)
    elif s == "new":
        run("plaza", "r1241_plaza", timeout=200)
        run("labels", "r1241_labels", timeout=200)
        run("placement", "r1241_placement", timeout=420)
        run("construction", "r1241_construction", timeout=420)
        run("speed", "r1241_speed", timeout=200)
        run("settings", "r1241_settings", timeout=420)
        run("demolish", "r1241_demolish", timeout=420)
    elif s == "blink":
        for m in ("idle", "rapid", "normal", "dialog"):
            rec = os.path.join(FIN, "blink_rec_" + m)
            if os.path.isdir(rec):
                shutil.rmtree(rec)
            run("blink_" + m, "r1236_blink", w=1600, h=900, timeout=180,
                extra=["-r1236blinkmode", m, "-r1236blinkrec", rec])
    elif s == "reg":
        run("reg_tut", "r123_tutorial_manual", w=1600, h=900, timeout=480)
        run("reg_time", "r1237_time", w=1600, h=900, timeout=160)
        run("reg_res", "r1237_residence", w=1600, h=900, timeout=360)
        run("reg_kira", "r1237_kira", w=1600, h=900, timeout=150)
        run("reg_ocean", "r1237_ocean", w=1600, h=900, timeout=180)
        run("reg_play", "r1236_play", w=1600, h=900, timeout=200, save_src=SEED_V5)
        run("reg_icons", "r1236_icons", w=1600, h=900, timeout=300)
        run("reg_b_icons", "r1237b_icons", w=1600, h=900, timeout=200)
        sdir = os.path.join(FIN, "reg_save", "saves", "shared")
        run("reg_save", "r1237_save1", w=1600, h=900, timeout=150, save_dir=sdir)
        run("reg_save", "r1237_save2", w=1600, h=900, timeout=150, save_dir=sdir, keep_save=True)
        run("reg_fault", "r1237b_save_fault", w=1600, h=900, timeout=300)
        run("reg_v4", "r7_r1237b_v4_migrate", w=1600, h=900, timeout=180, save_src=SEED_V4, extra=["-r7"])
    elif s == "click":
        run("reg_click", "r1236_click", w=1600, h=900, timeout=720)
    elif s == "special":
        run("spec_save", "r124_save", timeout=150)
        run("spec_gate", "r124_gate", timeout=500)
        run("spec_ui", "r124_ui", timeout=500)
        run("spec_media", "r124_media", timeout=600)
    elif s == "routes":
        base = ["-r123speed", "2", "-r123interval", "3"]
        run("route_residence_first", "r123_full9_manual", timeout=900, extra=["-r123strategy", "residence_first", "-r124route", "residence_first", "-r124claim", "immediate", "-r124stopday", "3"] + base)
        run("route_planting_first", "r123_full9_manual", timeout=900, extra=["-r123strategy", "planting_first", "-r124route", "planting_first", "-r124claim", "immediate", "-r124stopday", "3"] + base)
        run("route_delayed_claim", "r123_full9_manual", timeout=900, extra=["-r123strategy", "balanced", "-r124route", "delayed_claim", "-r124claim", "delayed", "-r124stopday", "3"] + base)
        run("route_full9_balanced", "r123_full9_manual", timeout=2100, extra=["-r123strategy", "balanced", "-r124route", "full9_balanced", "-r124claim", "immediate", "-r124stopday", "9"] + base)
    elif s == "r1242":
        run("r1242", "r1242_drop", timeout=240)
        run("r1242", "r1242_intro", w=1600, h=900, timeout=180)


if __name__ == "__main__":
    main()
