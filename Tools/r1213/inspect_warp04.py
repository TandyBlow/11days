from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213/ext_day10"
OUT = ROOT / "_r1213/audit/warp04"
OUT.mkdir(parents=True, exist_ok=True)


def load(p):
    return Image.open(p).convert("RGBA")


def comp(img, size=600):
    bg = Image.new("RGBA", img.size, (245, 245, 240, 255))
    out = Image.alpha_composite(bg, img)
    return out.resize((size, size), Image.LANCZOS).convert("RGB")


items = [
    ("normal r53_warp04_8x8", ROOT / "Assets/Resources/R53/Sprites/r53_warp04_8x8.png", False),
    ("old world open", ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house/d10_house_base_r53_warp04_open_SE_000.png", False),
    ("optional world open", EXT / "Optional/base_r53_warp04/d10_house_base_r53_warp04_open_SE_000.png", False),
    ("old world warn", ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house/d10_house_base_r53_warp04_warn_SE_000.png", False),
    ("optional world warn", EXT / "Optional/base_r53_warp04/d10_house_base_r53_warp04_warn_SE_000.png", False),
    ("optional world empty", EXT / "Optional/base_r53_warp04/d10_house_base_r53_warp04_empty_SE_000.png", False),
    ("ext R73 21 open", EXT / "R73/houses/21/open.png", True),
    ("ext R73 21 warn", EXT / "R73/houses/21/warn.png", True),
]
W, H = 600, 600
sheet = Image.new("RGB", (W * 4, H * 2), (230, 230, 225))
for idx, (label, path, is_overlay) in enumerate(items):
    im = load(path)
    if idx == 0:
        # markers on normal: old (443,756), proposed (870,986) in 1200 canvas; scale if different size
        sx, sy = im.size[0] / 1200.0, im.size[1] / 1200.0
        tile = Image.alpha_composite(Image.new("RGBA", im.size, (245, 245, 240, 255)), im)
        dr = ImageDraw.Draw(tile)
        for (px, py, col) in ((443 * sx, 756 * sy, (255, 30, 30, 255)), (870 * sx, 986 * sy, (20, 200, 40, 255))):
            dr.ellipse([px - 14, py - 14, px + 14, py + 14], outline=col, width=6)
        tile = tile.resize((W, H), Image.LANCZOS).convert("RGB")
    else:
        # show overlay over checker/dark for visibility
        base_col = (236, 232, 222, 255) if not is_overlay else (60, 64, 72, 255)
        tile = comp(im, W) if not is_overlay else Image.alpha_composite(Image.new("RGBA", im.size, base_col), im).resize((W, H), Image.LANCZOS).convert("RGB")
    sheet.paste(tile, ((idx % 4) * W, (idx // 4) * H))
    d = ImageDraw.Draw(sheet)
    x = (idx % 4) * W; y = (idx // 4) * H
    d.rectangle([x + 4, y + 4, x + 420, y + 30], fill=(20, 20, 20))
    d.text((x + 10, y + 10), label, fill=(255, 255, 255))
sheet.save(OUT / "warp04_sheet.jpg", quality=88)
print("saved", OUT / "warp04_sheet.jpg")
for label, path, _ in items:
    im = Image.open(path)
    print(label, path.name, im.size, im.mode, path.stat().st_size)
