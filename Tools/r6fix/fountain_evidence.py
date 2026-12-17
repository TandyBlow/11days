# -*- coding: utf-8 -*-
"""校验喷泉取证报告并生成分色标注图、独立格表图与拼图。"""
import csv
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import gridgeo

OUT = os.path.join(ROOT, "_r6verify", "r6fix_fountain")
ZONE_REASON = "喷泉内圈不可建造"
MODES = [("lab", "自由建造 lab"), ("lab_reload", "自由建造重载"), ("formal", "正式 R3"), ("formal_reload", "正式 R3 重载")]
C_OK = (46, 160, 80, 120)
C_BAD = (214, 58, 58, 125)
C_LINE_OK = (255, 205, 90, 255)
C_LINE_BAD = (255, 110, 100, 255)
C_RIM = (60, 220, 240, 255)


def font(size, bold=False):
    cands = ["C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc",
             "C:/Windows/Fonts/simhei.ttf", "C:/Windows/Fonts/simsun.ttc"]
    for p in cands:
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def load_zone():
    j = json.load(open(os.path.join(HERE, "fountain_zone.json"), encoding="utf-8"))
    boundary = [tuple(c) for c in j["boundary_cells"]]
    interior = [tuple(c) for c in j["interior_cells"]]
    return j, boundary, interior


def rim_world(zone):
    a = zone["anchor"]
    r = zone["rim"]
    cx, cy = gridgeo.px_to_world(r["center_px"][0], r["center_px"][1], tuple(a["world"]), tuple(a["pixel"]), a["px_per_world"])
    return cx, cy, r["rx_px"] / a["px_per_world"], r["ry_px"] / a["px_per_world"]


def validate_mode(tag):
    d = os.path.join(OUT, tag)
    rp = os.path.join(d, "_fountain_report_%s.json" % tag)
    if not os.path.exists(rp):
        return None
    rep = json.load(open(rp, encoding="utf-8"))
    errors = []
    if rep.get("checksFailed", 1) != 0:
        errors.append("checksFailed=%s" % rep.get("checksFailed"))
    for c in rep.get("cases", []):
        if not c.get("ok"):
            errors.append("case failed: %s %s" % (c.get("name"), c.get("detail", "")))
    cells = rep.get("cells", [])
    boundary = [c for c in cells if c.get("cls") == "boundary"]
    interior = [c for c in cells if c.get("cls") == "interior"]
    if not rep.get("reloadOnly") and (len(boundary) != 29 or len(interior) != 21):
        errors.append("cells boundary=%d interior=%d" % (len(boundary), len(interior)))
    for c in boundary:
        occupied_ok = rep.get("reloadOnly") and not c.get("canBuild") and c.get("reason") == "这里已经有建筑"
        if (not c.get("canBuild") and not occupied_ok) or not c.get("ok") or c.get("previewX") != c.get("x") or c.get("previewY") != c.get("y"):
            errors.append("boundary bad %s,%s can=%s ok=%s reason=%s" % (c.get("x"), c.get("y"), c.get("canBuild"), c.get("ok"), c.get("reason")))
    for c in interior:
        if c.get("canBuild") or c.get("reason") != ZONE_REASON or not c.get("ok"):
            errors.append("interior bad %s,%s can=%s reason=%s ok=%s" % (c.get("x"), c.get("y"), c.get("canBuild"), c.get("reason"), c.get("ok")))
    return {"tag": tag, "rep": rep, "errors": errors, "boundary": boundary, "interior": interior}


