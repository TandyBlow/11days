# -*- coding: utf-8 -*-
"""Procedural soundtrack + SFX generator for 第十一日.

All output is synthesized from scratch (numpy/scipy), so the project owns the
rights to every sample. Run:  python -I Tools/audio_gen.py
Writes: Assets/Resources/Audio/{Music,Sfx}/*.wav
"""
import math
import os
import wave

import numpy as np
from scipy import signal

SR_MUSIC = 32000
SR_SFX = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_MUSIC = os.path.join(ROOT, "Assets", "Resources", "Audio", "Music")
OUT_SFX = os.path.join(ROOT, "Assets", "Resources", "Audio", "Sfx")
os.makedirs(OUT_MUSIC, exist_ok=True)
os.makedirs(OUT_SFX, exist_ok=True)

rng = np.random.default_rng(20251201)


# ---------------------------------------------------------------- helpers
def t_axis(sr, dur):
    return np.arange(int(sr * dur)) / sr


def env_adsr(n, sr, attack, decay, sustain, release):
    a = max(1, int(attack * sr))
    d = max(1, int(decay * sr))
    r = max(1, int(release * sr))
    s = max(1, n - a - d - r)
    env = np.concatenate([
        np.linspace(0, 1, a, endpoint=False),
        np.linspace(1, sustain, d, endpoint=False),
        np.full(s, sustain),
        np.linspace(sustain, 0, r),
    ])
    if len(env) < n:
        env = np.pad(env, (0, n - len(env)))
    return env[:n]


def exp_env(n, sr, tau, attack=0.004):
    t = np.arange(n) / sr
    e = np.exp(-t / max(1e-4, tau))
    a = max(1, int(attack * sr))
    e[:a] *= np.linspace(0, 1, a)
    return e


def lowpass(x, sr, cutoff, order=2):
    sos = signal.butter(order, min(cutoff, sr * 0.45) / (sr / 2), 'low', output='sos')
    return signal.sosfilt(sos, x)


def highpass(x, sr, cutoff, order=2):
    sos = signal.butter(order, max(20, cutoff) / (sr / 2), 'high', output='sos')
    return signal.sosfilt(sos, x)


def bandpass(x, sr, low, high, order=2):
    lo = max(20, low) / (sr / 2)
    hi = min(high, sr * 0.45) / (sr / 2)
    sos = signal.butter(order, [lo, hi], 'band', output='sos')
    return signal.sosfilt(sos, x)


def noise(n):
    return rng.standard_normal(n)


def music_box(freq, dur, sr, amp=0.2, brightness=1.0):
    """Soft bell / music-box voice."""
    n = int(sr * dur)
    t = np.arange(n) / sr
    parts = [(1.0, 1.0), (2.001, 0.42), (3.0, 0.18 * brightness), (4.2, 0.10 * brightness), (5.4, 0.05 * brightness)]
    x = np.zeros(n)
    for mult, pamp in parts:
        detune = 1.0 + rng.uniform(-0.0008, 0.0008)
        decay = 0.65 / (0.7 + 0.3 * mult)
        x += pamp * np.sin(2 * np.pi * freq * mult * detune * t + rng.uniform(0, 6.28)) * np.exp(-t / decay)
    x *= exp_env(n, sr, 0.9, attack=0.003)
    # tiny hammer transient
    tick = noise(n) * np.exp(-t / 0.012) * 0.05
    x += lowpass(tick, sr, 6000)
    return x * amp


def pad(freq, dur, sr, amp=0.08, detune=0.004, bright=2000):
    n = int(sr * dur)
    t = np.arange(n) / sr
    x = np.zeros(n)
    for d in (-detune, 0.0, detune):
        f = freq * (1 + d)
        x += np.sin(2 * np.pi * f * t) + 0.35 * np.sin(2 * np.pi * f * 2 * t + 0.4) + 0.12 * np.sin(2 * np.pi * f * 3 * t + 1.1)
    x = lowpass(x, sr, bright, order=2)
    x *= env_adsr(n, sr, min(1.5, dur * 0.3), 0.5, 0.75, min(2.5, dur * 0.4))
    return x * (amp / 3)


def sub_bass(freq, dur, sr, amp=0.16):
    n = int(sr * dur)
    t = np.arange(n) / sr
    x = np.sin(2 * np.pi * freq * t) + 0.18 * np.sin(2 * np.pi * freq * 2 * t)
    x *= env_adsr(n, sr, 0.02, 0.2, 0.8, min(1.2, dur * 0.4))
    return x * amp


def add(buf, sample, at, sr):
    i = int(at * sr)
    end = min(len(buf), i + len(sample))
    if end > i:
        buf[i:end] += sample[:end - i]


