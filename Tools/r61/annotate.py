# -*- coding: utf-8 -*-
"""在 32 项图鉴游戏截图上叠加占地菱形、锚点、接触中心/半径与测量误差，输出接触标注图。"""
import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r60"))
import config as C

SIM = ROOT / "_simshots/r61"
SHOTS = SIM / "shots/all"
OUT = SIM / "annotated"
OUT.mkdir(parents=True, exist_ok=True)
W, H = 1920, 1080
FONT = "C:/Windows/Fonts/msyhbd.ttc"


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def canvas_to_cell(cx, cy, x0, y0):
    dcx = cx - 600.0
    dcy = cy - 1150.0
    u = (dcx / 70.710678 - dcy / 35.355339) / 2.0
    v = (-dcx / 70.710678 - dcy / 35.355339) / 2.0
    return x0 + u, y0 + v


def main():
    plan = json.load(open(SIM / "plans/plan_all.json", encoding="utf-8"))
    cams = {s["name"]: s for s in plan["shots"] if s["name"].startswith("item_") and not s["name"].endswith("_f6")}
    gallery = json.load(open(SIM / "layouts_gen_summary.json", encoding="utf-8"))["gallery"]
    meta = json.load(open(SIM / "_work/out/r61_meta.json", encoding="utf-8"))
    tiles = json.load(open(SIM / "_work/out/r61_tiles.json", encoding="utf-8"))
    allmeta = dict(meta)
    allmeta.update(tiles)
    done = 0
    for key in sorted(allmeta):
        d = allmeta[key]
        tag = d["tag"]
        src = SHOTS / ("item_%s.png" % tag)
        if not src.exists():
            print("missing shot", tag)
            continue
        s = cams["item_%s" % tag]
        camx, camy, ortho = s["camX"], s["camY"], s["ortho"]
        ppu = H / (2.0 * ortho)
        g = gallery[tag]
        x0, y0, w, h = g["x"], g["y"], g["w"], g["h"]

        def scr(gx, gy):
            wx, wy = C.cell_corner_world(gx, gy)
            return (W / 2.0 + (wx - camx) * ppu, H / 2.0 - (wy - camy) * ppu)

        im = Image.open(src).convert("RGB")
        if im.size != (W, H):
            im = im.resize((W, H), Image.LANCZOS)
        dr = ImageDraw.Draw(im, "RGBA")
        fp = [scr(x0, y0), scr(x0 + w, y0), scr(x0 + w, y0 + h), scr(x0, y0 + h)]
        dr.line(fp + [fp[0]], fill=(255, 214, 64, 235), width=4)
        # 锚点十字（占地底部角点）
        ax, ay = scr(x0, y0)
        dr.line([(ax - 16, ay), (ax + 16, ay)], fill=(64, 220, 255, 255), width=4)
        dr.line([(ax, ay - 16), (ax, ay + 16)], fill=(64, 220, 255, 255), width=4)
        # 接触中心与半径（画布像素 → 格坐标 → 屏幕）
        m = d.get("meas") or {}
        ct = m.get("contact")
        info = []
        if ct:
            px, py = canvas_to_cell(ct["cx"], ct["cy"], x0, y0)
            sx, sy = scr(px, py)
            rad = ct["radius_px"] * 0.002 * ppu
            dr.ellipse([sx - rad, sy - rad, sx + rad, sy + rad], outline=(255, 105, 180, 240), width=3)
            dr.line([(sx - 7, sy), (sx + 7, sy)], fill=(255, 105, 180, 255), width=3)
            dr.line([(sx, sy - 7), (sx, sy + 7)], fill=(255, 105, 180, 255), width=3)
            info.append("接触中心偏移 %.4f 格 / 半径 %.2f 格" % (m.get("contact_anchor_err_norm", 0.0), ct["radius_cells"]))
        if d["measure_mode"] == "edge":
            info.append("接地方向误差 L=%s° R=%s°" % (
                ("%.3f" % m["errL"]) if m.get("errL") is not None else "单边",
                ("%.3f" % m["errR"]) if m.get("errR") is not None else "单边"))
            info.append("锚点误差 %.4f 格" % m.get("anchor_err_norm", 0.0))
        elif d["measure_mode"] == "autotile":
            ln = d.get("line", {})
            info.append("原画接缝斜率 %.4f → 目标 -0.5，矫正前偏差 %.2f°" % (ln.get("slope", 0.0), ln.get("err_deg_before", 0.0)))
        else:
            info.append("接触中心模式：%s" % d.get("reason", ""))
        # 标签
        f1, f2 = font(34), font(24)
        gcn = d.get("group_cn") or {"garden": "花园", "street": "街道", "life": "生活", "courtyard": "庭院"}.get(d.get("group"), "")
        title = "%s  %s  [%s]  %dx%d  模式:%s" % (key, d["short"], gcn, w, h, d["measure_mode"])
        tw = dr.textlength(title, font=f1)
        dr.rounded_rectangle([24, 20, 24 + tw + 40, 76], radius=12, fill=(14, 30, 46, 220))
        dr.text((44, 26), title, font=f1, fill=(240, 248, 255, 255))
        y = 84
        for line in info + ["tag: " + tag]:
            tw2 = dr.textlength(line, font=f2)
            dr.rounded_rectangle([24, y, 24 + tw2 + 28, y + 36], radius=8, fill=(14, 30, 46, 200))
            dr.text((38, y + 4), line, font=f2, fill=(255, 240, 180, 255))
            y += 42
        # 图例
        leg = "黄菱形=实际占地  青十字=锚点(左下角)  粉圈=接地点/半径"
        tw3 = dr.textlength(leg, font=f2)
        dr.rounded_rectangle([24, H - 60, 24 + tw3 + 28, H - 20], radius=8, fill=(14, 30, 46, 210))
        dr.text((38, H - 56), leg, font=f2, fill=(230, 245, 255, 255))
        im.save(OUT / ("item_%s_contact.jpg" % tag), quality=88)
        done += 1
    print("annotated", done)


if __name__ == "__main__":
    main()
