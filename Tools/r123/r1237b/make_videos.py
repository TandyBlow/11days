# -*- coding: utf-8 -*-
"""R12.3.7-B: encode R123FrameRecorder frames into trimmed H.264 MP4 review videos."""
import os, subprocess, sys

ROOT = r"D:\others\TapTapGameJam\11days_r123"
V = os.path.join(ROOT, "_r1237bverify")
FR = os.path.join(V, "frames")
OUT = os.path.join(V, "videos")
FFMPEG = r"D:\others\2024-2025.3\ffmpeg-7.1.1-essentials_build\ffmpeg-7.1.1-essentials_build\bin\ffmpeg.exe"
FPS = 30


def encode_contiguous(frames_dir, start, end, out, crf=27):
    os.makedirs(os.path.dirname(out), exist_ok=True)
    cmd = [FFMPEG, "-y", "-hide_banner", "-loglevel", "error", "-framerate", str(FPS),
           "-start_number", str(start), "-i", os.path.join(frames_dir, "f_%05d.jpg"),
           "-frames:v", str(end - start + 1), "-r", str(FPS), "-c:v", "libx264", "-preset", "medium", "-crf", str(crf),
           "-pix_fmt", "yuv420p", "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True)


def encode_segments(frames_dir, segs, out, crf=27):
    os.makedirs(os.path.dirname(out), exist_ok=True)
    parts = []
    labels = []
    for i, (a, b) in enumerate(segs):
        parts.append("[0:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS[v%d]" % (a - 1, b, i))
        labels.append("[v%d]" % i)
    fc = ";".join(parts) + ";" + "".join(labels) + "concat=n=%d:v=1:a=0[out]" % len(segs)
    cmd = [FFMPEG, "-y", "-hide_banner", "-loglevel", "error", "-framerate", str(FPS),
           "-start_number", "1", "-i", os.path.join(frames_dir, "f_%05d.jpg"),
           "-filter_complex", fc, "-map", "[out]", "-r", str(FPS),
           "-c:v", "libx264", "-preset", "medium", "-crf", str(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True)


def main():
    crf = int(sys.argv[1]) if len(sys.argv) > 1 else 27
    jobs = [
        ("01_暂停隐藏与恢复教程.mp4", "tutorial", "seg", [(650, 790), (890, 1070), (1180, 1370), (1780, 1850), (2120, 2200), (2880, 3000)]),
        ("02_新游戏入水转场.mp4", "water_new", "cont", (61, 582)),
        ("03_继续游戏转场.mp4", "water_continue", "cont", (130, 415)),
        ("04_播种与收获图标.mp4", "icons", "cont", (150, 300)),
        ("05_Day9进入Day10.mp4", "day9", "seg", [(120, 210), (285, 360), (1430, 2100)]),
        ("06_Day10读档进入战斗.mp4", "day10reload", "cont", (61, 900)),
        ("07_动态海岸与海水.mp4", "sea", "seg", [(60, 450)]),
    ]
    total = 0
    for name, fd, kind, arg in jobs:
        out = os.path.join(OUT, name)
        d = os.path.join(FR, fd)
        if kind == "seg":
            encode_segments(d, arg, out, crf)
            frames = sum(b - a + 1 for a, b in arg)
        else:
            encode_contiguous(d, arg[0], arg[1], out, crf)
            frames = arg[1] - arg[0] + 1
        sz = os.path.getsize(out)
        total += sz
        print("%-28s frames=%4d dur=%5.1fs size=%.2fMB" % (name, frames, frames / float(FPS), sz / 1048576.0))
    print("TOTAL %.2f MB crf=%d" % (total / 1048576.0, crf))


if __name__ == "__main__":
    main()
