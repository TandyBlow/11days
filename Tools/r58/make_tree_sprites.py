"""R58 tree sprites: clean residue, scale by world height, place trunk contact on pivot."""
import json
import os
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from config import ROOT, ART_DIR, EVAL, PREVIEW

OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "R58", "TreeSprites")
ICON_DIR = os.path.join(ROOT, "Assets", "Resources", "TownIcons")
EVAL_DIR = str(EVAL)
PREVIEW_DIR = str(PREVIEW)
CANVAS = 1200
PIVOT_Y_FROM_BOTTOM = 50
CONTACT_X = 600
CONTACT_Y = CANVAS - PIVOT_Y_FROM_BOTTOM

# world heights: shop cafe door ~0.24 world / villager 0.52 world; existing 2x2 trees 1.05-1.50, 3x3 2.02
TREES = [
    ("r58_tree_round_2x2", "01_圆冠阔叶树.png", "圆冠阔叶树 2×2", 2, 2, 1.70),
    ("r58_tree_lemon_2x2", "02_柠檬树.png", "柠檬树 2×2", 2, 2, 1.30),
    ("r58_tree_jacaranda_2x2", "03_蓝花楹.png", "蓝花楹 2×2", 2, 2, 1.75),
    ("r58_tree_cypress_1x1", "04_意大利柏树.png", "意大利柏树 1×1", 1, 1, 1.85),
    ("r58_tree_palm_2x2", "05_海滨棕榈.png", "海滨棕榈 2×2", 2, 2, 1.70),
    ("r58_tree_pink_2x2", "06_粉花乔木.png", "粉花乔木 2×2", 2, 2, 1.55),
    ("r58_tree_oak_3x3", "07_遮阴橡树.png", "遮阴橡树 3×3", 3, 3, 1.98),
    ("r58_tree_maple_1x1", "08_庭院小树.png", "庭院红枫 1×1", 1, 1, 1.05),
]


def clean_residue(rgba):
    a = rgba[..., 3].astype(np.int32)
    out = rgba.copy()
    solid = a > 64
    dist = ndimage.distance_transform_edt(~solid)
    kill = (a > 0) & (a <= 14) & (dist > 4)
    out[kill, 3] = 0
    lab, n = ndimage.label(out[..., 3] > 8)
    if n > 1:
        sizes = ndimage.sum(np.ones_like(a), lab, range(1, n + 1))
        for i, s in enumerate(sizes):
            if s < 24 and i + 1 != int(np.argmax(sizes)) + 1:
                out[lab == i + 1, 3] = 0
    out[out[..., 3] == 0, :3] = 0
    return out, int(kill.sum())


def resize_rgba(rgba, new_w, new_h):
    f = rgba.astype(np.float32)
    f[..., :3] *= f[..., 3:4] / 255.0
    chans = []
    for c in range(4):
        im = Image.fromarray(f[..., c], mode="F").resize((new_w, new_h), Image.LANCZOS)
        chans.append(np.asarray(im))
    a = np.clip(chans[3], 0, 255)
    rgb = np.zeros((new_h, new_w, 3), np.float32)
    mask = a > 1.0
    for c in range(3):
        rgb[..., c][mask] = np.clip(chans[c][mask] / (a[mask] / 255.0), 0, 255)
    out = np.zeros((new_h, new_w, 4), np.uint8)
    out[..., :3] = np.clip(rgb + 0.5, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(a + 0.5, 0, 255).astype(np.uint8)
    return out


def find_contact(rgba):
    a = rgba[..., 3]
    ys, xs = np.where(a > 8)
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())
    band_h = max(4, int(round((y1 - y0 + 1) * 0.03)))
    band = a[y1 - band_h + 1:y1 + 1, :].astype(np.float64)
    col = band.sum(axis=0)
    col[col < 60] = 0
    if col.sum() <= 0:
        cx = (x0 + x1) * 0.5
    else:
        cx = float((np.arange(a.shape[1]) * col).sum() / col.sum())
    return cx, float(y1), (x0, x1, y0, y1)


