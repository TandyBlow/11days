# -*- coding: utf-8 -*-
"""R5 粗体量拼图与概念对照。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r5_masses")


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


def grid(rows, fname):
    h = max(img.shape[0] for r in rows for img in r)
    w = max(sum(c.shape[1] for c in r) for r in rows)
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


grid([[put(load("r5_masses_only_concept.png"), "1 four massing volumes (concept cam)"),
       put(load("r5_combined_concept.png"), "2 combined with terrain")]],
     "sheet_r5_stages.png")
grid([[put(load("r5_local0.png"), "mass local 0"),
       put(load("r5_local1.png"), "mass local 1"),
       put(load("r5_local2.png"), "mass local 2")]],
     "sheet_r5_local.png")
grid([[put(load("r5_join_foot.png"), "junction: foot / beach"),
       put(load("r5_join_crest.png"), "junction: crest / plateau")]],
     "sheet_r5_join.png")

concept_path = os.path.join(ROOT, "概念图.png")
ref = cv2.imdecode(np.fromfile(concept_path, np.uint8), cv2.IMREAD_COLOR)
combined = load("r5_combined_concept.png")
masses_img = load("r5_masses_only_concept.png")
cx, cy, pad = 330, 430, 330


def crop(img, z=1):
    h, w = img.shape[:2]
    x0, y0 = max(0, cx - pad), max(0, cy - pad)
    x1, y1 = min(w, cx + pad), min(h, cy + pad)
    c = img[y0:y1, x0:x1]
    return cv2.resize(c, (c.shape[1] * z, c.shape[0] * z), interpolation=cv2.INTER_NEAREST)


a = put(crop(ref), "concept art - west wall region")
b = put(crop(combined), "R5 combined - same region")
c = put(crop(masses_img), "R5 masses only - same region")
h = max(a.shape[0], b.shape[0], c.shape[0])
row = np.full((h, a.shape[1] + b.shape[1] + c.shape[1], 3), 245, np.uint8)
row[:a.shape[0], :a.shape[1]] = a
row[:b.shape[0], a.shape[1]:a.shape[1] + b.shape[1]] = b
row[:c.shape[0], a.shape[1] + b.shape[1]:] = c
cv2.imwrite(os.path.join(OUT, "sheet_r5_compare.png"), row)
print("saved sheet_r5_compare.png", row.shape)
