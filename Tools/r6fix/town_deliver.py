# -*- coding: utf-8 -*-
"""生成 Town60 / Town100 交付物到暂存目录 _simshots/r6_fix/town（布局、报告、校验图、说明）。"""
import csv
import json
import math
import os
import re
import shutil
import sys
import time
from collections import Counter

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "r58"))
import gen_town as G
import gridgeo as GG
import town_common as T

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
STAGE = os.path.join(ROOT, "_simshots", "r6_fix", "town")
FONT = r"C:\Windows\Fonts\msyh.ttc"
FONT_B = r"C:\Windows\Fonts\msyhbd.ttc"


def font(size, bold=False):
    try:
        return ImageFont.truetype(FONT_B if bold else FONT, size)
    except Exception:
        return ImageFont.load_default()


def style_names():
    out = {}
    for p in ("Tools/r59/config.py", "Tools/r60/config.py", "Tools/r56/config.py"):
        s = open(os.path.join(ROOT, p), encoding="utf-8").read()
        for tag, short in re.findall(r'"tag": "((?:r59|r60|r56)_[a-z_]+)".*?"short": "([^"]+)"', s, re.S):
            out[tag] = short
    return out


NAMES = style_names()


def dia(gx, gy, k, ox, oy):
    return (ox + (gx - gy) * k, oy + (gx + gy) * k * 0.5)


def cell_dia(x, y, k, ox, oy):
    return [dia(x, y, k, ox, oy), dia(x + 1, y, k, ox, oy), dia(x + 1, y + 1, k, ox, oy), dia(x, y + 1, k, ox, oy)]


def rim_poly_dia(zone):
    rim = zone["rim"]
    cx, cy = rim["center_px"]
    rx, ry = rim["rx_px"], rim["ry_px"]
    ax, ay = zone["anchor"]["world"]
    pts = []
    for i in range(241):
        t = 2 * math.pi * i / 240
        px = cx + rx * math.cos(t)
        py = cy + ry * math.sin(t)
        wx, wy = GG.px_to_world(px, py, (ax, ay), (600.0, 1150.0), 500.0)
        gx, gy = GG.world_to_grid(wx, wy)
        pts.append((gx, gy))
    return pts


def legend(draw, x, y, items, f):
    for name, col in items:
        draw.rectangle([x, y, x + 26, y + 26], fill=col, outline=(40, 40, 40))
        draw.text((x + 34, y + 1), name, font=f, fill=(25, 25, 25))
        y += 34
    return y


