# -*- coding: utf-8 -*-
"""R42 P3: original-vs-solid sheet and the 18-entry unified lineup."""
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
TEN = [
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
P2 = {
    "Resident_01": "bungalow",
    "Resident_02": "hut",
    "Commercial_04": "shop",
    "Decoration_04": "tower",
}
ORDER = ["FarmLand_01", "Resident_01", "Road_01", "Resident_02", "Resident_03",
         "Resident_04", "Resident_05", "Resident_06", "Commercial_01",
         "Commercial_02", "Commercial_03", "Commercial_04", "Commercial_05",
         "Commercial_06", "Decoration_02", "Decoration_01", "Decoration_03",
         "Decoration_04"]
FONT = ImageFont.load_default(16)


def on_paper(im, w, h, bg=(238, 234, 224)):
    im = im.convert("RGBA")
    im.thumbnail((w, h), Image.LANCZOS)
    out = Image.new("RGBA", (w, h), (*bg, 255))
    out.alpha_composite(im, ((w - im.width) // 2, (h - im.height) // 2))
    return out.convert("RGB")


def main():
    cw, ch, lab = 320, 376, 24
    sheet = Image.new("RGB", (cw * 2, (ch + lab) * len(TEN)), (30, 30, 32))
    d = ImageDraw.Draw(sheet)
    status = []
    for i, (name, sprite) in enumerate(TEN):
        y = i * (ch + lab)
        s = Image.open(ROOT / "Assets/Sprites" / sprite)
        r = Image.open(ROOT / "ArtSource/R42Structures" / name / "render.png")
        sheet.paste(on_paper(s, cw, ch), (0, y + lab))
        sheet.paste(on_paper(r, cw, ch), (cw, y + lab))
        m = json.load(open(ROOT / "ArtSource/R42Structures" / name / "metrics.json", encoding="utf-8"))
        status.append({"name": name, "sprite": sprite, "pass": m["pass"],
                       "kind": m.get("kind"), "base_px": m["footprint_width_px"],
                       "base_err_pct": m["footprint_width_error_pct"],
                       "center_err_px": m["anchor_error_to_grid_center_px"],
                       "max_h": m["max_horizontal_error_deg"],
                       "max_v": m["max_vertical_error_deg"]})
        d.text((4, y + 4), name + " / " + sprite, fill=(240, 240, 240), font=FONT)
        d.text((cw + 4, y + 4), "pass=%s  base=%.1f (%.1f%%)  center=%.1fpx" % (
            m["pass"], m["footprint_width_px"], m["footprint_width_error_pct"],
            m["anchor_error_to_grid_center_px"]),
            fill=(200, 225, 160) if m["pass"] else (240, 150, 140), font=FONT)
    sheet.save(ROOT / "ArtSource/R42Evidence/P3/solid_sheet.png")
    json.dump(status, open(ROOT / "ArtSource/R42Evidence/P3/solid_status.json", "w", encoding="utf-8"),
              ensure_ascii=False, indent=2)

    cols = 6
    lw, lh = 320, 376
    rows = (len(ORDER) + cols - 1) // cols
    lineup = Image.new("RGB", (lw * cols, (lh + lab) * rows), (238, 234, 224))
    dl = ImageDraw.Draw(lineup)
    for i, name in enumerate(ORDER):
        x = (i % cols) * lw
        y = (i // cols) * (lh + lab)
        if name in P2:
            path = ROOT / "ArtSource/R42Sprites" / P2[name] / "color.png"
        else:
            path = ROOT / "ArtSource/R42Structures" / name / "render.png"
        im = Image.open(path).convert("RGBA")
        im.thumbnail((lw - 10, lh - 10), Image.LANCZOS)
        canvas = Image.new("RGBA", (lw, lh), (238, 234, 224, 255))
        canvas.alpha_composite(im, ((lw - im.width) // 2, (lh - im.height) // 2))
        lineup.paste(canvas.convert("RGB"), (x, y + lab))
        dl.text((x + 6, y + 5), name + (" [P2]" if name in P2 else " [P3]"),
                fill=(40, 36, 30), font=FONT)
        dl.rectangle([x, y, x + lw - 1, y + lh + lab - 1], outline=(200, 192, 176))
    lineup.save(ROOT / "ArtSource/R42Evidence/P3/lineup.png")
    print("ok")


if __name__ == "__main__":
    main()
