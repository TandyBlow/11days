# -*- coding: utf-8 -*-
"""Record an unedited R7.3 normal-speed run (Day-9 continue -> opening + battle hold).
Frames: in-game ScreenCapture PNG; audio: game bus WAV; encode keeps real capture timeline and knock-synced audio."""
import argparse, hashlib, json, os, shutil, subprocess, sys, time, wave
import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
REAL_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")


def sha(p):
    if not os.path.exists(p):
        return None
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def real_snapshot():
    return {n: sha(os.path.join(REAL_DIR, n)) for n in ("savegame.json", "freebuild_layout.json")}


def frame_series(frames_dir):
    names = sorted(f for f in os.listdir(frames_dir) if f.endswith(".png"))
    paths = [os.path.join(frames_dir, n) for n in names]
    mt = np.array([os.path.getmtime(p) for p in paths])
    t = mt - mt[0]

    def load(p):
        return np.asarray(Image.open(p).convert("L").resize((160, 90), Image.BILINEAR), dtype=np.int16)

    prev = load(paths[0])
    diffs = [0.0]
    for p in paths[1:]:
        a = load(p)
        diffs.append(float(np.abs(a - prev).mean()))
        prev = a
    return names, paths, t, np.array(diffs)


def find_video_events(t, d):
    """Freeze sequence: warn (red windows) -> knock1 -> knock2 (~1.45s) -> open (~5s) -> cut jump (~1s)."""
    n = len(d)
    spikes = []
    for i in range(1, n):
        if 0.05 <= d[i] <= 3.0:
            if spikes and t[i] - spikes[-1][0] <= 0.25:
                if d[i] > spikes[-1][1]:
                    spikes[-1][1] = float(d[i])
            else:
                spikes.append([float(t[i]), float(d[i]), i])
    bigs = [(float(t[i]), float(d[i]), i) for i in range(1, n) if d[i] > 3.0]
    best = None
    for i in range(len(spikes)):
        if not (0.06 <= spikes[i][1] <= 0.6):
            continue
        t1 = spikes[i][0]
        for j in range(i + 1, len(spikes)):
            if not (0.06 <= spikes[j][1] <= 0.6):
                continue
            t2 = spikes[j][0]
            gap = t2 - t1
            if not (1.35 <= gap <= 1.60):
                continue
            warns = [s for s in spikes if 2.7 <= t1 - s[0] <= 3.4 and s[1] >= 0.3]
            opens = [s for s in spikes if 4.55 <= s[0] - t2 <= 5.45 and 0.06 <= s[1] <= 0.6]
            if not warns or not opens:
                continue
            w = min(warns, key=lambda s: abs((t1 - s[0]) - 3.0))
            o = min(opens, key=lambda s: abs((s[0] - t2) - 5.0))
            qmask = (t > t2 + 0.5) & (t < o[0] - 0.2)
            if qmask.any() and float(d[qmask].mean()) > 0.05:
                continue
            cuts = [b for b in bigs if 0.4 <= b[0] - o[0] <= 1.6]
            if not cuts:
                continue
            c = min(cuts, key=lambda b: abs((b[0] - o[0]) - 1.0))
            score = abs(gap - 1.45) + abs((t1 - w[0]) - 3.0) + abs((o[0] - t2) - 5.0) + abs((c[0] - o[0]) - 1.0)
            if best is None or score < best["score"]:
                best = {"score": round(score, 3), "warn": w, "knock1": spikes[i], "knock2": spikes[j], "open": o, "cut": c}
    return best


