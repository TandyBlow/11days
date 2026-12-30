# -*- coding: utf-8 -*-
"""Encode a contiguous slice of R123FrameRecorder JPG frames to H.264 MP4."""
import argparse
import os
import subprocess
import sys


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("frames_dir")
    ap.add_argument("start", type=int)
    ap.add_argument("end", type=int, help="exclusive")
    ap.add_argument("out")
    ap.add_argument("--crf", type=int, default=26)
    ap.add_argument("--fps", type=int, default=30)
    ap.add_argument("--ffmpeg", default="ffmpeg")
    a = ap.parse_args()
    have = set(int(f[2:7]) for f in os.listdir(a.frames_dir) if f.startswith("f_") and f.endswith(".jpg"))
    miss = [i for i in range(a.start, a.end) if i not in have]
    if miss:
        print("missing frames:", miss[:10], len(miss))
        sys.exit(1)
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    cmd = [a.ffmpeg, "-y", "-hide_banner", "-loglevel", "error", "-framerate", str(a.fps),
           "-start_number", str(a.start), "-i", os.path.join(a.frames_dir, "f_%05d.jpg"),
           "-frames:v", str(a.end - a.start), "-c:v", "libx264", "-preset", "medium", "-crf", str(a.crf),
           "-pix_fmt", "yuv420p", "-movflags", "+faststart", a.out]
    subprocess.run(cmd, check=True)
    size = os.path.getsize(a.out)
    print("ok %s frames=%d dur=%.1fs size=%.2fMB" % (os.path.basename(a.out), a.end - a.start, (a.end - a.start) / a.fps, size / 1048576.0))


if __name__ == "__main__":
    main()
