# -*- coding: utf-8 -*-
"""R10: run one real Release Player battle from a day-9 save with in-game frame capture."""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXE = ROOT / "Builds" / "Windows_Unity6" / "第十一日.exe"
REAL_DIR = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))


def sha(p):
    if not Path(p).exists():
        return None
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def real_snapshot():
    return {n: sha(REAL_DIR / n) for n in ("savegame.json", "freebuild_layout.json")}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--town", required=True)
    ap.add_argument("--save", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--width", type=int, default=1600)
    ap.add_argument("--height", type=int, default=900)
    ap.add_argument("--fps", type=int, default=30)
    ap.add_argument("--timeout", type=int, default=360)
    ap.add_argument("--record", action="store_true", help="enable in-game frame capture")
    ap.add_argument("--extra", default="")
    a = ap.parse_args()
    out = Path(a.out).resolve()
    if out.exists():
        shutil.rmtree(out)
    out.mkdir(parents=True)
    work_save = out / "save"
    work_save.mkdir()
    for n in ("savegame.json", "savegame.json.bak"):
        src = Path(a.save) / n
        if src.exists():
            shutil.copy(src, work_save / n)
    assert (work_save / "savegame.json").exists(), "missing day-9 save"
    plan = out / "plan.json"
    json.dump({"town": a.town + "_battle", "mode": "battle", "days": [], "shots": [], "stop": {}},
              open(plan, "w", encoding="utf-8"), ensure_ascii=False)
    real_before = real_snapshot()
    cmd = [str(EXE), "-screen-fullscreen", "0", "-screen-width", str(a.width), "-screen-height", str(a.height),
           "-r5scenario", "r7_town", "-r5out", str(out), "-savedir", str(work_save),
           "-logFile", str(out / "player.log"), "-r7plan", str(plan), "-r72ignorefocus", "-r10ignoreinput"]
    if a.record:
        cmd += ["-r10record", str(out / "frames"), "-r10fps", str(a.fps), "-r10q", "90"]
    if a.extra:
        cmd += a.extra.split()
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    t0 = time.time()
    proc = subprocess.Popen(cmd, cwd=str(EXE.parent), startupinfo=si,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        proc.wait(timeout=a.timeout)
    except subprocess.TimeoutExpired:
        proc.kill()
    real_after = real_snapshot()
    meta = {"town": a.town, "cmd": cmd, "width": a.width, "height": a.height,
            "rc": proc.returncode, "seconds": round(time.time() - t0, 1),
            "real_before": real_before, "real_after": real_after, "real_unchanged": real_before == real_after}
    rec = out / "frames" / "r10_record.json"
    if rec.exists():
        try:
            meta["record"] = json.load(open(rec, encoding="utf-8"))
        except Exception as e:
            meta["record_error"] = str(e)
    json.dump(meta, open(out / "run_meta.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps({k: meta[k] for k in ("town", "rc", "seconds", "real_unchanged")} | ({"record": {k: meta["record"].get(k) for k in ("frames", "seconds", "actual_fps", "battleStartFrame", "openingEndFrame", "finishedFrame", "resultFrame", "max_gap_s")}} if "record" in meta else {}), ensure_ascii=False))


if __name__ == "__main__":
    main()