def reverb_stereo(stereo, sr, decay=1.6, wet=0.32, predelay=0.02):
    """Convolve with a synthetic stereo impulse response."""
    n_ir = int(sr * decay)
    t = np.arange(n_ir) / sr
    out = np.empty_like(stereo)
    pan = np.linspace(-1, 1, 7)
    for ch in range(2):
        ir = np.zeros(n_ir)
        for p in pan:
            shift = int(sr * (predelay + 0.011 * (p + 1)))
            gain = 0.25 * (1 - abs(p) * 0.5)
            src = noise(n_ir) * np.exp(-t / (decay * 0.35))
            src = lowpass(src, sr, 5000 - 900 * abs(p))
            if shift < n_ir:
                ir[shift:] += src[:n_ir - shift] * gain
        ir[:int(sr * predelay)] = 0
        ir /= max(1e-6, np.max(np.abs(ir)))
        wet_sig = signal.fftconvolve(stereo[:, ch], ir)[:len(stereo)]
        dry = (1 - wet)
        out[:, ch] = dry * stereo[:, ch] + wet * wet_sig
    return out


def master_stereo(x, peak_db=-1.5, fade_loop_samples=0):
    x = x.copy()
    if fade_loop_samples:
        f = fade_loop_samples
        if f * 2 < len(x):
            fade = np.linspace(0, 1, f)[:, None]
            x[:f] *= fade
            x[-f:] *= fade[::-1]
    peak = np.max(np.abs(x)) or 1.0
    target = 10 ** (peak_db / 20)
    x *= target / peak
    return x


def write_wav(path, stereo, sr):
    pcm = np.clip(stereo, -1, 1)
    pcm = (pcm * 32767).astype('<i2')
    with wave.open(path, 'wb') as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(pcm.tobytes())
    print("wrote", path, "%.1fs" % (len(stereo) / sr))


def loop_wrap(stereo, loop_s, sr):
    """Fold audio rendered past the loop point back onto the loop start."""
    n = int(loop_s * sr)
    if len(stereo) <= n:
        return stereo
    head = stereo[:n]
    tail = stereo[n:]
    m = min(len(tail), n)
    head[:m] += tail[:m]
    return head


def panned(sample, pan):
    pan = max(-1.0, min(1.0, pan))
    l = math.cos((pan + 1) * math.pi / 4)
    r = math.sin((pan + 1) * math.pi / 4)
    return np.stack([sample * l, sample * r], axis=1)


def note_freq(midi):
    return 440.0 * (2 ** ((midi - 69) / 12.0))


# ---------------------------------------------------------------- music
NOTE = {'C': 0, 'C#': 1, 'Db': 1, 'D': 2, 'D#': 3, 'Eb': 3, 'E': 4, 'F': 5,
        'F#': 6, 'Gb': 6, 'G': 7, 'G#': 8, 'Ab': 8, 'A': 9, 'A#': 10, 'Bb': 10, 'B': 11}


def m(name):
    """'C4' / 'Bb3' -> midi."""
    pitch, octave = name[:-1], int(name[-1])
    return 12 * (octave + 1) + NOTE[pitch]


