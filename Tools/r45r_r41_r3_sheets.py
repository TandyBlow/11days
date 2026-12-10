# -*- coding: utf-8 -*-
"""R4.1 第三轮：渲染拼图（带标签）。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r3_walls")


def put(img, text, scale=0.6):
    cv2.putText(img, text, (8, 24), cv2.FONT_HERSHEY_SIMPLEX, scale, (20, 20, 20), 3, cv2.LINE_AA)
    cv2.putText(img, text, (8, 24), cv2.FONT_HERSHEY_SIMPLEX, scale, (255, 255, 255), 1, cv2.LINE_AA)
    return img


def load(name, size=None):
    img = cv2.imread(os.path.join(OUT, name))
    if img is None:
        raise SystemExit("missing " + name)
    if size:
        img = cv2.resize(img, size, interpolation=cv2.INTER_AREA)
    return img


def grid(rows, fname, scale=0.6):
    h = max(r[0].shape[0] for r in rows)
    w = sum(c.shape[1] for c in rows[0])
    sheet = np.full((h * len(rows), w, 3), 245, np.uint8)
    y = 0
    for r in rows:
        x = 0
        for img in r:
            sheet[y:y + img.shape[0], x:x + img.shape[1]] = img
            x += img.shape[1]
        y += h
    cv2.imwrite(os.path.join(OUT, fname), sheet)
    print("saved", fname, sheet.shape)


sz = (400, 400)
grid([[put(load("a_orig_front.png", sz), "rock_07 orig front (+X wide)"),
       put(load("a_orig_side.png", sz), "orig side"),
       put(load("a_orig_top.png", sz), "orig top"),
       put(load("a_orig_turn0.png", sz), "orig 3quarter")],
      [put(load("a_mod_front.png", sz), "rock_07 mod v2 front (+X wide)"),
       put(load("a_mod_side.png", sz), "mod side"),
       put(load("a_mod_top.png", sz), "mod top"),
       put(load("a_mod_turn0.png", sz), "mod 3quarter")]],
     "sheet_a_rock07.png")

sz2 = (640, 640)
grid([[put(load("wall_west_local%d.png" % i, sz2), "west wall local %d" % i) for i in range(3)]],
     "sheet_wall_west.png")
grid([[put(load("wall_north_local%d.png" % i, sz2), "north wall local %d" % i) for i in range(3)]],
     "sheet_wall_north.png")

concept = load("walls_concept.png")


def crop_zoom(img, cx, cy, pad, zoom, text):
    h, w = img.shape[:2]
    x0, y0 = max(0, cx - pad), max(0, cy - pad)
    x1, y1 = min(w, cx + pad), min(h, cy + pad)
    c = img[y0:y1, x0:x1]
    c = cv2.resize(c, (c.shape[1] * zoom, c.shape[0] * zoom), interpolation=cv2.INTER_NEAREST)
    return put(c, text, 0.9)


cw = crop_zoom(concept, 271, 402, 240, 2, "concept cam - west wall crop")
cn = crop_zoom(concept, 786, 169, 240, 2, "concept cam - north wall crop")
h = max(cw.shape[0], cn.shape[0])
row = np.full((h, cw.shape[1] + cn.shape[1], 3), 245, np.uint8)
row[:cw.shape[0], :cw.shape[1]] = cw
row[:cn.shape[0], cw.shape[1]:] = cn
cv2.imwrite(os.path.join(OUT, "sheet_walls_crops.png"), row)
print("saved sheet_walls_crops.png", row.shape)

ref_path = os.path.join(ROOT, "概念图.png")
row = [put(concept.copy(), "r4_whitebox + walls (concept cam)")]
if os.path.exists(ref_path):
    ref = cv2.imdecode(np.fromfile(ref_path, np.uint8), cv2.IMREAD_COLOR)
    ref = cv2.resize(ref, (concept.shape[1], int(ref.shape[0] * concept.shape[1] / ref.shape[1])),
                     interpolation=cv2.INTER_AREA)
    row.append(put(ref, "concept art"))
grid([row], "sheet_walls_concept.png", 0.8)
