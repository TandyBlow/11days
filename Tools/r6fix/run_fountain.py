# -*- coding: utf-8 -*-
"""在互斥量下运行 R6Fix 试用版喷泉取证（lab 自由建造 + 正式 R3，各含重启重载）并校验真实存档不变。"""
import argparse
import contextlib
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
from mutex_run import NamedMutex

OUT = os.path.join(ROOT, "_r6verify", "r6fix_fountain")
REAL_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")


def sha(path):
    if not os.path.exists(path):
        return None
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def snapshot_real():
    out = {}
    for name in ("savegame.json", "freebuild_layout.json"):
        p = os.path.join(REAL_DIR, name)
        out[name] = {"sha256": sha(p), "mtime": os.path.getmtime(p) if os.path.exists(p) else None}
    return out


def run_case(exe, args, log_path, timeout=240):
    os.makedirs(os.path.dirname(log_path), exist_ok=True)
    cmd = [exe] + args + ["-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-logFile", log_path]
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    t0 = time.time()
    proc = subprocess.Popen(cmd, cwd=os.path.dirname(exe), startupinfo=si,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    rc = None
    while time.time() - t0 < timeout:
        rc = proc.poll()
        if rc is not None:
            break
        time.sleep(0.5)
    if rc is None:
        proc.kill()
        rc = -9
    try:
        proc.wait(timeout=10)
    except Exception:
        proc.kill()
    return {"args": args, "rc": rc, "seconds": round(time.time() - t0, 1), "log": log_path}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=os.path.join(ROOT, "Builds", "Windows_R6Fix", "第十一日.exe"))
    ap.add_argument("--only", default="")
    ap.add_argument("--no-evidence", action="store_true")
    ap.add_argument("--no-mutex", action="store_true")
    a = ap.parse_args()
    exe = os.path.abspath(a.exe)
    if not os.path.exists(exe):
        print(json.dumps({"error": "exe missing", "exe": exe}))
        sys.exit(1)
    os.makedirs(OUT, exist_ok=True)
    shutil.copyfile(os.path.join(HERE, "fountain_plans.py"), os.path.join(OUT, "_fountain_plans.py"))
    subprocess.check_call([sys.executable, os.path.join(HERE, "fountain_plans.py")], stdout=subprocess.DEVNULL)
    real_before = snapshot_real()
    save_lab = os.path.join(OUT, "save_lab")
    save_formal = os.path.join(OUT, "save_formal")
    for d in (save_lab, save_formal):
        if os.path.isdir(d) and not a.only:
            for fn in os.listdir(d):
                if fn.lower().endswith(".json") or fn.endswith(".txt"):
                    os.remove(os.path.join(d, fn))
    plan_lab = os.path.join(OUT, "plan_lab.json")
    plan_lab_reload = os.path.join(OUT, "plan_lab_reload.json")
    plan_formal = os.path.join(OUT, "plan_formal.json")
    plan_formal_reload = os.path.join(OUT, "plan_formal_reload.json")
    logs = os.path.join(OUT, "logs")
    cases = {"lab": ["-freebuild", "-r59", "-r6fountainplan", plan_lab, "-savedir", save_lab],
             "lab_reload": ["-freebuild", "-r59", "-r6fountainplan", plan_lab_reload, "-savedir", save_lab],
             "formal": ["-r6fountainplan", plan_formal, "-savedir", save_formal],
             "formal_reload": ["-r6fountainplan", plan_formal_reload, "-savedir", save_formal]}
    results = {}
    with (contextlib.nullcontext() if a.no_mutex else NamedMutex()):
        for name, args in cases.items():
            if a.only and a.only != name:
                continue
            # 每次运行前清掉输出目录旧 done/report，避免误读
            outdir = os.path.join(OUT, name)
            for fn in ("_done.txt", "_fountain_report_%s.json" % name):
                p = os.path.join(outdir, fn)
                if os.path.exists(p):
                    os.remove(p)
            r = run_case(exe, args, os.path.join(logs, "log_%s.txt" % name))
            done = os.path.exists(os.path.join(outdir, "_done.txt"))
            rep_path = os.path.join(outdir, "_fountain_report_%s.json" % name)
            rep = json.load(open(rep_path, encoding="utf-8")) if os.path.exists(rep_path) else None
            r["done"] = done
            r["report"] = bool(rep)
            r["checksFailed"] = rep.get("checksFailed") if rep else None
            r["cases"] = len(rep.get("cases", [])) if rep else 0
            r["cells"] = len(rep.get("cells", [])) if rep else 0
            r["placed"] = len(rep.get("placed", [])) if rep else 0
            r["failedCases"] = [c.get("name") for c in (rep or {}).get("cases", []) if not c.get("ok")]
            results[name] = r
            print(json.dumps({"case": name, **{k: r[k] for k in ("rc", "seconds", "done", "report", "checksFailed", "cases", "cells", "placed", "failedCases")}}, ensure_ascii=False), flush=True)
    real_after = snapshot_real()
    unchanged = real_before == real_after
    manifest = {"exe": exe, "exe_sha256": sha(exe), "real_before": real_before, "real_after": real_after,
                "real_unchanged": unchanged, "results": results, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(OUT, "run_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({"real_unchanged": unchanged, "sha": real_after["savegame.json"]["sha256"]}, ensure_ascii=False))
    rc = 0
    for r in results.values():
        if not r["done"] or r["checksFailed"] not in (0, None) or r["rc"] != 0:
            rc = 1
    if not unchanged:
        rc = 1
    if not a.no_evidence and not a.only:
        er = subprocess.run([sys.executable, os.path.join(HERE, "fountain_evidence.py")], capture_output=True, text=True, encoding="utf-8", errors="replace")
        print(er.stdout[-3000:])
        if er.returncode != 0:
            rc = 1
    sys.exit(rc)


if __name__ == "__main__":
    main()