def render_music_day():
    sr = SR_MUSIC
    bpm = 72.0
    beat = 60.0 / bpm
    bar = beat * 4
    bars = 16
    loop_s = bars * bar
    total_s = loop_s + 4.0
    n = int(sr * total_s)
    buf = np.zeros((n, 2))

    # C(add9) G/B Am7 Fmaj7 — warm and open.
    chords = [
        (['C3', 'E3', 'G3', 'D4'], ['C4', 'E4', 'G4', 'D5']),
        (['B2', 'D3', 'G3', 'B3'], ['B3', 'D4', 'G4', 'D5']),
        (['A2', 'C3', 'E3', 'G3'], ['A3', 'C4', 'E4', 'G4']),
        (['F2', 'A2', 'C3', 'E3'], ['F3', 'A3', 'C4', 'E4']),
    ]
    melody = [
        # (midi, beat offset within 2-bar phrase, length in beats)
        [('E5', 0.0, 1.5), ('G5', 1.5, 1.0), ('A5', 3.0, 2.0), ('G5', 5.5, 1.0), ('E5', 7.0, 2.5)],
        [('D5', 0.0, 1.0), ('E5', 1.0, 1.5), ('C5', 3.0, 2.5), ('A4', 6.0, 2.0)],
        [('E5', 0.0, 1.5), ('A5', 2.0, 1.5), ('C6', 4.0, 2.0), ('A5', 6.5, 2.0)],
        [('G5', 0.0, 2.0), ('E5', 2.5, 1.0), ('D5', 4.0, 1.5), ('C5', 6.0, 2.5)],
        [('A5', 0.0, 1.0), ('G5', 1.0, 1.0), ('E5', 2.0, 2.0), ('D5', 4.5, 1.0), ('C5', 6.0, 2.0)],
        [('E5', 0.0, 1.5), ('G5', 2.0, 1.0), ('A5', 3.5, 2.5), ('C6', 6.5, 1.5)],
        [('D6', 0.0, 2.0), ('C6', 2.5, 1.0), ('A5', 4.0, 2.0), ('G5', 6.5, 2.0)],
        [('E5', 0.0, 3.0), ('D5', 3.5, 2.0), ('C5', 6.0, 2.0)],
    ]

    for b in range(bars):
        chord_idx = (b // 2) % 4
        low, high = chords[chord_idx]
        t0 = b * bar
        # pad, two bars long
        if b % 2 == 0:
            for j, nm in enumerate(low):
                s = pad(note_freq(m(nm)), bar * 2.1, sr, amp=0.055, detune=0.0035, bright=1400)
                add(buf, panned(s, -0.55 + j * 0.3), t0, sr)
            for j, nm in enumerate(high):
                s = pad(note_freq(m(nm)), bar * 2.0, sr, amp=0.028, detune=0.005, bright=2400)
                add(buf, panned(s, -0.3 + j * 0.22), t0 + 0.03, sr)
        # bass root
        root = low[0]
        s = sub_bass(note_freq(m(root)) / 2, bar * 1.2, sr, amp=0.11)
        add(buf, panned(s, 0), t0, sr)
        # music-box arpeggio
        pattern = [0, 1, 2, 3, 2, 1, 3, 2]
        for k, idx in enumerate(pattern):
            if (b + k) % 5 == 3:
                continue
            nm = high[idx]
            vel = 0.055 if k % 4 else 0.075
            s = music_box(note_freq(m(nm)), 1.6, sr, amp=vel, brightness=0.9)
            pan = -0.35 + 0.7 * (idx / 3.0)
            add(buf, panned(s, pan), t0 + k * beat * 0.5 + rng.uniform(-0.012, 0.012), sr)
        # lead melody over two bars
        if b % 2 == 0:
            phrase = melody[(b // 2) % len(melody)]
            for nm, off, ln in phrase:
                s = music_box(note_freq(m(nm)), max(1.0, ln * beat * 1.2), sr, amp=0.095, brightness=1.0)
                add(buf, panned(s, 0.18), t0 + off * beat + rng.uniform(-0.01, 0.01), sr)

    # soft delayed bell echo
    echo = np.zeros_like(buf)
    d = int(beat * sr * 1.5)
    echo[d:] += buf[:-d] * 0.16
    echo[2 * d:] += buf[:-2 * d] * 0.07
    buf += lowpass(echo[:, 0], sr, 3200)[:, None] * [1, 1]

    buf = reverb_stereo(buf, sr, decay=2.2, wet=0.30)
    buf = loop_wrap(buf, loop_s, sr)
    return master_stereo(buf, -2.0, fade_loop_samples=int(0.03 * sr))


def render_music_menu():
    sr = SR_MUSIC
    bpm = 54.0
    beat = 60.0 / bpm
    bar = beat * 4
    bars = 8
    loop_s = bars * bar
    n = int(sr * (loop_s + 5))
    buf = np.zeros((n, 2))
    chords = [
        (['C3', 'E3', 'G3'], ['E4', 'G4', 'B4', 'D5']),
        (['A2', 'C3', 'E3'], ['C4', 'E4', 'G4', 'B4']),
        (['F2', 'A2', 'C3'], ['A3', 'C4', 'E4', 'G4']),
        (['G2', 'B2', 'D3'], ['B3', 'D4', 'G4', 'A4']),
    ]
    for b in range(bars):
        low, high = chords[(b // 2) % 4]
        t0 = b * bar
        if b % 2 == 0:
            for j, nm in enumerate(low):
                s = pad(note_freq(m(nm)), bar * 2.2, sr, amp=0.07, detune=0.006, bright=1100)
                add(buf, panned(s, -0.5 + j * 0.35), t0, sr)
        s = sub_bass(note_freq(m(low[0])) / 2, bar * 1.4, sr, amp=0.09)
        add(buf, panned(s, 0), t0, sr)
        for k, idx in enumerate([0, 2, 1, 3, 2]):
            if (b + k) % 4 == 1:
                continue
            s = music_box(note_freq(m(high[idx])) * 2, 2.2, sr, amp=0.05, brightness=0.8)
            add(buf, panned(s, -0.4 + 0.5 * idx), t0 + k * beat, sr)
        if b % 2 == 0:
            for nm, off in [('B5', 0.5), ('E5', 2.0), ('D5', 3.5), ('G5', 5.5), ('E5', 7.0)]:
                s = music_box(note_freq(m(nm)), 2.4, sr, amp=0.075)
                add(buf, panned(s, 0.15), t0 + off * beat, sr)
    buf = reverb_stereo(buf, sr, decay=2.8, wet=0.42)
    buf = loop_wrap(buf, loop_s, sr)
    return master_stereo(buf, -2.5, fade_loop_samples=int(0.03 * sr))


def render_music_unease():
    sr = SR_MUSIC
    bpm = 60.0
    beat = 60.0 / bpm
    bar = beat * 4
    bars = 16
    loop_s = bars * bar
    n = int(sr * (loop_s + 5))
    buf = np.zeros((n, 2))
    chords = [
        (['A1', 'A2', 'E3'], ['A3', 'C4', 'E4', 'B4']),
        (['F1', 'F2', 'C3'], ['F3', 'A3', 'C4', 'E4']),
        (['D2', 'D3', 'A3'], ['D4', 'F4', 'A4', 'C5']),
        (['E2', 'E3', 'B3'], ['E4', 'G#4', 'B4', 'D5']),
    ]
    for b in range(bars):
        low, high = chords[(b // 2) % 4]
        t0 = b * bar
        if b % 2 == 0:
            for j, nm in enumerate(low[1:]):
                s = pad(note_freq(m(nm)), bar * 2.3, sr, amp=0.055, detune=0.01, bright=900)
                add(buf, panned(s, -0.6 + j * 0.35), t0, sr)
        drone = sub_bass(note_freq(m('A1')), bar * 2.4, sr, amp=0.10)
        add(buf, panned(drone, 0), t0, sr)
        # sparse, slightly out-of-key bells
        picks = ['E5', 'B5', 'C6', 'A5', 'Bb5', 'E5']
        for k, idx in enumerate([0, 3, 2]):
            if (b + k * 2) % 5 == 0:
                continue
            nm = picks[(b + k) % len(picks)]
            s = music_box(note_freq(m(nm)), 2.6, sr, amp=0.05, brightness=0.75)
            add(buf, panned(s, -0.5 + 0.4 * k), t0 + (k * 2 + 1) * beat + rng.uniform(-0.02, 0.02), sr)
        # single low piano-ish under-swell at end of phrase
        if b % 4 == 3:
            s = music_box(note_freq(m('A2')) / 2, 5.0, sr, amp=0.06)
            add(buf, panned(s, -0.1), t0 + 2 * beat, sr)
    buf = reverb_stereo(buf, sr, decay=3.2, wet=0.38)
    buf = loop_wrap(buf, loop_s, sr)
    return master_stereo(buf, -2.5, fade_loop_samples=int(0.03 * sr))


def render_music_finale():
    sr = SR_MUSIC
    bpm = 108.0
    beat = 60.0 / bpm
    bar = beat * 4
    bars = 16
    loop_s = bars * bar
    n = int(sr * (loop_s + 2.5))
    buf = np.zeros((n, 2))

    def kick(at, amp=0.5):
        ln = int(sr * 0.35)
        t = np.arange(ln) / sr
        f = 110 * np.exp(-t / 0.05) + 42
        x = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t / 0.12)
        add(buf, panned(x * amp, 0), at, sr)

    def hat(at, amp=0.06):
        ln = int(sr * 0.06)
        x = highpass(noise(ln), sr, 6000) * np.exp(-np.arange(ln) / sr / 0.012)
        add(buf, panned(x * amp, 0.3), at, sr)

    def snare(at, amp=0.16):
        ln = int(sr * 0.22)
        x = bandpass(noise(ln), sr, 800, 5000) * np.exp(-np.arange(ln) / sr / 0.06)
        add(buf, panned(x * amp, -0.1), at, sr)

    ostinato = ['A2', 'A2', 'C3', 'A2', 'E2', 'A2', 'G2', 'A2']
    for b in range(bars):
        t0 = b * bar
        for k in range(8):
            nm = ostinato[k]
            freq = note_freq(m(nm))
            ln = int(sr * beat * 0.45)
            t = np.arange(ln) / sr
            x = (np.sin(2 * np.pi * freq * t) + 0.5 * np.sin(2 * np.pi * freq * 2 * t) + 0.25 * np.sin(2 * np.pi * freq * 3 * t))
            x = lowpass(x, sr, 900) * exp_env(ln, sr, 0.12, 0.004)
            add(buf, panned(x * 0.14, 0.05), t0 + k * beat * 0.5, sr)
        for k in range(4):
            kick(t0 + k * beat, 0.4 if k % 2 == 0 else 0.28)
            hat(t0 + k * beat + beat * 0.5)
            if k in (1, 3):
                snare(t0 + k * beat)
        if b % 4 == 0:
            for nm in ['A4', 'Bb4', 'E5']:
                s = pad(note_freq(m(nm)), bar * 4.2, sr, amp=0.045, detune=0.012, bright=2600)
                add(buf, panned(s, rng.uniform(-0.4, 0.4)), t0, sr)
        if b == 8:
            ln = int(sr * 1.5)
            t = np.arange(ln) / sr
            boom = np.sin(2 * np.pi * np.cumsum(70 * np.exp(-t / 0.3) + 30) / sr) * np.exp(-t / 0.5)
            add(buf, panned(boom * 0.5, 0), t0, sr)
    buf = reverb_stereo(buf, sr, decay=1.8, wet=0.24)
    buf = loop_wrap(buf, loop_s, sr)
    return master_stereo(buf, -1.8, fade_loop_samples=int(0.02 * sr))


def render_sting_good():
    sr = SR_MUSIC
    dur = 14.0
    n = int(sr * dur)
    buf = np.zeros((n, 2))
    for nm, at, ln in [('C3', 0.0, 10), ('E3', 0.3, 10), ('G3', 0.6, 10), ('D4', 0.9, 10),
                       ('C5', 2.0, 4), ('E5', 2.6, 4), ('G5', 3.2, 4), ('D6', 4.0, 6)]:
        s = music_box(note_freq(m(nm)), ln, sr, amp=0.09 if m(nm) > 60 else 0.05)
        add(buf, panned(s, rng.uniform(-0.3, 0.3)), at, sr)
    for nm in ['C2', 'G2']:
        s = pad(note_freq(m(nm)), 12, sr, amp=0.05, detune=0.004, bright=900)
        add(buf, panned(s, 0), 0.4, sr)
    buf = reverb_stereo(buf, sr, decay=3.0, wet=0.4)
    return master_stereo(buf, -3.0)


def render_sting_bad():
    sr = SR_MUSIC
    dur = 15.0
    n = int(sr * dur)
    buf = np.zeros((n, 2))
    for nm in ['D2', 'Ab2', 'D3']:
        s = pad(note_freq(m(nm)), 13, sr, amp=0.06, detune=0.012, bright=700)
        add(buf, panned(s, rng.uniform(-0.3, 0.3)), 0.2, sr)
    ln = int(sr * 2.5)
    t = np.arange(ln) / sr
    thunder = lowpass(noise(ln), sr, 300) * np.exp(-t / 0.5) * 0.5
    add(buf, panned(thunder, -0.2), 0.1, sr)
    add(buf, panned(thunder, 0.3), 1.8, sr)
    for nm, at in [('A2', 0.5), ('G2', 3.0), ('F2', 6.0), ('D2', 9.0)]:
        s = music_box(note_freq(m(nm)) / 2, 4, sr, amp=0.07, brightness=0.4)
        add(buf, panned(s, 0), at, sr)
    buf = reverb_stereo(buf, sr, decay=3.4, wet=0.42)
    return master_stereo(buf, -3.0)


def render_sting_true():
    sr = SR_MUSIC
    dur = 20.0
    n = int(sr * dur)
    buf = np.zeros((n, 2))
    for nm in ['F2', 'C3', 'A3', 'E4']:
        s = pad(note_freq(m(nm)), 12, sr, amp=0.055, detune=0.003, bright=1800)
        add(buf, panned(s, rng.uniform(-0.4, 0.4)), 0.2, sr)
    for nm in ['C2', 'G2']:
        s = sub_bass(note_freq(m(nm)), 14, sr, amp=0.10)
        add(buf, panned(s, 0), 0.4, sr)
    seq = [('E5', 2.0), ('G5', 2.8), ('A5', 3.6), ('C6', 4.4), ('D6', 6.0), ('C6', 9.0), ('A5', 12.0)]
    for nm, at in seq:
        s = music_box(note_freq(m(nm)), 5.0, sr, amp=0.085)
        add(buf, panned(s, rng.uniform(-0.25, 0.25)), at, sr)
    ln = int(sr * 6)
    shimmer = bandpass(noise(ln), sr, 5000, 10000) * np.linspace(0, 1, ln) ** 2 * 0.012
    add(buf, panned(shimmer, 0.2), 4.0, sr)
    buf = reverb_stereo(buf, sr, decay=3.6, wet=0.45)
    return master_stereo(buf, -3.0)


def render_amb_sea():
    sr = SR_MUSIC
    dur = 40.0
    n = int(sr * dur)
    x = noise(n)
    x = bandpass(x, sr, 120, 2400)
    # slow wave swells
    t = np.arange(n) / sr
    swell = 0.35 + 0.65 * (0.5 + 0.5 * np.sin(2 * np.pi * t / 9.0 - 1.2))
    swell *= 0.75 + 0.25 * np.sin(2 * np.pi * t / 4.3 + 0.7)
    x *= swell
    x = lowpass(x, sr, 3000)
    stereo = np.stack([x * 0.35, np.roll(x, 311) * 0.33], axis=1)
    loop_n = int(dur * sr)
    stereo = loop_wrap(stereo, dur, sr)
    return master_stereo(stereo, -6.0, fade_loop_samples=int(0.05 * sr))


def render_amb_wind():
    sr = SR_MUSIC
    dur = 40.0
    n = int(sr * dur)
    x = noise(n)
    x = bandpass(x, sr, 200, 900)
    t = np.arange(n) / sr
    x *= 0.5 + 0.5 * (0.5 + 0.5 * np.sin(2 * np.pi * t / 13.0))
    x = lowpass(x, sr, 1200)
    stereo = np.stack([x * 0.22, np.roll(x, 977) * 0.2], axis=1)
    stereo = loop_wrap(stereo, dur, sr)
    return master_stereo(stereo, -6.0, fade_loop_samples=int(0.05 * sr))


def render_amb_birds():
    sr = SR_MUSIC
    dur = 40.0
    n = int(sr * dur)
    stereo = np.zeros((n, 2))
    local_rng = np.random.default_rng(20261203)
    for call in range(22):
        t0 = local_rng.uniform(0.8, dur - 1.2)
        pan = local_rng.uniform(-0.75, 0.75)
        base = local_rng.uniform(2300, 3300)
        notes = int(local_rng.integers(2, 5))
        for j in range(notes):
            ln = int(local_rng.uniform(0.05, 0.11) * sr)
            t = np.arange(ln) / sr
            f0 = base * local_rng.uniform(0.9, 1.1)
            f1 = f0 * local_rng.uniform(1.15, 1.45)
            phase = 2 * np.pi * np.cumsum(np.linspace(f0, f1, ln)) / sr
            x = np.sin(phase) * np.hanning(ln)
            x += 0.25 * np.sin(2 * phase) * np.hanning(ln)
            x *= local_rng.uniform(0.08, 0.2)
            p = panned(x, pan)
            at = t0 + j * local_rng.uniform(0.12, 0.2)
            add(stereo[:, 0], p[:, 0], at, sr)
            add(stereo[:, 1], p[:, 1], at, sr)
    return master_stereo(stereo, -6.0, fade_loop_samples=int(0.05 * sr))


# ---------------------------------------------------------------- sfx
def sfx_env(n, sr, tau, attack=0.002):
    return exp_env(n, sr, tau, attack)


def make_sfx(name, sr, dur, gain_db=-6.0):
    return {"name": name, "sr": sr, "dur": dur, "gain_db": gain_db}


def write_sfx(name, stereo, sr):
    # 5 ms in / 40 ms out keeps one-shots from popping at the edges.
    fi = min(len(stereo), int(sr * 0.005))
    fo = min(len(stereo), int(sr * 0.04))
    stereo = stereo.copy()
    stereo[:fi] *= np.linspace(0, 1, fi)[:, None]
    stereo[-fo:] *= np.linspace(1, 0, fo)[:, None]
    write_wav(os.path.join(OUT_SFX, name + ".wav"), stereo, sr)


def sfx_click():
    sr = SR_SFX
    ln = int(sr * 0.09)
    t = np.arange(ln) / sr
    f = 1400 * np.exp(-t / 0.02) + 500
    x = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t / 0.03)
    x += lowpass(noise(ln), sr, 5000) * np.exp(-t / 0.008) * 0.3
    return master_stereo(panned(x * 0.5, 0), -10)


def sfx_hover():
    sr = SR_SFX
    ln = int(sr * 0.05)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 2400 * t) * np.exp(-t / 0.012) * 0.3
    return master_stereo(panned(x, 0), -16)


def sfx_coin():
    sr = SR_SFX
    ln = int(sr * 0.5)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for f, at, tau in [(1046.5, 0.0, 0.10), (1568.0, 0.055, 0.20)]:
        tt = np.clip(t - at, 0, None)
        x += np.sin(2 * np.pi * f * tt) * np.exp(-tt / tau) * (t >= at)
        x += 0.3 * np.sin(2 * np.pi * f * 2 * tt) * np.exp(-tt / (tau * 0.5)) * (t >= at)
    return master_stereo(panned(x * 0.42, 0.1), -8)


def sfx_goods():
    sr = SR_SFX
    ln = int(sr * 0.28)
    t = np.arange(ln) / sr
    f = 330 * np.exp(-t / 0.06) + 140
    x = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t / 0.08)
    x += bandpass(noise(ln), sr, 700, 2500) * np.exp(-t / 0.03) * 0.12
    return master_stereo(panned(x * 0.4, -0.1), -9)


def sfx_plant():
    sr = SR_SFX
    ln = int(sr * 0.32)
    t = np.arange(ln) / sr
    x = bandpass(noise(ln), sr, 300, 1800) * (np.exp(-t / 0.09) + np.exp(-np.clip(t - 0.09, 0, None) / 0.06) * 0.6)
    return master_stereo(panned(x * 0.35, 0), -12)


def sfx_harvest():
    sr = SR_SFX
    ln = int(sr * 0.45)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for f, at in [(523.3, 0.0), (659.3, 0.07), (784.0, 0.13)]:
        tt = np.clip(t - at, 0, None)
        x += np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.11) * (t >= at)
    x += bandpass(noise(ln), sr, 900, 3500) * np.exp(-t / 0.04) * 0.1
    return master_stereo(panned(x * 0.32, 0.05), -10)


def sfx_restock():
    sr = SR_SFX
    ln = int(sr * 0.3)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 880 * t) * np.exp(-t / 0.04) * 0.25
    x += np.sin(2 * np.pi * 1320 * t) * np.exp(-t / 0.03) * 0.15
    x += lowpass(noise(ln), sr, 900) * np.exp(-t / 0.05) * 0.2
    return master_stereo(panned(x, -0.1), -12)


def sfx_error():
    sr = SR_SFX
    ln = int(sr * 0.35)
    t = np.arange(ln) / sr
    gate = (np.sin(2 * np.pi * 9 * t) > 0).astype(float)
    x = (np.sin(2 * np.pi * 130 * t) + 0.4 * np.sin(2 * np.pi * 195 * t)) * np.exp(-t / 0.13) * gate
    return master_stereo(panned(x * 0.28, 0), -12)


def sfx_unlock():
    sr = SR_SFX
    ln = int(sr * 1.1)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for f, at in [(523.3, 0.0), (659.3, 0.12), (784.0, 0.24), (1046.5, 0.38)]:
        tt = np.clip(t - at, 0, None)
        x += np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.28) * (t >= at)
        x += 0.25 * np.sin(2 * np.pi * f * 2 * tt) * np.exp(-tt / 0.12) * (t >= at)
    return master_stereo(panned(x * 0.3, 0.1), -11)


