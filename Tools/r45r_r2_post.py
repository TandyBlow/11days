# -*- coding: utf-8 -*-
"""R2：AI 网格渲染与概念图、R1 白模的对照图和局部放大。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R2")
R1 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R1")
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")


def load(p):
    return cv2.imdecode(np.fromfile(p, np.uint8), cv2.IMREAD_COLOR)


concept = load(SRC)
ai = load(os.path.join(EVID, "mesh_concept.png"))
h1 = load(os.path.join(R1, "h1_concept.png"))

ov = cv2.addWeighted(concept, 0.5, ai, 0.5, 0)
cv2.imwrite(os.path.join(EVID, "ai_overlay.png"), ov)

tiles = [cv2.resize(x, (674, 584), interpolation=cv2.INTER_AREA) for x in (concept, ai, h1)]
sheet = np.full((584, 674 * 3 + 20, 3), 255, np.uint8)
for i, t in enumerate(tiles):
    x = i * 674 + i * 10
    sheet[:, x:x + 674] = t
for i, lab in enumerate(("concept", "MoGe-2 mesh (concept camera)", "R1 H1 white model")):
    x = i * 674 + i * 10
    cv2.putText(sheet, lab, (x + 10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 2, cv2.LINE_AA)
    cv2.putText(sheet, lab, (x + 10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255, 255, 255), 1, cv2.LINE_AA)
cv2.imwrite(os.path.join(EVID, "compare_ai_vs_r1.png"), sheet)

for name, x0, y0, x1, y1, s in (("north_cliff", 560, 120, 920, 480, 2.0),
                                ("west_slope", 180, 370, 420, 700, 2.5),
                                ("beach", 300, 650, 700, 950, 1.8)):
    a = concept[y0:y1, x0:x1]
    b = ai[y0:y1, x0:x1]
    sa = cv2.resize(a, None, fx=s, fy=s, interpolation=cv2.INTER_NEAREST)
    sb = cv2.resize(b, None, fx=s, fy=s, interpolation=cv2.INTER_NEAREST)
    gap = 8
    out = np.full((sa.shape[0], sa.shape[1] * 2 + gap, 3), 255, np.uint8)
    out[:, :sa.shape[1]] = sa
    out[:, sa.shape[1] + gap:] = sb
    cv2.putText(out, "concept", (8, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 0, 0), 2, cv2.LINE_AA)
    cv2.putText(out, "MoGe mesh", (sa.shape[1] + gap + 8, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.7,
                (0, 0, 0), 2, cv2.LINE_AA)
    cv2.imwrite(os.path.join(EVID, "local_%s.png" % name), out)
print("wrote ai_overlay, compare_ai_vs_r1, local crops")