def find_audio_knocks(wav_path):
    w = wave.open(wav_path, "rb")
    sr, ch, n = w.getframerate(), w.getnchannels(), w.getnframes()
    a = np.frombuffer(w.readframes(n), dtype=np.int16).astype(np.float32) / 32768.0
    w.close()
    a = a[:len(a) // ch * ch].reshape(-1, ch).mean(axis=1)
    hop = int(sr * 0.02)
    m = len(a) // hop
    env = np.sqrt((a[:m * hop].reshape(m, hop) ** 2).mean(axis=1))
    peaks = []
    i0 = int(0.5 / 0.02)
    i1 = m - int(1.2 / 0.02)
    for i in range(i0, i1):
        if env[i] < 0.03:
            continue
        if env[i] < env[max(0, i - 5):i].max():
            continue
        pre = env[i - 25:i - 12]
        post = env[i + 25:i + 50]
        if pre.mean() > 0.006 or post.mean() > 0.006:
            continue
        k = i
        while k > 0 and env[k - 1] > 0.008 and i - k < 15:
            k -= 1
        peaks.append((round(k * 0.02, 3), float(env[i])))
    ded = []
    for p in peaks:
        if ded and p[0] - ded[-1][0] < 0.35:
            if p[1] > ded[-1][1]:
                ded[-1] = p
            continue
        ded.append(p)
    best = None
    for p1, p2 in zip(ded, ded[1:]):
        gap = p2[0] - p1[0]
        if 1.35 <= gap <= 1.65:
            score = abs(gap - 1.45)
            if best is None or score < best[0]:
                best = {"score": round(score, 3), "knock1_s": p1[0], "knock2_s": p2[0], "e1": round(p1[1], 3), "e2": round(p2[1], 3)}
    return {"sr": sr, "ch": ch, "seconds": round(len(a) / sr, 3), "peaks": ded[:16], "best": best}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=os.path.join(ROOT, "Builds", "Windows_R7", "第十一日.exe"))
    ap.add_argument("--save", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--width", type=int, default=1280)
    ap.add_argument("--height", type=int, default=720)
    ap.add_argument("--fps", type=float, default=30)
    ap.add_argument("--hold", type=float, default=15)
    ap.add_argument("--ffmpeg", default=r"D:\others\2024-2025.3\ffmpeg-7.1.1-essentials_build\ffmpeg-7.1.1-essentials_build\bin\ffmpeg.exe")
    ap.add_argument("--name", default="R73_住宅异变与凝视实录.mp4")
    ap.add_argument("--timeout", type=int, default=420)
    a = ap.parse_args()
    out = os.path.abspath(a.out)
    if os.path.exists(out):
        shutil.rmtree(out)
    os.makedirs(out)
    save = os.path.join(out, "save")
    os.makedirs(save)
    for n in ("savegame.json", "savegame.json.bak"):
        if os.path.exists(os.path.join(a.save, n)):
            shutil.copyfile(os.path.join(a.save, n), os.path.join(save, n))
    frames_dir = os.path.join(out, "frames")
    os.makedirs(frames_dir)
    wav = os.path.join(out, "player_audio.wav")
    real_before = real_snapshot()
    cmd = [a.exe, "-screen-fullscreen", "0", "-screen-width", str(a.width), "-screen-height", str(a.height),
           "-r5scenario", "r7_r73", "-r5out", out, "-savedir", save, "-logFile", os.path.join(out, "player.log"),
           "-r71wav", wav, "-r72ignorefocus", "-r72hold", str(a.hold),
           "-r5frames", frames_dir, "-r5fps", str(a.fps), "-r5framelog", os.path.join(out, "framelog.csv")]
    t0 = time.time()
    proc = subprocess.Popen(cmd, cwd=os.path.dirname(os.path.abspath(a.exe)), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    rc = None
    while time.time() - t0 < a.timeout:
        rc = proc.poll()
        if rc is not None:
            break
        time.sleep(0.5)
    if rc is None:
        proc.kill()
        rc = -1
    seconds = time.time() - t0
    real_after = real_snapshot()
    names, paths, t, d = frame_series(frames_dir)
    n = len(names)
    span = float(t[-1]) if n > 1 else 0.0
    avg_fps = (n - 1) / span if span > 0 else 0.0
    vev = find_video_events(t, d)
    ainfo = find_audio_knocks(wav)
    meta = {"cmd": cmd, "rc": rc, "seconds": round(seconds, 2), "width": a.width, "height": a.height,
            "hold": a.hold, "frames": n, "span_s": round(span, 3), "capture_fps": round(avg_fps, 2),
            "video_fps": a.fps, "video_seconds": round(span + 1.0 / a.fps, 3),
            "real_before": real_before, "real_after": real_after, "real_unchanged": real_before == real_after,
            "audio_bytes": os.path.getsize(wav) if os.path.exists(wav) else 0,
            "audio_seconds": ainfo["seconds"], "audio_rate": ainfo["sr"], "audio_channels": ainfo["ch"],
            "video_events": vev, "audio_peaks": ainfo["peaks"]}
    if vev is None or ainfo["best"] is None:
        json.dump(meta, open(os.path.join(out, "record_meta.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print(json.dumps({"rc": rc, "frames": n, "span_s": round(span, 2), "capture_fps": round(avg_fps, 2), "video_events": vev, "audio_best": ainfo["best"], "audio_peaks": ainfo["peaks"][:8]}, ensure_ascii=False))
        print("ERROR: event/audio alignment not found")
        sys.exit(2)
    vk1 = vev["knock1"][0]
    ak1 = ainfo["best"]["knock1_s"]
    offset = vk1 - ak1
    list_path = os.path.join(out, "frames_list.txt")
    with open(list_path, "w", encoding="utf-8", newline="\n") as f:
        for i, p in enumerate(paths):
            dur = float(t[i + 1] - t[i]) if i + 1 < n else 1.0 / avg_fps
            f.write("file '%s'\nduration %.5f\n" % (p.replace("\\", "/").replace("'", "'\\''"), max(0.001, dur)))
    mp4 = os.path.join(out, a.name)
    ff = [a.ffmpeg, "-hide_banner", "-loglevel", "error", "-y",
          "-f", "concat", "-safe", "0", "-i", list_path,
          "-itsoffset", "%.3f" % offset, "-i", wav,
          "-vf", "fps=%d,format=yuv420p" % int(a.fps),
          "-c:v", "libx264", "-preset", "medium", "-crf", "24", "-pix_fmt", "yuv420p",
          "-c:a", "aac", "-b:a", "160k", "-ar", "48000", "-movflags", "+faststart", "-shortest", mp4]
    enc = subprocess.run(ff, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    meta.update({"knock1_video_s": round(vk1, 3), "knock2_video_s": round(vev["knock2"][0], 3),
                 "open_video_s": round(vev["open"][0], 3), "cut_video_s": round(vev["cut"][0], 3),
                 "warn_video_s": round(vev["warn"][0], 3),
                 "knock1_audio_s": ak1, "knock2_audio_s": ainfo["best"]["knock2_s"],
                 "audio_offset": round(offset, 3),
                 "video_knock_gap": round(vev["knock2"][0] - vev["knock1"][0], 3),
                 "audio_knock_gap": round(ainfo["best"]["knock2_s"] - ak1, 3),
                 "mp4": mp4, "mp4_bytes": os.path.getsize(mp4) if os.path.exists(mp4) else 0,
                 "encode_rc": enc.returncode, "encode_err": enc.stderr.decode("utf-8", "ignore")[:400]})
    json.dump(meta, open(os.path.join(out, "record_meta.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps({k: meta[k] for k in ("rc", "frames", "span_s", "capture_fps", "video_seconds", "audio_seconds", "real_unchanged", "warn_video_s", "knock1_video_s", "knock2_video_s", "open_video_s", "cut_video_s", "knock1_audio_s", "knock2_audio_s", "audio_offset", "video_knock_gap", "audio_knock_gap", "mp4_bytes", "encode_rc")}, ensure_ascii=False))
    sys.exit(0 if enc.returncode == 0 else 3)


if __name__ == "__main__":
    main()
