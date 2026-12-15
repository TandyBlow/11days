# -*- coding: utf-8 -*-
"""Measure dominant edge angles of reference 04 in key regions (grid alignment audit)."""
from pathlib import Path
import math
import numpy as np
from PIL import Image
import cv2

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "_simshots/r53_work/ref04_clean_alpha.png"

ROIS = {
    "fence_left": (30, 780, 640, 1170),
    "fence_right": (620, 780, 1220, 1170),
    "front_wall_base": (240, 600, 790, 840),
    "right_wall_base": (740, 600, 1020, 840),
    "front_eave": (220, 340, 720, 600),
    "right_gable": (720, 270, 1050, 500),
    "main_ridge": (360, 100, 760, 420),
}

lines_all = []


def main():
    im = Image.open(SRC).convert("RGBA")
    rgb = np.array(im)[..., :3]
    bgr = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
    gray = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY)
    lsd = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    lines = lsd.detect(gray)[0]
    out = rgb.copy()
    for roi, (x0, y0, x1, y1) in ROIS.items():
        acc = []
        for x1s, y1s, x2s, y2s in lines.reshape(-1, 4):
            mx, my = (x1s + x2s) / 2, (y1s + y2s) / 2
            if not (x0 <= mx <= x1 and y0 <= my <= y1):
                continue
            dx, dy = x2s - x1s, y2s - y1s
            ln = math.hypot(dx, dy)
            if ln < 45:
                continue
            if dx < 0:
                dx, dy = -dx, -dy
            ang = math.degrees(math.atan2(dy, dx))
            if abs(ang) > 75:
                continue
            acc.append((ln, ang, x1s, y1s, x2s, y2s))
        if not acc:
            print(roi, "no lines")
            continue
        acc.sort(reverse=True)
        lens = np.array([a[0] for a in acc])
        angs = np.array([a[1] for a in acc])
        # weighted histogram 2-degree bins
        hist, edges = np.histogram(angs, bins=np.arange(-70, 72, 2), weights=lens)
        top = np.argsort(hist)[::-1][:5]
        peaks = [(int(edges[i]), int(edges[i + 1]), round(float(hist[i]), 1)) for i in top if hist[i] > 0]
        pos = angs[angs > 5]
        neg = angs[angs < -5]
        print(f"== {roi}: n={len(acc)} len_sum={lens.sum():.0f} pos_med={np.median(pos) if len(pos) else 0:.1f} neg_med={np.median(neg) if len(neg) else 0:.1f}")
        print("   bins(deg,weight):", peaks)
        for a in acc[:6]:
            print(f"   len={a[0]:.0f} ang={a[1]:.1f} ({a[2]:.0f},{a[3]:.0f})-({a[4]:.0f},{a[5]:.0f})")
        col = tuple(int(c) for c in np.random.RandomState(abs(hash(roi)) % 2**31).randint(40, 230, 3))
        for a in acc:
            cv2.line(out, (int(a[2]), int(a[3])), (int(a[4]), int(a[5])), col, 1, cv2.LINE_AA)
    Image.fromarray(out).save(ROOT / "_simshots/r53_work/ref04_lines_rois.jpg", quality=92)


if __name__ == "__main__":
    main()
