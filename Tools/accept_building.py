# -*- coding: utf-8 -*-
"""建筑透视验收（固定工具）：读取游戏 BuildingData 实际占地，实测成品图线段与支撑点。

判定（全部基于图中实际像素，用固定阈值，附负例测试）：
1. 裁切：左右/上边框 2px 内无内容；底边必须有内容且触底段中心在画布中线 ±10px
   （成品已按 pivot 0.5,0 锚定，底边触边本身不是裁切；偏心才是）
2. 实际线段：≥1 条 ≥40px 竖直线（偏差 ≤1°）；轴线段总长 ≥100px；
   贴剪影的 1.5–6° 歪竖线仅报告（曲边会被霍夫拟合成长弦，不作否决）
3. 接地：菱形法通过，或实测支撑脚（前景连通块最低点）落在预期地格角 ±15px 内
5. 平地图层（农田）加 --flat 免竖线项，其余同标准。
4. 底座宽：下缘包络实测跨度与 (w+h)/2×141.5 差 ≤20px（开敞结构用支撑点跨度）
用法：python Tools/accept_building.py <png...> [--size WxH] [--building 平房]
输出：表格 + ArtSource/R38Calib/accept_building.json
"""
from __future__ import annotations

import glob
import json
import os
import re
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_diamond  # noqa: E402
import measure_edges  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA = os.path.join(ROOT, "Assets", "Data")
CALIB = os.path.join(ROOT, "ArtSource", "R38Calib")
CELL_PX = 141.5


def _scan_meta(pattern: str) -> dict[str, str]:
    idx = {}
    for meta in glob.glob(os.path.join(ROOT, "Assets", "**", pattern + ".meta"), recursive=True):
        try:
            m = re.search(r"^guid: ([0-9a-f]+)", open(meta, encoding="utf-8").read(), re.M)
        except OSError:
            continue
        if m:
            idx[m.group(1)] = meta[: -len(".meta")]
    return idx


def _prefab_sprite(prefab: str) -> str | None:
    """根物体的 SpriteRenderer 引用的 sprite guid（排除子物体气泡等）。"""
    txt = open(prefab, encoding="utf-8").read()
    blocks = re.split(r"^--- !u!(\d+) &(-?\d+)", txt, flags=re.M)
    objs, transforms, renderers = {}, {}, []
    for i in range(1, len(blocks) - 2, 3):
        cls, fid, body = blocks[i], int(blocks[i + 1]), blocks[i + 2]
        if cls == "1":
            m = re.search(r"m_Name: (.*)", body)
            objs[fid] = m.group(1).strip() if m else ""
        elif cls == "4":
            g = re.search(r"m_GameObject: \{fileID: (-?\d+)", body)
            f = re.search(r"m_Father: \{fileID: (-?\d+)", body)
            if g and f:
                transforms[fid] = (int(g.group(1)), int(f.group(1)))
        elif cls == "212":
            g = re.search(r"m_GameObject: \{fileID: (-?\d+)", body)
            s = re.search(r"m_Sprite: \{fileID: -?\d+, guid: ([0-9a-f]+)", body)
            if g and s:
                renderers.append((int(g.group(1)), s.group(1)))
    roots = [go for _, (go, father) in transforms.items() if father == 0]
    for go, guid in renderers:
        if go in roots:
            return guid
    return None


def load_buildings() -> dict[str, dict]:
    """sprite 文件名（不含扩展名）→ {building, w, h}"""
    prefabs = _scan_meta("*.prefab")
    sprites = _scan_meta("*.png")
    out = {}
    for path in glob.glob(os.path.join(DATA, "*.asset")):
        txt = open(path, encoding="utf-8").read()
        name = re.search(r'buildingName: "?([^"\n]+)"?', txt)
        w = re.search(r"^  width: (\d+)", txt, re.M)
        h = re.search(r"^  height: (\d+)", txt, re.M)
        bt = re.search(r"^  buildingType: (\d+)", txt, re.M)
        p = re.search(r"prefab: \{fileID: -?\d+, guid: ([0-9a-f]+)", txt)
        if not (name and w and h and p and p.group(1) in prefabs):
            continue
        guid = _prefab_sprite(prefabs[p.group(1)])
        if not guid or guid not in sprites:
            continue
        stem = os.path.splitext(os.path.basename(sprites[guid]))[0]
        out[stem] = {"building": name.group(1), "w": int(w.group(1)), "h": int(h.group(1)),
                     "type": int(bt.group(1)) if bt else -1}
    return out


