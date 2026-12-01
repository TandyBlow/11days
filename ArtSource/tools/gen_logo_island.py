"""色块不是垫在字下面当基座，而是整个铺在字的**后面**（背景），
形状用游戏里那张岛图的真实轮廓，字压在它上面。
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7
import gen_logo21 as L21
import gen_logo22 as G22
import gen_logo34 as G34
import gen_logo36 as G36
import gen_logo41 as G41

OUT = L7.OUT


def assemble(scale=0.95, alpha=0.55, mix=0.88):
    body = L21.vertical(G22.REG, 250, ["第", "十一", "日"], 0.30, [-6, 0, 8], 6, 1.6)
    a_mask = body.getchannel("A")

    # 岛的轮廓按"字高"放大，作为背景铺满字块
    isl_h = int(body.height * scale)
    im = Image.open(G41.ISLAND_SRC).convert("RGBA")
    a = np.asarray(im)
    rgb = a[..., :3].astype(int)
    m = ((np.abs(rgb[..., 0] - rgb[..., 1]) > 10) | (rgb[..., 2] < 200)).astype(np.uint8) * 255
    mask = Image.fromarray(m, "L")
    mask = mask.crop(mask.getbbox())
    isl_w = int(mask.width * isl_h / mask.height)
    mask = mask.resize((isl_w, isl_h), Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.0))
    isl = np.asarray(mask, np.float32) / 255.0

    pad = 30
    size = (max(isl_w, body.width) + pad * 2, isl_h + pad * 2)
    grad = G34.gradient(size)

    m_full = np.zeros((size[1], size[0]), np.float32)
    ix = (size[0] - isl_w) // 2
    iy = (size[1] - isl_h) // 2
    m_full[iy:iy + isl_h, ix:ix + isl_w] = isl

    gx = (size[0] - body.width) // 2
    gy = (size[1] - body.height) // 2
    glyph = G36.glyph_with_gradient(size, a_mask, grad[gy:gy + body.height, gx:gx + body.width],
                                    mix=mix, deepen=0.66)

    gran = G34.lowfreq(size, 12, 5, 77)
    fine = G34.lowfreq(size, 3, 1, 41)
    a_isl = m_full * alpha * (0.86 + 0.16 * gran)
    rgb_isl = grad * (0.92 + 0.12 * gran[..., None] + 0.05 * fine[..., None])

    down = np.roll(m_full, 6, axis=0)
    up = np.roll(m_full, -6, axis=0)
    top_band = np.clip(m_full - down, 0, 1)
    bot_band = np.clip(m_full - up, 0, 1)
    wav = G34.lowfreq(size, 20, 9, 31)
    hi = np.clip(top_band * (0.45 + 0.9 * wav), 0, 1)
    lo = np.clip(bot_band * (0.4 + 0.8 * (1 - wav)), 0, 1)
    hi = np.asarray(Image.fromarray((hi * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(3)), np.float32) / 255.0
    lo = np.asarray(Image.fromarray((lo * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(4)), np.float32) / 255.0
    rgb_isl = rgb_isl * (1 - lo[..., None] * 0.45)
    rgb_isl = rgb_isl + (255 - rgb_isl) * (hi[..., None] * 0.5)

    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    canvas.alpha_composite(Image.fromarray(np.dstack([rgb_isl, np.clip(a_isl, 0, 1) * 255])
                                           .clip(0, 255).astype(np.uint8), "RGBA"))
    canvas.alpha_composite(glyph, (gx, gy))
    return canvas


if __name__ == "__main__":
    body = assemble().crop(lambda: None) if False else assemble()
    body = body.crop(body.getbbox())
    body.save(os.path.join(OUT, "_logo42_asset.png"))
    print("asset", body.size)

    cg = Image.open(L7.CG).convert("RGBA")
    cw, ch = cg.size
    th = int(ch * 0.56)
    tw = int(body.width * th / body.height)
    b = body.resize((tw, th), Image.LANCZOS)
    cg.alpha_composite(b, (cw - tw - int(cw * 0.03), int(ch * 0.04)))
    cg.crop((int(cw * 0.50), 0, cw, int(ch * 0.70))).convert("RGB").save(
        os.path.join(OUT, "_logo42_crop.jpg"), quality=90, optimize=True)
    cg.convert("RGB").resize((686, 386), Image.LANCZOS).save(
        os.path.join(OUT, "_logo42_real.jpg"), quality=88, optimize=True)
    print("ok", os.path.getsize(os.path.join(OUT, "_logo42_crop.jpg")) // 1024, "KB")
