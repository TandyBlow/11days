# -*- coding: utf-8 -*-
"""Run R12.4.3 specialized scenarios on the current worktree build (isolated desktops)."""
import argparse, csv, json, os, shutil, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
EXE = os.path.join(ROOT, "Builds", "Windows_Unity6", "第十一日.exe")
RUN = os.path.join(ROOT, "Tools", "r123", "r1237", "run.py")
OUT = os.path.join(ROOT, "_r1243verify", "final_special")
SEED_CONT = os.path.join(ROOT, "_r1243verify", "seeds", "r1242_play_save.json")


def load_res(tag, scenario):
    p = os.path.join(OUT, tag, scenario, "result_%s.json" % scenario)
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


def run(tag, scenario, w=1280, h=720, timeout=300, save_src="", extra=None):
    out_root = os.path.join(OUT, tag)
    os.makedirs(out_root, exist_ok=True)
    cmd = [sys.executable, RUN, "--exe", EXE, "--root", out_root, "--timeout", str(timeout),
           "--w", str(w), "--h", str(h), "--rtw", str(w), "--rth", str(h)]
    if save_src:
        cmd += ["--save-src", save_src]
    cmd.append(scenario)
    if extra:
        cmd += ["--"] + extra
    t0 = time.time()
    logdir = os.path.join(OUT, "logs")
    os.makedirs(logdir, exist_ok=True)
    log = os.path.join(logdir, tag + "_" + scenario + ".log")
    with open(log, "w", encoding="utf-8", errors="replace") as lf:
        subprocess.run(cmd, stdout=lf, stderr=subprocess.STDOUT)
    res = load_res(tag, scenario)
    fails = [c for c in (res or {}).get("checks", []) if c.startswith("FAIL")]
    row = {"tag": tag, "scenario": scenario, "pass": (res or {}).get("pass", ""), "fail": (res or {}).get("fail", ""),
           "seconds": round(time.time() - t0, 1), "extra": " ".join(extra or []),
           "fails": " || ".join(fails[:12]), "out": os.path.join(out_root, scenario)}
    print(json.dumps(row, ensure_ascii=False), flush=True)
    rows_path = os.path.join(OUT, "results_%s.csv" % os.environ.get("R1243_GROUP", "all"))
    exists = os.path.exists(rows_path)
    with open(rows_path, "a", encoding="utf-8-sig", newline="") as f:
        wr = csv.DictWriter(f, fieldnames=list(row.keys()))
        if not exists:
            wr.writeheader()
        wr.writerow(row)
    return row


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("group")
    a = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    g = a.group
    if g == "trans":
        run("trans_new", "r1243_transition", timeout=180, extra=["-r1241mode", "new"])
        run("trans_new_slow", "r1243_transition", timeout=180, extra=["-r1241mode", "new", "-r1243loadhold", "1.2"])
        run("trans_cont", "r1243_transition", timeout=180, save_src=SEED_CONT, extra=["-r1241mode", "continue"])
        run("trans_cont_slow", "r1243_transition", timeout=180, save_src=SEED_CONT, extra=["-r1241mode", "continue", "-r1243loadhold", "1.2"])
    elif g == "missing":
        for c in ("F06", "F09", "F10", "F11", "F12", "F15", "F17", "F20", "F23"):
            run(c, "r1243_missing", timeout=180, extra=["-r1243case", c])
    elif g == "quick":
        rec = os.path.join(OUT, "rec_preview")
        run("geometry", "r1243_geometry", timeout=200)
        run("preview", "r1243_preview", timeout=200, extra=["-r1243rec", rec])
        run("speed_720", "r1243_speed", timeout=200)
        run("speed_1080", "r1243_speed", w=1920, h=1080, timeout=200)
        run("speed_narrow", "r1243_speed", w=720, h=1280, timeout=200)
        rec2 = os.path.join(OUT, "rec_construction")
        run("construction", "r1243_construction", timeout=200, extra=["-r1243rec", rec2])
        run("art", "r1243_art", timeout=200)
    elif g == "tutorial":
        rec = os.path.join(OUT, "rec_tutorial")
        run("tutorial", "r1243_tutorial", w=1600, h=900, timeout=600, extra=["-r1243rec", rec])
    elif g == "one":
        pass


if __name__ == "__main__":
    main()
