# -*- coding: utf-8 -*-
"""启动 Windows_R60 构建跑镜头计划（隔离存档），记录真实存档哈希与退出码。"""
import hashlib
import json
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C

BUILD = C.ROOT / "Builds/Windows_R60"
REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else "missing"


def real_hashes():
    return {f: sha(REAL_SAVE / f) for f in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}


def main():
    plan = Path(sys.argv[1]).resolve()
    save = Path(sys.argv[2]).resolve() if len(sys.argv) > 2 else C.SIM / "save_verify"
    log = Path(sys.argv[3]).resolve() if len(sys.argv) > 3 else C.WORK / "player_verify.log"
    extra = sys.argv[4:]
    data = json.loads(plan.read_text(encoding="utf-8"))
    out_dir = Path(data["outDir"])
    done = out_dir / "_done.txt"
    if done.exists():
        done.unlink()
    save.mkdir(parents=True, exist_ok=True)
    before = real_hashes()
    exe = next(f for f in BUILD.iterdir() if f.suffix.lower() == ".exe" and "crash" not in f.name.lower())
    cmd = [str(exe), "-freebuild", "-r60", "-savedir", str(save), "-r60plan", str(plan),
           "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0",
           "-logFile", str(log)] + extra
    t0 = time.time()
    proc = subprocess.Popen(cmd, cwd=str(BUILD))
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
    after = real_hashes()
    print(json.dumps({"plan": str(plan), "outDir": str(out_dir), "done": done.exists(), "ok": ok,
                      "exit": proc.returncode, "seconds": round(time.time() - t0, 1),
                      "realUnchanged": before == after, "realBefore": before, "realAfter": after},
                     ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
