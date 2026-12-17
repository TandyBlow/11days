# -*- coding: utf-8 -*-
"""启动 Windows_R61 构建跑镜头计划/场景（隔离存档），记录真实存档哈希与退出码。"""
import hashlib
import json
import subprocess
import sys
import time
from pathlib import Path

BUILD = Path(r"D:/others/TapTapGameJam/11days_r61/Builds/Windows_R61")
REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else "missing"


def real_hashes():
    return {f: sha(REAL_SAVE / f) for f in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}


def main():
    mode = sys.argv[1]
    save = Path(sys.argv[2]).resolve()
    log = Path(sys.argv[3]).resolve()
    extra = sys.argv[4:]
    plan = None
    if mode == "plan":
        plan = Path(extra[0]).resolve()
        extra = extra[1:]
        data = json.loads(plan.read_text(encoding="utf-8"))
        out_dir = Path(data["outDir"])
        done = out_dir / "_done.txt"
        if done.exists():
            done.unlink()
        tail = ["-r59", "-r61", "-r59plan", str(plan)]
    else:
        # scenario: run_plan.py scenario <save> <log> <outdir> <scenario> [extra args...]
        out_dir = Path(extra[0]).resolve()
        out_dir.mkdir(parents=True, exist_ok=True)
        scen = extra[1]
        extra = extra[2:]
        done = out_dir / ("result_" + scen + ".json")
        if done.exists():
            done.unlink()
        tail = ["-r61", "-r5scenario", scen, "-r5out", str(out_dir)]
    save.mkdir(parents=True, exist_ok=True)
    log.parent.mkdir(parents=True, exist_ok=True)
    before = real_hashes()
    exe = next(f for f in BUILD.iterdir() if f.suffix.lower() == ".exe" and "crash" not in f.name.lower())
    cmd = [str(exe), "-freebuild", "-savedir", str(save),
           "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0",
           "-logFile", str(log)] + tail + extra
    t0 = time.time()
    proc = subprocess.Popen(cmd, cwd=str(BUILD))
    ok = False
    while time.time() - t0 < 900:
        if proc.poll() is not None:
            break
        if done.exists():
            time.sleep(1.2)
            try:
                proc.wait(timeout=20)
            except Exception:
                proc.kill()
            ok = True
            break
        time.sleep(0.5)
    if proc.poll() is None:
        proc.kill()
    after = real_hashes()
    print(json.dumps({"mode": mode, "done": done.exists(), "ok": ok, "exit": proc.returncode,
                      "seconds": round(time.time() - t0, 1), "realUnchanged": before == after,
                      "realBefore": before, "realAfter": after}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
