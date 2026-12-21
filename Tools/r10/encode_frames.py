# -*- coding: utf-8 -*-
"""Encode R10 in-game frames (jpg) into H.264 MP4; frames are real rendered frames at recorded cadence."""
import argparse
import json
import subprocess
import sys
from pathlib import Path

FFMPEG = r"D:\others\2024-2025.3\ffmpeg-7.1.1-essentials_build\ffmpeg-7.1.1-essentials_build\bin\ffmpeg.exe"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--frames", required=True)
    ap.add_argument("--start", type=int, default=0)
    ap.add_argument("--end", type=int, default=-1)
    ap.add_argument("--fps", type=float, default=0.0, help="input fps (default: from r10_record.json actual_fps)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--crf", type=int, default=24)
    ap.add_argument("--height", type=int, default=0, help="scale to this height (even) if > 0")
    a = ap.parse_args()
    fp = Path(a.frames)
    fps = a.fps
    if fps <= 0:
        meta = json.load(open(fp / "r10_record.json", encoding="utf-8"))
        fps = float(meta.get("actual_fps") or 30.0)
    files = sorted(p.name for p in fp.glob("f_*.jpg"))
    n0 = int(files[0][2:7]) if files else 0
    count = len(files) - a.start
    if a.end > 0:
        count = min(count, a.end - a.start)
    vf = "format=yuv420p" if a.height <= 0 else f"scale=-2:{a.height}:flags=lanczos,format=yuv420p"
    cmd = [FFMPEG, "-y", "-hide_banner", "-loglevel", "error",
           "-framerate", f"{fps:.4f}", "-start_number", str(n0 + a.start), "-i", str(fp / "f_%05d.jpg"),
           "-frames:v", str(count),
           "-vf", vf,
           "-c:v", "libx264", "-preset", "slow", "-crf", str(a.crf), "-profile:v", "high",
           "-movflags", "+faststart", "-an", a.out]
    r = subprocess.run(cmd)
    print("rc", r.returncode, a.out, "frames", count, "fps_in", round(fps, 3), "dur", round(count / fps, 2))
    sys.exit(r.returncode)


if __name__ == "__main__":
    main()
