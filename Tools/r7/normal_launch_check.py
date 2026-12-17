# -*- coding: utf-8 -*-
"""Normal-speed launch check: release/dbg exe with only window args, 14s alive, real save untouched."""
import argparse
import hashlib
import json
import os
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REAL_DIR = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))


def sha(p):
    if not Path(p).exists():
        return None
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def snaps():
    return {n: sha(REAL_DIR / n) for n in ("savegame.json", "freebuild_layout.json")}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=str(ROOT / "Builds" / "Windows_R7" / "第十一日.exe"))
    ap.add_argument("--seconds", type=float, default=14.0)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    out = Path(a.out).resolve()
    out.mkdir(parents=True, exist_ok=True)
    log = out / "normal_launch.log"
    before = snaps()
    cmd = [a.exe, "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080", "-logFile", str(log)]
    p = subprocess.Popen(cmd)
    time.sleep(a.seconds)
    alive = p.poll() is None
    if alive:
        p.kill()
        try:
            p.wait(10)
        except Exception:
            pass
    after = snaps()
    text = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
    err_lines = [l for l in text.splitlines() if "Error" in l or "Exception" in l or "error" in l.lower() and "0 error" not in l.lower()]
    rec = {
        "exe": a.exe, "alive_after_seconds": alive, "seconds": a.seconds,
        "real_before": before, "real_after": after, "real_unchanged": before == after,
        "r7_markers": [l for l in text.splitlines() if "[R7]" in l],
        "scenario_marker": "-r5scenario" in text or "R5Scenario" in text,
        "error_lines": err_lines[:10], "error_count": len(err_lines),
        "log_bytes": len(text), "rc_after_kill": p.returncode,
    }
    json.dump(rec, open(out / "normal_launch.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps({k: v for k, v in rec.items() if k not in ("real_before", "real_after")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
