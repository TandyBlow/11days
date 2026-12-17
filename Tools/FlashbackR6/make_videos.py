# -*- coding: utf-8 -*-
"""Encode the three FlashbackR6 segment videos (real in-game audio + 30fps frames)."""
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
V = ROOT / "_fbverify"
OUT = V / "videos"
FFMPEG = r"D:/others/2024-2025.3/ffmpeg-7.1.1-essentials_build/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe"
FFPROBE = r"D:/others/2024-2025.3/ffmpeg-7.1.1-essentials_build/ffmpeg-7.1.1-essentials_build/bin/ffprobe.exe"

SPECS = [
    ("video_d4", "01_第四日_童年的约定_15s.mp4", "poster_d4.jpg"),
    ("video_d6", "02_第六日_隐瞒与不安_22s.mp4", "poster_d6.jpg"),
    ("video_d8", "03_第八日_月光下的决定_28s.mp4", "poster_d8.jpg"),
]


def probe_duration(path):
    r = subprocess.run([FFPROBE, "-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1:nk=1", str(path)],
                       stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    try:
        return float(r.stdout.decode().strip().splitlines()[0])
    except Exception:
        return 0.0


TIMELINE_TOTAL = {4: 15.0, 6: 22.0, 8: 28.0}


def encode_one(src_dir, out_mp4, poster_name):
    meta = json.loads((src_dir / "video_meta.json").read_text(encoding="utf-8"))
    frames = meta["frames"]
    if not frames:
        raise SystemExit("no frames in " + str(src_dir))
    show_dur = meta["showEnd"] - meta["showStart"]
    total = TIMELINE_TOTAL.get(meta.get("day"), show_dur)
    dur = min(show_dur, total)
    audio_off = max(0.0, meta["showStart"] - meta["audioStart"])
    fps = 30.0
    n_out = int(round(dur * fps))
    seq = src_dir / "seq"
    if seq.exists():
        shutil.rmtree(seq)
    seq.mkdir(parents=True)
    fi = 0
    for k in range(n_out):
        t = k / fps
        while fi + 1 < len(frames) and frames[fi + 1]["t"] <= t + 0.001:
            fi += 1
        src = src_dir / "frames" / frames[fi]["file"]
        dst = seq / ("s_%05d.jpg" % k)
        if not dst.exists():
            os.link(src, dst) if os.name == "nt" else shutil.copy2(src, dst)
    OUT.mkdir(parents=True, exist_ok=True)
    out_mp4 = OUT / out_mp4
    cmd = [FFMPEG, "-y", "-framerate", "30", "-i", str(seq / "s_%05d.jpg"),
           "-ss", "%.4f" % audio_off, "-t", "%.4f" % dur, "-i", str(src_dir / "audio.wav"),
           "-map", "0:v", "-map", "1:a",
           "-c:v", "libx264", "-crf", "18", "-preset", "medium", "-pix_fmt", "yuv420p",
           "-c:a", "aac", "-b:a", "192k", "-ar", "48000",
           "-movflags", "+faststart", str(out_mp4)]
    r = subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    if r.returncode != 0:
        raise SystemExit(r.stderr.decode("utf-8", "replace")[-2000:])
    # poster from closest frame to 45% of the segment
    mid_t = dur * 0.45
    mf = min(frames, key=lambda f: abs(f["t"] - mid_t))
    im = Image.open(src_dir / "frames" / mf["file"]).convert("RGB")
    im.thumbnail((960, 540))
    im.save(OUT / poster_name, quality=88)
    real_dur = probe_duration(out_mp4)
    shutil.rmtree(seq)
    info = {"src": str(src_dir), "out": str(out_mp4), "day": meta["day"], "frames_captured": len(frames),
            "frames_out": n_out, "timeline_total": total, "show_duration": round(dur, 3), "audio_offset": round(audio_off, 3),
            "mp4_duration": round(real_dur, 3), "mp4_bytes": out_mp4.stat().st_size,
            "reason": meta.get("reason")}
    print(json.dumps(info, ensure_ascii=False))
    return info


def main():
    infos = []
    names = sys.argv[1:]
    for src_name, mp4_name, poster in SPECS:
        if names and src_name not in names and ("d" + src_name[-1]) not in names:
            continue
        src = V / src_name
        if not (src / "video_meta.json").exists():
            print("skip missing", src)
            continue
        infos.append(encode_one(src, mp4_name, poster))
    (OUT / "video_report.json").write_text(json.dumps(infos, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