def annotate(zone_meta, boundary, interior, cam, src, dst):
    img = Image.open(src).convert("RGBA")
    W, H = img.size
    lay = Image.new("RGBA", img.size, (0, 0, 0, 0))
    dr = ImageDraw.Draw(lay)
    ppw = H / (2.0 * cam["ortho"])

    def to_px(wx, wy):
        return ((wx - cam["camX"]) * ppw + W * 0.5, H * 0.5 - (wy - cam["camY"]) * ppw)

    for cls, cells in (("boundary", boundary), ("interior", interior)):
        for x, y in cells:
            poly = [to_px(*gridgeo.cell_corner_world(gx, gy)) for gx, gy in ((x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1))]
            dr.polygon(poly, fill=C_OK if cls == "boundary" else C_BAD)
            dr.line(poly + [poly[0]], fill=C_LINE_OK if cls == "boundary" else C_LINE_BAD, width=2)
    rcx, rcy, rrx, rry = rim_world(zone_meta)
    sx, sy = to_px(rcx, rcy)
    dr.ellipse([sx - rrx * ppw, sy - rry * ppw, sx + rrx * ppw, sy + rry * ppw], outline=C_RIM, width=3)

    f_big, f_mid, f_small = font(30, True), font(21), font(16)
    cell_h = 0.1414 * ppw
    f_lbl = font(max(11, min(16, int(cell_h * 0.3))))
    for cls, cells in (("boundary", boundary), ("interior", interior)):
        for x, y in cells:
            cx, cy = to_px(*gridgeo.cell_center_world(x, y))
            l1, l2 = "%d,%d" % (x, y), ("边界·可建" if cls == "boundary" else "内圈·禁建")
            dr.text((cx, cy - cell_h * 0.22), l1, font=f_lbl, fill=(255, 255, 255, 255), anchor="mm", stroke_width=2, stroke_fill=(20, 16, 12, 230))
            dr.text((cx, cy + cell_h * 0.22), l2, font=f_lbl, fill=(255, 255, 255, 255), anchor="mm", stroke_width=2, stroke_fill=(20, 16, 12, 230))

    lines = [
        ("喷泉池沿校准：边界 29 格可建 / 内圈 21 格禁建", f_big, (255, 240, 210, 255)),
        ("橙=边界（含池沿任意一段或切点，可建）  红=内圈（完整在环内且不碰边界，禁建）", f_mid, (235, 235, 235, 255)),
        ("内圈判定原因：%s   ｜   青色椭圆=地面池沿拟合线（中心 596.68,933.65 px；rms 1.95 px）" % ZONE_REASON, f_mid, (235, 235, 235, 255)),
        ("同机位 无网格 ｜ 相机 (%s, %s) ortho %s ｜ 1920×1080 ｜ progress 0.25" % (cam["camX"], cam["camY"], cam["ortho"]), f_small, (200, 210, 220, 255)),
    ]
    pad, lh = 22, 36
    bw = max(dr.textlength(t, font=f) for t, f, _ in lines) + pad * 2
    bh = pad * 2 + lh * len(lines)
    bx, by = 26, H - bh - 26
    dr.rectangle([bx, by, bx + bw, by + bh], fill=(18, 16, 14, 205))
    for i, (t, f, col) in enumerate(lines):
        dr.text((bx + pad, by + pad + i * lh), t, font=f, fill=col)
    out = Image.alpha_composite(img, lay).convert("RGB")
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    out.save(dst)
    return dst


