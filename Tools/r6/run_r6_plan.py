# -*- coding: utf-8 -*-
"""Run an R59LabRuntime shot plan on the R6 release build (lab flag -r59)."""
import json
import os
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXE = ROOT / "Builds" / "Windows_R6" / "第十一日.exe"


def main():
    plan = Path(sys.argv[1]).resolve()
    save = Path(sys.argv[2]).resolve()
    log = Path(sys.argv[3]).resolve()
    data = json.loads(plan.read_text(encoding="utf-8"))
    out_dir = Path(data["outDir"])
    done = out_dir / "_done.txt"
    if done.exists():
        done.unlink()
    save.mkdir(parents=True, exist_ok=True)
    cmd = [str(EXE), "-freebuild", "-r59", "-savedir", str(save), "-r59plan", str(plan),
           "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0",
           "-logFile", str(log)]
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    t0 = time.time()
    proc = subprocess.Popen(cmd, cwd=str(EXE.parent), startupinfo=si,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    ok = False
    while time.time() - t0 < 300:
        if proc.poll() is not None:
            break
        if done.exists():
            time.sleep(1.0)
            try:
                proc.wait(timeout=15)
            except Exception:
                proc.kill()
            ok = True
            break
        time.sleep(0.5)
    if proc.poll() is None:
        proc.kill()
    print(json.dumps({"plan": str(plan), "outDir": str(out_dir), "done": done.exists(), "ok": ok,
                      "exit": proc.returncode, "seconds": round(time.time() - t0, 1)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