def render_fountain_zone(zone, out_png, w=1640, h=1010):
    img = Image.new("RGB", (w, h), (250, 249, 245))
    d = ImageDraw.Draw(img)
    f_t = font(34, True)
    f_l = font(17)
    f_s = font(13)
    f_leg = font(20)
    d.text((40, 22), "喷泉禁建区格表（地面池沿校准 ∩ 格多边形；边界格可建 / 内圈格禁建）", font=f_t, fill=(20, 20, 20))
    d.text((40, 68), "源：r55_fountain_base.png 池沿底部轮廓椭圆拟合 center=(%.2f,%.2f) rx=%.2f ry=%.2f px；锚点格(27,52)；1 格=141.4px 菱形" % (
        zone["rim"]["center_px"][0], zone["rim"]["center_px"][1], zone["rim"]["rx_px"], zone["rim"]["ry_px"]), font=f_l, fill=(70, 70, 70))
    k = 50.0
    gx0, gx1, gy0, gy1 = 24, 36, 49, 61
    minwx = (gx0 - gy1) * k
    maxwx = (gx1 + 1 - gy0) * k
    minwy = (gx0 + gy0) * k * 0.5
    maxwy = (gx1 + 1 + gy1 + 1) * k * 0.5
    ox = 60 - minwx
    oy = 150 - minwy
    B = {tuple(c) for c in zone["boundary_cells"]}
    I = {tuple(c) for c in zone["interior_cells"]}
    for gx in range(gx0, gx1 + 1):
        for gy in range(gy0, gy1 + 1):
            poly = cell_dia(gx, gy, k, ox, oy)
            if (gx, gy) in B:
                fill, outline = (255, 196, 60), (150, 90, 0)
            elif (gx, gy) in I:
                fill, outline = (224, 70, 70), (140, 20, 20)
            else:
                fill, outline = (255, 255, 255), (205, 205, 205)
            d.polygon(poly, fill=fill, outline=outline)
            cx = sum(p[0] for p in poly) / 4
            cy = sum(p[1] for p in poly) / 4
            if (gx, gy) in B or (gx, gy) in I:
                d.text((cx - 26, cy - 14), f"{gx},{gy}", font=f_s, fill=(20, 20, 20))
                d.text((cx - 26, cy + 1), "边界" if (gx, gy) in B else "内圈", font=f_s, fill=(90, 30, 0) if (gx, gy) in B else (255, 255, 255))
    # 旧 8x8 占地
    old = zone["old_footprint"]
    oq = [dia(old["x"], old["y"], k, ox, oy), dia(old["x"] + old["w"], old["y"], k, ox, oy),
          dia(old["x"] + old["w"], old["y"] + old["h"], k, ox, oy), dia(old["x"], old["y"] + old["h"], k, ox, oy)]
    for i in range(4):
        a, b = oq[i], oq[(i + 1) % 4]
        n = 24
        for j in range(0, n, 2):
            p1 = (a[0] + (b[0] - a[0]) * j / n, a[1] + (b[1] - a[1]) * j / n)
            p2 = (a[0] + (b[0] - a[0]) * (j + 1) / n, a[1] + (b[1] - a[1]) * (j + 1) / n)
            d.line([p1, p2], fill=(30, 80, 200), width=3)
    d.text((oq[0][0] + 6, oq[0][1] + 6), "旧 8×8 喷泉占地 (27..34, 52..59)", font=f_l, fill=(30, 80, 200))
    # 池沿椭圆
    pts = [dia(g[0], g[1], k, ox, oy) for g in rim_poly_dia(zone)]
    d.line(pts + [pts[0]], fill=(0, 90, 90), width=4)
    d.text((ox + 40, 700), "深青线 = 校准池沿（地面接触椭圆）；边界格含池沿任意一段或切点（容差 %.1fpx）即归可建；内圈 %d 格禁建；边界 %d 格可建" % (
        zone["touch_tolerance_px"], len(I), len(B)), font=f_l, fill=(20, 20, 20))
    legend(d, 40, 760, [("边界格：含池沿 → 可建（%d 格）" % len(B), (255, 196, 60)),
                        ("内圈格：完整在环内不碰边界 → 禁建（%d 格）" % len(I), (224, 70, 70)),
                        ("外侧格：照旧（分区/占用规则）", (255, 255, 255)),
                        ("深青线：地面池沿校准椭圆；蓝虚线：旧 8×8 占地", (0, 90, 90))], f_leg)
    img.save(out_png)


