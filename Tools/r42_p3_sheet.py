# -*- coding: utf-8 -*-
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

root = Path(r"D:/others/TapTapGameJam/11days_2")
pairs = [
    ("Resident_03", "Resident_03_final.png"),
    ("Resident_04", "Resident_04_final.png"),
    ("Resident_05", "Resident_05_final.png"),
    ("Resident_06", "Resident_07_final.png"),
    ("Commercial_01", "Shop_1.png"),
    ("Commercial_02", "Shop_2.png"),
    ("Commercial_03", "Shop_3.png"),
    ("Commercial_05", "Shop_5.png"),
    ("Commercial_06", "Shop_6.png"),
    ("FarmLand_01", "Farmland_00_final.png"),
]
cw, ch = 320, 376
lab = 22
sheet = Image.new("RGB", (cw * 2, (ch + lab) * len(pairs)), (30, 30, 32))
draw = ImageDraw.Draw(sheet)
font = ImageFont.load_default(16)
status = []
for i, (name, sprite) in enumerate(pairs):
    sy = i * (ch + lab)
    s = Image.open(root / "Assets/Sprites" / sprite).convert("RGBA")
    s.thumbnail((cw, ch), Image.LANCZOS)
    canvas = Image.new("RGBA", (cw, ch), (30, 30, 32, 255))
    canvas.alpha_composite(s, ((cw - s.width) // 2, (ch - s.height) // 2))
    sheet.paste(canvas.convert("RGB"), (0, sy + lab))
    bpath = root / "ArtSource/R42Structures" / name / "block.png"
    b = Image.open(bpath).convert("RGBA")
    b.thumbnail((cw, ch), Image.LANCZOS)
    canvas = Image.new("RGBA", (cw, ch), (30, 30, 32, 255))
    canvas.alpha_composite(b, ((cw - b.width) // 2, (ch - b.height) // 2))
    sheet.paste(canvas.convert("RGB"), (cw, sy + lab))
    mpath = root / "ArtSource/R42Structures" / name / "metrics.json"
    m = json.load(open(mpath, encoding="utf-8"))
    cam = json.load(open(root / "ArtSource/R42Structures" / name / "camera.json", encoding="utf-8"))
    draw.text((4, sy + 3), name + " / " + sprite, fill=(240, 240, 240), font=font)
    draw.text((cw + 4, sy + 3),
              "pass=%s  base=%.1f (%.1f%%)  center=%.1fpx" % (
                  m["pass"], m["footprint_width_px"], m["footprint_width_error_pct"],
                  m["anchor_error_to_grid_center_px"]),
              fill=(200, 220, 160) if m["pass"] else (240, 150, 140), font=font)
    status.append({"name": name, "sprite": sprite, "pass": m["pass"],
                   "base_px": m["footprint_width_px"],
                   "base_err_pct": m["footprint_width_error_pct"],
                   "center_err_px": m["anchor_error_to_grid_center_px"],
                   "planes": len(cam["planes"])})
sheet.save(root / "ArtSource/R42Evidence/P3/structure_sheet.png")
json.dump(status, open(root / "ArtSource/R42Evidence/P3/structure_status.json", "w", encoding="utf-8"),
          ensure_ascii=False, indent=2)
print("ok")
