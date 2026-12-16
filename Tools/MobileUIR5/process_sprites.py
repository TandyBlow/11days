# -*- coding: utf-8 -*-
"""R5 sprite pipeline: clean alpha, bleed edges, trim, extract pearl/tail overlays,
inpaint stretch regions, and emit import metadata for Unity.

Run: python -I Tools/MobileUIR5/process_sprites.py
Inputs : docs/MobileUIR5/source_pack/Sprites (raw 31 PNGs)
Outputs: Assets/Art/MobileUIR5/Sprites/*.png, Assets/Art/MobileUIR5/r5_sprite_import.json,
         docs/MobileUIR5/asset_mapping.json, docs/MobileUIR5/processed_preview.jpg
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "docs", "MobileUIR5", "source_pack", "Sprites")
OUT = os.path.join(ROOT, "Assets", "Art", "MobileUIR5", "Sprites")
DOCS = os.path.join(ROOT, "docs", "MobileUIR5")
PAD = 2
ALPHA_CLEAN = 6   # alpha <= 6 -> 0 (removes stray low-alpha noise)
ALPHA_SOLID = 8   # content bbox threshold

# 9-slice borders in *content* pixel coordinates (left, bottom, right, top).
# Corners cover wave scrolls / pearls; only flat cream + plain edge lines stretch.
PANELS = {
    "resource":  {"slice": (85, 55, 85, 40),  "pearl": (171, 231, 98, 141)},
    "drawer":    {"slice": (165, 140, 165, 115), "pearl": (292, 364, 200, 256)},
    "detail":    {"slice": (110, 175, 110, 120), "pearl": (127, 179, 260, 309)},
    "speech":    {"slice": (85, 45, 85, 25),   "tail": True},
    "placement": {"slice": (85, 45, 85, 25),   "tail": True},
    "tab_on":    {"slice": (125, 50, 125, 28)},
    "tab_off":   {"slice": (125, 50, 125, 28)},
    "primary":   {"slice": (70, 20, 70, 20)},
    "date":      {"slice": None},
}

# Suggested display size (in 1920x1080-design canvas units, uiScale=1) for icons/buttons.
DISPLAY = {
    "build": 196, "move": 170, "demolish": 170, "pause": 92, "speed": 92, "settings": 94,
    "cancel": 150, "confirm": 150, "close": 74, "lock": 96, "entrance": 72,
    "clock": 210, "coins": 76, "people": 76, "goods": 76, "kira": 216,
    "cat_home": 72, "cat_shop": 72, "cat_production": 72, "cat_public": 72, "cat_garden": 72, "cat_road": 72,
}


def load_rgba(path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.uint8).copy()


def save_rgba(arr, path):
    Image.fromarray(arr, "RGBA").save(path)


def clean_and_bleed(arr):
    """Zero faint alpha noise and bleed edge RGB into transparent pixels (3 px)."""
    out = arr.copy()
    a = out[..., 3]
    faint = int(((a > 0) & (a <= ALPHA_CLEAN)).sum())
    out[a <= ALPHA_CLEAN, 3] = 0
    valid = out[..., 3] > 0
    rgb = out[..., :3].astype(np.float32)
    for _ in range(3):
        inv = ~valid
        if not inv.any():
            break
        acc = np.zeros_like(rgb)
        cnt = np.zeros(valid.shape, dtype=np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                sh = np.roll(np.roll(valid, dy, axis=0), dx, axis=1)
                sr = np.roll(np.roll(rgb, dy, axis=0), dx, axis=1)
                m = sh & inv
                acc[m] += sr[m]
                cnt[m] += 1.0
        fill = cnt > 0
        rgb[fill] = acc[fill] / cnt[fill][..., None]
        valid = valid | fill
    out[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    return out, faint


def crop_content(arr):
    ys, xs = np.where(arr[..., 3] > ALPHA_SOLID)
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
    return arr[y0:y1, x0:x1].copy(), (x0, y0, x1, y1)


def pad_arr(arr, pad=PAD):
    h, w = arr.shape[:2]
    out = np.zeros((h + pad * 2, w + pad * 2, 4), dtype=np.uint8)
    out[pad:pad + h, pad:pad + w] = arr
    return out


def feather_edges(arr, left=3, right=3, top=3, bottom=0):
    out = arr.copy()
    h, w = out.shape[:2]
    a = out[..., 3].astype(np.float32)
    for x in range(min(left, w)):
        a[:, x] *= (x + 1) / (left + 1)
    for x in range(min(right, w)):
        a[:, w - 1 - x] *= (x + 1) / (right + 1)
    for y in range(min(top, h)):
        a[y, :] *= (y + 1) / (top + 1)
    for y in range(min(bottom, h)):
        a[h - 1 - y, :] *= (y + 1) / (bottom + 1)
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def inpaint_columns(arr, x0, x1, y0, y1):
    """Replace [x0,x1) x [y0,y1) by horizontal linear interpolation between neighbor strips."""
    h, w = arr.shape[:2]
    x0, x1, y0, y1 = max(1, x0), min(w - 1, x1), max(0, y0), min(h, y1)
    if x1 <= x0 or y1 <= y0:
        return
    left = arr[y0:y1, max(0, x0 - 3):x0].astype(np.float32).mean(axis=1)
    right = arr[y0:y1, x1:min(w, x1 + 3)].astype(np.float32).mean(axis=1)
    span = x1 - x0
    for i in range(span):
        t = (i + 1) / (span + 1)
        arr[y0:y1, x0 + i] = np.clip(left * (1 - t) + right * t, 0, 255).astype(np.uint8)


def extract_tail(arr, name):
    """Find centered pointer tail at bottom, copy it out, patch base from neighbor columns."""
    h, w = arr.shape[:2]
    alpha = arr[..., 3] > ALPHA_SOLID
    bottom = np.zeros(w, dtype=int)
    for x in range(w):
        ys = np.where(alpha[:, x])[0]
        bottom[x] = ys.max() if len(ys) else 0
    sample = np.concatenate([bottom[int(w * 0.28):int(w * 0.42)], bottom[int(w * 0.58):int(w * 0.72)]])
    base = int(np.median(sample))
    tail_cols = [x for x in range(int(w * 0.30), int(w * 0.70)) if bottom[x] > base + 4]
    if not tail_cols:
        print("WARN no tail found for", name)
        return None
    t0, t1 = max(0, min(tail_cols) - 5), min(w - 1, max(tail_cols) + 5)
    y_top = max(0, base - 22)
    tail = arr[y_top:h, t0 - 2 if t0 >= 2 else 0:t1 + 3].copy()
    tail = feather_edges(tail, left=3, right=3, top=3, bottom=1)
    shift = (t1 - t0 + 1) + 14
    patched = arr.copy()
    for y in range(max(0, base - 14), h):
        for x in range(t0, t1 + 1):
            src_x = x - shift if x - shift >= 0 else x + shift
            if 0 <= src_x < w:
                patched[y, x] = arr[y, src_x]
    center_x = (t0 + t1) / 2.0
    meta = {
        "sprite": f"{name}_tail",
        "w": tail.shape[1], "h": tail.shape[0],
        "offset_x": round(center_x - w / 2.0, 1),
    }
    return patched, tail, meta


def nine_slice_preview(panel, borders, scale, tw, th, overlays=()):
    l, b, r, t = borders
    h, w = panel.shape[:2]
    sl, sr, st, sb = int(round(l * scale)), int(round(r * scale)), int(round(t * scale)), int(round(b * scale))
    sw, sh = int(round(w * scale)), int(round(h * scale))
    img = Image.fromarray(panel, "RGBA")
    out_w = max(1, tw)
    out_h = max(1, th)
    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    # source boxes (l, t, r, b)
    xs_src = [0, l, w - r, w]
    ys_src = [0, t, h - b, h]
    xs_dst = [0, sl, out_w - sr, out_w]
    ys_dst = [0, st, out_h - sb, out_h]
    for j in range(3):
        for i in range(3):
            sx0, sx1 = xs_src[i], xs_src[i + 1]
            sy0, sy1 = ys_src[j], ys_src[j + 1]
            dx0, dx1 = xs_dst[i], xs_dst[i + 1]
            dy0, dy1 = ys_dst[j], ys_dst[j + 1]
            if dx1 <= dx0 or dy1 <= dy0 or sx1 <= sx0 or sy1 <= sy0:
                continue
            piece = img.crop((int(round(sx0)), int(round(sy0)), int(round(sx1)), int(round(sy1))))
            piece = piece.resize((dx1 - dx0, dy1 - dy0), Image.BILINEAR)
            canvas.paste(piece, (dx0, dy0), piece)
    for ov_img, ov in overlays:
        ow = max(1, int(round(ov_img.width * scale)))
        oh = max(1, int(round(ov_img.height * scale)))
        oi = ov_img.resize((ow, oh), Image.BILINEAR)
        if ov["anchor"] == "bottom-center":
            px = (out_w - ow) // 2 + int(round(ov["offset_x"] * scale))
            py = out_h - oh
        else:
            px, py = 0, 0
        canvas.alpha_composite(oi, (px, py)) if 0 <= px and 0 <= py and px + ow <= out_w and py + oh <= out_h else canvas.paste(oi, (px, py), oi)
    return canvas


def main():
    os.makedirs(OUT, exist_ok=True)
    files = sorted(f for f in os.listdir(SRC) if f.lower().endswith(".png"))
    mapping = {}
    import_cfg = {}
    preview = Image.new("RGBA", (1500, 1100), (232, 226, 210))
    px = py = 10
    row_h = 0

    for fn in files:
        name = os.path.splitext(fn)[0]
        raw = load_rgba(os.path.join(SRC, fn))
        raw_size = (raw.shape[1], raw.shape[0])
        cleaned, faint = clean_and_bleed(raw)
        content, bbox = crop_content(cleaned)
        overlays = []
        borders = None
        notes = []
        processed = content
        if name in PANELS:
            cfg = PANELS[name]
            if "pearl" in cfg:
                x0, x1, y0, y1 = cfg["pearl"]
                pearl = content[y0:min(y1, content.shape[0]), x0:min(x1, content.shape[1])].copy()
                pearl = feather_edges(pearl, left=4, right=4, top=4, bottom=0)
                pname = f"pearl_{name}"
                save_rgba(pearl, os.path.join(OUT, pname + ".png"))
                overlays.append({"sprite": pname, "w": int(pearl.shape[1]), "h": int(pearl.shape[0]),
                                 "anchor": "bottom-center", "offset_x": 0})
                inpaint_columns(content, x0, x1, y0, min(y1, content.shape[0]))
                notes.append("pearl extracted + horizontal inpaint")
            if cfg.get("tail"):
                res = extract_tail(content, name)
                if res:
                    content, tail, tmeta = res
                    tname = f"{name}_tail"
                    save_rgba(tail, os.path.join(OUT, tname + ".png"))
                    tmeta.update({"h": int(tail.shape[0]), "w": int(tail.shape[1]), "anchor": "bottom-center"})
                    overlays.append(tmeta)
                    notes.append("tail extracted + base patched")
            if cfg.get("slice"):
                l, b, r, t = cfg["slice"]
                borders = [l + PAD, b + PAD, r + PAD, t + PAD]
            processed = pad_arr(content)
        else:
            processed = pad_arr(content)

        out_name = name + ".png"
        save_rgba(processed, os.path.join(OUT, out_name))

        # per-sprite metadata
        a = processed[..., 3]
        ys, xs = np.where(a > 0)
        cy = float(ys.mean()) if len(ys) else 0
        cx = float(xs.mean()) if len(xs) else 0
        meta = {
            "raw": f"docs/MobileUIR5/source_pack/Sprites/{fn}",
            "asset": f"Assets/Art/MobileUIR5/Sprites/{out_name}",
            "raw_canvas": list(raw_size),
            "raw_content_bbox": list(bbox),
            "faint_alpha_pixels_removed": faint,
            "processed_size": [int(processed.shape[1]), int(processed.shape[0])],
            "pad": PAD,
            "nine_slice_lbrt": borders,
            "overlays": overlays,
            "alpha_coverage": round(float((a > ALPHA_SOLID).mean()), 3),
            "visual_centroid_offset": [round(cx - processed.shape[1] / 2.0, 1), round(cy - processed.shape[0] / 2.0, 1)],
            "display_height_1080": DISPLAY.get(name),
            "notes": "; ".join(notes),
        }
        mapping[name] = meta
        import_cfg[name] = {
            "file": f"Assets/Art/MobileUIR5/Sprites/{out_name}",
            "border": borders or [0, 0, 0, 0],
            "sliced": borders is not None,
            "meshType": "FullRect",
        }

        # preview strip (scaled to fit)
        tw = 170
        scale = tw / processed.shape[1]
        im = Image.fromarray(processed, "RGBA")
        im = im.resize((tw, max(1, int(processed.shape[0] * scale))), Image.LANCZOS)
        if px + tw + 20 > preview.width:
            px = 10
            py += row_h + 26
            row_h = 0
        preview.paste(im, (px, py + 14), im)
        ImageDraw.Draw(preview).text((px, py), name, fill=(20, 40, 70))
        px += tw + 16
        row_h = max(row_h, im.height + 18)

    # overlay assets metadata
    for ovname in ("pearl_resource", "pearl_drawer", "pearl_detail", "speech_tail", "placement_tail"):
        p = os.path.join(OUT, ovname + ".png")
        if os.path.exists(p):
            im = Image.open(p)
            import_cfg[ovname] = {"file": f"Assets/Art/MobileUIR5/Sprites/{ovname}.png", "border": [0, 0, 0, 0], "sliced": False, "meshType": "FullRect"}
            mapping[ovname] = {"asset": f"Assets/Art/MobileUIR5/Sprites/{ovname}.png", "processed_size": list(im.size), "derived_from": ovname.split("_")[1] if ovname.startswith("pearl_") else ovname.replace("_tail", "")}

    json.dump(import_cfg, open(os.path.join(ROOT, "Assets", "Art", "MobileUIR5", "r5_sprite_import.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    json.dump(mapping, open(os.path.join(DOCS, "asset_mapping.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    preview.convert("RGB").save(os.path.join(DOCS, "processed_preview.jpg"), quality=88)

    # 9-slice simulation previews (drawer / detail / resource / speech / tabs)
    def with_ov(src, name, scale, tw, th):
        cfg = PANELS[name]
        if not cfg.get("slice"):
            return None
        content_img = Image.open(os.path.join(OUT, name + ".png")).convert("RGBA")
        arr = np.asarray(content_img)[PAD:-PAD, PAD:-PAD]
        ovs = []
        for ov in mapping[name]["overlays"]:
            oi = Image.open(os.path.join(OUT, ov["sprite"] + ".png")).convert("RGBA")
            ovs.append((oi, ov))
        return nine_slice_preview(arr, cfg["slice"], scale, tw, th, ovs)

    sim = Image.new("RGB", (1300, 760), (190, 210, 190))
    d = ImageDraw.Draw(sim)
    dr = with_ov(OUT, "drawer", 1.25, 1180, 320)
    if dr:
        sim.paste(dr, (20, 10), dr); d.text((24, 334), "drawer 1180x320 @1.25", fill=(20, 20, 20))
    dt = with_ov(OUT, "detail", 1.5, 420, 660)
    if dt:
        sim.paste(dt, (20, 356), dt); d.text((24, 342), "detail 420x660 @1.5", fill=(20, 20, 20))
    rs = with_ov(OUT, "resource", 1.0, 330, 141)
    if rs:
        sim.paste(rs, (470, 380), rs); d.text((474, 364), "resource 330x141", fill=(20, 20, 20))
    rs2 = with_ov(OUT, "resource", 1.0, 450, 141)
    if rs2:
        sim.paste(rs2, (470, 540), rs2); d.text((474, 524), "resource 450x141", fill=(20, 20, 20))
    sp = with_ov(OUT, "speech", 1.3, 520, 176)
    if sp:
        sim.paste(sp, (470, 690), sp); d.text((474, 674), "speech 520x176 @1.3", fill=(20, 20, 20))
    sim.save(os.path.join(DOCS, "nine_slice_sim.jpg"), quality=90)
    print("sprites processed:", len(files), "outputs:", len(os.listdir(OUT)))


if __name__ == "__main__":
    main()
