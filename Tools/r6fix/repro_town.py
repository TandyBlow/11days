# -*- coding: utf-8 -*-
"""在 R6 发行版（059c719）上用 -freebuild -r59 -r59plan 重放本档 layout.json。

用法: python repro.py [--exe <第十一日.exe>] [--out <输出目录>] [--save <隔离存档目录>] [--no-mutex] [--timeout 300]
"""
import argparse
import json
import os
import subprocess
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
DEFAULT_EXE = r"D:\others\TapTapGameJam\11days_2\Builds\Windows_R6\第十一日.exe"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=DEFAULT_EXE)
    ap.add_argument("--out", default=os.path.join(HERE, "repro_out"))
    ap.add_argument("--save", default="")
    ap.add_argument("--no-mutex", action="store_true")
    ap.add_argument("--timeout", type=int, default=300)
    ap.add_argument("--layout", default="")
    a = ap.parse_args()
    exe = os.path.abspath(a.exe)
    if not os.path.exists(exe):
        print("exe not found:", exe)
        sys.exit(2)
    out_dir = os.path.abspath(a.out)
    os.makedirs(out_dir, exist_ok=True)
    save = os.path.abspath(a.save) if a.save else tempfile.mkdtemp(prefix="r6fix_save_")
    os.makedirs(save, exist_ok=True)
    plan = json.load(open(os.path.join(HERE, "shot_plan.json"), encoding="utf-8"))
    layout_abs = os.path.abspath(a.layout) if a.layout else os.path.join(HERE, "layout.json")
    for s in plan["shots"]:
        if s.get("layout") == "layout.json":
            s["layout"] = layout_abs
    if a.layout:
        plan["shots"][0]["name"] = "reload"
    plan["outDir"] = out_dir.replace("\\", "/")
    plan_path = os.path.join(out_dir, "plan_resolved.json")
    json.dump(plan, open(plan_path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    done = os.path.join(out_dir, "_done.txt")
    if os.path.exists(done):
        os.remove(done)
    cmd = [exe, "-freebuild", "-r59", "-savedir", save, "-r59plan", plan_path,
           "-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0",
           "-logFile", os.path.join(out_dir, "player.log")]
    ctx = None
    if not a.no_mutex:
        from mutex_run import NamedMutex
        ctx = NamedMutex()
        ctx.__enter__()
    try:
        si = subprocess.STARTUPINFO()
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = 4
        t0 = time.time()
        proc = subprocess.Popen(cmd, cwd=os.path.dirname(exe), startupinfo=si,
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        while time.time() - t0 < a.timeout:
            if proc.poll() is not None:
                break
            if os.path.exists(done):
                time.sleep(1.0)
                try:
                    proc.wait(timeout=15)
                except Exception:
                    proc.kill()
                break
            time.sleep(0.5)
        if proc.poll() is None:
            proc.kill()
    finally:
        if ctx is not None:
            ctx.__exit__(None, None, None)
    res = {"done": os.path.exists(done), "out": out_dir, "save": save, "seconds": round(time.time() - t0, 1)}
    diag = None
    for fn in ("_diag_reload.txt", "_diag_town.txt", "_diag.txt"):
        p = os.path.join(out_dir, fn)
        if not os.path.exists(p):
            continue
        txt = open(p, encoding="utf-8", errors="ignore").read()
        diag = {"file": fn, "placed": next((l for l in txt.splitlines() if l.startswith("placed=")), ""),
                "counts": next((l for l in txt.splitlines() if l.startswith("roads=")), "")}
        break
    res["diag"] = diag
    for nm in ("town", "reload"):
        rt = os.path.join(out_dir, "_roundtrip_%s.txt" % nm)
        if os.path.exists(rt):
            res["roundtrip"] = open(rt, encoding="utf-8", errors="ignore").read().splitlines()[:2]
    saved = os.path.join(save, "freebuild_layout.json")
    res["saved_layout"] = saved if os.path.exists(saved) else None
    print(json.dumps(res, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
