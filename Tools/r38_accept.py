# -*- coding: utf-8 -*-
"""Round 38 验收汇总：集成稿 → 底座角 / 竖直实测边 / 底座宽 / 灰模剪影 IoU（仅筛选）。

判定规则（对应验收表）：
- 底座两轴角 26.565/153.435 ±2°（下包络斜率，verify_iso）
- 竖直结构边：measure_edges 实测线段中存在 ≥40px、偏差 ≤1° 的竖直线段
- 底座宽：按建筑实际占地，4×4 → 566px（±20）
- IoU 只用于候选稿筛选，不作为透视判定
用法：python Tools/r38_accept.py [name...]   默认 ArtSource/R38Out 全部
输出：对齐表格 + ArtSource/R38Calib/acceptance.json + 逐栋 *_edges.png 标注
"""
from __future__ import annotations

import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import calibrate_r38  # noqa: E402
import measure_edges  # noqa: E402
import verify_iso  # noqa: E402

ROOT = verify_iso.ROOT
OUT = os.path.join(ROOT, "ArtSource", "R38Out")
GREY = os.path.join(ROOT, "ArtSource", "R38Greybox")
REPORT = os.path.join(ROOT, "ArtSource", "R38Calib", "acceptance.json")

# 实际占地（Assets/Data 审计 2026-12-06）：本表 14 个精灵均为 4×4 格
FOOTPRINT = {
    "Resident_01_final": 4, "Resident_02_final": 4, "Resident_03_final": 4,
    "Resident_04_final": 4, "Resident_05_final": 4, "Resident_07_final": 4,
    "Shop_1": 4, "Shop_2": 4, "Shop_3": 4, "Shop_4": 4, "Shop_5": 4, "Shop_6": 4,
    "Farmland_00_final": 4, "Tower": 4,
}
CELL_PX = 141.5  # 1 格 2:1 菱形屏幕宽（0.2×√2×500）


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
    target = FOOTPRINT[name] * CELL_PX
    v = verify_iso.analyze(path)
    c = calibrate_r38.calibrate(path)
    e = measure_edges.measure(path)
    vert_long = [s for s in e["vert"] if s["len"] >= 40]
    width_ok = abs(c["base_width"] - target) <= 20
    vert_ok = len(vert_long) > 0
    j = iou(sil(path), sil(grey)) if os.path.exists(grey) else None
    return {
        "name": name,
        "left_angle": v.get("left_angle"),
        "right_angle": v.get("right_angle"),
        "base_pass": bool(v.get("pass")),
        "vertical_segments": len(vert_long),
        "vertical_max_dev": round(max((s["dev"] for s in vert_long), default=99.0), 2),
        "vertical_pass": vert_ok,
        "base_width": c["base_width"],
        "target_width": target,
        "width_deficit": round(c["base_width"] - target, 1),
        "center_offset_x": c["center_offset_x"],
        "iou_screening_only": None if j is None else round(j, 3),
        "iso_segments": len(e["iso"]),
        "pass": bool(v.get("pass") and vert_ok and width_ok),
    }


def main() -> None:
    names = sys.argv[1:] or sorted(os.path.splitext(f)[0] for f in os.listdir(OUT) if f.endswith(".png"))
    rows = []
    print("%-22s %7s %7s %4s %6s %7s %6s %6s %s" % (
        "name", "L", "R", "vert", "vdev", "baseW", "iou", "offX", "verdict"))
    for name in names:
        if name not in FOOTPRINT:
            print("%-22s not a target building" % name)
            continue
        if not os.path.exists(os.path.join(OUT, name + ".png")):
            print("%-22s missing" % name)
            continue
        r = check(name)
        rows.append(r)
        print("%-22s %7s %7s %4d %6.2f %7d %6s %6d %s" % (
            name, r["left_angle"], r["right_angle"], r["vertical_segments"],
            r["vertical_max_dev"], r["base_width"], r["iou_screening_only"],
            r["center_offset_x"], "PASS" if r["pass"] else "FAIL"))
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    n = sum(1 for r in rows if r["pass"])
    print("PASS %d / %d -> %s" % (n, len(rows), os.path.relpath(REPORT, ROOT)))


if __name__ == "__main__":
    main()
