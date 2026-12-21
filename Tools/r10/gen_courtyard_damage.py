# -*- coding: utf-8 -*-
"""R10: synthesize aligned damaged/critical overlays for courtyard_house from Art03 frame 0001."""
import json
import math
import os
import random
from PIL import Image, ImageDraw
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MANIFEST = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "art01_manifest.json")
COLLAPSE = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "collapse_manifest.json")
ART03 = os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "Art03")
OUT = os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "Art01", "assets_destruction", "destroy")
CANVAS = 1200


def warp_to_official(src_path, scale, tx, ty):
    im = Image.open(src_path).convert("RGBA")
    w = int(round(im.width * scale))
    h = int(round(im.height * scale))
    up = im.resize((w, h), Image.LANCZOS)
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    ox = int(round(-tx))
    oy = int(round(-ty))
    canvas.alpha_composite(up, (max(0, ox), max(0, oy))) if ox >= 0 and oy >= 0 else None
    if ox < 0 or oy < 0:
        box = (max(0, -ox), max(0, -oy), max(0, -ox) + CANVAS, max(0, -oy) + CANVAS)
        crop = up.crop(box)
        canvas.paste(crop, (0, 0))
    return canvas


def damage(img, level, seed):
    rng = random.Random(seed)
    arr = np.array(img, dtype=np.uint8)
    h, w = arr.shape[:2]
    a = arr[:, :, 3]
    ys, xs = np.nonzero(a > 128)
    y0, y1, x0, x1 = int(ys.min()), int(ys.max()), int(xs.min()), int(xs.max())
    bh = y1 - y0
    bw = x1 - x0
    # soot / darken upper structure
    top = y0 + int(bh * (0.62 if level == "critical" else 0.5))
    band = np.zeros((h, w), dtype=np.float32)
    band[y0:top, x0:x1] = 1.0
    band[y0:y0 + int(bh * 0.12), x0:x1] = 1.25
    band = np.clip(band, 0, 1)
    k = 0.80 if level == "critical" else 0.90
    for c in range(3):
        ch = arr[:, :, c].astype(np.float32)
        ch = ch * (1.0 - band * (1.0 - k))
        arr[:, :, c] = np.clip(ch, 0, 255).astype(np.uint8)

    out = Image.fromarray(arr, "RGBA")
    d = ImageDraw.Draw(out)
    mask_ok = a > 128
    # cracks: jagged vertical-ish walks on upper walls/roof
    n_cracks = 7 if level == "critical" else 4
    for ci in range(n_cracks):
        for _ in range(60):
            sx = rng.randint(x0 + int(bw * 0.12), x1 - int(bw * 0.12))
            sy = rng.randint(y0 + int(bh * 0.10), y0 + int(bh * 0.40))
            if mask_ok[sy, sx]:
                break
        else:
            continue
        pts = [(sx, sy)]
        cx, cy = float(sx), float(sy)
        segs = rng.randint(5, 9) if level == "critical" else rng.randint(3, 6)
        lean = rng.uniform(-0.45, 0.45)
        for s in range(segs):
            cx += lean * rng.uniform(14, 34) + rng.uniform(-16, 16)
            cy += rng.uniform(18, 38)
            pts.append((int(cx), int(cy)))
        lw = rng.randint(7, 12) if level == "critical" else rng.randint(5, 8)
        d.line(pts, fill=(42, 31, 27, 225), width=lw, joint="curve")
        for (px, py) in pts[1::2]:
            r = rng.randint(6, 12)
            d.ellipse([px - r, py - r, px + r, py + r], fill=(52, 38, 32, 215))
        # short branch
        bx, by = pts[len(pts) // 2]
        d.line([(bx, by), (bx + rng.randint(-30, 30), by + rng.randint(14, 34))], fill=(42, 31, 27, 210), width=max(4, lw - 2))

    # broken holes in roof band
    n_holes = 6 if level == "critical" else 3
    hr = (24, 48) if level == "critical" else (14, 28)
    for hi in range(n_holes):
        for _ in range(80):
            hx = rng.randint(x0 + int(bw * 0.15), x1 - int(bw * 0.15))
            hy = rng.randint(y0 + int(bh * 0.08), y0 + int(bh * 0.42))
            if mask_ok[hy, hx]:
                break
        else:
            continue
        r = rng.randint(hr[0], hr[1])
        poly = []
        n = 9
        for k2 in range(n):
            ang = 2 * math.pi * k2 / n
            rr = r * rng.uniform(0.55, 1.15)
            poly.append((hx + math.cos(ang) * rr, hy + math.sin(ang) * rr * 0.72))
        d.polygon(poly, fill=(0, 0, 0, 0))
        # broken tile rim
        for k2 in range(n):
            p1 = poly[k2]
            p2 = poly[(k2 + 1) % n]
            d.line([p1, p2], fill=(70, 46, 34, 235), width=6)
        # dark inner shadow rim
        inner = [(hx + (px - hx) * 0.82, hy + (py - hy) * 0.82) for (px, py) in poly]
        for k2 in range(n):
            d.line([inner[k2], inner[(k2 + 1) % n]], fill=(30, 22, 20, 190), width=4)

    # falling rubble specks below holes / cracks
    for _ in range(26 if level == "critical" else 12):
        rx = rng.randint(x0 + int(bw * 0.2), x1 - int(bw * 0.2))
        ry = rng.randint(y0 + int(bh * 0.35), min(y1, y0 + int(bh * 0.86)))
        rr = rng.randint(3, 7)
        col = rng.choice([(120, 78, 52, 230), (152, 110, 74, 220), (96, 84, 80, 220)])
        d.polygon([(rx - rr, ry), (rx, ry - rr * 0.7), (rx + rr, ry + rr * 0.3), (rx - rr * 0.2, ry + rr)], fill=col)

    # keep holes transparent (lines drawn later may have painted inside holes)
    return out


def main():
    man = json.load(open(MANIFEST, encoding="utf-8"))
    col = json.load(open(COLLAPSE, encoding="utf-8"))
    seq = col["sequences"]["r53_courtyard_house"]
    os.makedirs(OUT, exist_ok=True)
    entry = {
        "rid": "r53_courtyard_house", "kind": "house", "cn": "庭院小屋", "size": [8, 8],
        "source": "Assets/StreamingAssets/Day10R7/Art03/r53_courtyard_house_SE/0001.png",
        "stateOrder": ["intact", "damaged", "critical", "ruin"],
        "anchors": {"ground": [0.5, 0.041667], "footprintCells": [8, 8]},
        "collapse": {"duration": 2.9},
        "states": {},
        "note": "R10 damaged/critical overlays synthesized from Art03 frame 0001 aligned to official 1200 canvas; destruction plays Art03 sequence",
    }
    for d in ("SE", "SW"):
        s = seq[d]
        sc = s["align"]["scale"]
        tx, ty = s["align"]["translate"]
        base = warp_to_official(os.path.join(ART03, s["frames"][0]["file"]), sc, tx, ty)
        states = {}
        for level, seed in (("damaged", 1101 if d == "SE" else 1102), ("critical", 1201 if d == "SE" else 1202)):
            im = damage(base, level, seed)
            fn = "d10_destroy_r53_courtyard_house_%s_%s_000.png" % (level, d)
            im.save(os.path.join(OUT, fn))
            states[level] = "assets_destruction/destroy/" + fn
            print("wrote", fn, im.size)
        entry["states"][d] = states
    man["buildings"]["r53_courtyard_house"] = entry
    json.dump(man, open(MANIFEST, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("manifest buildings", len(man["buildings"]))


if __name__ == "__main__":
    main()
