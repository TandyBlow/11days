# -*- coding: utf-8 -*-
"""Generate FlashbackR6 foley and ambience from scratch (numpy/scipy).

Run: python Tools/FlashbackR6/gen_audio.py
Output: Assets/Resources/FlashbackR6/Audio/*.wav + manifest.json
"""
import json
import os
import wave

import numpy as np
from scipy import signal

SR = 48000
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Resources", "FlashbackR6", "Audio")
os.makedirs(OUT, exist_ok=True)


def rng(seed):
    return np.random.default_rng(seed)


def t_axis(dur):
    return np.arange(int(SR * dur), dtype=np.float64) / SR


def noise(n, seed):
    return rng(seed).standard_normal(n)


def lp(x, cutoff, order=2):
    return signal.sosfilt(signal.butter(order, min(cutoff, SR * 0.45) / (SR * 0.5), "low", output="sos"), x)


def hp(x, cutoff, order=2):
    return signal.sosfilt(signal.butter(order, max(20.0, cutoff) / (SR * 0.5), "high", output="sos"), x)


def bp(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [max(20.0, lo) / (SR * 0.5), min(hi, SR * 0.45) / (SR * 0.5)], "band", output="sos"), x)


def env_ar(n, attack, release, hold=1.0):
    a = max(1, int(attack * SR))
    r = max(1, int(release * SR))
    e = np.full(n, hold, dtype=np.float64)
    a = min(a, n)
    e[:a] = np.linspace(0.0, hold, a)
    r = min(r, n)
    e[n - r:] *= np.linspace(1.0, 0.0, r)
    return e


def smoothstep(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3.0 - 2.0 * x)


