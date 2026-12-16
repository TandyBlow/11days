# -*- coding: utf-8 -*-
"""R59 收尾：生成 o1 镜像，还原 16 骑士宅邸旗帜纹章；输出两朝向对比预览。"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import config as C

FONT = "C:/Windows/Fonts/msyhbd.ttc"

# 镜像后需要还原为未镜像的局部细节（打包精灵坐标）
MIRROR_RESTORE = {
    "16": [{"name": "knight_banner", "center": (748.0, 648.0), "radii": (56.0, 102.0)}],
}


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


def main():
    meta = json.load(open(C.OUT / "r59_meta.json", encoding="utf-8"))
    font = ImageFont.truetype(FONT, 20)
    tiles = []
    for key in sorted(C.ASSETS):
        a = C.ASSETS[key]
        tag = a["tag"]
        o0 = np.asarray(Image.open(C.SPR / f"{tag}_o0.png").convert("RGBA"))
        items = MIRROR_RESTORE.get(key, [])
        o1 = mirror_restore(o0, items)
        Image.fromarray(o1, "RGBA").save(C.SPR / f"{tag}_o1.png")
        if items:
            meta[key]["mirror_restore"] = items
        tiles.append((key, a, o0, o1))
        print(key, a["short"], "mirror_restore", len(items), flush=True)
    # 两朝向对比预览
    T = 420
    sheet = Image.new("RGB", (T * 4, 300 * 4), (24, 26, 28))
    d = ImageDraw.Draw(sheet)
    for i, (key, a, o0, o1) in enumerate(tiles):
        for j, arr in enumerate((o0, o1)):
            im = Image.fromarray(arr, "RGBA")
            comp = Image.alpha_composite(Image.new("RGBA", im.size, (104, 132, 92, 255)), im).convert("RGB")
            bb = im.getbbox()
            crop = comp.crop((max(0, bb[0] - 10), max(0, bb[1] - 10), min(im.width, bb[2] + 10), min(im.height, bb[3] + 10)))
            crop.thumbnail((T // 2 - 8, 270), Image.Resampling.LANCZOS)
            x = (i % 2) * (T * 2) + j * T + (T - crop.width) // 2
            y = (i // 2) * 300 + 28 + (270 - crop.height) // 2
            sheet.paste(crop, (x, y))
        d.rectangle([(i % 2) * T * 2, (i // 2) * 300, (i % 2) * T * 2 + 400, (i // 2) * 300 + 26], fill=(12, 12, 12))
        d.text(((i % 2) * T * 2 + 4, (i // 2) * 300 + 1), f"{key} {a['short']}  o0 / o1", font=font, fill=(255, 235, 150))
    sheet.save(C.PREV / "orientations_sheet.jpg", quality=88)
    (C.OUT / "r59_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
