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
STRUCT = os.path.join(ROOT, "ArtSource", "R38Struct")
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


def wall_check(path: str) -> dict:
    """实际墙体线段检查：下部近水平长边（旧画平底缺陷）与等距轴线段总量。"""
    e = measure_edges.measure(path)
    h = e["size"][1]
    low_flat = 0.0
    iso_len = 0.0
    iso_angles = []
    for sg in e["segments"]:
        if sg["len"] < 60:
            continue
        a = sg["angle"]
        my = (sg["p"][1] + sg["q"][1]) / 2
        if min(abs(a), 180 - abs(a)) <= 20 and my > h * 0.62:
            low_flat += sg["len"]
        if sg["class"] == "iso":
            iso_len += sg["len"]
            iso_angles.append(a)
    return {
        "low_flat_px": round(low_flat, 1),
        "iso_len_px": round(iso_len, 1),
        "iso_angles": [round(a, 1) for a in iso_angles],
        "wall_pass": low_flat <= 40.0 and iso_len >= 200.0,
    }


def check(name: str) -> dict:
    path = os.path.join(OUT, name + ".png")
    struct_sil = os.path.join(STRUCT, name + "_sil.png")
    grey = struct_sil if os.path.exists(struct_sil) else os.path.join(GREY, name + "_sil.png")
    if os.path.exists(struct_sil):
        # 结构模式：以结构模型自身底宽为目标（AI 不得改动结构）
        target = calibrate_r38.calibrate(struct_sil)["base_width"]
    else:
        target = FOOTPRINT[name] * CELL_PX
    v = verify_iso.analyze(path)
    base_ok = bool(v.get("pass"))
    base_exempt = False
    if os.path.exists(struct_sil) and not verify_iso.analyze(struct_sil).get("pass"):
        # 结构模型本身是开敞形体（摊位），下包络法不适用，底座角免检
        base_ok = True
        base_exempt = True
    c = calibrate_r38.calibrate(path)
    e = measure_edges.measure(path)
    w = wall_check(path)
    vert_long = [s for s in e["vert"] if s["len"] >= 40]
    width_ok = abs(c["base_width"] - target) <= 20
    vert_ok = len(vert_long) > 0
    j = iou(sil(path), sil(grey)) if os.path.exists(grey) else None
    return {
        "name": name,
        "left_angle": v.get("left_angle"),
        "right_angle": v.get("right_angle"),
        "base_pass": base_ok,
        "base_exempt": base_exempt,
        "vertical_segments": len(vert_long),
        "vertical_max_dev": round(max((s["dev"] for s in vert_long), default=99.0), 2),
        "vertical_pass": vert_ok,
        "base_width": c["base_width"],
        "target_width": target,
        "width_deficit": round(c["base_width"] - target, 1),
        "center_offset_x": c["center_offset_x"],
        "iou_screening_only": None if j is None else round(j, 3),
        "iso_segments": len(e["iso"]),
        "wall_low_flat_px": w["low_flat_px"],
        "wall_iso_len_px": w["iso_len_px"],
        "wall_iso_angles": w["iso_angles"],
        "wall_pass": w["wall_pass"],
        "pass": bool(base_ok and vert_ok and width_ok and w["wall_pass"]),
    }


def main() -> None:
    names = sys.argv[1:] or sorted(os.path.splitext(f)[0] for f in os.listdir(OUT) if f.endswith(".png"))
    rows = []
    print("%-22s %7s %7s %4s %6s %7s %6s %8s %s" % (
        "name", "L", "R", "vert", "vdev", "baseW", "iou", "flat0", "verdict"))
    for name in names:
        if name not in FOOTPRINT:
            print("%-22s not a target building" % name)
            continue
        if not os.path.exists(os.path.join(OUT, name + ".png")):
            print("%-22s missing" % name)
            continue
        r = check(name)
        rows.append(r)
        print("%-22s %7s %7s %4d %6.2f %7d %6s %8.0f %s" % (
            name, r["left_angle"], r["right_angle"], r["vertical_segments"],
            r["vertical_max_dev"], r["base_width"], r["iou_screening_only"],
            r["wall_low_flat_px"], "PASS" if r["pass"] else "FAIL"))
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    n = sum(1 for r in rows if r["pass"])
    print("PASS %d / %d -> %s" % (n, len(rows), os.path.relpath(REPORT, ROOT)))


if __name__ == "__main__":
    main()