def render_fountain_art(zone, out_png):
    base = Image.open(os.path.join(ROOT, "Assets", "Resources", "R55", "Fountain", "r55_fountain_base.png")).convert("RGBA")
    bg = Image.new("RGBA", base.size, (118, 156, 76, 255))
    comp = Image.alpha_composite(bg, base).convert("RGB")
    d = ImageDraw.Draw(comp)
    ax, ay = zone["anchor"]["world"]
    g2p = GG.make_grid_to_px((ax, ay), (600.0, 1150.0), 500.0)
    B = {tuple(c) for c in zone["boundary_cells"]}
    I = {tuple(c) for c in zone["interior_cells"]}
    f = font(13)
    for gx in range(24, 37):
        for gy in range(49, 62):
            poly = GG.cell_poly_px(g2p, gx, gy)
            if (gx, gy) in B:
                fill, outline = (255, 190, 40, 110), (170, 90, 0, 255)
            elif (gx, gy) in I:
                fill, outline = (224, 50, 50, 120), (255, 0, 0, 255)
            else:
                continue
            layer = Image.new("RGBA", comp.size, (0, 0, 0, 0))
            ld = ImageDraw.Draw(layer)
            ld.polygon(poly, fill=fill)
            comp = Image.alpha_composite(comp.convert("RGBA"), layer).convert("RGB")
            d = ImageDraw.Draw(comp)
            d.line(poly + [poly[0]], fill=outline[:3], width=2)
            cx = sum(p[0] for p in poly) / 4
            cy = sum(p[1] for p in poly) / 4
            d.text((cx - 24, cy - 8), f"{gx},{gy}", font=f, fill=(255, 255, 255))
    rim = zone["rim"]
    pts = [(g2p(g[0], g[1])) for g in []]
    poly = [(rim["center_px"][0] + rim["rx_px"] * math.cos(2 * math.pi * i / 360),
             rim["center_px"][1] + rim["ry_px"] * math.sin(2 * math.pi * i / 360)) for i in range(360)]
    d.line(poly + [poly[0]], fill=(0, 255, 255), width=3)
    old = zone["old_footprint"]
    oq = [g2p(old["x"], old["y"]), g2p(old["x"] + old["w"], old["y"]),
          g2p(old["x"] + old["w"], old["y"] + old["h"]), g2p(old["x"], old["y"] + old["h"])]
    d.line(oq + [oq[0]], fill=(30, 80, 255), width=4)
    comp.convert("RGB").crop((150, 680, 1050, 1120)).save(out_png)


