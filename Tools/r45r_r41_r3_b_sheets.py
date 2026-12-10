# -*- coding: utf-8 -*-
"""B 类资产调研：带标签的预览拼图（商业 + 免费）。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BD = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r3_b_assets")
CELL = (470, 400)
IMG = (420, 300)


def read_img(path, size):
    img = cv2.imdecode(np.fromfile(os.path.join(ROOT, path), np.uint8), cv2.IMREAD_COLOR)
    if img is None:
        img = np.full((size[1], size[0], 3), 220, np.uint8)
        cv2.putText(img, "no preview", (10, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (50, 50, 50), 1)
        return img
    h, w = img.shape[:2]
    s = min(size[0] / w, size[1] / h)
    img = cv2.resize(img, (max(1, int(w * s)), max(1, int(h * s))), interpolation=cv2.INTER_AREA)
    pad = np.full((size[1], size[0], 3), 250, np.uint8)
    y0 = (size[1] - img.shape[0]) // 2
    x0 = (size[0] - img.shape[1]) // 2
    pad[y0:y0 + img.shape[0], x0:x0 + img.shape[1]] = img
    return pad


def cell(item, idx):
    cw, ch = CELL
    out = np.full((ch, cw, 3), 255, np.uint8)
    im = read_img(item["thumb"], IMG)
    out[8:8 + IMG[1], 25:25 + IMG[0]] = im
    def put(t, y, scale=0.42, col=(30, 30, 30)):
        cv2.putText(out, t, (10, y), cv2.FONT_HERSHEY_SIMPLEX, scale, col, 1, cv2.LINE_AA)
    name = item["name"]
    while len(name) > 46:
        name = name[:-2]
    put("%d. %s" % (idx, name), IMG[1] + 34, 0.5, (0, 0, 0))
    put("%s | %s | %s" % (item["source"], item["price"], item["license"]), IMG[1] + 56)
    put("volume: %s   bedding: %s   fracture: %s"
        % (item["volume"], item["bedding"], item["fracture"]), IMG[1] + 76)
    return out


def sheet(items, fname, title):
    cw, ch = CELL
    cols = 3
    rows = (len(items) + cols - 1) // cols
    hh = 40 + rows * ch
    out = np.full((hh, cols * cw, 3), 240, np.uint8)
    cv2.putText(out, title, (12, 27), cv2.FONT_HERSHEY_SIMPLEX, 0.75, (0, 0, 0), 2, cv2.LINE_AA)
    for i, it in enumerate(items):
        r, c = divmod(i, cols)
        out[40 + r * ch:40 + (r + 1) * ch, c * cw:(c + 1) * cw] = cell(it, i + 1)
    path = os.path.join(BD, fname)
    cv2.imwrite(path, out)
    print("saved", path, out.shape)


with open(os.path.join(BD, "commercial.json"), encoding="utf-8") as f:
    sheet(json.load(f), "sheet_b_commercial.png", "B-class rock candidates - commercial (previews only, not purchased)")
with open(os.path.join(BD, "free_cc.json"), encoding="utf-8") as f:
    sheet(json.load(f), "sheet_b_free.png", "B-class rock candidates - free / CC (previews only)")
