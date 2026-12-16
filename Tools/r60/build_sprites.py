# -*- coding: utf-8 -*-
"""R60 16 款资产：底面拟合 -> 分区垂直场（铺地/墙脚/门槛/保护盒）-> 打包 o0/o1 -> 图标与检查图。"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from artlib import (HALF_SLOPE, fit_line_ransac, pack_sprite, resize_rgba_premultiplied,
                     smooth_boundary, bottom_boundary, solve_field, warp_vertical)
from config import (ANCHOR, ASSETS, HALF_CELL_PX, ICONS, OUT, PREV, SPR, WORK, GRID_ANGLE)
from features import SHOP_FEATURES, STALL_FEATURES

FONT = "C:/Windows/Fonts/msyhbd.ttc"
WALL_BAND = 16.0
TH_BAND = 14.0
BASE_BAND = 28.0


def line_params(p0, p1):
    k = (p1[1] - p0[1]) / (p1[0] - p0[0])
    b = p0[1] - k * p0[0]
    return k, b, min(p0[0], p1[0]), max(p0[0], p1[0])


def detect_segments(clean):
    gray = cv2.cvtColor(clean[..., :3], cv2.COLOR_RGB2GRAY)
    lsd = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    lines = lsd.detect(gray)[0]
    segs = []
    if lines is None:
        return segs
    for l in lines[:, 0]:
        x0, y0, x1, y1 = map(float, l)
        if x0 > x1:
            x0, y0, x1, y1 = x1, y1, x0, y0
        L = math.hypot(x1 - x0, y1 - y0)
        if L < 45:
            continue
        ang = math.degrees(math.atan2(y1 - y0, x1 - x0))
        segs.append(dict(x0=x0, y0=y0, x1=x1, y1=y1, len=L, ang=ang))
    return segs


def snap_line(rough, fam, segs, max_vdist=20.0, max_dang=14.0):
    k_r, b_r, x0, x1 = line_params(rough["p0"], rough["p1"])
    ang_r = math.degrees(math.atan(k_r))
    best = None
    for s in segs:
        if s["len"] < 50:
            continue
        if fam == "L" and not (12 <= s["ang"] <= 45):
            continue
        if fam == "R" and not (-45 <= s["ang"] <= -12):
            continue
        if abs(s["ang"] - ang_r) > max_dang:
            continue
        d0 = abs(s["y0"] - (k_r * s["x0"] + b_r))
        d1 = abs(s["y1"] - (k_r * s["x1"] + b_r))
        if max(d0, d1) > max_vdist:
            continue
        ov = min(x1, s["x1"]) - max(x0, s["x0"])
        if ov < max(28.0, 0.25 * min(s["len"], x1 - x0)):
            continue
        score = s["len"] - 3.0 * 0.5 * (d0 + d1)
        if best is None or score > best[0]:
            best = (score, s)
    out = {"p0": tuple(rough["p0"]), "p1": tuple(rough["p1"]), "snapped": False}
    if best is not None:
        s = best[1]
        k_s = (s["y1"] - s["y0"]) / (s["x1"] - s["x0"])
        b_s = s["y0"] - k_s * s["x0"]
        a = max(min(x0, s["x0"]) - 10, min(s["x0"], x1 + 10))
        c = min(max(x1, s["x1"]) + 10, max(s["x1"], x0 - 10))
        a = max(s["x0"] - 10, min(a, s["x1"]))
        c = min(s["x1"] + 10, max(c, s["x0"]))
        if c - a < 30:
            a, c = s["x0"], s["x1"]
        out = {"p0": (a, k_s * a + b_s), "p1": (c, k_s * c + b_s), "snapped": True,
               "angle": math.degrees(math.atan(k_s)), "len": s["len"]}
    k, b, a, c = line_params(out["p0"], out["p1"])
    out["k"], out["b"], out["x0"], out["x1"] = k, b, a, c
    out["rough_angle"] = ang_r
    out["angle"] = math.degrees(math.atan(k))
    return out


def line_delta(line, fam_slope, xs):
    """目标斜率线与实测线的垂直位移 d(x)。"""
    x0, x1 = line["x0"], line["x1"]
    xm = 0.5 * (x0 + x1)
    ym = line["k"] * xm + line["b"]
    y_t = ym + fam_slope * (xs - xm)
    return y_t - (line["k"] * xs + line["b"])


def build_field(key, clean, base, gray_segs):
    H, W = clean.shape[:2]
    alpha = clean[..., 3]
    geom = base[key]
    ax, ay, kl, kr, lx, rx = geom["ax"], geom["ay"], geom["kl"], geom["kr"], geom["lx"], geom["rx"]
    xs = np.arange(W, dtype=np.float64)
    yy = np.arange(H, dtype=np.float64)[:, None]
    y_old = np.where(xs <= ax, ay + kl * (xs - ax), ay + kr * (xs - ax))
    y_tgt = ay - HALF_SLOPE * np.abs(xs - ax)
    d_edge = np.clip(y_tgt - y_old, -100.0, 140.0)
    # 铺地外底边按实际 alpha 底边逐列钉到目标网格边（保留原拟合线供其余约束）
    b_act = smooth_boundary(bottom_boundary(alpha, 128), 2)
    b_use = np.where(b_act >= 0, np.clip(b_act, 0, H - 1), y_old)
    d_base = np.clip(y_tgt - b_use, -120.0, 160.0)

    info = {"key": key, "lines": {}, "snap": {}}
    a = ASSETS[key]
    if a["kind"] == "stall":
        f = STALL_FEATURES[key]
        rim = float(f["rim_band"])
        house_dy = 0.0
        rigid = (alpha >= 40) & (yy <= (y_old[None, :] - rim))
        cons = [{"mask": rigid, "val": house_dy}]
        info["stall"] = {"rim_band": rim}
    else:
        f = SHOP_FEATURES[key]
        gap = float(f["house_gap"])
        house_dy = float(np.median(d_edge[(xs >= lx) & (xs <= rx)]))
        # 墙脚线（可吸附 LSD）
        lines = {}
        for side, fam in (("wall_left", "L"), ("wall_right", "R")):
            w = f[side]
            ln = snap_line(w, fam, gray_segs)
            ln["pin"] = bool(w["pin"])
            ln["fam"] = fam
            lines[side] = ln
        th = None
        if f.get("threshold"):
            th = snap_line(f["threshold"], f["threshold"]["fam"], gray_segs)
            th["fam"] = f["threshold"]["fam"]
        # 刚性分界线（两墙脚线交会）
        ll, rr = lines["wall_left"], lines["wall_right"]
        denom = ll["k"] - rr["k"]
        xf = (rr["b"] - ll["b"]) / denom if abs(denom) > 1e-6 else ax
        xf = float(np.clip(xf, min(ll["x0"], rr["x0"]) - 40, max(ll["x1"], rr["x1"]) + 40))
        y_prof = np.where(xs <= xf, ll["k"] * xs + ll["b"], rr["k"] * xs + rr["b"])
        rigid = (alpha >= 40) & (yy <= (y_prof[None, :] - gap))
        cons = [{"mask": rigid, "val": house_dy}]
        for side in ("wall_left", "wall_right"):
            ln = lines[side]
            if not ln["pin"]:
                continue
            s = HALF_SLOPE if ln["fam"] == "L" else -HALF_SLOPE
            d = line_delta(ln, s, xs)
            y_w = ln["k"] * xs + ln["b"]
            m = ((xs >= ln["x0"] - 2) & (xs <= ln["x1"] + 2) &
                 (np.abs(yy - y_w[None, :]) <= WALL_BAND))
            cons.append({"mask": m, "val": np.broadcast_to(d[None, :], (H, W))})
        if th is not None:
            s = HALF_SLOPE if th["fam"] == "L" else -HALF_SLOPE
            d = line_delta(th, s, xs)
            y_t = th["k"] * xs + th["b"]
            m = ((xs >= th["x0"] - 2) & (xs <= th["x1"] + 2) &
                 (np.abs(yy - y_t[None, :]) <= TH_BAND))
            cons.append({"mask": m, "val": np.broadcast_to(d[None, :], (H, W))})
            info["threshold"] = {"p0": [round(v, 1) for v in th["p0"]], "p1": [round(v, 1) for v in th["p1"]],
                                 "angle": round(th["angle"], 3), "snapped": th["snapped"], "fam": th["fam"]}
        info["lines"] = {k: {"p0": [round(v, 1) for v in ln["p0"]], "p1": [round(v, 1) for v in ln["p1"]],
                             "angle": round(ln["angle"], 3), "rough_angle": round(ln["rough_angle"], 3),
                             "snapped": ln["snapped"], "pin": ln["pin"], "fam": ln["fam"]} for k, ln in lines.items()}
        info["house_dy"] = round(house_dy, 2)
        info["xf"] = round(xf, 1)
        info["y_prof"] = y_prof
        info["protect_cfg"] = f.get("protect", [])
        info["notes"] = f.get("notes", "")

    base_mask = ((xs >= lx - 4) & (xs <= rx + 4) &
                 (yy >= (b_use[None, :] - BASE_BAND)) & (yy <= (b_use[None, :] + 8.0)))
    base_c = {"mask": base_mask, "val": np.broadcast_to(d_base[None, :], (H, W))}

    if a["kind"] == "shop":
        pre = list(cons) + [base_c]
        D_pre = solve_field(W, H, pre)
        prots = []
        for p in info["protect_cfg"]:
            bx0, by0, bx1, by1 = p["box"]
            cx, cy = p.get("contact", ((bx0 + bx1) // 2, by1 - 4))
            cx = int(np.clip(cx, 4, W - 5)); cy = int(np.clip(cy, 4, H - 5))
            val = float(np.median(D_pre[cy - 3:cy + 4, cx - 8:cx + 9]))
            m = np.zeros((H, W), bool)
            m[max(0, by0):min(H, by1), max(0, bx0):min(W, bx1)] = True
            cons.append({"mask": m, "val": val})
            prots.append({"box": list(p["box"]), "contact": [cx, cy], "D": round(val, 2)})
        info["protect"] = prots
        if prots:
            new_dy = 0.5 * house_dy + 0.5 * float(np.mean([p["D"] for p in prots]))
            house_dy = float(new_dy)
            cons[0]["val"] = house_dy
            info["house_dy"] = round(house_dy, 2)
    cons.append(base_c)
    if "y_prof" in info:
        info.pop("y_prof")
    D = solve_field(W, H, cons)
    info["D"] = {"min": round(float(D.min()), 2), "max": round(float(D.max()), 2),
                 "house_dy": round(float(info.get("house_dy", 0.0)), 2),
                 "d_edge_l": round(float(d_edge[lx]), 2), "d_edge_r": round(float(d_edge[rx]), 2)}
    return D, info, lines if a["kind"] == "shop" else None, (th if a["kind"] == "shop" else None)


def measure_packed(alpha, cells):
    w, h = cells
    bot = smooth_boundary(bottom_boundary(alpha, 128), 2)
    H, W = alpha.shape
    xs = np.arange(W)
    valid = bot >= 0
    ymax = float(bot[valid].max())
    tip = xs[valid & (bot >= ymax - 2.0)]
    fx = float(np.median(tip))
    span = w * HALF_CELL_PX
    wl = [(max(0, fx - span * 0.88), fx - 18)]
    wr = [(fx + 18, min(W - 1, fx + span * 0.88))]
    fl = fit_line_ransac(xs, bot, wl, tol=2.5, seed=7)
    fr = fit_line_ransac(xs, bot, wr, tol=2.5, seed=9)
    if fl is None or fr is None:
        return None
    kl, bl = fl[0], fl[1]
    kr, br = fr[0], fr[1]
    ax = (br - bl) / (kl - kr)
    ay = kl * ax + bl
    angL = math.degrees(math.atan(kl))
    angR = math.degrees(math.atan(-kr))
    dx = ax - ANCHOR[0]
    dy = ay - ANCHOR[1]
    dgx = 0.5 * (dx / HALF_CELL_PX - dy / (HALF_CELL_PX * 0.5))
    dgy = 0.5 * (-dx / HALF_CELL_PX - dy / (HALF_CELL_PX * 0.5))
    # 底边水平外延（格）
    yb = bot[valid]
    lx = float(xs[valid].min()); rx = float(xs[valid].max())
    # 用拟合线求与底边重合端点
    m_l = valid & (xs < ax) & (np.abs(bot - (kl * xs + bl)) <= 6)
    m_r = valid & (xs > ax) & (np.abs(bot - (kr * xs + br)) <= 6)
    lx_fit = float(xs[m_l].min()) if m_l.any() else lx
    rx_fit = float(xs[m_r].max()) if m_r.any() else rx
    return {
        "angL": round(angL, 4), "angR": round(angR, 4),
        "errL": round(angL - GRID_ANGLE, 4), "errR": round(angR - GRID_ANGLE, 4),
        "front": [round(ax, 2), round(ay, 2)],
        "anchor_err_cells": [round(dgx, 4), round(dgy, 4)],
        "anchor_err_norm": round(math.hypot(dgx, dgy), 4),
        "ext_left_cells": round((ax - lx_fit) / HALF_CELL_PX, 3),
        "ext_right_cells": round((rx_fit - ax) / HALF_CELL_PX, 3),
        "ext_px": [round(ax - lx_fit, 1), round(rx_fit - ax, 1)],
    }


def make_icon(spr, dst, size=256):
    bb = spr.getbbox()
    crop = spr.crop(bb)
    s = (size - 8) / float(max(crop.width, crop.height))
    nw, nh = max(1, round(crop.width * s)), max(1, round(crop.height * s))
    rs = resize_rgba_premultiplied(crop, (nw, nh))
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.alpha_composite(rs, ((size - nw) // 2, (size - nh) // 2))
    out.save(dst)


def mirror_restore(arr, key, meta):
    """镜像后的 o1：按 MIRROR_RESTORE 配置还原不应反转的细节（如 08 钟面）。"""
    m = arr[:, ::-1].copy()
    for item in meta.get("mirror_restore", []):
        cx, cy, rx, ry = item["center"][0], item["center"][1], item["radii"][0], item["radii"][1]
        H, W = arr.shape[:2]
        tx = W - 1 - cx
        out = m
        x0 = int(max(0, math.floor(min(cx, tx) - rx - 4)))
        x1 = int(min(W, math.ceil(max(cx, tx) + rx + 5)))
        y0 = int(max(0, math.floor(cy - ry - 4)))
        y1 = int(min(H, math.ceil(cy + ry + 5)))
        yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        dx = (xx - tx) / rx
        dy = (yy - cy) / ry
        r = np.sqrt(dx * dx + dy * dy)
        edge_px = (1.0 - r) * min(rx, ry)
        w = np.clip(edge_px / 3.0, 0, 1)
        w = w * w * (3 - 2 * w)
        sx = np.clip(np.round(xx - tx + cx).astype(int), 0, W - 1)
        sy = np.clip(np.round(yy).astype(int), 0, H - 1)
        src = arr[sy, sx].astype(np.float32)
        dst = out[y0:y1, x0:x1].astype(np.float32)
        a_src = (src[..., 3:4] / 255.0) * w[..., None]
        a_dst = dst[..., 3:4] / 255.0
        a_out = a_src + a_dst * (1 - a_src)
        rgb = (src[..., :3] * a_src + dst[..., :3] * (a_dst * (1 - a_src))) / np.maximum(a_out, 1e-5)
        dst[..., :3] = np.clip(rgb, 0, 255)
        dst[..., 3:4] = np.clip(a_out * 255.0, 0, 255)
        out[y0:y1, x0:x1] = dst.round().astype(np.uint8)
    return m


def main():
    base = json.load(open(OUT / "base_src.json", encoding="utf-8"))
    meta = {}
    for key in sorted(ASSETS):
        a = ASSETS[key]
        clean = np.asarray(Image.open(WORK / "clean" / f"{key}_clean.png").convert("RGBA"))
        H, W = clean.shape[:2]
        segs = detect_segments(clean)
        D, info, lines, th = build_field(key, clean, base, segs)
        warped = warp_vertical(clean, D)
        Image.fromarray(warped, "RGBA").save(OUT / f"{key}_warped.png")
        geom = base[key]
        anchor = (geom["ax"], geom["ay"])
        slab_w = geom["rx"] - geom["lx"]
        warped_img = Image.fromarray(warped, "RGBA")
        spr, pack_meta = pack_sprite(warped_img, anchor, slab_w, a["cells"], SPR / f"{a['tag']}_o0.png")
        meas = measure_packed(np.asarray(spr)[..., 3], a["cells"])
        if meas is not None:
            dx = meas["front"][0] - ANCHOR[0]
            dy = meas["front"][1] - ANCHOR[1]
            if abs(dx) > 0.05 or abs(dy) > 0.05:
                sc = pack_meta["scale"]
                anchor2 = (anchor[0] + dx / sc, anchor[1] + dy / sc)
                spr, pack_meta = pack_sprite(warped_img, anchor2, slab_w, a["cells"], SPR / f"{a['tag']}_o0.png")
                pack_meta["anchor_adjust_src"] = [round(dx / sc, 2), round(dy / sc, 2)]
                meas = measure_packed(np.asarray(spr)[..., 3], a["cells"])
        o0 = np.asarray(spr)
        # 源图特征快照
        src_meas = {"angL": geom["angL"], "angR": geom["angR"], "ax": geom["ax"], "ay": geom["ay"],
                    "ext": [geom["lx"], geom["rx"]]}
        for k, v in info["lines"].items():
            info["lines"][k]["dev_source"] = round(v["angle"] - GRID_ANGLE, 3) if v["fam"] == "L" else round(-v["angle"] - GRID_ANGLE, 3)
        if th is not None:
            dev = th["angle"] - GRID_ANGLE if th["fam"] == "L" else -th["angle"] - GRID_ANGLE
            info["threshold"]["dev_source"] = round(dev, 3)
        e = {"key": key, "tag": a["tag"], "short": a["short"], "kind": a["kind"], "cells": list(a["cells"]),
             "display": a["display"], "pack": pack_meta, "src": src_meas, "meas": meas, **info}
        meta[key] = e
        # 镜像朝向 o1（暂存；钟面等细节在下一脚本还原）
        Image.fromarray(mirror_restore(o0, key, {"mirror_restore": []}), "RGBA").save(SPR / f"{a['tag']}_o1.png")
        make_icon(spr, ICONS / f"{a['tag']}.png")
        print(key, a["short"], "cells", a["cells"], "pack", pack_meta["scale"],
              "err", (meas["errL"], meas["errR"]) if meas else None,
              "anchor", meas["anchor_err_norm"] if meas else None,
              "ext", (meas["ext_left_cells"], meas["ext_right_cells"]) if meas else None,
              "lines", {k: (v["snapped"], round(v["dev_source"], 2)) for k, v in info["lines"].items()},
              "th", (info.get("threshold", {}).get("snapped"), info.get("threshold", {}).get("dev_source")),
              "prot", len(info.get("protect", [])))
    (OUT / "r60_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    # 检查图：每款 原图约束 | 结果+网格
    make_check_sheets(meta, base, lines_by_key=None)


def make_check_sheets(meta, base, lines_by_key=None):
    font = ImageFont.truetype(FONT, 15)
    for key in sorted(ASSETS):
        a = ASSETS[key]
        clean = Image.open(WORK / "clean" / f"{key}_clean.png").convert("RGBA")
        bg = Image.new("RGBA", clean.size, (120, 150, 110, 255))
        comp = Image.alpha_composite(bg, clean).convert("RGB")
        d = ImageDraw.Draw(comp)
        info = meta[key]
        for k, ln in info.get("lines", {}).items():
            col = (255, 230, 0) if ln["pin"] else (180, 180, 255)
            d.line([tuple(ln["p0"]), tuple(ln["p1"])], fill=col, width=3)
        if info.get("threshold"):
            t = info["threshold"]
            d.line([tuple(t["p0"]), tuple(t["p1"])], fill=(255, 80, 200), width=3)
        for p in info.get("protect", []):
            d.rectangle(p["box"], outline=(0, 220, 255), width=3)
        g = base[key]
        xs = range(g["lx"], g["rx"], 8)
        d.line([(x, g["ay"] + g["kl"] * (x - g["ax"]) if x <= g["ax"] else g["ay"] + g["kr"] * (x - g["ax"])) for x in xs],
               fill=(0, 255, 80), width=2)
        comp = comp.crop((0, 380, 1254, 1254)).resize((700, 487), Image.Resampling.LANCZOS)
        spr = Image.open(SPR / f"{a['tag']}_o0.png").convert("RGBA")
        bg2 = Image.new("RGBA", spr.size, (118, 156, 76, 255))
        c2 = Image.alpha_composite(bg2, spr).convert("RGB")
        d2 = ImageDraw.Draw(c2)
        w, h = a["cells"]
        L = (ANCHOR[0] - h * HALF_CELL_PX, ANCHOR[1] - h * HALF_CELL_PX * 0.5)
        R = (ANCHOR[0] + w * HALF_CELL_PX, ANCHOR[1] - w * HALF_CELL_PX * 0.5)
        T = (ANCHOR[0] + (w - h) * HALF_CELL_PX, ANCHOR[1] - (w + h) * HALF_CELL_PX * 0.5)
        d2.line([L, ANCHOR, R, T, L], fill=(0, 235, 100), width=3)
        c2 = c2.crop((0, 0, 1200, 1200)).resize((700, 700), Image.Resampling.LANCZOS)
        sheet = Image.new("RGB", (1400, 700), (24, 26, 28))
        sheet.paste(comp, (0, 100))
        sheet.paste(c2, (700, 0))
        d3 = ImageDraw.Draw(sheet)
        m = info.get("meas") or {}
        d3.text((8, 6), f"{key} {a['short']} {a['cells']}  原图约束(黄=墙脚/粉=门槛/青=保护盒/绿=旧底边)", font=font, fill=(255, 235, 150))
        d3.text((708, 4), f"校正后: L{m.get('errL')} R{m.get('errR')} 锚点{m.get('anchor_err_norm')}格 边{m.get('ext_left_cells')}/{m.get('ext_right_cells')}", font=font, fill=(255, 235, 150))
        sheet.save(PREV / f"chk_{key}.jpg", quality=88)
        # 单资产小图：左原图右结果
        tile = Image.new("RGB", (700, 350), (24, 26, 28))
        tile.paste(comp.resize((350, 244), Image.Resampling.LANCZOS), (0, 60))
        tile.paste(c2.resize((350, 350), Image.Resampling.LANCZOS), (350, 0))
        dt = ImageDraw.Draw(tile)
        dt.text((4, 4), f"{key} {a['short']} {a['cells']} L{m.get('errL')} R{m.get('errR')} a{m.get('anchor_err_norm')}", font=font, fill=(255, 235, 150))
        tile.save(PREV / f"tile_{key}.jpg", quality=88)
    # 4 张 2x2 汇总（每格 700x350）
    for i in range(4):
        keys = [f"{k:02d}" for k in range(i * 4 + 1, i * 4 + 5)]
        sh = Image.new("RGB", (1400, 700), (18, 18, 20))
        for j, k in enumerate(keys):
            im = Image.open(PREV / f"tile_{k}.jpg")
            sh.paste(im, ((j % 2) * 700, (j // 2) * 350))
        sh.save(PREV / f"chk_sheet_{i + 1}.jpg", quality=88)


if __name__ == "__main__":
    main()