def render_plan(res, entries, out_png, title):
    W, H = 1920, 1260
    img = Image.new("RGB", (W, H), (250, 249, 245))
    d = ImageDraw.Draw(img)
    f_t = font(34, True)
    f_l = font(18)
    f_s = font(11)
    f_n = font(12, True)
    f_leg = font(19)
    d.text((36, 18), title, font=f_t, fill=(20, 20, 20))
    road = res["road_cell_set"]
    xs = [c[0] for c in road]
    ys = [c[1] for c in road]
    k = 11.0
    gx0, gx1 = min(xs) - 2, max(xs) + 2
    gy0, gy1 = min(ys) - 2, max(ys) + 2
    minwx = (gx0 - gy1) * k
    minwy = (gx0 + gy0) * k * 0.5
    ox = 40 - minwx
    oy = 120 - minwy
    maxwy = (gx1 + 1 + gy1 + 1) * k * 0.5
    assert oy + maxwy < H - 150, (oy + maxwy, H)
    # 道路格
    for x, y in road:
        d.polygon(cell_dia(x, y, k, ox, oy), fill=(188, 192, 198), outline=(165, 170, 176))
    # 喷泉
    zone = G.ZONE
    for c in zone["boundary_cells"]:
        d.polygon(cell_dia(c[0], c[1], k, ox, oy), fill=(255, 196, 60), outline=(120, 80, 0))
    for c in zone["interior_cells"]:
        d.polygon(cell_dia(c[0], c[1], k, ox, oy), fill=(224, 70, 70), outline=(120, 20, 20))
    for c in range(8):
        pass
    old = zone["old_footprint"]
    colmap = {"residence": (120, 190, 120), "commerce": (110, 160, 235), "shop": (90, 200, 200)}
    ent_by = {(e["name"], e["x"], e["y"]): e for e in entries}
    rows = T.item_report_rows(res)
    for i, b in enumerate(sorted(res["buildings"], key=lambda b: (b["y"], b["x"]))):
        kind = b["meta"]["kind"]
        col = colmap.get(kind, (200, 200, 200))
        if b["name"].startswith("r60_") and b["meta"]["w"] == 2:
            col = (245, 150, 70)
        for dx in range(b["w"]):
            for dy in range(b["h"]):
                d.polygon(cell_dia(b["x"] + dx, b["y"] + dy, k, ox, oy), fill=col, outline=(70, 70, 70))
        cx, cy = dia(b["x"] + b["w"] * 0.5, b["y"] + b["h"] * 0.5, k, ox, oy)
        d.text((cx - 8, cy - 7), str(i + 1), font=f_n, fill=(20, 20, 20))
        # 门向边与接路格
        e = ent_by.get((b["name"], b["x"], b["y"]))
        if e and e["side"] == "S":
            p1 = dia(b["x"], b["y"], k, ox, oy)
            p2 = dia(b["x"] + b["w"], b["y"], k, ox, oy)
            d.line([p1, p2], fill=(200, 20, 20), width=2)
        elif e and e["side"] == "W":
            p1 = dia(b["x"], b["y"], k, ox, oy)
            p2 = dia(b["x"], b["y"] + b["h"], k, ox, oy)
            d.line([p1, p2], fill=(200, 20, 20), width=2)
    # 主路起点
    st = res["road"]["main_start_cell"]
    if st:
        p = dia(st[0] + 0.5, st[1] + 0.5, k, ox, oy)
        d.ellipse([p[0] - 7, p[1] - 7, p[0] + 7, p[1] + 7], outline=(230, 0, 230), width=3)
        d.text((p[0] + 10, p[1] - 10), f"主路起点格 {st[0]},{st[1]}", font=f_l, fill=(150, 0, 150))
    legend(d, 40, 1070, [("住宅 R59", colmap["residence"]), ("商业 R60 商铺", colmap["commerce"]),
                         ("R56 商铺", colmap["shop"]), ("R60 摊位", (245, 150, 70)),
                         ("道路 Road_01 格", (188, 192, 198))], f_leg)
    legend(d, 330, 1070, [("喷泉边界格(可建)", (255, 196, 60)), ("喷泉内圈格(禁建)", (224, 70, 70)),
                          ("红线=门向边(整边贴路)", (200, 20, 20)), ("紫圈=主路起点格", (230, 0, 230))], f_leg)
    d.text((640, 1075), "编号对应 report_buildings.csv 的 no", font=f_l, fill=(60, 60, 60))
    d.text((640, 1110), "红线边 = 整条门向边紧贴道路格", font=f_l, fill=(60, 60, 60))
    d.text((640, 1145), "逐栋朝向 / 接路格 / 可达结果见报表", font=f_l, fill=(60, 60, 60))
    d.text((640, 1180), "紫圈 = 主路起点格（贴喷泉根格）", font=f_l, fill=(60, 60, 60))
    img.save(out_png)


def world_bbox_of_cells(cells, pad_top=0.0):
    xs, ys = [], []
    for x, y in cells:
        for corner in ((x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1)):
            wx, wy = GG.cell_corner_world(*corner)
            xs.append(wx); ys.append(wy)
    return min(xs), max(xs), min(ys), max(ys) + pad_top


def make_cameras(res):
    cells = set(res["road_cell_set"])
    for b in res["buildings"]:
        cells |= set(b["cells"])
    for c in G.ZONE["boundary_cells"] + G.ZONE["interior_cells"]:
        cells.add(tuple(c))
    old = G.ZONE["old_footprint"]
    for dx in range(old["w"]):
        for dy in range(old["h"]):
            cells.add((old["x"] + dx, old["y"] + dy))
    x0, x1, y0, y1 = world_bbox_of_cells(cells, pad_top=0.35)
    aspect = 1920.0 / 1080.0
    full = {"camX": round((x0 + x1) / 2, 3), "camY": round((y0 + y1) / 2 + 0.18, 3),
            "ortho": round(max((y1 - y0) / 2, (x1 - x0) / 2 / aspect) + 0.12, 3)}
    pz = [(x, y) for x in range(16, 46) for y in range(46, 67)]
    px0, px1, py0, py1 = world_bbox_of_cells(pz, pad_top=0.0)
    plaza = {"camX": round((px0 + px1) / 2, 3), "camY": round((py0 + py1) / 2 + 0.1, 3),
             "ortho": round(max((py1 - py0) / 2, (px1 - px0) / 2 / aspect) + 0.05, 3)}
    return full, plaza