def sfx_day_end():
    sr = SR_SFX
    ln = int(sr * 3.0)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for f, amp, tau in [(55, 0.35, 1.6), (110, 0.18, 1.1), (164.8, 0.08, 0.7)]:
        x += np.sin(2 * np.pi * f * t) * np.exp(-t / tau) * amp
    x += lowpass(noise(ln), sr, 300) * np.exp(-t / 0.5) * 0.1
    return master_stereo(panned(x, 0), -10)


def sfx_day_start():
    sr = SR_SFX
    ln = int(sr * 1.6)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 660 * t) * np.exp(-t / 0.5) * 0.22
    x += np.sin(2 * np.pi * 990 * t) * np.exp(-t / 0.35) * 0.14
    x += np.sin(2 * np.pi * 1320 * t) * np.exp(-t / 0.2) * 0.07
    return master_stereo(panned(x, 0), -13)


def sfx_kira():
    sr = SR_SFX
    ln = int(sr * 0.7)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for f, at in [(1174.7, 0.0), (1568.0, 0.10)]:
        tt = np.clip(t - at, 0, None)
        x += np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.22) * (t >= at)
        x += 0.2 * np.sin(2 * np.pi * f * 2.01 * tt) * np.exp(-tt / 0.1) * (t >= at)
    return master_stereo(panned(x * 0.25, 0), -15)


