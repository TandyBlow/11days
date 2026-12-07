# -*- coding: utf-8 -*-
"""Side-by-side R39 sprite vs Blender camera-projection render at 500 px/world."""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
R39 = os.path.join(ROOT, "ArtSource", "R39Final")
GAME = os.path.join(ROOT, "ArtSource", "R40Blender", "game")
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "compare")
GRASS = (118, 146, 78, 255)
W, H = 1600, 1100
BASE_W = 566  # 4x4 footprint diamond at 500 px/world

PAIRS = [
    ("hut", "Resident_02_final.png", "hut_game_day.png", "高脚屋 R39 sprite", "高脚屋 C-projection"),
    ("shop", "Shop_4.png", "shop_game_day.png", "鱼店 R39 sprite", "鱼店 C-projection"),
]
NIGHT = [("hut", "hut_game_day.png", "hut_game_night.png"), ("shop", "shop_game_day.png", "shop_game_night.png")]


def font(size):
    p = r"C:\Windows\Fonts\msyh.ttc"
    return ImageFont.truetype(p, size) if os.path.exists(p) else ImageFont.load_default()


def paste_anchored(canvas, im, cx, bottom):
    px = int(round(cx - im.width / 2.0))
    py = bottom - im.height
    canvas.alpha_composite(im, (px, py))


def ground_marker(d, cx, bottom):
    half_w, half_h = BASE_W // 2, BASE_W // 4
    d.line([(cx - half_w, bottom - half_h), (cx, bottom - 2 * half_h), (cx + half_w, bottom - half_h), (cx, bottom)],
           fill=(255, 255, 0, 200), width=2)


def main():
    os.makedirs(OUT, exist_ok=True)
    f = font(30)
    for key, r39_name, render_name, left, right in PAIRS:
        c = Image.new("RGBA", (W, H), GRASS)
        d = ImageDraw.Draw(c)
        cw = W // 2
        for cx, path, label, src in [(cw // 2 + 80, R39, left, r39_name), (cw + cw // 2 - 80, GAME, right, render_name)]:
            im = Image.open(os.path.join(path, src)).convert("RGBA")
            paste_anchored(c, im, cx, H - 90)
            ground_marker(d, cx, H - 90)
            d.text((cx - 150, H - 64), label, font=f, fill=(30, 30, 30, 255))
        c.convert("RGB").save(os.path.join(OUT, "compare_" + key + "_day.png"))
        print("saved compare_" + key + "_day.png")
    for key, day_name, night_name in NIGHT:
        c = Image.new("RGBA", (W, H), GRASS)
        d = ImageDraw.Draw(c)
        cw = W // 2
        for cx, src, label in [(cw // 2 + 80, day_name, key + " C day"), (cw + cw // 2 - 80, night_name, key + " C night")]:
            im = Image.open(os.path.join(GAME, src)).convert("RGBA")
            paste_anchored(c, im, cx, H - 90)
            ground_marker(d, cx, H - 90)
            d.text((cx - 120, H - 64), label, font=f, fill=(30, 30, 30, 255))
        c.convert("RGB").save(os.path.join(OUT, "compare_" + key + "_night.png"))
        print("saved compare_" + key + "_night.png")


if __name__ == "__main__":
    main()
