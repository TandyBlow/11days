# -*- coding: utf-8 -*-
"""Round 38 验收汇总：集成稿 → 底座两轴角 / 竖直边 / 底座宽 / 灰模剪影 IoU。

用法：python Tools/r38_accept.py [name...]   默认 ArtSource/R38Out 全部
输出：对齐表格 + ArtSource/R38Calib/acceptance.json
判定：底座左右角 ±2°、竖直边 ±1°（verify_iso 规则）、底座宽 566±20px。
"""
from __future__ import annotations

import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import calibrate_r38  # noqa: E402
import verify_iso  # noqa: E402

ROOT = verify_iso.ROOT
OUT = os.path.join(ROOT, "ArtSource", "R38Out")
GREY = os.path.join(ROOT, "ArtSource", "R38Greybox")
REPORT = os.path.join(ROOT, "ArtSource", "R38Calib", "acceptance.json")
TARGET = 566.0


def sil(path: str) -> np.ndarray:
    im = Image.open(path)
    a = np.asarray(im.convert("RGBA"))
    if int(a[..., 3].max()) > int(a[..., 3].min()):
        return a[..., 3] > 128
    return np.asarray(im.convert("L")) > 128


def iou(a: np.ndarray, b: np.ndarray) -> float:
    if a.shape != b.shape:
        b = np.asarray(Image.fromarray(b).resize((a.shape[1], a.shape[0]), Image.NEAREST))
    union = np.logical_or(a, b).sum()
    return float(np.logical_and(a, b).sum()) / max(1, union)


def check(name: str) -> dict:
    path = os.path.join(OUT, name + ".png")
    grey = os.path.join(GREY, name + "_sil.png")
    v = verify_iso.analyze(path)
    c = calibrate_r38.calibrate(path)
    j = iou(sil(path), sil(grey)) if os.path.exists(grey) else None
    width_ok = abs(c["base_width"] - TARGET) <= 20
    ok = bool(v.get("pass")) and width_ok
    return {
        "name": name,
        "left_angle": v.get("left_angle"),
        "right_angle": v.get("right_angle"),
        "vertical_edges": v.get("vertical_edges"),
        "base_width": c["base_width"],
        "width_deficit": c["width_deficit"],
        "center_offset_x": c["center_offset_x"],
        "bottom_margin": c["bottom_margin"],
        "iou_greybox": None if j is None else round(j, 3),
        "axes_pass": bool(v.get("pass")),
        "width_pass": width_ok,
        "pass": ok,
    }


def main() -> None:
    names = sys.argv[1:] or sorted(os.path.splitext(f)[0] for f in os.listdir(OUT) if f.endswith(".png"))
    rows = []
    print("%-22s %7s %7s %4s %6s %8s %6s %6s %s" % (
        "name", "L", "R", "vert", "baseW", "deficit", "iou", "offX", "verdict"))
    for name in names:
        if not os.path.exists(os.path.join(OUT, name + ".png")):
            print("%-22s missing" % name)
            continue
        r = check(name)
        rows.append(r)
        print("%-22s %7s %7s %4s %6d %8.1f %6s %6d %s" % (
            name, r["left_angle"], r["right_angle"], r["vertical_edges"],
            r["base_width"], r["width_deficit"], r["iou_greybox"],
            r["center_offset_x"], "PASS" if r["pass"] else "FAIL"))
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    n = sum(1 for r in rows if r["pass"])
    print("PASS %d / %d -> %s" % (n, len(rows), os.path.relpath(REPORT, ROOT)))


if __name__ == "__main__":
    main()