def sfx_whoosh():
    sr = SR_SFX
    ln = int(sr * 1.1)
    t = np.arange(ln) / sr
    sweep = bandpass(noise(ln), sr, 200, 1800)
    shape = np.sin(np.pi * np.clip(t / 1.0, 0, 1)) ** 2
    x = sweep * shape * 0.5
    x += np.sin(2 * np.pi * 90 * t) * np.exp(-t / 0.4) * 0.1
    return master_stereo(panned(x, 0), -10)


def sfx_monster_spawn():
    sr = SR_SFX
    ln = int(sr * 1.2)
    t = np.arange(ln) / sr
    f = 70 + 60 * np.sin(2 * np.pi * 3.2 * t) * np.exp(-t / 0.8)
    x = np.sin(2 * np.pi * np.cumsum(f) / sr)
    x = np.tanh(x * 2.2) * 0.4
    x += bandpass(noise(ln), sr, 150, 1200) * np.exp(-t / 0.5) * 0.25
    x *= np.clip(t / 0.15, 0, 1) * np.exp(-t / 0.9)
    return master_stereo(panned(x, -0.2), -9)


def sfx_monster_attack():
    sr = SR_SFX
    ln = int(sr * 0.4)
    t = np.arange(ln) / sr
    x = bandpass(noise(ln), sr, 300, 3000) * np.exp(-t / 0.07) * 0.5
    x += np.sin(2 * np.pi * 160 * t) * np.exp(-t / 0.05) * 0.3
    return master_stereo(panned(x, 0.1), -10)


