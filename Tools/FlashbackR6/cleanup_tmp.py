# -*- coding: utf-8 -*-
"""Remove FlashbackR6 temp frames after videos are encoded and verified."""
import json
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
V = ROOT / "_fbverify"


def main():
    report = V / "videos" / "video_report.json"
    if not report.exists():
        raise SystemExit("video_report.json missing; run make_videos.py first")
    infos = json.loads(report.read_text(encoding="utf-8"))
    removed = 0
    for info in infos:
        mp4 = Path(info["out"])
        if not mp4.exists() or mp4.stat().st_size < 100000:
            raise SystemExit("video missing/too small: %s" % mp4)
        src = Path(info["src"])
        for sub in ("frames", "seq"):
            d = src / sub
            if d.exists():
                shutil.rmtree(d)
                removed += 1
        for name in ("audio.wav",):
            p = src / name
            if p.exists() and "--keep-audio" not in sys.argv:
                p.unlink()
                removed += 1
    print("removed", removed, "temp items")


if __name__ == "__main__":
    main()
