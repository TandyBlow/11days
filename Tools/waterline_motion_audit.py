"""Optical-flow audit for waterline character motion between frames.

Usage: python Tools/waterline_motion_audit.py <frames_dir> [long_pair_seconds]
"""
import csv
import os
import sys

import cv2
import numpy as np

REGIONS = {
    'face':  (470, 370, 580, 470),
    'hair':  (10, 300, 430, 600),
    'chest': (600, 380, 900, 560),
    'skirt': (960, 340, 1400, 595),
    'legs':  (1500, 410, 1900, 600),
    'root':  (1080, 500, 1220, 590),
}


def frames(directory):
    names = sorted(n for n in os.listdir(directory) if n.startswith('anim_') and n.endswith('.png'))
    return [os.path.join(directory, n) for n in names]


def flow(prev, nxt):
    return cv2.calcOpticalFlowFarneback(prev, nxt, None, 0.5, 4, 23, 3, 7, 1.5, 0)


def audit(pair, prev, nxt, label, rows):
    f = flow(prev, nxt)
    for name, (x0, y0, x1, y1) in REGIONS.items():
        sub = f[y0:y1, x0:x1]
        mag = np.sqrt(sub[..., 0] ** 2 + sub[..., 1] ** 2)
        rows.append([label, name, round(float(mag.mean()), 2), round(float(np.percentile(mag, 95)), 2),
                     round(float(sub[..., 0].mean()), 2), round(float(sub[..., 1].mean()), 2)])
    return f


def main():
    directory = sys.argv[1]
    path = frames(directory)
    if len(path) < 2:
        print('need >=2 anim frames, got', len(path))
        return
    gray = [cv2.cvtColor(cv2.imread(p), cv2.COLOR_BGR2GRAY) for p in path]
    rows = []
    for i in range(len(gray) - 1):
        audit(i, gray[i], gray[i + 1], f'{i}->{i + 1}', rows)
    audit(0, gray[0], gray[-1], f'0->{len(gray) - 1}', rows)

    out = os.path.join(directory, 'motion_audit.csv')
    with open(out, 'w', newline='', encoding='utf-8') as fh:
        w = csv.writer(fh)
        w.writerow(['pair', 'region', 'mean_px', 'p95_px', 'mean_dx', 'mean_dy'])
        w.writerows(rows)
    for r in rows:
        if r[0].startswith('0->') or r[0] in ('0->1', '1->2'):
            print(r)
    print('written', out)


if __name__ == '__main__':
    main()