def sfx_hit():
    sr = SR_SFX
    ln = int(sr * 0.2)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 140 * t) * np.exp(-t / 0.035) * 0.5
    x += lowpass(noise(ln), sr, 1200) * np.exp(-t / 0.025) * 0.3
    return master_stereo(panned(x, 0), -12)


def sfx_monster_die():
    sr = SR_SFX
    ln = int(sr * 0.9)
    t = np.arange(ln) / sr
    f = 160 * np.exp(-t / 0.25) + 45
    x = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t / 0.3)
    x += bandpass(noise(ln), sr, 200, 1600) * np.exp(-t / 0.25) * 0.3
    return master_stereo(panned(x * 0.4, -0.15), -10)


def sfx_tower_shoot():
    sr = SR_SFX
    ln = int(sr * 0.18)
    t = np.arange(ln) / sr
    f = 700 * np.exp(-t / 0.04) + 200
    x = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t / 0.06)
    x += highpass(noise(ln), sr, 3000) * np.exp(-t / 0.01) * 0.15
    return master_stereo(panned(x * 0.32, 0.25), -13)


def sfx_projectile_hit():
    sr = SR_SFX
    ln = int(sr * 0.16)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 900 * t) * np.exp(-t / 0.02) * 0.25
    x += bandpass(noise(ln), sr, 400, 3000) * np.exp(-t / 0.03) * 0.3
    return master_stereo(panned(x, 0), -13)


