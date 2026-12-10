# -*- coding: utf-8 -*-
"""R4 西壁：拼图 + 与概念图同区域对照。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r4_west")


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


grid([[put(load("terrain_cut_concept.png"), "1 terrain after cut (old thin walls removed)"),
       put(load("west_rocks_only_concept.png"), "2 west wall rocks only (concept cam)"),
       put(load("west_combined_concept.png"), "3 combined (terrain + west wall)")]],
     "sheet_r4_stages.png")

grid([[put(load("west_local0.png"), "west local 0 (island side)"),
       put(load("west_local1.png"), "west local 1 (oblique)"),
       put(load("west_local2.png"), "west local 2 (sea side)")]],
     "sheet_r4_wall_local.png")
grid([[put(load("join_foot.png"), "junction: cliff foot"),
       put(load("join_crest.png"), "junction: crest / plateau rim"),
       put(load("terrain_cut_plan.png"), "plan after cut (+ rocks)", 0.5)]],
     "sheet_r4_join.png")

# 概念图同区域对照
concept = load("west_combined_concept.png")
rocks = load("west_rocks_only_concept.png")
ref = cv2.imdecode(np.fromfile(os.path.join(ROOT, "概念图.png"), np.uint8), cv2.IMREAD_COLOR)
cx, cy, pad = 330, 430, 330
def crop(img, z):
    h, w = img.shape[:2]
    x0, y0 = max(0, cx - pad), max(0, cy - pad)
    x1, y1 = min(w, cx + pad), min(h, cy + pad)
    c = img[y0:y1, x0:x1]
    return cv2.resize(c, (c.shape[1] * z, c.shape[0] * z), interpolation=cv2.INTER_NEAREST)
a = put(crop(ref, 1), "concept art - west wall region")
b = put(crop(concept, 1), "R4 combined - same region")
c = put(crop(rocks, 1), "R4 rocks only - same region")
h = max(a.shape[0], b.shape[0], c.shape[0])
row = np.full((h, a.shape[1] + b.shape[1] + c.shape[1], 3), 245, np.uint8)
row[:a.shape[0], :a.shape[1]] = a
row[:b.shape[0], a.shape[1]:a.shape[1] + b.shape[1]] = b
row[:c.shape[0], a.shape[1] + b.shape[1]:] = c
cv2.imwrite(os.path.join(OUT, "sheet_r4_compare.png"), row)
print("saved sheet_r4_compare.png", row.shape)
