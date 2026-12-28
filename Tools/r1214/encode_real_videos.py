# -*- coding: utf-8 -*-
"""Encode RealDriver PostRecorder frames (f_*.jpg) to H.264 720p MP4."""
import argparse, subprocess
from pathlib import Path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--frames", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--fps", type=int, default=10)
    ap.add_argument("--crf", type=int, default=26)
    a = ap.parse_args()
    frames = Path(a.frames)
    out = Path(a.out); out.parent.mkdir(parents=True, exist_ok=True)
    n = len(list(frames.glob("f_*.jpg")))
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(a.fps), "-i", str(frames / "f_%05d.jpg"),
           "-vf", "scale=1280:720:flags=lanczos,fps=30", "-c:v", "libx264", "-preset", "medium",
           "-crf", str(a.crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(out)]
    r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    print("frames", n, "rc", r.returncode, "out", out, "bytes", out.stat().st_size if out.exists() else 0, "err", (r.stderr or "")[-300:])


if __name__ == "__main__":
    main()