def diagram(zone_meta, boundary, interior, dst):
    W, H = 1720, 1620
    img = Image.new("RGB", (W, H), (250, 246, 236))
    dr = ImageDraw.Draw(img)
    bset, iset = set(boundary), set(interior)
    x0, x1, y0, y1 = 21, 38, 47, 64
    xs, ys = [], []
    for gx, gy in [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]:
        wx, wy = gridgeo.cell_corner_world(gx, gy)
        xs.append(wx)
        ys.append(wy)
    scale = min((W - 120) / (max(xs) - min(xs)), (H - 300) / (max(ys) - min(ys)))
    ox = (W - (max(xs) - min(xs)) * scale) * 0.5 - min(xs) * scale
    oy = (H - 240 - (max(ys) - min(ys)) * scale) * 0.5 - min(ys) * scale

    def pt(gx, gy):
        wx, wy = gridgeo.cell_corner_world(gx, gy)
        return (ox + wx * scale, H - 190 - (oy + wy * scale))

    dr.text((60, 42), "喷泉池沿校准格表（地面池沿 ∩ 格多边形）", font=font(42, True), fill=(38, 30, 22))
    dr.text((60, 104), "边界 29 格可建（含池沿任意一段或切点）｜内圈 21 格禁建（完整在环内且不碰边界）｜旧 8×8 矩形其余 43 格释放", font=font(24), fill=(90, 72, 54))
    for gy in range(y0, y1):
        for gx in range(x0, x1):
            poly = [pt(gx, gy), pt(gx + 1, gy), pt(gx + 1, gy + 1), pt(gx, gy + 1)]
            inside_old = 27 <= gx < 35 and 52 <= gy < 60
            if (gx, gy) in bset:
                fill, edge = (255, 205, 100), (176, 122, 20)
            elif (gx, gy) in iset:
                fill, edge = (236, 112, 104), (150, 42, 38)
            elif inside_old:
                fill, edge = (190, 232, 190), (70, 130, 80)
            else:
                fill, edge = (240, 238, 230), (190, 185, 174)
            dr.polygon(poly, fill=fill, outline=edge)
            cx, cy = pt(gx + 0.5, gy + 0.5)
            if (gx, gy) in bset or (gx, gy) in iset:
                dr.text((cx, cy), "%d,%d" % (gx, gy), font=font(15), fill=(30, 24, 18), anchor="mm")
    rcx, rcy, rrx, rry = rim_world(zone_meta)
    sx, sy = ox + rcx * scale, H - 190 - (oy + rcy * scale)
    dr.ellipse([sx - rrx * scale, sy - rry * scale, sx + rrx * scale, sy + rry * scale], outline=(20, 140, 190), width=4)
    old = [pt(27, 52), pt(35, 52), pt(35, 60), pt(27, 60)]
    dr.line(old + [old[0]], fill=(40, 90, 50), width=3)
    lx, ly = 60, H - 150
    legend = [((255, 205, 100), "边界格 29：可建"), ((236, 112, 104), "内圈格 21：禁建（%s）" % ZONE_REASON),
              ((190, 232, 190), "旧 8×8 矩形内其余 22 格：已释放"), ((20, 140, 190), "青色椭圆：地面池沿拟合线"),
              ((40, 90, 50), "深绿框：旧 8×8 碰撞矩形 (27,52)-(34,59)")]
    for i, (col, t) in enumerate(legend):
        bx = lx + (i % 3) * 560
        by = ly + (i // 3) * 42
        dr.rectangle([bx, by, bx + 26, by + 26], fill=col, outline=(60, 50, 40))
        dr.text((bx + 36, by), t, font=font(22), fill=(50, 40, 30))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    img.save(dst)
    return dst


def montage(items, dst):
    cols, tw, th = 4, 640, 360
    pad, cap = 16, 34
    avail = [it for it in items if os.path.exists(it[0])]
    if not avail:
        return None
    rows = (len(avail) + cols - 1) // cols
    W = pad + cols * (tw + pad)
    H = pad + rows * (th + cap + pad)
    sheet = Image.new("RGB", (W, H), (24, 22, 20))
    dr = ImageDraw.Draw(sheet)
    f = font(20)
    for i, (path, title) in enumerate(avail):
        r, c = divmod(i, cols)
        x = pad + c * (tw + pad)
        y = pad + r * (th + cap + pad)
        im = Image.open(path).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        dr.text((x + 4, y + th + 5), title, font=f, fill=(240, 232, 220))
    sheet.save(dst)
    return dst


def main():
    zone_meta, boundary, interior = load_zone()
    cam = json.load(open(os.path.join(OUT, "plan_lab.json"), encoding="utf-8"))
    results, all_errors = {}, []
    for tag, label in MODES:
        r = validate_mode(tag)
        if r is None:
            continue
        results[tag] = {"label": label, "errors": r["errors"], "cases": r["rep"].get("cases", []),
                        "cells": len(r["rep"].get("cells", [])), "placed": len(r["rep"].get("placed", [])),
                        "checksFailed": r["rep"].get("checksFailed"),
                        "boundaryOk": sum(1 for c in r["boundary"] if c.get("ok") and (c.get("canBuild") or (r["rep"].get("reloadOnly") and c.get("reason") == "这里已经有建筑"))),
                        "interiorOk": sum(1 for c in r["interior"] if (not c.get("canBuild")) and c.get("reason") == ZONE_REASON and c.get("ok"))}
        for e in r["errors"]:
            all_errors.append("%s: %s" % (tag, e))

    src = os.path.join(OUT, "lab", "01_nogrid.png")
    if not os.path.exists(src):
        src = os.path.join(OUT, "formal", "01_nogrid.png")
    ann = None
    if os.path.exists(src):
        ann = annotate(zone_meta, boundary, interior, cam, src, os.path.join(OUT, "annotated", "03_zone_annotated.png"))
    dg = diagram(zone_meta, boundary, interior, os.path.join(OUT, "annotated", "zone_diagram.png"))

    caps = [
        (os.path.join(OUT, "lab", "01_nogrid.png"), "① 同机位无网格（自由建造 lab）"),
        (os.path.join(OUT, "lab", "02_f6.png"), "② F6 网格审计叠加（lab）"),
        (ann or "", "③ 边界/内圈分色标注 + 逐格坐标与判定"),
        (dg, "④ 池沿校准格表（旧 8×8 释放 22 格）"),
        (os.path.join(OUT, "lab", "03_preview_boundary_legal.png"), "⑤ 边界格预览：可建"),
        (os.path.join(OUT, "lab", "04_after_boundary_placed.png"), "⑥ 边界放置成功"),
        (os.path.join(OUT, "lab", "05_continuous_interior_fail.png"), "⑦ 连续建造：向内一格拒绝"),
        (os.path.join(OUT, "lab", "06_fail_anchor_outside_crossing.png"), "⑧ 锚点池外、占地跨内圈：拒绝"),
        (os.path.join(OUT, "lab", "07_rotated_legal_preview.png"), "⑨ 旋转前 6×4：合法"),
        (os.path.join(OUT, "lab", "08_rotated_crossing_fail.png"), "⑩ 旋转后 4×6 跨内圈：拒绝"),
        (os.path.join(OUT, "lab", "09_move_into_interior_fail.png"), "⑪ 移动进内圈：拒绝"),
        (os.path.join(OUT, "lab", "10_move_cancel_restored.png"), "⑫ 取消移动：原位复原"),
        (os.path.join(OUT, "lab", "11_move_to_boundary_preview.png"), "⑬ 移动到边界格：可建"),
        (os.path.join(OUT, "lab", "12_demolished.png"), "⑭ 拆除"),
        (os.path.join(OUT, "lab", "13_rebuilt.png"), "⑮ 原地重建"),
        (os.path.join(OUT, "lab", "14_road_batch_partial.png"), "⑯ 道路整段：贴边成功/跨内圈拒绝"),
        (os.path.join(OUT, "lab_reload", "reload_after_restart.png"), "⑰ 自由建造重启读档后复验"),
        (os.path.join(OUT, "formal", "01_nogrid.png"), "⑱ 正式 R3 同机位无网格"),
        (os.path.join(OUT, "formal", "02_f6.png"), "⑲ 正式 R3 F6 叠加"),
        (os.path.join(OUT, "formal", "03_preview_boundary_legal.png"), "⑳ 正式 R3 边界预览：可建"),
        (os.path.join(OUT, "formal", "05_continuous_interior_fail.png"), "㉑ 正式 R3 向内一格：拒绝"),
        (os.path.join(OUT, "formal", "06_fail_anchor_outside_crossing.png"), "㉒ 正式 R3 锚点池外跨内圈：拒绝"),
        (os.path.join(OUT, "formal", "09_move_into_interior_fail.png"), "㉓ 正式 R3 移动进内圈：拒绝"),
        (os.path.join(OUT, "formal", "14_road_batch_partial.png"), "㉔ 正式 R3 道路整段：贴边成功/跨内圈拒绝"),
        (os.path.join(OUT, "formal_reload", "reload_after_restart.png"), "㉕ 正式 R3 重启读档后复验"),
    ]
    mont = montage(caps, os.path.join(OUT, "annotated", "fountain_montage.png"))
    summary = {"modes": results, "errors": all_errors, "annotated": ann, "diagram": dg, "montage": mont}
    with open(os.path.join(OUT, "summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    print(json.dumps({"errors": all_errors, "modes": {k: {kk: v[kk] for kk in ("boundaryOk", "interiorOk", "checksFailed", "placed", "errors")} for k, v in results.items()}, "annotated": ann, "diagram": dg, "montage": mont}, ensure_ascii=False, indent=1))
    sys.exit(1 if all_errors else 0)


if __name__ == "__main__":
    main()
