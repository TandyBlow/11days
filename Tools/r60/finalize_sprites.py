# -*- coding: utf-8 -*-
"""R60 收尾：镜像 o1（钟面还原）+ 摊位“去掉外沿铺地”版本 np + 对比预览。"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi

from config import ANCHOR, ASSETS, HALF_CELL_PX, OUT, PREV, SPR
from features import MIRROR_RESTORE

FONT = "C:/Windows/Fonts/msyhbd.ttc"


def mirror_restore(arr, items):
    m = arr[:, ::-1].copy()
    H, W = arr.shape[:2]
    for item in items:
        cx, cy = item["center"]
        rx, ry = item["radii"]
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


# 摊位“去掉外沿铺地”裁剪线（打包精灵坐标）：折线以下、折线两端以外铺地移除，保留物件与落地阴影
CUT_POLY = {
    "13": [(478, 1055), (498, 1092), (520, 1108), (545, 1122), (566, 1136), (600, 1128), (630, 1122), (662, 1120), (692, 1100), (712, 1068), (735, 1050)],
    "14": [(492, 1040), (505, 1082), (525, 1108), (548, 1112), (568, 1126), (600, 1124), (634, 1116), (665, 1100), (690, 1084), (712, 1055), (728, 1020)],
    "15": [(486, 1048), (500, 1074), (518, 1094), (543, 1130), (575, 1130), (605, 1126), (645, 1112), (682, 1106), (702, 1098), (722, 1080)],
    "16": [(480, 1035), (495, 1058), (512, 1090), (540, 1098), (560, 1110), (589, 1138), (612, 1128), (634, 1122), (660, 1104), (680, 1098), (698, 1098), (724, 1094), (735, 1065)],
}


def no_outer_paving(arr, key, feather=3):
    """按折线逐列裁掉外沿铺地，末端 3px 柔化。"""
    H, W = arr.shape[:2]
    poly = CUT_POLY[key]
    px = np.array([p[0] for p in poly], float)
    py = np.array([p[1] for p in poly], float)
    xs = np.arange(W, dtype=float)
    ycut = np.interp(xs, px, py)
    ycut[(xs < px[0]) | (xs > px[-1])] = -1e6
    out = arr.astype(np.float32).copy()
    yy = np.arange(H, dtype=np.float32)[:, None]
    cut = yy - ycut[None, :]
    alpha_f = np.ones((H, W), np.float32)
    alpha_f[cut > 0] = 0.0
    band = (cut > -feather) & (cut <= 0)
    alpha_f[band] = np.clip(1.0 + cut[band] / feather, 0.0, 1.0)
    out[..., 3] *= alpha_f
    out[alpha_f <= 0] = 0
    removed = int(((arr[..., 3] > 0) & (alpha_f <= 0)).sum())
    return out.round().astype(np.uint8), {"polyline": poly, "removed_px": removed}


def main():
    meta = json.load(open(OUT / "r60_meta.json", encoding="utf-8"))
    font = ImageFont.truetype(FONT, 15)
    tiles = []
    for key in sorted(ASSETS):
        a = ASSETS[key]
        tag = a["tag"]
        if a["kind"] != "shop":
            continue
        o0 = np.asarray(Image.open(SPR / f"{tag}_o0.png").convert("RGBA"))
        items = MIRROR_RESTORE.get(key, [])
        o1 = mirror_restore(o0, items)
        Image.fromarray(o1, "RGBA").save(SPR / f"{tag}_o1.png")
        if items:
            meta[key]["mirror_restore"] = items
        print(key, "mirror_restore", len(items))
    # 摊位 np 版
    for key in sorted(ASSETS):
        a = ASSETS[key]
        if a["kind"] != "stall":
            continue
        tag = a["tag"]
        o0 = np.asarray(Image.open(SPR / f"{tag}_o0.png").convert("RGBA"))
        np0, st = no_outer_paving(o0, key)
        Image.fromarray(np0, "RGBA").save(SPR / f"{tag}_o0_np.png")
        np1 = np0[:, ::-1].copy()
        Image.fromarray(np1, "RGBA").save(SPR / f"{tag}_o1_np.png")
        meta[key]["no_paving"] = st
        print(key, "np", st)
        tiles.append((key, a, o0, np0))
    # A/B 预览：草地 / 铺装广场 / 灰色路面
    bgs = [("草地", (96, 132, 70)), ("铺装广场", (205, 190, 162)), ("路面", (150, 150, 148))]
    W0, H0 = 360, 360
    sheet = Image.new("RGB", (W0 * 6, 300 * 4), (20, 20, 22))
    d = ImageDraw.Draw(sheet)
    for row, (key, a, o0, np0) in enumerate(tiles):
        for bi, (bn, col) in enumerate(bgs):
            for vi, (vn, arr) in enumerate((("A保留", o0), ("B去外沿", np0))):
                bg = Image.new("RGBA", (1200, 1200), col + (255,))
                comp = Image.alpha_composite(bg, Image.fromarray(arr, "RGBA")).convert("RGB")
                crop = comp.crop((600 - 470, 1150 - 360, 600 + 470, 1150 + 120)).resize((250, 120), Image.Resampling.LANCZOS)
                x = (bi * 2 + vi) * W0 + 20
                y = row * 300 + 40
                sheet.paste(crop.resize((330, 158), Image.Resampling.LANCZOS), (x, y))
                d.text((x, y - 18), f"{key} {a['short']} {bn} · {vn}", font=font, fill=(255, 235, 150))
        d.line([(0, row * 300), (W0 * 6, row * 300)], fill=(70, 70, 70))
    sheet.save(PREV / "stall_ab_preview.jpg", quality=88)
    (OUT / "r60_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
