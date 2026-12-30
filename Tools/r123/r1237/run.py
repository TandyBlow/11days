# -*- coding: utf-8 -*-
"""Run one -r5scenario on an isolated desktop via launch_iso.py (R12.3.7)."""
import argparse, json, os, shutil, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
LAUNCH = os.path.join(os.path.dirname(HERE), "r1236", "launch_iso.py")

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("scenario")
    ap.add_argument("--exe", required=True)
    ap.add_argument("--root", default=r"D:\others\TapTapGameJam\11days_r123\_r1237verify")
    ap.add_argument("--timeout", type=int, default=420)
    ap.add_argument("--w", type=int, default=1920)
    ap.add_argument("--h", type=int, default=1080)
    ap.add_argument("--rtw", type=int, default=1920)
    ap.add_argument("--rth", type=int, default=1080)
    ap.add_argument("--keep-out", action="store_true")
    ap.add_argument("--keep-save", action="store_true")
    ap.add_argument("--save-dir", default="")
    ap.add_argument("--save-src", default="")
    ap.add_argument("extra", nargs=argparse.REMAINDER)
    a = ap.parse_args()
    out = os.path.join(a.root, a.scenario)
    save = a.save_dir or os.path.join(a.root, "saves", a.scenario)
    if os.path.isdir(out) and not a.keep_out:
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    if not a.keep_save and os.path.isdir(save):
        shutil.rmtree(save)
    os.makedirs(save, exist_ok=True)
    if a.save_src and not os.path.exists(os.path.join(save, "savegame.json")):
        if os.path.exists(a.save_src):
            shutil.copyfile(a.save_src, os.path.join(save, "savegame.json"))
    extra = list(a.extra)
    if extra and extra[0] == "--":
        extra = extra[1:]
    args = ["-screen-fullscreen", "0", "-screen-width", str(a.w), "-screen-height", str(a.h),
            "-r5scenario", a.scenario, "-r5out", out, "-savedir", save, "-r5w", str(a.rtw), "-r5h", str(a.rth),
            "-logFile", os.path.join(out, "player.log")] + extra
    cmd = [sys.executable, LAUNCH, "--exe", os.path.abspath(a.exe), out, str(a.timeout), "--"] + args
    subprocess.run(cmd, check=False)
    res_path = os.path.join(out, "result_%s.json" % a.scenario)
    result = json.load(open(res_path, encoding="utf-8-sig")) if os.path.exists(res_path) else None
    fails = [c for c in (result or {}).get("checks", []) if c.startswith("FAIL")]
    passes = [c for c in (result or {}).get("checks", []) if c.startswith("PASS")]
    summary = {"scenario": a.scenario, "result": {k: result.get(k) for k in ("pass", "fail", "elapsed_seconds")} if result else None,
               "fails": fails[:30], "out": out, "save": save}
    print(json.dumps(summary, ensure_ascii=False, indent=1))
    sys.exit(0 if (result is not None and result.get("fail") == 0) else 1)

if __name__ == "__main__":
    main()
