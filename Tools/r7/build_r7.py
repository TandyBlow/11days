# -*- coding: utf-8 -*-
"""Batch-build R7 Windows players under the shared mutex with a log watchdog.

Unity on this machine can stall after logging checkout during shutdown; once the
build result line is in the log we wait briefly, then end only our own process tree.
"""
import argparse
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r6fix"))
from mutex_run import NamedMutex

UNITY = r"D:\software\unity\2022.3.27f1c1\Editor\Unity.exe"


def read_log(path):
    try:
        with open(path, "r", encoding="utf-8", errors="ignore") as f:
            return f.read()
    except OSError:
        return ""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--method", required=True)
    ap.add_argument("--log", required=True)
    ap.add_argument("--timeout", type=int, default=2400)
    ap.add_argument("--grace", type=int, default=45)
    a = ap.parse_args()
    os.makedirs(os.path.dirname(os.path.abspath(a.log)), exist_ok=True)
    if os.path.exists(a.log):
        os.remove(a.log)
    cmd = [UNITY, "-batchmode", "-quit", "-projectPath", ROOT, "-executeMethod", a.method, "-logFile", a.log]
    with NamedMutex():
        t0 = time.time()
        proc = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        marker_at = None
        status = "timeout"
        while time.time() - t0 < a.timeout:
            rc = proc.poll()
            log = read_log(a.log)
            done = "[R7Build] windows debug=" in log or "[R7Build] launchers written" in log
            failed = "Scripts have compiler errors" in log or "Aborting batchmode due to failure" in log
            ok_line = [l for l in log.splitlines() if "[R7Build] windows debug=" in l]
            bad_line = [l for l in log.splitlines() if "error CS" in l or "[R7Build] windows build failed" in l or "Aborting batchmode" in l]
            if rc is not None:
                status = "exited rc=%s" % rc
                break
            if failed:
                status = "failed"
                time.sleep(1.0)
                break
            if ok_line and "result=Succeeded" in ok_line[-1] and marker_at is None:
                marker_at = time.time()
            if marker_at is not None and time.time() - marker_at > a.grace:
                status = "ok-marker-killed-stalled"
                break
        rc = proc.poll()
        if rc is None:
            subprocess.call(["taskkill", "/PID", str(proc.pid), "/T", "/F"],
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            try:
                proc.wait(timeout=15)
            except Exception:
                pass
        log = read_log(a.log)
        lines = [l for l in log.splitlines() if "[R7Build]" in l or "error CS" in l or "Aborting batchmode" in l or "Scripts have compiler errors" in l]
        print("status=%s seconds=%.1f" % (status, time.time() - t0))
        for l in lines[-25:]:
            print(l)
        print("--- tail ---")
        print("\n".join(log.splitlines()[-12:]))
        ok = ("result=Succeeded" in log and "[R7Build] windows build failed" not in log and "Scripts have compiler errors" not in log and "Aborting batchmode due to failure" not in log)
        sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
