"""Verify baked island detail + runtime GroundCover/TrampledPatch layering.

Read-only: reads Round 30 screenshots, writes only to _simshots/ground_verify/.
Run: & "D:\\software\\Anaconda\\python.exe" Tools/evidence/verify_ground_layers.py
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"D:\others\TapTapGameJam\11days_2")
ITEM = ROOT / "_simshots" / "r30_accept" / "items"
OUT = ROOT / "_simshots" / "ground_verify"
OUT.mkdir(parents=True, exist_ok=True)

ENTRANCE_SRC = ITEM / "03_day5_town_1080.png"
MEADOW_SRC = ITEM / "05_dense_town_1080.png"
ENTRANCE_CROP = (1340, 480, 1660, 800)
MEADOW_CROP = (1300, 170, 1820, 690)


def load_crop(path, box):
    return Image.open(path).convert("RGBA").crop(box)


def highpass(gray):
    blur = gray.filter(ImageFilter.GaussianBlur(3))
    return np.abs(np.asarray(gray, np.float32) - np.asarray(blur, np.float32))


def green_excess(im):
    a = np.asarray(im.convert("RGB"), np.float32)
    return a[:, :, 1] - 0.5 * (a[:, :, 0] + a[:, :, 2])


def make_dirt(size, seed=7):
    rng = np.random.default_rng(seed)
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w]
    cx, cy = w / 2.0, h / 2.0
    dx = (xx - cx) / (w * 0.46)
    dy = (yy - cy) / (h * 0.40)
    radial = np.sqrt(dx * dx + dy * dy)
    wobble = 0.10 * np.sin(np.arctan2(dy, dx) * 5 + 1.7)
    mask = np.clip(1.10 - radial - wobble, 0.0, 1.0)
    mask = mask * mask * (3 - 2 * mask)
    # 低频斑驳，避免自身高频噪声与草叶混淆
    low = rng.normal(0, 0.5, (h // 8 + 2, w // 8 + 2)).astype(np.float32)
    low = np.asarray(Image.fromarray(low).resize((w, h), Image.BICUBIC), np.float32)
    base = np.array([0.31, 0.23, 0.15], np.float32)
    rgb = np.clip(base[None, None, :] * (1.0 + 0.18 * low[..., None]), 0, 1) * 255
    alpha = np.clip(mask, 0, 1) * 255
    arr = np.dstack([rgb[..., 0], rgb[..., 1], rgb[..., 2], alpha]).astype(np.uint8)
    return Image.fromarray(arr, "RGBA")


def composite_decal(crop, decal, center, alpha):
    layer = Image.new("RGBA", crop.size, (0, 0, 0, 0))
    px = int(center[0] - decal.width / 2)
    py = int(center[1] - decal.height / 2)
    layer.alpha_composite(decal, (px, py))
    a = np.asarray(layer, np.float32)
    a[..., 3] *= alpha
    layer = Image.fromarray(a.astype(np.uint8), "RGBA")
    return Image.alpha_composite(crop, layer), (px, py, decal.width, decal.height)


def stroke_metrics(orig, comp, bbox, decal):
    x, y, w, h = bbox
    ho = highpass(orig.convert("L"))[y:y + h, x:x + w]
    hc = highpass(comp.convert("L"))[y:y + h, x:x + w]
    core = np.asarray(decal)[..., 3][:h, :w] > 200
    if core.sum() < 64:
        return {"p97": 0.0, "corr": 0.0, "pixels": int(core.sum())}
    a = ho[core]
    b = hc[core]
    corr = float(np.corrcoef(a, b)[0, 1]) if a.std() > 0 else 0.0
    return {
        "p97": float(np.percentile(b, 97)),
        "corr": corr,
        "pixels": int(core.sum()),
    }


def label(im, text):
    out = im.copy()
    d = ImageDraw.Draw(out)
    d.rectangle((0, 0, out.width, 22), fill=(20, 18, 16, 220))
    d.text((6, 5), text, fill=(235, 228, 210))
    return out


def entrance_test():
    crop = load_crop(ENTRANCE_SRC, ENTRANCE_CROP)
    decal = make_dirt((240, 160))
    center = (crop.width // 2, crop.height - 80)
    alphas = [0.5, 0.8, 0.85, 0.9]
    panels = []
    rows = ["alpha | residual p97 | blade corr"]
    for a in alphas:
        comp, bbox = composite_decal(crop, decal, center, a)
        m = stroke_metrics(crop, comp, bbox, decal)
        rows.append(f"{a:0.2f} | {m['p97']:.1f} | {m['corr']:.2f}")
        panels.append(label(comp, f"dirt alpha {a:0.2f}"))
    strip = Image.new("RGBA", (crop.width * len(panels), crop.height), (0, 0, 0, 255))
    for i, p in enumerate(panels):
        strip.alpha_composite(p, (i * crop.width, 0))
    strip.save(OUT / "entrance_decals.png")
    zoom = panels[-1].crop((center[0] - 120, center[1] - 80, center[0] + 120, center[1] + 80))
    zoom = zoom.resize((zoom.width * 4, zoom.height * 4), Image.NEAREST)
    zoom.save(OUT / "entrance_decal_090_4x.png")
    return rows


def draw_tufts(im, points, seed=11):
    rng = np.random.default_rng(seed)
    d = ImageDraw.Draw(im)
    for (x, y) in points:
        for _ in range(int(rng.integers(4, 7))):
            dx = rng.normal(0, 1.8)
            h = rng.uniform(8, 15)
            c = (int(rng.uniform(118, 165)), int(rng.uniform(170, 210)), int(rng.uniform(92, 132)), 255)
            d.line((x + dx, y - h, x + dx * 0.4, y), fill=c, width=2)
    return im


def clump_base(im, centers, radius=52):
    layer = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for (x, y) in centers:
        d.ellipse((x - radius, y - radius * 0.5, x + radius, y + radius * 0.5),
                  fill=(58, 84, 48, 46))
    return Image.alpha_composite(im, layer)


def cluster_points(cx, cy, count, radius, rng):
    pts = []
    for _ in range(count):
        a = rng.uniform(0, 2 * np.pi)
        r = radius * np.sqrt(rng.uniform(0, 1))
        pts.append((cx + np.cos(a) * r, cy + np.sin(a) * r))
    return pts


def quadrat_dispersion(im, cell=128):
    hp = np.asarray(highpass(im.convert("L")), np.float32)
    h, w = hp.shape
    counts = []
    for y in range(0, h - cell + 1, cell):
        for x in range(0, w - cell + 1, cell):
            counts.append(float((hp[y:y + cell, x:x + cell] > 9).sum()))
    counts = np.array(counts)
    if counts.mean() <= 0:
        return 0.0, 0.0
    return float(counts.std() / counts.mean()), float(counts.mean())


def count_dispersion(points, w, h, cell=128):
    counts = np.zeros((max(1, h // cell), max(1, w // cell)), np.float32)
    for (x, y) in points:
        counts[min(counts.shape[0] - 1, int(y) // cell),
               min(counts.shape[1] - 1, int(x) // cell)] += 1
    if counts.mean() <= 0:
        return 0.0
    return float(counts.std() / counts.mean())


def meadow_test():
    crop = load_crop(MEADOW_SRC, MEADOW_CROP)
    rng = np.random.default_rng(5)
    centers = [(crop.width * 0.28, crop.height * 0.62), (crop.width * 0.70, crop.height * 0.36),
               (crop.width * 0.58, crop.height * 0.78), (crop.width * 0.16, crop.height * 0.28)]
    base = crop.copy()
    plus1 = clump_base(crop.copy(), centers)
    pts1 = []
    for c in centers:
        pts1 += cluster_points(c[0], c[1], 40, 44, rng)
    draw_tufts(plus1, pts1, seed=21)
    plus2 = clump_base(crop.copy(), centers)
    pts2 = []
    for c in centers:
        pts2 += cluster_points(c[0], c[1], 80, 44, rng)
    draw_tufts(plus2, pts2, seed=22)
    rows = []
    for name, im, pts in (("base", base, []), ("+1x clusters", plus1, pts1), ("+2x clusters", plus2, pts2)):
        disp, mean = quadrat_dispersion(im)
        cdisp = count_dispersion(pts, crop.width, crop.height) if pts else 0.0
        rows.append(f"{name} | image dispersion {disp:.2f} | mean {mean:.0f} | tuft-count dispersion {cdisp:.2f}")
    panels = [label(base, "base (baked uniform)"), label(plus1, "+1x clusters"), label(plus2, "+2x clusters")]
    strip = Image.new("RGBA", (crop.width * len(panels), crop.height), (0, 0, 0, 255))
    for i, p in enumerate(panels):
        strip.alpha_composite(p, (i * crop.width, 0))
    strip.save(OUT / "meadow_density_ab.png")
    return rows


def main():
    ent = entrance_test()
    mea = meadow_test()
    report = ["Round 31 ground layering verification", ""]
    report += ["## Entrance decal coverage (residual = through decal)", *ent, ""]
    report += ["## Meadow density A/B", *mea, ""]
    report += [
        "Read: blade corr drops as alpha rises; 0.9 should read as covered.",
        "Clusters: tuft-count dispersion >> base proves the additive layer can vary density.",
        "Decision: overlay-only viable if 0.9 covers blades visually and clusters read;",
        "otherwise re-bake the base with density noise (separate art change).",
    ]
    (OUT / "summary.txt").write_text("\n".join(report), encoding="utf-8")
    print("\n".join(report))


if __name__ == "__main__":
    main()
