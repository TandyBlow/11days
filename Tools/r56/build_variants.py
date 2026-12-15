# -*- coding: utf-8 -*-
"""Generate localized appearance variants and mirrored orientations for R56 shops."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi
from config import SPR, PREV, OUT, SHOPS, VARIANTS, VARIANT_SPECS, SIGN_FACES, CANVAS

FONT = "C:/Windows/Fonts/msyhbd.ttc"


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def hue_dist(h, center):
    d = np.abs(h - center)
    return np.minimum(d, 360.0 - d)


def apply_edit(rgba, edit):
    """Localized HSV hue shift inside a box with soft colour selection."""
    arr = rgba.astype(np.float32) / 255.0
    rgb = arr[..., :3]
    al = arr[..., 3]
    hsv = cv2.cvtColor(rgb.astype(np.float32), cv2.COLOR_RGB2HSV)
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    H, W = al.shape
    xs = np.arange(W, dtype=np.float32)[None, :]
    ys = np.arange(H, dtype=np.float32)[:, None]
    f = float(edit.get("feather", 12.0))
    if "poly" in edit:
        pm = Image.new("L", (W, H), 0)
        ImageDraw.Draw(pm).polygon([tuple(p) for p in edit["poly"]], fill=255)
        spatial = np.asarray(pm, dtype=np.float32) / 255.0
        if f > 0:
            spatial = ndi.gaussian_filter(spatial, f * 0.5)
    else:
        x0, y0, x1, y1 = edit["box"]
        sx = smoothstep((xs - x0 + f) / f) * smoothstep((x1 - xs + f) / f)
        sy = smoothstep((ys - y0 + f) / f) * smoothstep((y1 - ys + f) / f)
        spatial = sx * sy
    for (ex, ey, er) in edit.get("exclude", []):
        d = np.sqrt((xs - ex) ** 2 + (ys - ey) ** 2)
        spatial = spatial * smoothstep((d - er * 0.82) / max(1.0, er * 0.18))
    # soft colour mask
    tol = float(edit.get("tol", 20.0))
    inner = tol * 0.55
    d = hue_dist(h, float(edit["hue"]))
    cw = 1.0 - smoothstep((d - inner) / max(1e-3, tol - inner))
    sat_min = float(edit.get("sat_min", 0.2))
    cw *= smoothstep((s - sat_min + 0.08) / 0.16)
    val_min = float(edit.get("val_min", 0.12))
    cw *= smoothstep((v - val_min + 0.06) / 0.12)
    cw *= (al > 0.1)
    weight = cw * spatial * al
    h2 = h.copy()
    h2 = (h2 + float(edit["shift"])) % 360.0
    s2 = np.clip(s * float(edit.get("sat_scale", 1.0)), 0, 1)
    v2 = np.clip(v * float(edit.get("val_scale", 1.0)), 0, 1)
    hsv2 = np.dstack([h2, s2, v2]).astype(np.float32)
    rgb2 = cv2.cvtColor(hsv2, cv2.COLOR_HSV2RGB)
    out = rgb * (1 - weight[..., None]) + rgb2 * weight[..., None]
    res = np.dstack([np.clip(out, 0, 1), al]) * 255.0
    return res.round().astype(np.uint8), weight


def make_variant(base_rgba, specs):
    img = base_rgba.copy()
    for e in specs:
        img, _ = apply_edit(img, e)
    return img


def restore_sign_face(mirrored, source, face):
    """Paste source sign-face pixels (un-mirrored) at the mirrored centre."""
    cx, cy, rx, ry = face
    H, W = mirrored.shape[:2]
    tx = W - 1 - cx
    out = mirrored.copy()
    x0 = int(max(0, math.floor(min(cx, tx) - rx - 4)))
    x1 = int(min(W, math.ceil(max(cx, tx) + rx + 5)))
    y0 = int(max(0, math.floor(cy - ry - 4)))
    y1 = int(min(H, math.ceil(cy + ry + 5)))
    # source face patch around (cx,cy), destination around (tx,cy)
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    dx = (xx - tx) / rx
    dy = (yy - cy) / ry
    r = np.sqrt(dx * dx + dy * dy)
    edge_px = (1.0 - r) * min(rx, ry)
    w = smoothstep(edge_px / 3.0)
    sx = np.clip(np.round(xx - tx + cx).astype(int), 0, W - 1)
    sy = np.clip(np.round(yy).astype(int), 0, H - 1)
    src = source[sy, sx].astype(np.float32)
    dst = out[y0:y1, x0:x1].astype(np.float32)
    a_src = (src[..., 3:4] / 255.0) * w[..., None]
    a_dst = dst[..., 3:4] / 255.0
    a_out = a_src + a_dst * (1 - a_src)
    rgb = (src[..., :3] * a_src + dst[..., :3] * (a_dst * (1 - a_src))) / np.maximum(a_out, 1e-5)
    dst[..., :3] = np.clip(rgb, 0, 255)
    dst[..., 3:4] = np.clip(a_out * 255.0, 0, 255)
    out[y0:y1, x0:x1] = dst.round().astype(np.uint8)
    return out


def mirror_with_fix(arr, face=None):
    m = arr[:, ::-1].copy()
    if face is not None:
        m = restore_sign_face(m, arr, face)
    return m


def main():
    meta = {}
    font = ImageFont.truetype(FONT, 18)
    preview_dir = PREV / "variants"
    preview_dir.mkdir(parents=True, exist_ok=True)
    for key, cfg in SHOPS.items():
        base_path = SPR / f"{cfg['tag']}_v0_o0.png"
        base = np.asarray(Image.open(base_path).convert("RGBA"))
        face = SIGN_FACES.get(key)
        specs_list = [{"name": "基础原画", "edits": []}] + VARIANT_SPECS.get(key, [])
        assert len(specs_list) == VARIANTS, (key, len(specs_list))
        tiles = []
        meta[key] = {"tag": cfg["tag"], "variants": []}
        for vi, spec in enumerate(specs_list):
            if vi == 0:
                var = base.copy()
            else:
                var = make_variant(base, spec["edits"])
                Image.fromarray(var, "RGBA").save(SPR / f"{cfg['tag']}_v{vi}_o0.png")
            ori1 = mirror_with_fix(var, face)
            Image.fromarray(ori1, "RGBA").save(SPR / f"{cfg['tag']}_v{vi}_o1.png")
            meta[key]["variants"].append({"index": vi, "name": spec["name"], "edits": spec["edits"]})
            # preview tile on grass
            bg = Image.new("RGBA", (CANVAS, CANVAS), (118, 156, 76, 255))
            comp = Image.alpha_composite(bg, Image.fromarray(var, "RGBA")).convert("RGB")
            comp2 = Image.alpha_composite(bg.copy(), Image.fromarray(ori1, "RGBA")).convert("RGB")
            pair = Image.new("RGB", (CANVAS * 2, CANVAS), (24, 26, 28))
            pair.paste(comp, (0, 0)); pair.paste(comp2, (CANVAS, 0))
            # crop to content bbox vertically
            bb = Image.fromarray(var, "RGBA").getbbox()
            crop = (max(0, bb[0] - 60), max(0, bb[1] - 40), min(CANVAS, bb[2] + 60), min(CANVAS, bb[3] + 40))
            pair = pair.crop((crop[0], crop[1], crop[2], crop[3]))
            pair.thumbnail((720, 420), Image.Resampling.LANCZOS)
            tiles.append((f"v{vi} {spec['name']}  o0 | o1", pair))
        sheet = Image.new("RGB", (3 * 740, 470), (24, 26, 28))
        d = ImageDraw.Draw(sheet)
        for i, (label, im) in enumerate(tiles):
            x = i * 740 + 10; y = 34
            sheet.paste(im, (x, y))
            d.text((x, 6), f"{cfg['short']} · {label}", font=font, fill=(255, 232, 150))
        sheet.save(preview_dir / f"{key}_variants.jpg", quality=90)
        print(key, cfg["short"], "variants", [v["name"] for v in meta[key]["variants"]])
    (OUT / "variants_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
