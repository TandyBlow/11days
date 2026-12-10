import os

from PIL import Image, ImageDraw, ImageFont

BASE = r"D:\others\TapTapGameJam\11days_2\ArtSource\R45Evidence\R4.1\r2_triposr"
IN_DIR = os.path.join(BASE, "inputs_prep")
REN_DIR = os.path.join(BASE, "renders")
OUT = os.path.join(BASE, "_render_test", "_review_sheet.png")
NAMES = [
    "rockA_cutout",
    "rockA_repaint",
    "rockA_photo",
    "rockB_cutout",
    "rockB_repaint",
    "rockB_photo",
]
TILE = 320
LABEL = 26
FONT = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 20)

rows = []
for name in NAMES:
    src = Image.open(os.path.join(IN_DIR, name + ".png"))
    if src.mode == "RGBA":
        bg = Image.new("RGB", src.size, (255, 255, 255))
        bg.paste(src, mask=src.split()[3])
        src = bg
    src = src.convert("RGB")
    items = [("input", src)]
    for view in ("front", "threequarter"):
        items.append(
            (view, Image.open(os.path.join(REN_DIR, "%s_%s.png" % (name, view))).convert("RGB"))
        )
    rows.append((name, items))

sheet = Image.new("RGB", (TILE * 3 + 8, (TILE + LABEL) * len(rows)), (230, 230, 230))
draw = ImageDraw.Draw(sheet)
for r, (name, items) in enumerate(rows):
    for c, (view, im) in enumerate(items):
        im.thumbnail((TILE, TILE), Image.LANCZOS)
        x = c * TILE + (TILE - im.width) // 2
        y = r * (TILE + LABEL) + LABEL + (TILE - im.height) // 2
        sheet.paste(im, (x, y))
        draw.text((c * TILE + 4, r * (TILE + LABEL) + 3), "%s %s" % (name, view), fill=(0, 0, 0), font=FONT)
sheet.save(OUT)
print("saved", OUT, sheet.size, flush=True)
