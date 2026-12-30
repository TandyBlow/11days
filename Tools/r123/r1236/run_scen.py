# -*- coding: utf-8 -*-
"""Run one -r5scenario on an isolated desktop via launch_iso.py and summarize result."""
import argparse
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
LAUNCH = os.path.join(HERE, "launch_iso.py")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("scenario")
    ap.add_argument("--exe", required=True)
    ap.add_argument("--root", default=r"C:\UnityLibs\r123\r1236verify")
    ap.add_argument("--timeout", type=int, default=420)
    ap.add_argument("--w", type=int, default=1920)
    ap.add_argument("--h", type=int, default=1080)
    ap.add_argument("--keep-out", action="store_true")
    ap.add_argument("--keep-save", action="store_true")
    ap.add_argument("--save-src", default="")
    ap.add_argument("extra", nargs=argparse.REMAINDER)
    a = ap.parse_args()
    out = os.path.join(a.root, a.scenario)
    save = os.path.join(a.root, "saves", a.scenario)
    if os.path.isdir(out) and not a.keep_out:
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    if not a.keep_save and os.path.isdir(save):
        shutil.rmtree(save)
    os.makedirs(save, exist_ok=True)
    if a.save_src and not os.path.exists(os.path.join(save, "savegame.json")):
        if os.path.exists(a.save_src):
            shutil.copyfile(a.save_src, os.path.join(save, "savegame.json"))
    args = ["-screen-fullscreen", "0", "-screen-width", str(a.w), "-screen-height", str(a.h),
            "-r5scenario", a.scenario, "-r5out", out, "-savedir", save,
            "-logFile", os.path.join(out, "player.log")] + list(a.extra)
    cmd = [sys.executable, LAUNCH, "--exe", os.path.abspath(a.exe), out, str(a.timeout), "--"] + args
    subprocess.run(cmd, check=False)
    res_path = os.path.join(out, "result_%s.json" % a.scenario)
    result = json.load(open(res_path, encoding="utf-8-sig")) if os.path.exists(res_path) else None
    fails = [c for c in (result or {}).get("checks", []) if c.startswith("FAIL")]
    summary = {"scenario": a.scenario, "result": {k: result.get(k) for k in ("pass", "fail", "elapsed_seconds")} if result else None,
               "fails": fails[:25], "out": out}
    print(json.dumps(summary, ensure_ascii=False, indent=1))
    ok = result is not None and result.get("fail") == 0
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
