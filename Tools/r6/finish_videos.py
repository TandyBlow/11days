# -*- coding: utf-8 -*-
"""Encode captured R6 operation frames, concat representative clips, write thumbnails/notes."""
import os
import subprocess
import sys
from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import encode_video as EV

ROOT = HERE.parents[1]
V = ROOT / "_r6verify"
FR = V / "vid_frames"
OUT = V / "videos_r6"
OUT.mkdir(parents=True, exist_ok=True)
FFMPEG = EV.FFMPEG


def ff(args):
    r = subprocess.run([FFMPEG, "-y"] + args, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    if r.returncode != 0:
        raise SystemExit(r.stderr.decode("utf-8", "replace")[-1600:])


def concat(clips, out_name, fps=8):
    inputs = []
    for c in clips:
        inputs += ["-i", str(c)]
    n = len(clips)
    parts = []
    for i in range(n):
        parts.append(f"[{i}:v]scale=1280:720:force_original_aspect_ratio=decrease,pad=1280:720:(ow-iw)/2:(oh-ih)/2,setsar=1,fps={fps}[v{i}]")
    parts.append("".join(f"[v{i}]" for i in range(n)) + f"concat=n={n}:v=1:a=0[v]")
    ff(inputs + ["-filter_complex", ";".join(parts), "-map", "[v]", "-c:v", "libx264", "-crf", "20",
                 "-preset", "medium", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(OUT / out_name)])


def thumb(clip_name, frame_dir, frac=0.5, fps=8.0):
    files = sorted([p for p in (FR / frame_dir).iterdir() if p.name.startswith("f_") and p.suffix.lower() in (".jpg", ".png")])
    if not files:
        return
    f = files[min(len(files) - 1, max(0, int(len(files) * frac)))]
    im = Image.open(f).convert("RGB")
    im.thumbnail((640, 360))
    im.save(OUT / (clip_name.replace(".mp4", "") + ".jpg"), quality=84)


def main():
    specs = [
        ("01_主菜单_序章_教程.mp4", "entry", 8.0),
        ("02_正式住宅_商铺建造.mp4", "skin_save", 8.0),
        ("03_移动_拆除_连续建造.mp4", "touch", 8.0),
        ("06_结局_好结局.mp4", "end_good", 6.0),
        ("07_结局_坏结局.mp4", "end_bad", 6.0),
        ("08_结局_真结局.mp4", "end_true", 6.0),
    ]
    for name, d, fps in specs:
        EV.encode(FR / d, OUT / name, fps=fps)
    EV.encode(FR / "daycycle", OUT / "_daycycle.mp4", fps=8.0)
    EV.encode(FR / "reload", OUT / "_reload.mp4", fps=8.0)
    EV.encode(FR / "skin_load", OUT / "_skin_load.mp4", fps=8.0)
    concat([OUT / "_daycycle.mp4", OUT / "_reload.mp4"], "04_日期推进_保存_退出重进.mp4")
    concat([OUT / "01_主菜单_序章_教程.mp4", OUT / "02_正式住宅_商铺建造.mp4", OUT / "03_移动_拆除_连续建造.mp4",
            OUT / "_daycycle.mp4", OUT / "_reload.mp4", OUT / "06_结局_好结局.mp4"], "05_代表性完整流程.mp4")
    thumb("01_主菜单_序章_教程.mp4", "entry", 0.45)
    thumb("02_正式住宅_商铺建造.mp4", "skin_save", 0.85)
    thumb("03_移动_拆除_连续建造.mp4", "touch", 0.35)
    thumb("04_日期推进_保存_退出重进.mp4", "daycycle", 0.55)
    thumb("05_代表性完整流程.mp4", "touch", 40 / 253.0)
    src02 = V / "vid_skin" / "skin_place_preview_r60_seafood_restaurant.png"
    if src02.exists():
        im = Image.open(src02).convert("RGB")
        im.thumbnail((640, 360))
        im.save(OUT / "02_正式住宅_商铺建造.jpg", quality=84)
    thumb("06_结局_好结局.mp4", "end_good", 0.95, 6.0)
    thumb("07_结局_坏结局.mp4", "end_bad", 0.95, 6.0)
    thumb("08_结局_真结局.mp4", "end_true", 0.95, 6.0)
    for tmp in ("_daycycle.mp4", "_reload.mp4", "_skin_load.mp4"):
        p = OUT / tmp
        if p.exists():
            p.unlink()
    print("videos done")


if __name__ == "__main__":
    main()