def sfx_build():
    sr = SR_SFX
    ln = int(sr * 0.6)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 85 * t) * np.exp(-t / 0.09) * 0.5
    x += lowpass(noise(ln), sr, 1600) * np.exp(-t / 0.06) * 0.25
    x += np.sin(2 * np.pi * 320 * t) * np.exp(-np.clip(t - 0.04, 0, None) / 0.02) * (t >= 0.04) * 0.15
    return master_stereo(panned(x, 0), -8)


def sfx_build_advance():
    sr = SR_SFX
    ln = int(sr * 0.35)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for at in (0.0, 0.12):
        tt = np.clip(t - at, 0, None)
        x += np.sin(2 * np.pi * 250 * tt) * np.exp(-tt / 0.03) * (t >= at) * 0.3
        x += bandpass(noise(ln), sr, 500, 4000) * np.exp(-tt / 0.02) * (t >= at) * 0.18
    return master_stereo(panned(x, 0), -11)


def sfx_building_destroy():
    sr = SR_SFX
    ln = int(sr * 1.6)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * 50 * t) * np.exp(-t / 0.3) * 0.5
    x += lowpass(noise(ln), sr, 900) * np.exp(-t / 0.5) * 0.35
    crackle = noise(ln) * (rng.random(ln) > 0.9985)
    x += bandpass(crackle, sr, 1500, 6000) * 0.8
    return master_stereo(panned(x, 0), -8)


