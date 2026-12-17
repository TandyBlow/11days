# -*- coding: utf-8 -*-
"""R61 32 款装饰：清理 -> 底面拟合/校正 -> 打包 o0/o1 -> 图标、量测表与检查图。"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from artlib import (clean_alpha, fit_ground_edges, warp_fields, warp_vertical, pack_to_canvas,
                    measure_packed, mirror_rgba, make_icon, bottom_boundary)
from config import ANCHOR, ASSETS, GROUPS, HALF_CELL_PX, ICONS, OUT, PREV, SRC_CLEAN, SPR, src_path

FONT = "C:/Windows/Fonts/msyhbd.ttc"


def footprint_poly(cells, origin=ANCHOR):
    w, h = cells
    L = (origin[0] - h * HALF_CELL_PX, origin[1] - h * HALF_CELL_PX * 0.5)
    R = (origin[0] + w * HALF_CELL_PX, origin[1] - w * HALF_CELL_PX * 0.5)
    T = (origin[0] + (w - h) * HALF_CELL_PX, origin[1] - (w + h) * HALF_CELL_PX * 0.5)
    return [L, origin, R, T]


def contact_anchor(alpha):
    bot = bottom_boundary(alpha, 128)
    xs = np.arange(len(bot))
    ymax = float(bot.max())
    ys, xc = np.where(alpha >= 128)
    band = ys >= ymax - 9.0
    return float(xc[band].mean()), ymax


def main():
    meta = {}
    for key in sorted(ASSETS):
        a = ASSETS[key]
        if a["kind"] in ("fence", "wall"):
            continue
        im = Image.open(src_path(key)).convert("RGBA")
        cleaned, cstats = clean_alpha(im)
        Image.fromarray(cleaned, "RGBA").save(SRC_CLEAN / f"{key}_clean.png")
        alpha = cleaned[..., 3]
        H, W = alpha.shape
        geom = fit_ground_edges(alpha, force_single=a.get("edge_side")) if a["edge"] else None
        warped = cleaned
        winfo = None
        reason = ""
        single = None
        if geom is not None:
            for _it in range(3):
                D, winfo = warp_fields(warped, geom)
                warped = warp_vertical(warped, D)
                single = geom.get("single")
                g2 = fit_ground_edges(warped[..., 3], tol=2.2, force_single=a.get("edge_side"))
                if g2 is None:
                    break
                if g2.get("single") and not single:
                    single = g2.get("single")
                # 收敛后仍以更准的拟合更新锚点
                geom = g2
            anchor = (geom["ax"], geom["ay"])
            mode_meas = "edge"
        else:
            anchor = contact_anchor(alpha)
            mode_meas = "contact"
            reason = "无明确连续地面直边（接触点为底缘中心）" if not a["edge"] else "未拟合到连续直边（保留原画底面，按接触中心量测）"
        wob = Image.fromarray(warped, "RGBA")
        bb = wob.getbbox()
        bw, bh = bb[2] - bb[0], bb[3] - bb[1]
        scale = a["target"] / float(bw if a["mode"] == "w" else bh)
        tag = a["tag"]
        spr, pack = pack_to_canvas(wob, anchor, scale, SPR / f"{tag}_o0.png")
        o0 = np.asarray(spr)
        w, h = a["cells"]
        meas = measure_packed(o0[..., 3], anchor=ANCHOR, cells=(w, h),
                               fit=(mode_meas == "edge"), organic=(mode_meas != "edge"), single=single)
        # 直边款若打包后拟合失败，回退有机量测说明
        if mode_meas == "edge" and (meas is None or ("errL" not in meas and "errR" not in meas)):
            meas = measure_packed(o0[..., 3], anchor=ANCHOR, cells=(w, h), fit=False, organic=True)
            mode_meas = "contact"
            reason = "打包后未能拟合直边，按接触中心量测"
        adj = None
        if meas and meas.get("front"):
            dx = meas["front"][0] - ANCHOR[0]
            dy = meas["front"][1] - ANCHOR[1]
            if abs(dx) > 0.02 or abs(dy) > 0.02:
                adj = (dx / scale, dy / scale)
        elif meas and meas.get("contact_anchor_err_cells"):
            ex, ey = meas["contact_anchor_err_cells"]
            if abs(ex) > 0.005 or abs(ey) > 0.005:
                adj = (ex * HALF_CELL_PX / scale, ey * HALF_CELL_PX / scale)
        if adj is not None:
            anchor = (anchor[0] + adj[0], anchor[1] + adj[1])
            spr, pack = pack_to_canvas(wob, anchor, scale, SPR / f"{tag}_o0.png")
            o0 = np.asarray(spr)
            meas = measure_packed(o0[..., 3], anchor=ANCHOR, cells=(w, h),
                                   fit=(mode_meas == "edge"), organic=(mode_meas != "edge"), single=single)
            pack["anchor_adjust_src"] = [round(adj[0], 2), round(adj[1], 2)]
        if a["swap"]:
            o1 = mirror_rgba(o0)
            Image.fromarray(o1, "RGBA").save(SPR / f"{tag}_o1.png")
        make_icon(spr, ICONS / f"{tag}.png")
        meta[key] = {
            "key": key, "tag": tag, "short": a["short"], "group": a["group"], "group_cn": GROUPS[a["group"]],
            "cells": [w, h], "swap": a["swap"], "kind": a["kind"], "mode": a["mode"], "target": a["target"],
            "measure_mode": mode_meas, "single_edge": single, "warp_iters": 0, "reason": reason,
            "clean": cstats, "src_size": [W, H], "src_anchor": [round(anchor[0], 2), round(anchor[1], 2)],
            "geom": None if geom is None else {k: (round(v, 3) if isinstance(v, float) else v) for k, v in geom.items()},
            "warp": winfo, "pack": pack, "meas": meas,
        }
        print(key, tag, a["short"], f"{w}x{h}", mode_meas, "scale", pack["scale"], "bbox", pack["bbox"],
              "err", (meas.get("errL"), meas.get("errR")) if meas else None,
              "anchor", meas.get("anchor_err_norm") if meas else None,
              "contact", meas.get("contact") if meas else None, reason)
    (OUT / "r61_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    make_previews(meta)


def draw_packed(key, a, m, bg=(104, 138, 76)):
    tag = a["tag"]
    spr = Image.open(SPR / f"{tag}_o0.png").convert("RGBA")
    canvas = Image.new("RGBA", (1200, 1200), bg + (255,))
    comp = Image.alpha_composite(canvas, spr).convert("RGB")
    d = ImageDraw.Draw(comp)
    poly = footprint_poly(a["cells"])
    d.line(poly + [poly[0]], fill=(0, 235, 110), width=2)
    # 目标 ±0.5 斜率参考线
    d.line([(600 - 200, 1150 - 100), (600 + 200, 1150 + 100)], fill=(255, 255, 0), width=1)
    d.line([(600 + 200, 1150 - 100), (600 - 200, 1150 + 100)], fill=(255, 255, 0), width=1)
    d.line([(600, 1150 - 70), (600, 1150 + 30)], fill=(0, 200, 255), width=2)
    d.line([(600 - 24, 1150), (600 + 24, 1150)], fill=(0, 200, 255), width=2)
    crop = comp.crop((240, 520, 960, 1200)).resize((450, 425), Image.Resampling.LANCZOS)
    font = ImageFont.truetype(FONT, 15)
    out = Image.new("RGB", (450, 458), (22, 24, 26))
    out.paste(crop, (0, 30))
    if m["meas"] and ("errL" in m["meas"] or "errR" in m["meas"]):
        eL = m["meas"].get("errL"); eR = m["meas"].get("errR")
        t = f"{key} {a['short']} {a['cells'][0]}x{a['cells'][1]} L{'-' if eL is None else f'{eL:+.2f}°'} R{'-' if eR is None else f'{eR:+.2f}°'} anchor {m['meas']['anchor_err_norm']:.3f}格"
    else:
        mc = m["meas"]["contact"] if m["meas"] else {}
        t = f"{key} {a['short']} {a['cells'][0]}x{a['cells'][1]} 接触中心({mc.get('cx')},{mc.get('cy')}) 半径{mc.get('radius_px')}px={mc.get('radius_cells')}格"
    ImageDraw.Draw(out).text((4, 6), t, font=font, fill=(255, 235, 150))
    return out


def make_previews(meta):
    tiles = []
    for key in sorted(meta):
        a = ASSETS[key]
        m = meta[key]
        clean = Image.open(SRC_CLEAN / f"{key}_clean.png").convert("RGBA")
        bg = Image.new("RGBA", clean.size, (128, 150, 120, 255))
        left = Image.alpha_composite(bg, clean).convert("RGB")
        dl = ImageDraw.Draw(left)
        if m["geom"]:
            g = m["geom"]
            xs = range(int(g["ax"]) - 560, int(g["ax"]) + 561, 6)
            pts = [(x, g["kl"] * x + g["bl"] if x <= g["ax"] else g["kr"] * x + g["br"]) for x in xs]
            dl.line(pts, fill=(0, 255, 80), width=4)
            dl.ellipse([g["ax"] - 9, g["ay"] - 9, g["ax"] + 9, g["ay"] + 9], outline=(255, 0, 255), width=4)
        else:
            ax, ay = m["src_anchor"]
            dl.ellipse([ax - 9, ay - 9, ax + 9, ay + 9], outline=(255, 0, 255), width=4)
        left = left.resize((450, 450), Image.Resampling.LANCZOS)
        right = draw_packed(key, a, m)
        tile = Image.new("RGB", (900, 480), (22, 24, 26))
        tile.paste(left, (0, 30))
        tile.paste(right, (450, 22))
        dt = ImageDraw.Draw(tile)
        font = ImageFont.truetype(FONT, 15)
        dt.text((6, 6), f"{key} {a['short']} {a['cells'][0]}x{a['cells'][1]} [{GROUPS[a['group']]}] {m['measure_mode']} 原画/校正打包", font=font, fill=(255, 235, 150))
        tile.save(PREV / f"tile_{key}.jpg", quality=88)
        tiles.append(tile)
    for i in range((len(tiles) + 3) // 4):
        sh = Image.new("RGB", (1800, 960), (14, 14, 16))
        for j in range(4):
            idx = i * 4 + j
            if idx < len(tiles):
                sh.paste(tiles[idx], ((j % 2) * 900, (j // 2) * 480))
        sh.save(PREV / f"sheet_{i + 1}.jpg", quality=86)


if __name__ == "__main__":
    main()
