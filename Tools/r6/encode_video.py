# -*- coding: utf-8 -*-
"""Encode captured f_*.jpg/png frames into an mp4 at the capture cadence."""
import os
import shutil
import subprocess
import sys
from pathlib import Path

FFMPEG = r"D:/others/2024-2025.3/ffmpeg-7.1.1-essentials_build/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe"


def encode(frames_dir, out_mp4, fps=8.0, start_s=0.0, end_s=None):
    frames_dir = Path(frames_dir)
    files = sorted([p for p in frames_dir.iterdir() if p.name.startswith("f_") and p.suffix.lower() in (".jpg", ".png")])
    if not files:
        raise SystemExit("no frames in " + str(frames_dir))
    i0 = max(0, int(start_s * fps))
    i1 = len(files) if end_s is None else min(len(files), int(end_s * fps))
    files = files[i0:i1]
    tmp = frames_dir.parent / (frames_dir.name + "_seq")
    if tmp.exists():
        shutil.rmtree(tmp)
    tmp.mkdir(parents=True)
    exts = set(f.suffix.lower() for f in files)
    ext = ".jpg" if len(exts) > 1 else files[0].suffix
    prev = None
    for idx, f in enumerate(files):
        dst = tmp / ("s_%05d%s" % (idx, ext))
        src = f
        if prev is not None and f.exists() and f.stat().st_size == 0:
            src = prev
        if len(exts) > 1:
            from PIL import Image
            Image.open(src).convert("RGB").save(dst, quality=92)
        else:
            shutil.copy2(src, dst)
        prev = src
    out_mp4 = Path(out_mp4)
    out_mp4.parent.mkdir(parents=True, exist_ok=True)
    cmd = [FFMPEG, "-y", "-framerate", str(fps), "-i", str(tmp / ("s_%05d" + ext)),
           "-c:v", "libx264", "-crf", "20", "-preset", "medium", "-pix_fmt", "yuv420p",
           "-movflags", "+faststart", str(out_mp4)]
    r = subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    if r.returncode != 0:
        raise SystemExit(r.stderr.decode("utf-8", "replace")[-1500:])
    print("encoded", out_mp4, len(files), "frames")


if __name__ == "__main__":
    if len(sys.argv) < 4:
        print(__doc__)
        sys.exit(2)
    fd, out, fps = sys.argv[1], sys.argv[2], float(sys.argv[3])
    start = float(sys.argv[4]) if len(sys.argv) > 4 else 0.0
    end = float(sys.argv[5]) if len(sys.argv) > 5 else None
    encode(fd, out, fps, start, end)
