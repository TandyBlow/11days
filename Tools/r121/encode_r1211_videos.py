# -*- coding: utf-8 -*-
"""R12.1.1: encode captured Release-player frames (10 fps, mixed png/jpg, stale files ignored) into H.264 MP4s."""
import json, os, re, shutil, subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FRAMES = ROOT / "_r1211_staging" / "frames"
OUT = ROOT / "_r1211_staging" / "videos"


def collect(d):
    zero = d / "f_00000.png"
    anchor = zero.stat().st_mtime if zero.exists() else min(f.stat().st_mtime for f in d.iterdir() if f.is_file())
    picked = {}
    for f in d.iterdir():
        m = re.match(r"^f_(\d{5})\.(png|jpg)$", f.name)
        if not m or f.stat().st_mtime < anchor - 0.5:
            continue
        i = int(m.group(1))
        if i not in picked or m.group(2) == "png":
            picked[i] = f
    return [picked[i] for i in sorted(picked)]


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    rows = []
    for res in ["1600x900", "1920x1080", "1600x720", "1200x900"]:
        d = FRAMES / res
        if not d.exists():
            print("missing frames", res)
            continue
        frames = collect(d)
        if not frames:
            print("empty frames", res)
            continue
        seq = OUT / ("seq_" + res)
        seq.mkdir()
        from PIL import Image
        for n, f in enumerate(frames):
            Image.open(f).convert("RGB").save(seq / ("s_%05d.jpg" % n), "JPEG", quality=95)
        dst = OUT / ("R1211_%s_规划交互_交换_批量_回滚_撤销_预览.mp4" % res)
        cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "10", "-i", str(seq / "s_%05d.jpg"),
               "-c:v", "libx264", "-preset", "medium", "-crf", "25", "-pix_fmt", "yuv420p",
               "-movflags", "+faststart", str(dst)]
        r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        shutil.rmtree(seq, ignore_errors=True)
        rows.append({"res": res, "frames": len(frames), "file": dst.name, "rc": r.returncode,
                     "bytes": dst.stat().st_size if dst.exists() else 0,
                     "seconds": round(len(frames) / 10.0, 1),
                     "stderr": (r.stderr or "")[-300:]})
        print(rows[-1])
    (OUT / "videos.json").write_text(json.dumps(rows, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
