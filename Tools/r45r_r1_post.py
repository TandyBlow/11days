# -*- coding: utf-8 -*-
"""R1：概念图与三组体块的概念机位渲染叠加对照。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R1")
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")


def load(p):
    return cv2.imdecode(np.fromfile(p, np.uint8), cv2.IMREAD_COLOR)


concept = load(SRC)
tiles = [cv2.resize(concept, (674, 584), interpolation=cv2.INTER_AREA)]
for h in ("h1", "h2", "h3"):
    r = load(os.path.join(EVID, "%s_concept.png" % h))
    ov = cv2.addWeighted(concept, 0.55, r, 0.45, 0)
    cv2.imwrite(os.path.join(EVID, "%s_overlay.png" % h), ov)
    tiles.append(cv2.resize(r, (674, 584), interpolation=cv2.INTER_AREA))

sheet = np.zeros((584 * 2, 674 * 2, 3), np.uint8)
sheet[:584, :674] = tiles[0]
sheet[:584, 674:] = tiles[1]
sheet[584:, :674] = tiles[2]
sheet[584:, 674:] = tiles[3]
for i, lab in enumerate(("concept original", "h1 concept camera", "h2 concept camera", "h3 concept camera")):
    x, y = (i % 2) * 674, (i // 2) * 584
    cv2.putText(sheet, lab, (x + 12, y + 28), cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 0, 0), 2, cv2.LINE_AA)
    cv2.putText(sheet, lab, (x + 12, y + 28), cv2.FONT_HERSHEY_SIMPLEX, 0.8, (255, 255, 255), 1, cv2.LINE_AA)
cv2.imwrite(os.path.join(EVID, "contact_sheet.png"), sheet)
print("wrote overlays + contact_sheet.png")