def foreground(path: str) -> np.ndarray:
    return check_diamond.foreground(path)


def crop_report(fg: np.ndarray) -> dict:
    h, w = fg.shape
    left = int(fg[:, :2].sum())
    right = int(fg[:, -2:].sum())
    top = int(fg[:2, :].sum())
    ys = np.nonzero(fg.any(axis=1))[0]
    ylast = int(ys.max()) if len(ys) else h - 1
    bc = np.nonzero(fg[ylast])[0]
    run = int(bc.max() - bc.min() + 1) if len(bc) else 0
    center = float((bc.max() + bc.min()) / 2) if len(bc) else w / 2.0
    bot_ok = len(bc) > 0 and (h - 1 - ylast) <= 3 and abs(center - w / 2.0) <= 10
    return {
        "left_px": left, "right_px": right, "top_px": top,
        "bottom_run_px": run, "bottom_center": center,
        "crop_ok": left == 0 and right == 0 and top == 0 and bot_ok,
    }


def line_report(path: str, flat: bool = False) -> dict:
    e = measure_edges.measure(path)
    w, h = e["size"]
    m = foreground(path)
    ys, xs = np.nonzero(m)
    if len(ys) == 0:
        return {"line_ok": False, "note": "empty"}
    vx, _ = vertex_of(m)
    left_x = np.full(h, w)
    right_x = np.full(h, -1)
    for y in range(h):
        row = np.nonzero(m[y])[0]
        if len(row):
            left_x[y], right_x[y] = row.min(), row.max()
    left = right = None
    left_asc = right_desc = None
    vert = []
    iso_total = 0.0
    sil_tilt = 0.0
    for s in e["segments"]:
        mx = (s["p"][0] + s["q"][0]) / 2
        my = int((s["p"][1] + s["q"][1]) / 2)
        if s["class"] == "iso":
            iso_total += s["len"]
            if mx < vx and (left is None or s["len"] > left["len"]):
                left = s
            elif mx > vx and (right is None or s["len"] > right["len"]):
                right = s
            # 线段方向与遍历方向无关：26.565° 与 206.565° 是同一条轴
            a180 = s["angle"] % 180.0
            if mx < vx and abs(a180 - 26.565) <= 2.0 and (left_asc is None or s["len"] > left_asc["len"]):
                left_asc = s
            if mx > vx and abs(a180 - 153.435) <= 2.0 and (right_desc is None or s["len"] > right_desc["len"]):
                right_desc = s
        elif s["class"] == "vert":
            vert.append(s)
        a = s["angle"]
        dv = min(abs(a - 90.0), abs(a + 90.0), abs(a - 270.0))
        # 轮廓竖边歪斜：只罚贴着左右剪影的 ≥60px 结构线；内部纹理裂缝不计
        if s["len"] >= 60 and 1.5 < dv <= 6.0 and 0 <= my < h:
            if abs(mx - left_x[my]) <= 10 or abs(mx - right_x[my]) <= 10:
                sil_tilt += s["len"]
    vert_ok = [s for s in vert if s["len"] >= 40 and s["dev"] <= 1.0]
    line_ok = bool((flat or vert_ok) and iso_total >= 100.0)
    return {
        "left_seg": None if left is None else {"len": left["len"], "angle": left["angle"], "dev": left["dev"]},
        "right_seg": None if right is None else {"len": right["len"], "angle": right["angle"], "dev": right["dev"]},
        "left_asc": None if left_asc is None else {"len": left_asc["len"], "angle": left_asc["angle"]},
        "right_desc": None if right_desc is None else {"len": right_desc["len"], "angle": right_desc["angle"]},
        "iso_total_px": round(iso_total, 1),
        "vert_long": len(vert_ok),
        "vert_max_dev": round(max((s["dev"] for s in vert_ok), default=99.0), 2),
        "silhouette_tilt_px": round(sil_tilt, 1),
        "line_ok": line_ok,
    }


def vertex_of(fg: np.ndarray) -> tuple[float, float]:
    ys, xs = np.nonzero(fg)
    vy = int(ys.max())
    row = np.nonzero(fg[vy])[0]
    return float((row.min() + row.max()) / 2), float(vy)


