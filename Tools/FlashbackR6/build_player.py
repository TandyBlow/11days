# -*- coding: utf-8 -*-
"""Build the R6 Windows release/debug players for the flashback worktree under the shared mutex."""
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MUTEX = HERE / "with_mutex.py"
UNITY = r"D:\software\unity\2022.3.27f1c1\Editor\Unity.exe"
OUT = ROOT / "docs" / "fbverify"
OUT.mkdir(parents=True, exist_ok=True)


def write_launchers(debug):
    if debug:
        d = ROOT / "Builds" / "Windows_R6_Debug"
        exe = "第十一日_debug.exe"
        pairs = [("调试启动_闪回展示_第四日.bat", "-fbR6Day 4 -fbR6Loop"),
                 ("调试启动_闪回展示_第八日.bat", "-fbR6Day 8 -fbR6Loop")]
    else:
        d = ROOT / "Builds" / "Windows_R6"
        exe = "第十一日.exe"
        pairs = [("启动闪回展示.bat", "-fbR6Day 4 -fbR6Loop"),
                 ("启动闪回展示_第六日.bat", "-fbR6Day 6 -fbR6Loop"),
                 ("启动闪回展示_第八日.bat", "-fbR6Day 8 -fbR6Loop")]
    if not (d / exe).exists():
        return
    for name, args in pairs:
        txt = "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + exe + "\" " + args + "\r\n"
        (d / name).write_text(txt, encoding="utf-8")


def build(debug):
    method = "R6BuildTool.BuildDebugBatch" if debug else "R6BuildTool.BuildReleaseBatch"
    log = OUT / ("build_%s.log" % ("debug" if debug else "release"))
    cmd = [sys.executable, str(MUTEX), UNITY, "-batchmode", "-projectPath", str(ROOT),
           "-executeMethod", method, "-logFile", str(log)]
    r = subprocess.run(cmd, cwd=str(ROOT))
    print("build", "debug" if debug else "release", "rc=", r.returncode, "log=", log)
    tail = log.read_text(encoding="utf-8", errors="ignore")[-3000:] if log.exists() else ""
    for line in tail.splitlines():
        if "R6Build" in line or "error" in line.lower() or "exception" in line.lower():
            print(line)
    if r.returncode == 0:
        write_launchers(debug)
    return r.returncode


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "release"
    rc = 0
    if mode in ("release", "both"):
        rc |= build(False)
    if mode in ("debug", "both"):
        rc |= build(True)
    sys.exit(rc)
