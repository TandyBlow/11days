"""Compose same-camera comparison sheets for the Strata stage captures."""
from PIL import Image, ImageDraw, ImageFont
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "_simshots/strata_stage"
OUT = ROOT / "ArtReview_R46/compare"
GROUPS = [("stage", "未处理"), ("wc", "WaterColorFilter 默认参数"), ("ink", "CIPR 材质")]
VIEWS = [("concept", "全岛 · 概念机位"), ("village", "村庄 · 游戏机位"), ("orbit", "环视 · 透视机位")]
PANEL = (1600, 900)
BAR = 40


def font(size):
    for path in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\msyhbd.ttc"):
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            pass
    return ImageFont.load_default()


def sheet(view, suffix, title):
    rows = len(GROUPS)
    img = Image.new("RGB", (PANEL[0], rows * (PANEL[1] + BAR)), "#1c1a17")
    draw = ImageDraw.Draw(img)
    f = font(24)
    for i, (prefix, label) in enumerate(GROUPS):
        src = SRC / f"{prefix}_{view}{suffix}.png"
        panel = Image.open(src).convert("RGB").resize(PANEL, Image.LANCZOS)
        y = i * (PANEL[1] + BAR)
        img.paste(panel, (0, y + BAR))
        draw.text((18, y + 8), f"{label} · {title}", font=f, fill="#f4efe4")
    OUT.mkdir(parents=True, exist_ok=True)
    out = OUT / f"compare_{view}{suffix.replace('_terrain', '_terrain')}.png"
    img.save(out, optimize=True)
    print(out)


for view, title in VIEWS:
    sheet(view, "", title)
for view in ("concept", "village"):
    sheet(view, "_terrain", "地形无建筑对照")