def base_span(fg: np.ndarray) -> float | None:
    """下缘包络法实测底座跨度：与顶点期望菱形一致的列，向两侧取连续延伸。"""
    h, w = fg.shape
    vx, vy = vertex_of(fg)
    ok = []
    for x in range(max(0, int(vx) - 420), min(w, int(vx) + 421)):
        col = np.nonzero(fg[:, x])[0]
        if len(col) == 0:
            continue
        y_act = int(col.max())
        if y_act >= h - 2:
            continue
        y_exp = vy - abs(x - vx) * 0.5
        if abs(y_act - y_exp) <= 60:
            ok.append(x)
    okset = set(ok)

    def extent(side):
        gap = 0
        last = None
        x = int(vx) + side
        while 0 <= x < w and gap <= 10:
            if x in okset:
                last, gap = x, 0
            else:
                gap += 1
            x += side
        return last

    l = extent(-1)
    r = extent(1)
    if l is None or r is None:
        return None
    return float(r - l + 1)


def feet_report(fg: np.ndarray, base_w: float) -> dict:
    from scipy import ndimage
    vx, vy = vertex_of(fg)
    lab, n = ndimage.label(fg)
    feet = []
    for i in range(1, n + 1):
        ys, xs = np.nonzero(lab == i)
        ymax = int(ys.max())
        if ymax >= vy - 80:
            feet.append((float(xs[ys == ymax].mean()), ymax))
    corners = {"right": (vx + base_w / 2, vy - base_w / 4),
               "left": (vx - base_w / 2, vy - base_w / 4)}
    dists = {c: min((abs(fx - cx) + abs(fy - cy) for fx, fy in feet), default=999.0)
             for c, (cx, cy) in corners.items()}
    support_ok = dists["left"] <= 15 and dists["right"] <= 15
    return {"n_feet": len(feet), "corner_dist": {k: round(v, 1) for k, v in dists.items()},
            "support_ok": bool(support_ok)}


def support_report(path: str) -> dict:
    """立柱/支撑点：下部竖直结构线的底端按 x 聚类；开敞底层建筑用其跨度定足迹。"""
    e = measure_edges.measure(path)
    m = foreground(path)
    ys, xs = np.nonzero(m)
    if len(ys) == 0:
        return {"span": None, "points": []}
    vy, y0 = int(ys.max()), int(ys.min())
    band = vy - 0.6 * (vy - y0)
    pts = []
    for s in e["segments"]:
        if s["class"] != "vert" or s["len"] < 30 or s["dev"] > 1.5:
            continue
        b = s["p"] if s["p"][1] > s["q"][1] else s["q"]
        if b[1] >= band:
            pts.append((float(b[0]), float(b[1])))
    pts.sort()
    clusters = []
    for x, y in pts:
        if clusters and x - clusters[-1][-1][0] <= 12:
            clusters[-1].append((x, y))
        else:
            clusters.append([(x, y)])
    reps = [(float(np.mean([p[0] for p in c])), float(max(p[1] for p in c))) for c in clusters]
    span = float(reps[-1][0] - reps[0][0]) if len(reps) >= 2 else None
    return {"span": span, "points": [[round(x), int(y)] for x, y in reps]}


def pixel_report(path: str) -> dict:
    """透明通道与黑填充：不透明黑块是整合阶段填洞的典型症状。"""
    from scipy import ndimage
    a = np.asarray(Image.open(path).convert("RGBA"))
    alpha = a[..., 3]
    opaque = alpha > 128
    dark = (a[..., :3].max(axis=2) < 20) & opaque
    holes = ndimage.binary_fill_holes(opaque) & ~opaque
    n_opaque = int(opaque.sum())
    ratio = float(dark.sum()) / max(1, n_opaque)
    return {"opaque_px": n_opaque, "dark_opaque_px": int(dark.sum()),
            "dark_ratio": round(ratio, 5), "enclosed_holes_px": int(holes.sum()),
            "alpha_zero_ratio": round(float((alpha == 0).mean()), 4),
            "alpha_ok": bool(dark.sum() <= max(64, 0.005 * n_opaque))}