def sfx_finale_start():
    sr = SR_SFX
    ln = int(sr * 3.0)
    t = np.arange(ln) / sr
    x = np.sin(2 * np.pi * np.cumsum(60 * np.exp(-t / 0.4) + 28) / sr) * np.exp(-t / 0.7) * 0.55
    riser = bandpass(noise(ln), sr, 400, 6000) * np.clip(t / 2.2, 0, 1) ** 2 * 0.3
    x += riser
    x += np.sin(2 * np.pi * 73.4 * t) * np.exp(-t / 1.2) * 0.2
    return master_stereo(panned(x, 0), -7)


def sfx_heartbeat():
    sr = SR_SFX
    ln = int(sr * 0.8)
    t = np.arange(ln) / sr
    x = np.zeros(ln)
    for at, amp in [(0.0, 1.0), (0.24, 0.65)]:
        tt = np.clip(t - at, 0, None)
        x += np.sin(2 * np.pi * 55 * tt) * np.exp(-tt / 0.09) * (t >= at) * amp
    return master_stereo(panned(x * 0.55, 0), -9)


def main():
    music = {
        "music_day": render_music_day(),
        "music_menu": render_music_menu(),
        "music_unease": render_music_unease(),
        "music_finale": render_music_finale(),
        "sting_good": render_sting_good(),
        "sting_bad": render_sting_bad(),
        "sting_true": render_sting_true(),
        "amb_sea": render_amb_sea(),
        "amb_wind": render_amb_wind(),
        "amb_birds": render_amb_birds(),
    }
    for name, data in music.items():
        write_wav(os.path.join(OUT_MUSIC, name + ".wav"), data, SR_MUSIC)

    sfx = {
        "ui_click": sfx_click(),
        "ui_hover": sfx_hover(),
        "coin": sfx_coin(),
        "goods": sfx_goods(),
        "plant": sfx_plant(),
        "harvest": sfx_harvest(),
        "restock": sfx_restock(),
        "error": sfx_error(),
        "unlock": sfx_unlock(),
        "day_end": sfx_day_end(),
        "day_start": sfx_day_start(),
        "kira": sfx_kira(),
        "whoosh": sfx_whoosh(),
        "monster_spawn": sfx_monster_spawn(),
        "monster_attack": sfx_monster_attack(),
        "hit": sfx_hit(),
        "monster_die": sfx_monster_die(),
        "tower_shoot": sfx_tower_shoot(),
        "projectile_hit": sfx_projectile_hit(),
        "build": sfx_build(),
        "build_advance": sfx_build_advance(),
        "building_destroy": sfx_building_destroy(),
        "finale_start": sfx_finale_start(),
        "heartbeat": sfx_heartbeat(),
    }
    for name, data in sfx.items():
        write_sfx(name, data, SR_SFX)


if __name__ == "__main__":
    main()
