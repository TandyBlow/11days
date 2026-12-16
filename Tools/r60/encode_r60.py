# -*- coding: utf-8 -*-
"""把 record_r60.py 抓取的帧目录编码为 MP4（A+B 合并，C1+C2 合并）。"""
import shutil
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C

OUT = C.SIM / "record_final"
FFMPEG = Path(r"D:/others/2024-2025.3/ffmpeg-7.1.1-essentials_build/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe")


def enc(video_dir, fps, out):
    frames = Path(video_dir) / "frames"
    n = len(list(frames.glob("f_*.jpg")))
    if n == 0:
        print("no frames in", video_dir)
        return None
    tmp = Path(video_dir) / (out.stem + "_part.mp4")
    cmd = [str(FFMPEG), "-y", "-loglevel", "error", "-framerate", str(fps), "-i", str(frames / "f_%05d.jpg"),
           "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "25", "-preset", "medium", "-movflags", "+faststart", str(tmp)]
    subprocess.run(cmd, check=True)
    print("encoded", video_dir.name, n, "frames ->", tmp.name)
    return tmp


def concat(parts, out):
    lst = OUT / "_concat.txt"
    lst.write_text("".join(f"file '{p.as_posix()}'\n" for p in parts), encoding="utf-8")
    cmd = [str(FFMPEG), "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", str(lst),
           "-c", "copy", "-movflags", "+faststart", str(out)]
    subprocess.run(cmd, check=True)
    for p in parts:
        p.unlink(missing_ok=True)
    lst.unlink(missing_ok=True)
    print("concat ->", out.name, round(out.stat().st_size / 1048576, 1), "MB")


def main():
    if not OUT.exists():
        print("no record_final")
        return
    pA = enc(OUT / "videoA", 8, OUT / "R60_商铺与集市操作录像.mp4")
    pB = enc(OUT / "videoB", 8, OUT / "R60_商铺与集市操作录像.mp4")
    if pA and pB:
        concat([pA, pB], OUT / "R60_商铺与集市操作录像.mp4")
    p1 = enc(OUT / "videoC1", 6, OUT / "R60_R58兼容与边界录像.mp4")
    p2 = enc(OUT / "videoC2", 8, OUT / "R60_R58兼容与边界录像.mp4")
    if p1 and p2:
        concat([p1, p2], OUT / "R60_R58兼容与边界录像.mp4")


if __name__ == "__main__":
    main()