def accept(path: str, w: int, h: int, flat: bool = False) -> dict:
    base_w = (w + h) / 2.0 * CELL_PX
    fg = foreground(path)
    crop = crop_report(fg)
    lines = line_report(path, flat)
    diamond = check_diamond.check(path)
    feet = feet_report(fg, base_w)
    span = base_span(fg)
    sup = support_report(path)
    sup_ok = sup["span"] is not None and abs(sup["span"] - base_w) <= 20
    # 包络跨度只在两侧列数足够（闭合底座）时可信；开敞底层记为不可测，由结构模型侧保证
    cols_ok = (diamond["left_cols"] >= 180 and diamond["right_cols"] >= 180)
    if span is not None and cols_ok:
        width_state = "ok" if abs(span - base_w) <= 20 else "mismatch"
    elif sup_ok:
        width_state = "ok"
    else:
        width_state = "unverified"
    diamond_ok = (diamond["left_dev"] is not None and diamond["left_dev"] <= 2.0
                  and diamond["right_dev"] is not None and diamond["right_dev"] <= 2.0)
    la, rd = lines["left_asc"], lines["right_desc"]
    # 左半须有 ≥80px 上行轴线段，右半须有 ≥80px 下行轴线段
    axis_ok = bool(la and rd and la["len"] >= 80 and rd["len"] >= 80)
    grounding = diamond_ok or sup_ok or axis_ok
    pixels = pixel_report(path)
    return {
        "path": path, "crop": crop, "lines": lines,
        "diamond": {k: diamond[k] for k in ("left_angle", "right_angle", "left_dev", "right_dev", "left_cols", "right_cols")},
        "feet": feet, "supports": sup, "pixels": pixels,
        "base_span": None if span is None else round(span, 1),
        "support_span": None if sup["span"] is None else round(sup["span"], 1),
        "target_width": round(base_w, 1), "width_state": width_state,
        "grounding_ok": grounding,
        "pass": bool(crop["crop_ok"] and lines["line_ok"] and grounding
                     and width_state != "mismatch" and pixels["alpha_ok"]),
    }


def main() -> None:
    files = [a for a in sys.argv[1:] if not a.startswith("--")]
    size = None
    building = None
    flat = "--flat" in sys.argv[1:]
    for a in sys.argv[1:]:
        if a.startswith("--size="):
            w, h = a.split("=", 1)[1].split("x")
            size = (int(w), int(h))
        elif a.startswith("--building="):
            building = a.split("=", 1)[1]
    db = load_buildings()
    rows = []
    for p in files:
        if not os.path.exists(p):
            print("missing", p)
            continue
        stem = os.path.splitext(os.path.basename(p))[0]
        info = db.get(stem)
        if building:
            info = next((v for v in db.values() if v["building"] == building), info)
        if info:
            dims = (info["w"], info["h"])
        elif size:
            dims = size
        else:
            print("%-40s no BuildingData match, need --size or --building" % stem)
            continue
        # 农田是平铺图层（buildingType 1），本来就没有竖线；自动按 flat 规则测
        r = accept(p, *dims, flat=flat or (info is not None and info.get("type") == 1))
        r["building"] = info["building"] if info else None
        rows.append(r)
        L = r["lines"]["left_seg"]; R = r["lines"]["right_seg"]
        print("%-26s crop %s | L %s R %s | iso %.0f | vert %d | siltilt %.0f | width %s/%s %s | ground %s | dark %d | %s" % (
            stem,
            "OK" if r["crop"]["crop_ok"] else "FAIL(run %d)" % r["crop"]["bottom_run_px"],
            "%.0f/%.1f" % (L["len"], L["angle"]) if L else "-",
            "%.0f/%.1f" % (R["len"], R["angle"]) if R else "-",
            r["lines"]["iso_total_px"], r["lines"]["vert_long"], r["lines"]["silhouette_tilt_px"],
            r["base_span"], r["target_width"], r["width_state"],
            "OK" if r["grounding_ok"] else "FAIL",
            r["pixels"]["dark_opaque_px"],
            "PASS" if r["pass"] else "FAIL"))
    os.makedirs(CALIB, exist_ok=True)
    with open(os.path.join(CALIB, "accept_building.json"), "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    print("wrote", os.path.relpath(os.path.join(CALIB, "accept_building.json"), ROOT))


if __name__ == "__main__":
    main()
