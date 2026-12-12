"""Comparison sheets for the R47 watercolor and art passes."""
from PIL import Image, ImageDraw, ImageFont
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "_simshots/strata_stage"
OUT = ROOT / "ArtReview_R47/compare"
PANEL = (1600, 900)
BAR = 40

WC = [
    ("stage", "未处理 · R46 基准"),
    ("wcs", "水彩 R2 · 全场景弱化"),
    ("wct", "水彩 R2 · 仅地形与海水"),
    ("wcb", "水彩 R2 · 建筑弱纸纹"),
]
ART = [("stage", "未处理 · R46 基准"), ("art", "美术改善 · 材质/阴影/海水/光照")]


def font(size):
    for path in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\msyhbd.ttc"):
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            pass
    return ImageFont.load_default()


def sheet(name, rows, view):
    img = Image.new("RGB", (PANEL[0], len(rows) * (PANEL[1] + BAR)), "#1c1a17")
    draw = ImageDraw.Draw(img)
    f = font(24)
    for i, (prefix, label) in enumerate(rows):
        src = SRC / f"{prefix}_{view}.png"
        panel = Image.open(src).convert("RGB").resize(PANEL, Image.LANCZOS)
        y = i * (PANEL[1] + BAR)
        img.paste(panel, (0, y + BAR))
        draw.text((18, y + 8), label, font=f, fill="#f4efe4")
    OUT.mkdir(parents=True, exist_ok=True)
    img.save(OUT / name, optimize=True)
    print(name)


for view in ("village", "concept", "orbit"):
    sheet(f"wc2_{view}.png", WC, view)
for view in ("village", "concept"):
    sheet(f"art_{view}.png", ART, view)
sheet("water_diagnosis.png", [("wcs", "弱化水彩 · 含浅海 Tide"), ("wcdry", "同一机位 · 隐藏 Tide")], "orbit")
