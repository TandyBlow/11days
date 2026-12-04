"""Align generated expression portraits by eye centers and cut soft eye patches for Unity."""
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "Kira_01_final.png"
GEN = ROOT / "ArtSource" / "Props" / "gen_r19" / "kira_faces"
OUT = ROOT / "Assets" / "Resources" / "Kira"
# target eye patch box in portrait pixels
BOX = (210, 105, 430, 180)
META_TEMPLATE = ROOT / "Assets" / "Sprites" / "Kira_01_final.png.meta"

VARIANTS = {
    "happy": "p_happy.png",
    "worried": "p_worried.png",
    "hesitant": "p_hesitant.png",
    "cold": "p_cold.png",
    "relieved": "p_relieved.png",
    "blink": "p_blink.png",
}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    src = Image.open(SRC).convert("RGBA")
    src_rgb = on_light(src)
    orig = eye_centers(src_rgb) or ((275.1, 139.2), (358.6, 147.5))
    omid = ((orig[0][0] + orig[1][0]) / 2, (orig[0][1] + orig[1][1]) / 2)
    odist = abs(orig[1][0] - orig[0][0])
    sheet = []
    for name, file in VARIANTS.items():
        path = GEN / file
        if not path.exists():
            print("skip missing", file)
            continue
        gen = on_light(Image.open(path).convert("RGBA"))
        centers = eye_centers(gen) or orig
        gmid = ((centers[0][0] + centers[1][0]) / 2, (centers[0][1] + centers[1][1]) / 2)
        gdist = max(10.0, abs(centers[1][0] - centers[0][0]))
        s = odist / gdist
        # map generated coordinates into source coordinates around the eye midpoint
        a = s
        c = omid[0] - s * gmid[0]
        f = omid[1] - s * gmid[1]
        aligned = gen.transform(gen.size, Image.AFFINE, (a, 0, c, 0, a, f), Image.BICUBIC)
        patch = aligned.crop(BOX)
        mask = patch_mask(patch.size)
        patch = match_colors(src_rgb.crop(BOX), patch, mask)
        out = patch.convert("RGBA")
        out.putalpha(mask)
        dest = OUT / ("Eyes_" + name + ".png")
        out.save(dest)
        write_meta(dest)
        print("saved", dest.name, out.size, f"scale={s:.3f}", f"centers={centers}")
        sheet.append((name, out))
    contact(sheet)


def on_light(im):
    bg = Image.new("RGBA", im.size, (236, 228, 214, 255))
    bg.alpha_composite(im)
    return bg.convert("RGB")


def eye_centers(im):
    a = np.asarray(im, dtype=np.float32) / 255.0
    g = a.mean(axis=2)
    ys, xs = np.mgrid[0:g.shape[0], 0:g.shape[1]]
    region = (xs >= 200) & (xs <= 460) & (ys >= 105) & (ys <= 175) & (g < 0.42)
    left, right = region & (xs < 325), region & (xs >= 325)
    def c(m):
        if m.sum() < 5:
            return None
        return (float(xs[m].mean()), float(ys[m].mean()))
    l, r = c(left), c(right)
    return (l, r) if l and r else None


def patch_mask(size):
    w, h = size
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    d.ellipse([20, 7, w - 21, h - 8], fill=255)
    return m.filter(ImageFilter.GaussianBlur(10))


def match_colors(base, gen, mask):
    b = np.asarray(base, dtype=np.float32)
    g = np.asarray(gen, dtype=np.float32)
    m = np.asarray(mask, dtype=np.float32) > 32
    if m.sum() < 100:
        return gen
    bgray = b.mean(axis=2)
    ggray = g.mean(axis=2)
    skin = m & (bgray > 0.55) & (ggray > 0.55)
    if skin.sum() > 50:
        m = skin
    for ch in range(3):
        bm, bs = b[..., ch][m].mean(), b[..., ch][m].std() + 1e-3
        gm, gs = g[..., ch][m].mean(), g[..., ch][m].std() + 1e-3
        g[..., ch] = (g[..., ch] - gm) * (bs / gs) * 0.8 + bm + (g[..., ch] - gm) * 0.2
    return Image.fromarray(np.uint8(np.clip(g, 0, 255)), "RGB")


def contact(items):
    if not items:
        return
    cell_w, cell_h = 220 * 3, 75 * 3
    sheet = Image.new("RGBA", (cell_w * len(items), cell_h + 26), (30, 30, 30, 255))
    d = ImageDraw.Draw(sheet)
    for i, (name, im) in enumerate(items):
        big = im.resize((cell_w, cell_h), Image.LANCZOS)
        sheet.alpha_composite(big, (i * cell_w, 26))
        d.text((i * cell_w + 6, 7), name, fill=(255, 255, 255))
    path = ROOT / "Review" / "evidence" / "kira_eyes19.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(path, quality=92)
    print("contact", path)


def write_meta(path):
    tpl = META_TEMPLATE.read_text(encoding="utf-8")
    guid = hashlib.md5(str(path).encode()).hexdigest()
    lines = tpl.splitlines()
    out = []
    for line in lines:
        if line.startswith("guid:"):
            out.append("guid: " + guid)
        elif line.startswith("  spriteBorder:"):
            out.append("  spriteBorder: {x: 0, y: 0, z: 0, w: 0}")
        elif line.startswith("  alphaIsTransparency:"):
            out.append("  alphaIsTransparency: 1")
        elif line.startswith("    textureCompression:"):
            out.append("    textureCompression: 0")
        else:
            out.append(line)
    path.with_suffix(path.suffix + ".meta").write_text("\n".join(out) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
