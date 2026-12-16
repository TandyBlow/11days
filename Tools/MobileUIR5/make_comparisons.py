# Builds reference-vs-game comparison sheets and zoom crops for the R5 review package.
import argparse
import os
from PIL import Image, ImageDraw, ImageFont

W, H = 2340, 1080
PAIRS = [
    ("A_daily", "daily.png", "ref_A_daily.png", "A 日常经营"),
    ("B_catalog", "catalog.png", "ref_B_catalog.png", "B 建造菜单"),
    ("C_detail", "detail.png", "ref_C_cafe_detail.png", "C 咖啡馆详情"),
    ("D_placement", "placement.png", "ref_D_placement.png", "D 庭院住宅放置"),
]
ZOOMS = {
    "A_daily": [
        ("clock_date", (0.02, 0.0, 0.27, 0.22)),
        ("resources", (0.27, 0.0, 0.72, 0.16)),
        ("kira", (0.0, 0.64, 0.26, 1.0)),
        ("actions", (0.66, 0.66, 1.0, 1.0)),
    ],
    "B_catalog": [
        ("drawer_left", (0.0, 0.50, 0.55, 1.0)),
        ("drawer_right", (0.45, 0.50, 1.0, 1.0)),
    ],
    "C_detail": [
        ("panel_top", (0.64, 0.10, 1.0, 0.56)),
        ("panel_bottom", (0.64, 0.50, 1.0, 1.0)),
    ],
    "D_placement": [
        ("label_warning", (0.12, 0.10, 0.62, 0.46)),
        ("buttons", (0.14, 0.44, 0.56, 0.80)),
    ],
}


def font(size):
    for p in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"):
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def caption(img, text, f):
    band = 56
    out = Image.new("RGB", (img.width, img.height + band), (248, 244, 232))
    out.paste(img, (0, band))
    ImageDraw.Draw(out).text((20, 10), text, fill=(30, 40, 70), font=f)
    return out


def crop_norm(img, r):
    x0, y0, x1, y1 = r
    return img.crop((int(x0 * img.width), int(y0 * img.height), int(x1 * img.width), int(y1 * img.height)))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=r"docs/MobileUIR5/reference/Reference")
    ap.add_argument("--game", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    f = font(34)
    fz = font(26)
    for key, ref_name, game_name, title in PAIRS:
        ref = Image.open(os.path.join(a.ref, ref_name)).convert("RGB").resize((W, H), Image.LANCZOS)
        game_path = os.path.join(a.game, game_name)
        if not os.path.exists(game_path):
            print("missing", game_path)
            continue
        game = Image.open(game_path).convert("RGB").resize((W, H), Image.LANCZOS)
        top = caption(ref, title + " · 设计参考图（1846×852 放大到 2340×1080）", f)
        bot = caption(game, title + " · Unity 实机同状态截图（2340×1080，真实城镇 + R5 UI）", f)
        sheet = Image.new("RGB", (W, top.height + bot.height), (248, 244, 232))
        sheet.paste(top, (0, 0))
        sheet.paste(bot, (0, top.height))
        sheet.save(os.path.join(a.out, "cmp_%s.jpg" % key), quality=88)
        for zname, reg in ZOOMS.get(key, []):
            rc = crop_norm(ref, reg)
            gc = crop_norm(game, reg)
            scale = min(1100 / rc.width, 900 / rc.height, 1100 / gc.width, 900 / gc.height, 1.6)
            if scale != 1.0:
                rs = (max(1, int(rc.width * scale)), max(1, int(rc.height * scale)))
                rc = rc.resize(rs, Image.LANCZOS)
                gc = gc.resize(rs, Image.LANCZOS)
            lc = caption(rc, "参考 · " + zname, fz)
            gc2 = caption(gc, "实机 · " + zname, fz)
            z = Image.new("RGB", (lc.width + gc2.width + 16, max(lc.height, gc2.height)), (248, 244, 232))
            z.paste(lc, (0, 0))
            z.paste(gc2, (lc.width + 16, 0))
            z.save(os.path.join(a.out, "zoom_%s_%s.jpg" % (key, zname)), quality=88)
        print("ok", key)


if __name__ == "__main__":
    main()
