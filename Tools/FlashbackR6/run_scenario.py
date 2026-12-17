# -*- coding: utf-8 -*-
"""Run a FlashbackR6 Player scenario with isolated save/output under the shared mutex."""
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
V = ROOT / "_fbverify"
EXE = ROOT / "Builds" / "Windows_R6" / "第十一日.exe"
DEBUG_EXE = ROOT / "Builds" / "Windows_R6_Debug" / "第十一日_debug.exe"
MUTEX = HERE / "with_mutex.py"
REAL_SAVE = Path(os.path.expanduser("~")) / "AppData" / "LocalLow" / "玉振翼工作室" / "第十一日" / "savegame.json"
EXPECTED_REAL = "c15e99d1dc42eb89bb87f2b00b42385ab56a68020469b39f4217f1deea8ea841"


def save_hash():
    if not REAL_SAVE.exists():
        return "missing"
    h = hashlib.sha256()
    h.update(REAL_SAVE.read_bytes())
    return h.hexdigest()


def run(scenario, debug=False, out_name=None, save_name=None, width=1920, height=1080, timeout=900,
        keep_save=False, keep_out=False, extra=None):
    name = out_name or scenario
    out = V / name
    save = V / ("save_" + (save_name or name))
    if out.exists() and not keep_out:
        shutil.rmtree(out)
    out.mkdir(parents=True, exist_ok=True)
    if save.exists() and not keep_save:
        shutil.rmtree(save)
    save.mkdir(parents=True, exist_ok=True)
    before = save_hash()
    if before != EXPECTED_REAL:
        print(json.dumps({"error": "real save hash unexpected before run", "hash": before}, ensure_ascii=False))
    exe = DEBUG_EXE if debug else EXE
    args = [exe, "-screen-fullscreen", "0", "-screen-width", str(width), "-screen-height", str(height),
            "-fbR6scenario", scenario, "-fbR6out", str(out), "-savedir", str(save),
            "-logFile", str(out / "player.log")]
    if extra:
        args += [str(a) for a in extra]
    cmd = [sys.executable, str(MUTEX)] + args
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    t0 = time.time()
    timed_out = False
    proc = subprocess.Popen(cmd, startupinfo=si, cwd=str(ROOT), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        rc = proc.wait(timeout=timeout)
    except subprocess.TimeoutExpired:
        timed_out = True
        subprocess.run(["taskkill", "/F", "/T", "/PID", str(proc.pid)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            rc = proc.wait(timeout=10)
        except Exception:
            rc = -9
    elapsed = round(time.time() - t0, 1)
    after = save_hash()
    check = {"scenario": scenario, "rc": rc, "timed_out": timed_out, "elapsed_s": elapsed,
             "real_save_before": before, "real_save_after": after, "real_save_ok": before == after == EXPECTED_REAL}
    (out / "real_save_check.json").write_text(json.dumps(check, ensure_ascii=False, indent=2), encoding="utf-8")
    summary = {"scenario": scenario, "out": str(out), "rc": rc, "timed_out": timed_out, "elapsed_s": elapsed,
               "real_save_ok": check["real_save_ok"]}
    res_path = out / ("result_%s.json" % scenario)
    if res_path.exists():
        try:
            d = json.loads(res_path.read_text(encoding="utf-8-sig"))
            summary["pass"] = d.get("pass")
            summary["fail"] = d.get("fail")
            summary["fails"] = [c["name"] + " | " + c.get("detail", "") for c in d.get("checks", []) if not c.get("ok")]
        except Exception as e:
            summary["parse_error"] = str(e)
    else:
        summary["error"] = "no result json"
        log = out / "player.log"
        if log.exists():
            summary["log_tail"] = log.read_text(encoding="utf-8", errors="ignore")[-1500:]
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return summary


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(2)
    scenario = sys.argv[1]
    rest = sys.argv[2:]
    kw = dict(debug=False, width=1920, height=1080, timeout=900, keep_save=False, keep_out=False, out_name=None, save_name=None)
    extra = []
    i = 0
    while i < len(rest):
        a = rest[i]
        if a == "--debug":
            kw["debug"] = True; i += 1
        elif a == "--width":
            kw["width"] = int(rest[i + 1]); i += 2
        elif a == "--height":
            kw["height"] = int(rest[i + 1]); i += 2
        elif a == "--timeout":
            kw["timeout"] = int(rest[i + 1]); i += 2
        elif a == "--out":
            kw["out_name"] = rest[i + 1]; i += 2
        elif a == "--save":
            kw["save_name"] = rest[i + 1]; i += 2
        elif a == "--keep-save":
            kw["keep_save"] = True; i += 1
        elif a == "--keep-out":
            kw["keep_out"] = True; i += 1
        else:
            extra.append(a); i += 1
    r = run(scenario, extra=extra, **kw)
    sys.exit(0 if r.get("fail") == 0 and not r.get("timed_out") and r.get("real_save_ok", True) else 1)


if __name__ == "__main__":
    main()