def process_one(tag, src_name, display, w, h, world_h):
    src = os.path.join(ART_DIR, src_name)
    im = Image.open(src).convert("RGBA")
    rgba = np.asarray(im).copy()
    cleaned, killed = clean_residue(rgba)
    cx, bottom, bbox = find_contact(cleaned)
    x0, x1, y0, y1 = bbox
    content_h = y1 - y0 + 1
    content_w = x1 - x0 + 1
    target_px = world_h / 0.002
    scale = target_px / content_h
    new_w = max(1, int(round(rgba.shape[1] * scale)))
    new_h = max(1, int(round(rgba.shape[0] * scale)))
    resized = resize_rgba(cleaned, new_w, new_h)
    canvas = np.zeros((CANVAS, CANVAS, 4), np.uint8)
    px = int(round(CONTACT_X - cx * scale))
    py = int(round(CONTACT_Y - bottom * scale))
    sx0, sy0 = max(0, -px), max(0, -py)
    dx0, dy0 = max(0, px), max(0, py)
    cw = min(new_w - sx0, CANVAS - dx0)
    ch = min(new_h - sy0, CANVAS - dy0)
    canvas[dy0:dy0 + ch, dx0:dx0 + cw] = resized[sy0:sy0 + ch, sx0:sx0 + cw]
    clipped = int(new_w > CANVAS or new_h > CANVAS or px < 0 or py < 0 or px + new_w > CANVAS or py + new_h > CANVAS)
    os.makedirs(OUT_DIR, exist_ok=True)
    out_path = os.path.join(OUT_DIR, tag + ".png")
    Image.fromarray(canvas, "RGBA").save(out_path)

    ys, xs = np.where(canvas[..., 3] > 8)
    ox0, ox1, oy0, oy1 = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())
    crop = Image.fromarray(canvas[oy0:oy1 + 1, ox0:ox1 + 1], "RGBA")
    icon = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    s = min(460.0 / crop.width, 460.0 / crop.height)
    crop = crop.resize((max(1, int(round(crop.width * s))), max(1, int(round(crop.height * s)))), Image.LANCZOS)
    icon.alpha_composite(crop, ((512 - crop.width) // 2, (512 - crop.height) // 2))
    os.makedirs(ICON_DIR, exist_ok=True)
    Image.fromarray(np.asarray(icon), "RGBA").save(os.path.join(ICON_DIR, tag + ".png"))

    info = {
        "tag": tag, "display": display, "size": [w, h], "source": src_name,
        "sourceSize": [rgba.shape[1], rgba.shape[0]],
        "sourceBBox": [x0, x1, y0, y1], "sourceContent": [content_w, content_h],
        "contact": [round(cx, 1), bottom], "residuePixelsRemoved": killed,
        "scale": round(scale, 4), "targetWorldHeight": world_h,
        "worldHeight": round((oy1 - oy0 + 1) * 0.002, 3), "worldWidth": round((ox1 - ox0 + 1) * 0.002, 3),
        "pivotWorld": [round((CONTACT_X - 600) * 0.002, 3) + 0.0, 0.0],
        "canvasBBox": [ox0, ox1, oy0, oy1], "contactOnCanvas": [CONTACT_X, CONTACT_Y],
        "footAtCanvasBottom": int(oy1), "clipped": clipped,
    }
    return info, canvas


def main():
    os.makedirs(EVAL_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    infos = []
    thumbs = []
    for tag, src, display, w, h, wh in TREES:
        info, canvas = process_one(tag, src, display, w, h, wh)
        infos.append(info)
        print(tag, "worldH", info["worldHeight"], "worldW", info["worldWidth"], "scale", info["scale"],
              "contact", info["contact"], "killed", info["residuePixelsRemoved"], "clipped", info["clipped"])
        th = Image.fromarray(canvas, "RGBA").resize((300, 300), Image.LANCZOS)
        thumbs.append(th)
    with open(os.path.join(EVAL_DIR, "tree_sprites.json"), "w", encoding="utf-8") as f:
        json.dump(infos, f, ensure_ascii=False, indent=1)

    cell = 320
    for bg_name, bg in [("grass", (126, 160, 84)), ("dark", (34, 34, 34))]:
        sheet = Image.new("RGBA", (cell * 4, cell * 2), bg + (255,))
        for i, th in enumerate(thumbs):
            sheet.alpha_composite(th, ((i % 4) * cell + 10, (i // 4) * cell + 10))
        sheet.convert("RGB").save(os.path.join(PREVIEW_DIR, "_tree_sprites_" + bg_name + ".jpg"), quality=92)
    print("done")


if __name__ == "__main__":
    main()
