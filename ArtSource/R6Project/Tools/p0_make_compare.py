# Build original/migrated side-by-side sheets and difference metrics for P0.
import json
import os
import sys
from PIL import Image, ImageChops, ImageDraw, ImageStat

NAMES = [
    "Main_Camera", "Shot1", "Shot2", "Shot3", "Shot4", "FishermansBay",
    "ShaggyCove", "BlimpCamera", "Cutscene_TopDown", "DroneCam", "CM_vcam1",
    "GameView_Iso", "GameView_Iso_Pier",
]
W, H = 960, 540
TW, TH = 480, 270


def main(base):
    orig = os.path.join(base, "original")
    migr = os.path.join(base, "migrated")
    out = os.path.join(base, "compare")
    os.makedirs(out, exist_ok=True)
    metrics = {}
    thumbs = []
    for name in NAMES:
        pa = os.path.join(orig, name + ".png")
        pb = os.path.join(migr, name + ".png")
        if not (os.path.exists(pa) and os.path.exists(pb)):
            continue
        a = Image.open(pa).convert("RGB")
        b = Image.open(pb).convert("RGB")
        aa, bb = a.resize((W, H)), b.resize((W, H))
        diff = ImageChops.difference(aa, bb)
        mean = [round(v, 2) for v in ImageStat.Stat(diff).mean]
        metrics[name] = {"mae_rgb": mean, "mae": round(sum(mean) / 3, 2)}
        canvas = Image.new("RGB", (W * 2, H + 36), (24, 24, 24))
        canvas.paste(aa, (0, 36))
        canvas.paste(bb, (W, 36))
        draw = ImageDraw.Draw(canvas)
        draw.text((12, 10), "original  " + name, fill=(255, 255, 255))
        draw.text((W + 12, 10), "migrated  " + name, fill=(255, 255, 255))
        canvas.save(os.path.join(out, name + "_compare.png"))
        ta, tb = a.resize((TW, TH)), b.resize((TW, TH))
        pair = Image.new("RGB", (TW, TH * 2 + 24), (24, 24, 24))
        pair.paste(ta, (0, 0))
        pair.paste(tb, (0, TH + 24))
        ImageDraw.Draw(pair).text((6, TH + 4), name + "  orig / migrated", fill=(255, 255, 255))
        thumbs.append(pair)
    if thumbs:
        cols = 3
        rows = (len(thumbs) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * TW, rows * (TH * 2 + 24)), (24, 24, 24))
        for i, im in enumerate(thumbs):
            sheet.paste(im, ((i % cols) * TW, (i // cols) * (TH * 2 + 24)))
        sheet.save(os.path.join(out, "contact_sheet.png"))
    with open(os.path.join(out, "metrics.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, indent=2)
    print("compared", len(metrics), "shots ->", out)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else r"_simshots\boat_attack_captures")