def edge_fade(x, ms=4.0):
    k = max(1, int(SR * ms / 1000.0))
    k = min(k, len(x) // 2)
    x[:k] *= np.linspace(0.0, 1.0, k)
    x[-k:] *= np.linspace(1.0, 0.0, k)
    return x


def norm(x, peak):
    m = float(np.max(np.abs(x))) if len(x) else 0.0
    return x * (peak / m) if m > 1e-9 else x


def add_at(buf, clip, at):
    i = int(at * SR)
    if i >= len(buf):
        return
    end = min(len(buf), i + len(clip))
    buf[i:end] += clip[:end - i]


def save(name, data, stereo=False, loop=False):
    data = np.asarray(data, dtype=np.float64)
    if stereo and data.ndim == 1:
        data = np.stack([data, data], axis=1)
    if not stereo and data.ndim == 2:
        data = data.mean(axis=1)
    if loop:
        # equal-power crossfade tail into head to hide the seam
        n = data.shape[0]
        k = min(int(SR * 0.5), n // 6)
        head = data[:k].copy()
        tail = data[-k:].copy()
        w = np.linspace(0.0, 1.0, k)
        if data.ndim == 1:
            data = data.copy()
            data[:k] = tail * np.sqrt(1.0 - w) + head * np.sqrt(w)
            data = data[:-k]
        else:
            data = data.copy()
            data[:k] = tail * np.sqrt(1.0 - w)[:, None] + head * np.sqrt(w)[:, None]
            data = data[:-k]
    pcm = np.clip(data, -1.0, 1.0)
    pcm = (pcm * 32767.0).astype("<i2")
    path = os.path.join(OUT, name)
    ch = 2 if stereo else 1
    with wave.open(path, "wb") as w:
        w.setnchannels(ch)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    dur = len(data) / SR
    rms = float(np.sqrt(np.mean(np.square(data)))) if len(data) else 0.0
    print(f"{name:26s} {dur:5.2f}s rms={rms:.3f} peak={float(np.max(np.abs(data))):.3f}")
    return {"file": name, "seconds": round(dur, 3), "rms": round(rms, 4), "loop": loop}


def make_cicada():
    dur = 8.0
    t = t_axis(dur)
    out = np.zeros((len(t), 2), dtype=np.float64)
    for ch, seed in ((0, 11), (1, 12)):
        r = rng(seed)
        x = np.zeros_like(t)
        # three buzzing voices; AM rates land on 0.125 Hz grid
        for lo, hi, am_hz, gain, phase in ((3600, 5200, 84.0, 0.55, 0.2),
                                           (5000, 6600, 96.0, 0.45, 1.4),
                                           (6500, 8200, 108.0, 0.28, 2.7)):
            src = bp(r.standard_normal(len(t)), lo, hi, 2)
            am = 0.5 + 0.5 * np.sin(2 * np.pi * am_hz * t + phase)
            am = 0.25 + 0.75 * am ** 2
            swell = 0.62 + 0.30 * np.sin(2 * np.pi * 0.25 * t + phase * 0.7) + 0.08 * np.sin(2 * np.pi * 0.5 * t + 1.0)
            x += src * am * swell * gain
        out[:, ch] = x
    out -= out.mean(axis=0, keepdims=True)
    out = norm(out, 0.24)
    meta = save("amb_cicada.wav", out, stereo=True, loop=True)
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_grass_wind():
    n = int(SR * 3.0)
    t = t_axis(3.0)
    r = rng(21)
    wind = bp(r.standard_normal(n), 240, 1700, 2)
    sw = smoothstep(t / 0.9) * (1.0 - smoothstep((t - 1.5) / 1.3))
    grass = bp(r.standard_normal(n), 3200, 8200, 2)
    flutter = 0.45 + 0.55 * np.clip(lp(r.standard_normal(n), 9.0, 2) * 6.0 + 0.5, 0.0, 1.0)
    x = wind * 0.9 * sw + grass * 0.55 * sw * flutter
    x = edge_fade(norm(x, 0.34), 30.0)
    meta = save("amb_grass_wind.wav", x)
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def pen_stroke(dur, seed, bright=1.0, amp=1.0):
    n = int(SR * dur)
    t = t_axis(dur)
    r = rng(seed)
    nz = bp(r.standard_normal(n), 1400 * bright, 5600 * bright, 2)
    res = 0.35 * np.sin(2 * np.pi * (1050.0 * bright) * t + 0.8 * np.sin(2 * np.pi * 37.0 * t))
    grain = 0.55 + 0.45 * np.clip(lp(r.standard_normal(n), 28.0, 2) * 5.0, 0.0, 1.0)
    e = np.sin(np.pi * np.clip(t / dur, 0.0, 1.0)) ** 0.7
    x = (nz * 0.85 + res * 0.4) * grain * e * amp
    return edge_fade(x, 6.0)


def make_pen_wood():
    buf = np.zeros(int(SR * 2.4))
    knock = np.sin(2 * np.pi * 210.0 * t_axis(0.12)) * np.exp(-t_axis(0.12) / 0.03)
    add_at(buf, edge_fade(knock * 0.45, 4.0), 0.01)
    for i, (at, dur, seed, amp) in enumerate(((0.06, 0.30, 31, 0.9), (0.46, 0.22, 32, 0.7),
                                               (0.86, 0.34, 33, 1.0), (1.32, 0.26, 34, 0.8),
                                               (1.72, 0.32, 35, 0.95), (2.14, 0.14, 36, 0.5))):
        add_at(buf, pen_stroke(dur, seed, 1.0, amp), at)
    meta = save("foley_pen_wood.wav", norm(buf, 0.30))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_cloth():
    n = int(SR * 1.4)
    t = t_axis(1.4)
    r = rng(41)
    nz = bp(r.standard_normal(n), 480, 3600, 2)
    sw = np.exp(-((t - 0.35) / 0.22) ** 2) + 0.65 * np.exp(-((t - 0.95) / 0.26) ** 2)
    flut = 0.5 + 0.5 * np.clip(lp(r.standard_normal(n), 14.0, 2) * 6.0 + 0.5, 0.0, 1.0)
    x = nz * sw * flut
    meta = save("foley_cloth.wav", edge_fade(norm(x, 0.22), 40.0))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_window_knock():
    buf = np.zeros(int(SR * 1.2))
    for at, amp, f in ((0.02, 1.0, 150.0), (0.21, 0.8, 145.0)):
        t = t_axis(0.35)
        body = (np.sin(2 * np.pi * f * t) + 0.45 * np.sin(2 * np.pi * f * 2.05 * t)) * np.exp(-t / 0.055)
        click = lp(noise(len(t), 51 + int(at * 100)), 1400) * np.exp(-t / 0.008) * 0.5
        add_at(buf, edge_fade((body + click) * amp, 3.0), at)
    # distant tail
    tail = np.zeros_like(buf)
    ir_n = int(SR * 0.5)
    ir = bp(noise(ir_n, 55), 160, 900, 2) * np.exp(-np.arange(ir_n) / (SR * 0.11))
    tail = signal.fftconvolve(buf, ir, mode="full")[:len(buf)] * 0.16
    x = buf * 0.85 + tail
    meta = save("foley_window_knock.wav", norm(x, 0.30))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_pen_scratch():
    buf = np.zeros(int(SR * 6.0))
    phrases = ((0.02, (0.00, 0.20, 0.42, 0.70, 0.95)), (1.95, (0.00, 0.26, 0.52, 0.80)),
               (3.72, (0.00, 0.18, 0.38, 0.66, 0.92, 1.12)))
    seed = 100
    for start, offs in phrases:
        for j, off in enumerate(offs):
            seed += 1
            add_at(buf, pen_stroke(0.20 + 0.06 * (j % 3), seed, 1.08, 0.95 - 0.08 * (j % 2)), start + off)
    meta = save("foley_pen_scratch.wav", norm(buf, 0.26))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_pen_stop():
    t = t_axis(0.6)
    body = np.sin(2 * np.pi * 140.0 * t) * np.exp(-t / 0.045) + 0.3 * np.sin(2 * np.pi * 290.0 * t) * np.exp(-t / 0.025)
    click = hp(noise(len(t), 61), 1800) * np.exp(-t / 0.004) * 0.25
    x = body + click
    meta = save("foley_pen_stop.wav", edge_fade(norm(x, 0.22), 5.0))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_door_hinge():
    n = int(SR * 1.5)
    t = t_axis(1.5)
    r = rng(71)
    f0 = 380.0 + 180.0 * smoothstep(t / 1.1) + 25.0 * np.sin(2 * np.pi * 4.2 * t)
    ph = 2 * np.pi * np.cumsum(f0) / SR
    saw = np.zeros(n)
    for k in range(1, 7):
        saw += np.sin(k * ph) / k
    stick = np.clip(np.sin(2 * np.pi * 26.0 * t + 0.3) * 1.4 + 0.4, 0.0, 1.0) ** 2
    e = smoothstep(t / 0.10) * (1.0 - smoothstep((t - 0.72) / 0.5))
    air = bp(r.standard_normal(n), 300, 2400, 2) * 0.35
    x = bp(saw * stick * e * 0.5 + air * e, 260, 2800, 2)
    # short room tail
    ir_n = int(SR * 0.4)
    ir = bp(noise(ir_n, 73), 250, 1800, 2) * np.exp(-np.arange(ir_n) / (SR * 0.09))
    x = x + signal.fftconvolve(x, ir, mode="full")[:n] * 0.12
    meta = save("foley_door_hinge.wav", norm(x, 0.26))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_curtain():
    n = int(SR * 2.0)
    t = t_axis(2.0)
    r = rng(81)
    nz = bp(r.standard_normal(n), 380, 3800, 2)
    sw = np.exp(-((t - 0.35) / 0.32) ** 2) + 0.7 * np.exp(-((t - 1.05) / 0.40) ** 2) + 0.25 * np.exp(-((t - 1.6) / 0.22) ** 2)
    flut = 0.55 + 0.45 * np.clip(lp(r.standard_normal(n), 7.0, 2) * 7.0 + 0.5, 0.0, 1.0)
    x = nz * sw * flut
    meta = save("foley_curtain.wav", edge_fade(norm(x, 0.20), 60.0))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_dry_leaves():
    n = int(SR * 2.2)
    t = t_axis(2.2)
    r = rng(91)
    bed = bp(r.standard_normal(n), 2200, 7500, 2) * 0.10
    bed *= np.exp(-((t - 0.55) / 0.35) ** 2) + 0.8 * np.exp(-((t - 1.25) / 0.45) ** 2)
    buf = bed.copy()
    for _ in range(150):
        at = float(np.clip(r.normal(0.9, 0.45), 0.02, 2.05))
        w = float(np.exp(-((at - 0.55) / 0.35) ** 2) + 0.8 * np.exp(-((at - 1.25) / 0.45) ** 2))
        if r.random() > min(1.0, 0.35 + w):
            continue
        d = r.uniform(0.002, 0.014)
        m = max(8, int(SR * d))
        tt = np.arange(m) / SR
        click = hp(r.standard_normal(m), r.uniform(1800, 4200)) * np.exp(-tt / (d * 0.35))
        click *= r.uniform(0.15, 0.6) * r.choice([-1.0, 1.0])
        add_at(buf, click, at)
    meta = save("foley_dry_leaves.wav", edge_fade(norm(buf, 0.28), 25.0))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def make_fire_soft():
    n = int(SR * 2.8)
    t = t_axis(2.8)
    r = rng(101)
    # soft ignition whoosh
    whoosh = bp(r.standard_normal(n), 180, 1300, 2)
    whoosh *= (1.0 - np.exp(-t / 0.12)) * np.exp(-t / 0.85)
    hum = np.sin(2 * np.pi * 92.0 * t) * 0.10 * (1.0 - np.exp(-t / 0.3)) * np.exp(-t / 1.6)
    buf = whoosh * 0.8 + hum
    for _ in range(46):
        at = float(r.uniform(0.10, 2.45))
        env = float(np.exp(-at / 1.4) * 0.7 + 0.3)
        d = r.uniform(0.002, 0.009)
        m = max(8, int(SR * d))
        tt = np.arange(m) / SR
        pop = bp(r.standard_normal(m), r.uniform(1200, 2600), r.uniform(4200, 6800), 1) * np.exp(-tt / (d * 0.4))
        add_at(buf, pop * r.uniform(0.25, 0.9) * env, at)
    meta = save("foley_fire_soft.wav", edge_fade(norm(buf, 0.30), 25.0))
    meta["source"] = "procedural (Tools/FlashbackR6/gen_audio.py)"
    return meta


def main():
    items = [make_cicada(), make_grass_wind(), make_pen_wood(), make_cloth(), make_window_knock(),
             make_pen_scratch(), make_pen_stop(), make_door_hinge(), make_curtain(), make_dry_leaves(),
             make_fire_soft()]
    manifest = {
        "schema": "flashback-r6-audio-1",
        "sampleRate": SR,
        "generatedBy": "Tools/FlashbackR6/gen_audio.py",
        "license": "project-owned procedural synthesis (no third-party samples)",
        "clips": items,
    }
    with open(os.path.join(OUT, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
    print("done", len(items), "clips")


if __name__ == "__main__":
    main()
