# -*- coding: utf-8 -*-
"""在互斥量下构建 Windows_R6Fix 试用版。"""
import argparse
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
from mutex_run import NamedMutex

UNITY = r"D:\software\unity\2022.3.27f1c1\Editor\Unity.exe"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--method", default="R6BuildTool.BuildFixBatch")
    ap.add_argument("--log", default=os.path.join(ROOT, "_r6verify", "r6fix_fountain", "logs", "build_r6fix.log"))
    a = ap.parse_args()
    os.makedirs(os.path.dirname(a.log), exist_ok=True)
    cmd = [UNITY, "-batchmode", "-quit", "-projectPath", ROOT, "-executeMethod", a.method, "-logFile", a.log]
    with NamedMutex():
        t0 = time.time()
        rc = subprocess.call(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    tail = ""
    if os.path.exists(a.log):
        tail = open(a.log, encoding="utf-8", errors="ignore").read()[-2500:]
    print("rc=%s seconds=%.1f" % (rc, time.time() - t0))
    print(tail)
    sys.exit(0 if rc == 0 else 1)


if __name__ == "__main__":
    main()
