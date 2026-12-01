"""反射在这个尺寸下读不出来（缩到 686，镜像笔画只剩几个像素的黑块）。
换成"湿面反光"：水迹上沿一道亮高光、下沿压暗，字与水迹接触处加一点接触阴影。
这在游戏尺寸下是能看见的"水是湿的、有立体感"的信号。
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7
import gen_logo34 as G34
import gen_logo36 as G36

OUT = L7.OUT
SOURCE = [
    [(0.34, 0.16, 0.26, 0.17, 0.3), (0.46, 0.24, 0.19, 0.13, -0.4)],
    [(0.42, 0.50, 0.28, 0.19, 0.1), (0.54, 0.58, 0.20, 0.14, 0.6), (0.36, 0.42, 0.16, 0.11, 0.0)],
    [(0.60, 0.82, 0.22, 0.15, -0.2), (0.68, 0.90, 0.15, 0.10, 0.5)],
]


def wet_sheen(size, groups, strength=1.0):
    """沿着每块水迹的上沿加高光、下沿压暗，做出液面的弧度。"""
    W, H = size
    total = np.zeros((H, W), np.float32)
    hi = np.zeros((H, W), np.float32)
    lo = np.zeros((H, W), np.float32)

    for blobs in groups:
        m = G34.round_mask(size, blobs, blur=2.2)
        total = np.maximum(total, m)

        # 上沿：把 mask 往下挪几像素再相减，得到上边缘带
        shift = 5
        down = np.roll(m, shift, axis=0)
        up = np.roll(m, -shift, axis=0)
        top_band = np.clip(m - down, 0, 1)
        bot_band = np.clip(m - up, 0, 1)

        w = G34.lowfreq(size, 18, 8, 31)               # 高光不要是均匀一条
        hi = np.maximum(hi, top_band * (0.5 + 0.9 * w))
        lo = np.maximum(lo, bot_band * (0.4 + 0.8 * (1 - w)))

    hi = np.asarray(Image.fromarray((hi * 255).clip(0, 255).astype(np.uint8), "L")
                    .filter(ImageFilter.GaussianBlur(3)), np.float32) / 255.0
    lo = np.asarray(Image.fromarray((lo * 255).clip(0, 255).astype(np.uint8), "L")
                    .filter(ImageFilter.GaussianBlur(4)), np.float32) / 255.0
    return hi * strength, lo * strength, total


def assemble(alpha=0.62, mix=0.88, pad_ratio=0.55, sheen=1.0):
    import gen_logo21 as L21, gen_logo22 as G22
    body = L21.vertical(G22.REG, 250, ["第", "十一", "日"], 0.30, [-6, 0, 8], 6, 1.6)
    a_mask = body.getchannel("A")
    pad = int(body.width * pad_ratio)
    size = (body.width + pad * 2, int(body.height * 1.12))
    grad = G34.gradient(size)
    gx, gy = pad, (size[1] - body.height) // 2
    glyph = G36.glyph_with_gradient(size, a_mask, grad[gy:gy + body.height, gx:gx + body.width],
                                    mix=mix, deepen=0.66)

    groups = [[(0.5 + (cx - 0.54) * 1.05, cy, rx, ry, rot) for (cx, cy, rx, ry, rot) in blobs]
              for blobs in SOURCE]

    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    canvas.alpha_composite(G34.puddle_layer(size, alpha=alpha, blur=2.2, groups=groups))

    hi, lo, total = wet_sheen(size, groups, sheen)
    base = np.asarray(canvas).astype(np.float32)
    base[..., :3] = base[..., :3] * (1 - lo[..., None] * 0.45) + 255 * 0  # 下沿压暗
    base[..., :3] = base[..., :3] + (255 - base[..., :3]) * (hi[..., None] * 0.55)  # 上沿提亮
    canvas = Image.fromarray(base.clip(0, 255).astype(np.uint8), "RGBA")

    # 字落在水迹上的接触阴影：字往下偏几像素的暗影，只在水迹里
    gs = glyph.size
    contact = glyph.getchannel("A").filter(ImageFilter.GaussianBlur(6)).point(lambda v: int(v * 0.45))
    cs = Image.new("RGBA", gs, (0, 0, 0, 0))
    cs.alpha_composite(Image.merge("RGBA", [Image.new("L", gs, 8)] * 3 + [contact]))
    box = Image.fromarray((np.clip(total[gy:gy + gs[1], gx:gx + gs[0]], 0, 1) * 255)
                          .astype(np.uint8), "L")
    cs.putalpha(Image.composite(cs.getchannel("A"), Image.new("L", gs, 0), box))
    canvas.alpha_composite(cs, (gx + 1, gy + 5))
    canvas.alpha_composite(glyph, (gx, gy))
    return canvas


if __name__ == "__main__":
    body = assemble()
    body = body.crop(body.getbbox())
    body.save(os.path.join(OUT, "_logo39_asset.png"))
    print("asset", body.size)

    cg = Image.open(L7.CG).convert("RGBA")
    cw, ch = cg.size
    th = int(ch * 0.50)
    tw = int(body.width * th / body.height)
    b = body.resize((tw, th), Image.LANCZOS)
    cg.alpha_composite(b, (cw - tw - int(cw * 0.022), int(ch * 0.05)))
    crop = cg.crop((int(cw * 0.56), 0, cw, int(ch * 0.58))).convert("RGB")
    crop.save(os.path.join(OUT, "_logo39_crop.jpg"), quality=90, optimize=True)
    cg.convert("RGB").resize((686, 386), Image.LANCZOS).save(os.path.join(OUT, "_logo39_real.jpg"), quality=88, optimize=True)
    print("ok", os.path.getsize(os.path.join(OUT, "_logo39_crop.jpg")) // 1024, "KB")
