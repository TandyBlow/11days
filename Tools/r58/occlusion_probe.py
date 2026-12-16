# -*- coding: utf-8 -*-
"""Live-mode probe: tree occlusion fade when hovering a building behind R58 tree canopy."""
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r58 as m
import win_cap as wc

ROOT = Path(r"D:/others/TapTapGameJam/11days_r58")
OUT = ROOT / "_simshots/r58/record/occlusion"
OUT.mkdir(parents=True, exist_ok=True)
SAVE = OUT / "save"
LAYOUT = ROOT / "_simshots/r58/layouts_gen/r58_multi_tree_mix.json"
W, H = 1536, 864


def snap(hwnd, name):
    im = wc.capture_window_rect(hwnd)
    if im is None:
        return None
    im.save(OUT / (name + ".png"))
    return im


def main():
    if not SAVE.exists():
        SAVE.mkdir(parents=True)
    proc, hwnd = m.launch(W, H, args=("-savedir", str(SAVE), "-r58layout", str(LAYOUT), "-r58cam", "4.2,1.3", "-r58ortho", "1.5"),
                          log_name=str(OUT / "occ.log"))
    print("hwnd", hwnd)
    time.sleep(14.0)
    d = m.Driver(hwnd)
    d.move(80, 760, dur=0.2)
    time.sleep(1.0)
    base = snap(hwnd, "occ_base")
    if base is None:
        print("no capture")
        m.close_r58()
        return
    ox, oy = 768, 432
    pxw = H / (2 * 1.5)
    pts = {
        "house_center": (4.19, 1.65),
        "house_left": (3.7, 1.5),
        "house_right": (4.7, 1.75),
        "tree_crown": (4.05, 1.75),
        "empty": (2.0, 2.5),
    }
    imgs = {"base": base}
    for k, (wx, wy) in pts.items():
        sx = int(round(ox + (wx - 4.2) * pxw))
        sy = int(round(oy - (wy - 1.3) * pxw))
        d.move(sx, sy, dur=0.35)
        time.sleep(1.1)
        snap(hwnd, "occ_" + k)
        imgs[k] = wc.capture_window_rect(hwnd)
        time.sleep(0.2)
    d.move(80, 760, dur=0.3)
    time.sleep(1.0)
    snap(hwnd, "occ_release")
    m.close_r58()

    a0 = np.asarray(imgs["base"].convert("RGB")).astype(int)
    for k in pts:
        a = np.asarray(imgs[k].convert("RGB")).astype(int)
        diff = np.abs(a - a0).sum(axis=2)
        print(k, "changedPx", int((diff > 30).sum()), "maxdiff", int(diff.max()))
    a_r = np.asarray(wc.capture_window_rect(hwnd).convert("RGB")) if False else None
    print("done")


if __name__ == "__main__":
    main()
