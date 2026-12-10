# -*- coding: utf-8 -*-
"""R6 调查：候选预览拼图（地形商业/地形免费/测试场景）。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BD = os.path.join(ROOT, "ArtSource", "R45Evidence", "R6")
CELL = (470, 400)
IMG = (420, 290)


def read_img(path, size):
    try:
        img = cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_COLOR)
    except Exception:
        img = None
    if img is None:
        img = np.full((size[1], size[0], 3), 225, np.uint8)
        cv2.putText(img, "no preview", (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (60, 60, 60), 1)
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
    im = read_img(item.get("thumb") or "", IMG)
    out[8:8 + IMG[1], 25:25 + IMG[0]] = im

    def put(t, y, scale=0.42, col=(30, 30, 30)):
        cv2.putText(out, t, (10, y), cv2.FONT_HERSHEY_SIMPLEX, scale, col, 1, cv2.LINE_AA)
    name = item["name"]
    while len(name) > 46:
        name = name[:-2]
    put("%d. %s" % (idx, name), IMG[1] + 32, 0.5, (0, 0, 0))
    put("%s | %s" % (item["source"], item["price"]), IMG[1] + 54)
    lic = item["license"]
    while len(lic) > 55:
        lic = lic[:-2]
    put(lic, IMG[1] + 74)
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
    print("saved", fname, out.shape)


with open(os.path.join(BD, "terrain_commercial.json"), encoding="utf-8") as f:
    sheet(json.load(f)["candidates"], "sheet_r6_terrain_commercial.png",
          "R6 terrain candidates - commercial (previews only, not purchased)")
with open(os.path.join(BD, "terrain_free_commission.json"), encoding="utf-8") as f:
    free = [c for c in json.load(f)["candidates"] if c.get("task", "A") == "A"]
    sheet(free, "sheet_r6_terrain_free.png", "R6 terrain candidates - free / CC (previews only)")
with open(os.path.join(BD, "test_scenes.json"), encoding="utf-8") as f:
    sheet(json.load(f)["candidates"], "sheet_r6_test_scenes.png",
          "R6 rendering test scenes (previews only, not purchased)")
