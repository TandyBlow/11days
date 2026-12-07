# -*- coding: utf-8 -*-
"""Four-way hut comparison sheet: A material / B material+C9 / C projection / D Unity."""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
AB = os.path.join(ROOT, "ArtSource", "R40Blender", "ab")
PROJ = os.path.join(ROOT, "ArtSource", "R40Blender", "projected")
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "compare")
PAPER = (245, 238, 225, 255)
CELL = 600
LABEL_H = 54


def font(size):
    p = r"C:\Windows\Fonts\msyh.ttc"
    return ImageFont.truetype(p, size) if os.path.exists(p) else ImageFont.load_default()


def on_paper(path):
    im = Image.open(path).convert("RGBA")
    bg = Image.new("RGBA", im.size, PAPER)
    bg.alpha_composite(im)
    return bg


def fit(im, size):
    k = min(size / im.width, size / im.height)
    return im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    f = font(26)
    panels = [
        (on_paper(os.path.join(AB, "hut_A.png")), "A 分面材质 + 三点光"),
        (on_paper(os.path.join(AB, "hut_B.png")), "B 分面材质 + C9 水彩"),
        (on_paper(os.path.join(PROJ, "hut_proj_day.png")), "C 整栋重绘 + 相机投影"),
    ]
    game = Image.open(os.path.join(ROOT, "_simshots", "r40_night_final2.png")).convert("RGBA")
    panels.append((game.crop((100, 520, 700, 1080)), "D C 进 Unity（动画/窗光/居民）"))
    sheet = Image.new("RGBA", (CELL * 2, (CELL + LABEL_H) * 2), PAPER)
    d = ImageDraw.Draw(sheet)
    for i, (im, label) in enumerate(panels):
        x = (i % 2) * CELL
        y = (i // 2) * (CELL + LABEL_H)
        cell = Image.new("RGBA", (CELL, CELL), PAPER)
        t = fit(im, CELL - 20)
        cell.alpha_composite(t, ((CELL - t.width) // 2, (CELL - t.height) // 2))
        sheet.paste(cell, (x, y))
        d.rectangle([x, y, x + CELL - 1, y + CELL + LABEL_H - 1], outline=(170, 150, 120, 255), width=2)
        d.text((x + 16, y + CELL + 8), label, font=f, fill=(40, 34, 28, 255))
    sheet.convert("RGB").save(os.path.join(OUT, "abcd_hut.png"))
    print("saved abcd_hut.png")


if __name__ == "__main__":
    main()