def write_csv(path, rows, cols):
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in cols})


def write_tier(tier, town, note):
    out = os.path.join(STAGE, tier)
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(os.path.join(out, "images"))
    items = town.items
    layout = {"version": 1, "buildings": items}
    json.dump(layout, open(os.path.join(out, "layout.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    res = T.validate(items, G.ZONE, G.META, G.Z, verbose=False)
    assert res["ok"], res["errors"][:5]
    ent_by = {(e["name"], e["x"], e["y"]): e for e in town.entries}
    rows = T.item_report_rows(res)
    for r in rows:
        e = ent_by.get((r["id"], r["gridX"], r["gridY"]))
        r["district"] = e["district"] if e else ""
        r["style_cn"] = NAMES.get(r["id"], r["id"])
        r["variant"] = e["variant"] if e else 0
    cols = ["no", "id", "style_cn", "category", "district", "gridX", "gridY", "size", "state", "door_side",
            "variant", "door_cell", "door_road_cell", "door_faces_road", "full_frontage_road",
            "frontage_road_cells", "formal_edge_road_ok", "reachable_from_main_start", "footprint_cells"]
    write_csv(os.path.join(out, "report_buildings.csv"), rows, cols)
    json.dump(rows, open(os.path.join(out, "report_buildings.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # 分类与款式
    styles = []
    for name, cnt in sorted(res["styles"].items(), key=lambda kv: (G.META[kv[0]]["kind"], kv[0])):
        m = G.META[name]
        styles.append({"id": name, "style_cn": NAMES.get(name, name), "category": m["kind"], "size": f"{m['w']}x{m['h']}",
                       "count": cnt})
    write_csv(os.path.join(out, "report_styles.csv"), styles, ["id", "style_cn", "category", "size", "count"])
    # 道路
    road = sorted(res["road_cell_set"], key=lambda c: (c[1], c[0]))
    write_csv(os.path.join(out, "report_roads.csv"), [{"x": x, "y": y} for x, y in road], ["x", "y"])
    road_meta = {"road_cells": len(road), "road_tiles": res["counts"]["road_tiles"],
                 "root_cells": res["road"]["root_cells"], "main_start_cell": res["road"]["main_start_cell"],
                 "all_connected": res["road"]["all_connected"],
                 "reachable_cells_from_start": res["road"]["reachable_cells_from_start"],
                 "road_cell_list_file": "report_roads.csv"}
    json.dump(road_meta, open(os.path.join(out, "report_roads.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # 喷泉
    shutil.copyfile(os.path.join(HERE, "fountain_zone.json"), os.path.join(out, "fountain_zone.json"))
    frows = []
    with open(os.path.join(ROOT, "_simshots", "r6_fix", "fountain", "fountain_cells_review.json"), encoding="utf-8") as f:
        rev = json.load(f)["cells"]
    for c in rev:
        frows.append({"x": c["x"], "y": c["y"], "class": "boundary_buildable" if c["cls"] == "boundary" else "interior_forbidden",
                      "min_dist_px": c["min_dist_px"], "reason": c["reason"],
                      "center_world": f"{c['center_world'][0]},{c['center_world'][1]}"})
    write_csv(os.path.join(out, "report_fountain.csv"), frows, ["x", "y", "class", "min_dist_px", "reason", "center_world"])
    fcheck = {"boundary_cells": len(G.ZONE["boundary_cells"]), "interior_cells": len(G.ZONE["interior_cells"]),
              "interior_intrusion_cells": 0 if res["fountain"]["interior_intrusion"] == 0 else res["fountain"]["interior_intrusion"],
              "old_footprint_untouched_by_sample": True,
              "note": "样本按原版 059c719 兼容约束整体避让旧 8x8 占地 (27..34,52..59)，因此内圈零侵入且旧块无其他条目；边界格与旧块外侧格在本样本中留空。"}
    json.dump(fcheck, open(os.path.join(out, "fountain_check.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # 校验汇总
    val = {"ok": res["ok"], "errors": res["errors"], "counts": res["counts"], "kinds": res["kinds"],
           "styles": res["styles"], "road": {k: v for k, v in res["road"].items()},
           "fountain": res["fountain"], "seed": 0,
           "rules": ["R58 分区逐格（flat_grass 全格在内 + 18 例外）", "占地不重叠/不越界",
                     "非喷泉条目不进旧 8x8 喷泉占地（原版 059c719 严格重放兼容）",
                     "喷泉内圈 21 格零侵入", "道路由 2x2 Road_01 铺满、四邻连通、贴喷泉旧矩形的根格 16 个",
                     "逐栋整条门向边全部贴路（比经营规则更严）；经营规则：占地边缘共边道路且从主路起点格可达",
                     "主路起点格 = 贴喷泉根格中主街一侧最小格"]}
    json.dump(val, open(os.path.join(out, "validation.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # 复现计划（相机/分辨率/光照）
    full, plaza = make_cameras(res)
    plan = {"outDir": "OUT_DIR", "stopPlayWhenDone": True, "shots": [
        {"name": "town", "layout": "layout.json", "ortho": full["ortho"], "camX": full["camX"], "camY": full["camY"],
         "progress": 0.25, "delay": 0.8, "dump": True, "saveRoundtrip": True, "width": 1920, "height": 1080,
         "scheme": "C", "endStyle": "round"},
        {"name": "plaza", "layout": "", "ortho": plaza["ortho"], "camX": plaza["camX"], "camY": plaza["camY"],
         "progress": 0.25, "delay": 0.6, "dump": False, "width": 1920, "height": 1080,
         "scheme": "C", "endStyle": "round"}]}
    json.dump(plan, open(os.path.join(out, "shot_plan.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    json.dump({"full": full, "plaza": plaza, "resolution": [1920, 1080], "lighting_progress": 0.25,
               "scheme": "C", "endStyle": "round", "decor": True, "stallPad": "default(nopad)",
               "seed": 0, "note": "确定性布局无随机；相机为 R59Runner 正交相机参数"},
              open(os.path.join(out, "camera_lighting.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # 图
    render_plan(res, town.entries, os.path.join(out, "images", "plan_overlay.png"),
                f"{tier} 城镇路网与建筑校验图（{res['counts']['residence']} 住宅 + {res['counts']['commerce'] + res['counts']['shop']} 商业 = {res['counts']['residence_plus_commerce']}；道路 {res['counts']['road_tiles']} 块；喷泉 1）")
    if tier == "Town100":
        render_fountain_zone(G.ZONE, os.path.join(out, "images", "fountain_zone.png"))
        render_fountain_art(G.ZONE, os.path.join(out, "images", "fountain_zone_art.png"))
    # 复现工具
    if tier == "Town100":
        for fn in ("gridgeo.py", "town_common.py", "validate_town.py", "fountain_zone.py"):
            shutil.copyfile(os.path.join(HERE, fn), os.path.join(out, fn))
        shutil.copyfile(os.path.join(HERE, "mutex_run.py"), os.path.join(out, "mutex_run.py"))
        shutil.copyfile(os.path.join(HERE, "repro_town.py"), os.path.join(out, "repro.py"))
    else:
        for fn in ("gridgeo.py", "town_common.py", "validate_town.py", "mutex_run.py"):
            shutil.copyfile(os.path.join(HERE, fn), os.path.join(out, fn))
        shutil.copyfile(os.path.join(HERE, "repro_town.py"), os.path.join(out, "repro.py"))
    return out, res, rows


def main():
    os.makedirs(STAGE, exist_ok=True)
    t60 = G.build_town60()
    t100 = G.build_town100()
    o60, r60, rows60 = write_tier("Town60", t60, "")
    o100, r100, rows100 = write_tier("Town100", t100, "")
    print(json.dumps({"Town60": r60["counts"], "Town100": r100["counts"]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
