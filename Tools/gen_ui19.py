"""Round 19 UI theme sprites: washi+wood, picture book, night glass.

Outputs PNGs into Assets/Resources/UI19 and a contact sheet into Review/evidence.
"""
import hashlib
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "Resources" / "UI19"
EVIDENCE = ROOT / "Review" / "evidence"
SS = 4


def rgba(hex_color, alpha=255):
    hex_color = hex_color.lstrip("#")
    return (int(hex_color[0:2], 16), int(hex_color[2:4], 16), int(hex_color[4:6], 16), alpha)


def noise_layer(size, amount, scale=1.0, seed=0):
    rng = np.random.default_rng(seed)
    h = w = size
    small = rng.normal(0, amount, (max(2, int(h / scale)), max(2, int(w / scale))))
    img = Image.fromarray(np.uint8(np.clip(small * 128 + 128, 0, 255)), "L").resize((w, h), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0 - 0.5


def apply_noise(img, amount=0.05, scale=2.0, seed=0):
    arr = np.asarray(img, dtype=np.float32)
    n = noise_layer(img.width, amount, scale, seed)[..., None]
    arr[..., :3] = np.clip(arr[..., :3] + n * 255.0, 0, 255)
    return Image.fromarray(np.uint8(arr), "RGBA")


def rounded_mask(size, radius, inset=0):
    w, h = size if isinstance(size, tuple) else (size, size)
    big = (w * SS, h * SS)
    mask = Image.new("L", big, 0)
    d = ImageDraw.Draw(mask)
    d.rounded_rectangle(
        [inset * SS, inset * SS, big[0] - 1 - inset * SS, big[1] - 1 - inset * SS],
        radius=radius * SS, fill=255,
    )
    return mask.resize((w, h), Image.LANCZOS)


def radial_mask(size, power=1.6):
    big = size * SS
    yy, xx = np.mgrid[0:big, 0:big]
    cx = cy = (big - 1) / 2.0
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / (big * 0.5)
    a = np.clip(1.0 - d, 0, 1) ** power
    img = Image.fromarray(np.uint8(a * 255), "L")
    return img.resize((size, size), Image.LANCZOS)


def fill_rgba(size, color):
    return Image.new("RGBA", (size, size), color)


def paste_masked(base, layer, mask, pos=(0, 0)):
    base.paste(layer, pos, mask)


def draw_paper(size, radius, inset, base, noise_seed, fiber_alpha=0.018):
    img = fill_rgba(size, base)
    # soft top-left light and slow mottling; keep the grain nearly invisible
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    light = (1.0 - (xx + yy) / (size * 2.0)) * 0.05
    arr = np.asarray(img, dtype=np.float32)
    arr[..., :3] = np.clip(arr[..., :3] * (0.98 + light[..., None]), 0, 255)
    img = Image.fromarray(np.uint8(arr), "RGBA")
    img = apply_noise(img, 0.010, 9.0, noise_seed)
    img = apply_noise(img, 0.006, 1.6, noise_seed + 1)
    if fiber_alpha > 0:
        draw = ImageDraw.Draw(img, "RGBA")
        rng = random.Random(noise_seed)
        for _ in range(max(4, size // 24)):
            x = rng.uniform(0, size)
            y = rng.uniform(0, size)
            length = rng.uniform(4, 14)
            ang = rng.uniform(-0.2, 0.2)
            draw.line(
                [x, y, x + math.cos(ang) * length, y + math.sin(ang) * length],
                fill=(120, 90, 60, int(fiber_alpha * 255)), width=1,
            )
    mask = rounded_mask(size, radius, inset)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(img, (0, 0), mask)
    return out, mask


def draw_wood(size, base, seed, horizontal=True):
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    t = (yy if horizontal else xx) / size
    grain = (np.sin(t * 38.0 + np.sin(t * 7.0) * 1.4) * 0.5 + 0.5) * 0.55
    grain += np.sin(t * 91.0 + 1.3) * 0.15
    grain += noise_layer(size, 0.22, 1.4, seed)
    grain += noise_layer(size, 0.10, 5.0, seed + 3)
    arr = np.zeros((size, size, 4), np.float32)
    for c in range(3):
        arr[..., c] = base[c] * (0.72 + grain * 0.42)
    arr[..., 3] = 255
    return Image.fromarray(np.uint8(np.clip(arr, 0, 255)), "RGBA")


def rounded_mask_wh(w, h, radius, inset=0):
    big = (w * SS, h * SS)
    mask = Image.new("L", big, 0)
    d = ImageDraw.Draw(mask)
    d.rounded_rectangle(
        [inset * SS, inset * SS, big[0] - 1 - inset * SS, big[1] - 1 - inset * SS],
        radius=radius * SS, fill=255,
    )
    return mask.resize((w, h), Image.LANCZOS)


def outline(img, radius, inset, color, width):
    big = img.size[0] * SS
    layer = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle(
        [inset * SS, inset * SS, big - 1 - inset * SS, big - 1 - inset * SS],
        radius=radius * SS, outline=color, width=width * SS,
    )
    return layer.resize(img.size, Image.LANCZOS)


def inner_light(img, radius, inset, color, width):
    return outline(img, radius, inset, color, width)


# ---------------------------------------------------------------- theme A

def theme_a():
    size = 512
    wood = draw_wood(size, rgba("#3b2a1e"), 11)
    wood = apply_noise(wood, 0.03, 6.0, 12)
    paper, mask = draw_paper(size, 22, 0, rgba("#f4e8d0"), 21)
    outer = rounded_mask(size, 40, 4)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(wood, (0, 0), outer)
    # paper inset
    inset = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    p = paper.resize((size - 56, size - 56), Image.LANCZOS)
    pm = rounded_mask(size - 56, 20, 0)
    inset.paste(p, (28, 28), pm)
    out.alpha_composite(inset)
    out.alpha_composite(outline(out, 38, 6, rgba("#c9a25a", 190), 2))
    out.alpha_composite(outline(out, 20, 27, rgba("#c9a25a", 140), 2))
    out.alpha_composite(outline(out, 24, 34, rgba("#2a1c12", 120), 1))
    save("a_panel_9s", out, border=72)

    size = 320
    card, _ = draw_paper(size, 18, 0, rgba("#f8eedb"), 31)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(card, (0, 0), rounded_mask(size, 18, 0))
    out.alpha_composite(outline(out, 16, 4, rgba("#9a7449", 210), 2))
    out.alpha_composite(outline(out, 12, 10, rgba("#d8b878", 120), 1))
    draw = ImageDraw.Draw(out)
    draw.line([(18, size - 76), (size - 18, size - 76)], fill=rgba("#b08a55", 90), width=2)
    save("a_card_9s", out, border=30)

    for name, on in (("a_tab_on", True), ("a_tab_off", False)):
        size = 128
        if on:
            base = draw_wood(size, rgba("#3b2a1e"), 42)
            out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
            out.paste(base, (0, 0), rounded_mask(size, 16, 2))
            paper, _ = draw_paper(size - 20, 10, 0, rgba("#f6ebd4"), 43)
            out.paste(paper, (10, 10), rounded_mask(size - 20, 10, 0))
            out.alpha_composite(outline(out, 12, 8, rgba("#b4472e", 210), 2))
            out.alpha_composite(outline(out, 15, 1, rgba("#c9a25a", 200), 2))
            hole = rgba("#1b130c", 255)
        else:
            paper, _ = draw_paper(size, 16, 0, rgba("#e9dcc2"), 44)
            out = paper
            out.alpha_composite(outline(out, 14, 2, rgba("#8a6a45", 200), 2))
            out.alpha_composite(outline(out, 12, 7, rgba("#c9a25a", 90), 1))
            hole = rgba("#6b5136", 255)
        # hanging hole
        draw = ImageDraw.Draw(out)
        draw.ellipse([56, 4, 72, 20], fill=hole, outline=rgba("#c9a25a", 140))
        save(name, out)

    size = 256
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    disc = draw_wood(size, rgba("#3b2a1e"), 51)
    out.paste(disc, (0, 0), radial_mask(size, 0.35))
    out.alpha_composite(outline(out, 124, 12, rgba("#c9a25a", 220), 3))
    out.alpha_composite(outline(out, 112, 26, rgba("#c9a25a", 120), 2))
    inner, _ = draw_paper(size - 80, 84, 0, rgba("#f4e8d0"), 52)
    out.paste(inner.resize((size - 80, size - 80), Image.LANCZOS), (40, 40), radial_mask(size - 80, 0.9))
    save("a_build", out)

    size = (1024, 150)
    wood = draw_wood(1024, rgba("#3b2a1e"), 61).resize(size, Image.LANCZOS)
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    out.paste(wood, (0, 0), rounded_mask(1024, 26, 0).resize(size, Image.LANCZOS))
    paper, _ = draw_paper(1024, 20, 0, rgba("#f4e8d0"), 62)
    out.paste(paper.resize((1024 - 44, 150 - 34), Image.LANCZOS), (22, 17))
    out.alpha_composite(outline_img(out, 28, 4, rgba("#c9a25a", 170), 3))
    draw = ImageDraw.Draw(out)
    for x in (18, 1024 - 18):
        draw.ellipse([x - 7, 71, x + 7, 85], fill=rgba("#c9a25a", 230))
    save("a_hud", out)

    size = (900, 108)
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    paper, _ = draw_paper(900, 18, 0, rgba("#f6ecd6"), 71)
    out.paste(paper.resize(size, Image.LANCZOS), (0, 0), rounded_mask(900, 18, 0).resize(size, Image.LANCZOS))
    out.alpha_composite(outline_img(out, 16, 3, rgba("#9a7449", 180), 2))
    draw = ImageDraw.Draw(out)
    draw.polygon([(0, 0), (26, 0), (10, 108), (0, 108)], fill=rgba("#b4472e", 200))
    draw.polygon([(900, 0), (874, 0), (890, 108), (900, 108)], fill=rgba("#b4472e", 200))
    save("a_banner", out)

    size = 96
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    d.ellipse([2, 2, 94, 94], fill=rgba("#b4472e", 235), outline=rgba("#7d2a1a", 255), width=3)
    d.ellipse([10, 10, 86, 86], outline=rgba("#f4e8d0", 170), width=2)
    save("a_stamp", out)


# ---------------------------------------------------------------- theme A compact

def theme_a_compact():
    # thin wood/paper panel for the compact build bar
    size = 512
    wood = draw_wood(size, rgba("#3b2a1e"), 71)
    paper, _ = draw_paper(size, 18, 0, rgba("#f4e8d0"), 72)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(wood, (0, 0), rounded_mask(size, 34, 2))
    inset = size - 36
    out.paste(paper.resize((inset, inset), Image.LANCZOS), (18, 18),
              rounded_mask(inset, 18, 0))
    out.alpha_composite(outline(out, 31, 6, rgba("#c9a25a", 190), 1))
    out.alpha_composite(outline(out, 21, 16, rgba("#c9a25a", 110), 1))
    out.alpha_composite(outline(out, 19, 19, rgba("#2a1c12", 90), 1))
    save("a_panel_thin_9s", out, border=40)

    # landscape paper card; 1:1 with the 356x176 UI card, so no 9-slice distortion
    w, h = 712, 352
    paper, _ = draw_paper(512, 18, 0, rgba("#f8eedb"), 81)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(paper.resize((w, h), Image.LANCZOS), (0, 0), rounded_mask_wh(w, h, 22, 1))
    out.alpha_composite(outline_img(out, 20, 5, rgba("#9a7449", 210), 2))
    out.alpha_composite(outline_img(out, 16, 12, rgba("#d8b878", 110), 1))
    tint = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(tint)
    draw.rounded_rectangle([6, 18, 228, h - 18], radius=10, fill=rgba("#d8b878", 42))
    draw.line([(232, 22), (232, h - 22)], fill=rgba("#b08a55", 130), width=2)
    out.alpha_composite(tint)
    save("a_card_row", out)

    for name, on in (("a_tab_row_on", True), ("a_tab_row_off", False)):
        w, h = 192, 168
        base = rgba("#f6ebd4") if on else rgba("#e9dcc2")
        paper, _ = draw_paper(192, 16, 0, base, 84 if on else 85)
        out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        out.paste(paper.resize((w, h), Image.LANCZOS), (0, 0), rounded_mask_wh(w, h, 14, 1))
        edge = rgba("#b4472e", 220) if on else rgba("#8a6a45", 200)
        out.alpha_composite(outline_img(out, 12, 3, edge, 2))
        out.alpha_composite(outline_img(out, 9, 8, rgba("#c9a25a", 110 if on else 70), 1))
        if on:
            stripe = Image.new("RGBA", (w, h), (0, 0, 0, 0))
            ImageDraw.Draw(stripe).rectangle([8, 8, 13, h - 8], fill=rgba("#b4472e", 190))
            out.alpha_composite(stripe)
        save(name, out)

    # paper plaque for pause/settings/main-menu buttons
    w, h = 360, 100
    paper, _ = draw_paper(360, 18, 0, rgba("#f6ebd4"), 91)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(paper.resize((w, h), Image.LANCZOS), (0, 0), rounded_mask_wh(w, h, 18, 2))
    out.alpha_composite(outline_img(out, 16, 5, rgba("#9a7449", 220), 2))
    out.alpha_composite(outline_img(out, 13, 10, rgba("#d8b878", 100), 1))
    save("a_button_9s", out, border=30)

    # slim HUD plate
    w, h = 1024, 120
    wood = draw_wood(1024, rgba("#3b2a1e"), 95).resize((w, h), Image.LANCZOS)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(wood, (0, 0), rounded_mask_wh(w, h, 22, 0))
    paper, _ = draw_paper(1024, 16, 0, rgba("#f4e8d0"), 96)
    out.paste(paper.resize((w - 28, h - 24), Image.LANCZOS), (14, 12),
              rounded_mask_wh(w - 28, h - 24, 14, 0))
    out.alpha_composite(outline_img(out, 26, 4, rgba("#c9a25a", 150), 2))
    save("a_hud_thin", out)


# ---------------------------------------------------------------- theme B

def theme_b():
    size = 512
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    card, _ = draw_paper(size, 38, 0, rgba("#fff8e8"), 111, fiber_alpha=0.02)
    out.paste(card, (0, 0), rounded_mask(size, 38, 0))
    out.alpha_composite(outline(out, 36, 8, rgba("#ffffff", 255), 8))
    out.alpha_composite(outline(out, 30, 22, rgba("#a9d8e8", 200), 3))
    out.alpha_composite(outline(out, 26, 30, rgba("#e8b9a6", 90), 1))
    save("b_panel_9s", out, border=64)

    size = 384
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    card, _ = draw_paper(size, 28, 0, rgba("#fffdf6"), 121, fiber_alpha=0.02)
    out.paste(card, (0, 0), rounded_mask(size, 28, 0))
    out.alpha_composite(outline(out, 26, 7, rgba("#a9d8e8", 255), 7))
    out.alpha_composite(outline(out, 20, 18, rgba("#f2d7c6", 160), 2))
    draw = ImageDraw.Draw(out)
    draw.line([(26, size - 92), (size - 26, size - 92)], fill=rgba("#e8b9a6", 110), width=3)
    save("b_card_9s", out, border=36)

    for name, on in (("b_tab_on", True), ("b_tab_off", False)):
        size = (148, 84)
        out = Image.new("RGBA", size, (0, 0, 0, 0))
        base = rgba("#ffffff", 255) if on else rgba("#f2e7d2", 255)
        out.paste(Image.new("RGBA", size, base), (0, 0))
        out.alpha_composite(outline_img(out, 18, 3, rgba("#c96f5c" if on else "#b9a58a", 255), 3))
        draw = ImageDraw.Draw(out)
        draw.line([(16, 24), (size[0] - 16, 24)], fill=rgba("#c96f5c" if on else "#c9b79c", 120), width=2)
        save(name, out)

    size = 256
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    d.ellipse([6, 6, 250, 250], fill=rgba("#e8836f"), outline=rgba("#b9543f", 255), width=3)
    d.ellipse([22, 22, 234, 234], outline=rgba("#fff8e8", 210), width=4)
    d.arc([36, 36, 220, 220], 200, 340, fill=rgba("#ffd9c9", 120), width=8)
    save("b_build", out)

    size = (1500, 132)
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    band = Image.new("RGBA", size, rgba("#fff8e8", 246))
    out.paste(band, (0, 0))
    draw = ImageDraw.Draw(out)
    draw.rectangle([0, 0, size[0], 6], fill=rgba("#a9d8e8", 220))
    # scalloped bottom
    for x in range(0, size[0], 36):
        draw.ellipse([x, size[1] - 20, x + 36, size[1] + 10], fill=rgba("#fff8e8", 246))
    for x in range(22, size[0], 72):
        draw.ellipse([x, 18, x + 8, 26], fill=rgba("#e8836f", 150))
    out.alpha_composite(outline_img(out, 18, 3, rgba("#e8d6b8", 200), 2))
    save("b_hud", out)

    size = (900, 96)
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    out.paste(Image.new("RGBA", size, rgba("#ffe9a8", 248)), (0, 0), rounded_mask(900, 16, 0).resize(size, Image.LANCZOS))
    out.alpha_composite(outline_img(out, 14, 3, rgba("#d8a93f", 210), 3))
    draw = ImageDraw.Draw(out)
    draw.polygon([(0, 0), (30, 0), (14, 96), (0, 96)], fill=rgba("#e8836f", 220))
    draw.polygon([(900, 0), (870, 0), (886, 96), (900, 96)], fill=rgba("#e8836f", 220))
    save("b_banner", out)


# ---------------------------------------------------------------- theme C

def theme_c():
    size = 512
    yy = np.mgrid[0:size, 0:size][0].astype(np.float32) / size
    arr = np.zeros((size, size, 4), np.float32)
    base = np.array([0.055, 0.085, 0.115]) * 255
    for c in range(3):
        arr[..., c] = base[c] + (1 - yy) * 8 + noise_layer(size, 0.02, 2.0, 211) * 10
    arr[..., 3] = 232
    glass = Image.fromarray(np.uint8(np.clip(arr, 0, 255)), "RGBA")
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(glass, (0, 0), rounded_mask(size, 22, 0))
    out.alpha_composite(outline(out, 20, 4, rgba("#57d3c4", 190), 2))
    out.alpha_composite(outline(out, 16, 14, rgba("#7fe7d9", 45), 1))
    draw = ImageDraw.Draw(out)
    draw.line([(18, 16), (size - 18, 16)], fill=rgba("#bff7ee", 90), width=2)
    save("c_panel_9s", out, border=48)

    size = (480, 220)
    out = Image.new("RGBA", size, rgba("#0c141c", 226))
    out.alpha_composite(outline_img(out, 18, 3, rgba("#3d6a72", 190), 2))
    draw = ImageDraw.Draw(out)
    draw.line([(16, 14), (16, size[1] - 14)], fill=rgba("#57d3c4", 190), width=4)
    save("c_card_9s", out, border=28)

    for name, on in (("c_tab_on", True), ("c_tab_off", False)):
        size = (108, 108)
        out = Image.new("RGBA", size, (0, 0, 0, 0))
        fill = rgba("#173b3d", 240) if on else rgba("#0d1822", 220)
        out.paste(Image.new("RGBA", size, fill), (0, 0), rounded_mask(size, 16, 0))
        out.alpha_composite(outline(out, 15, 1, rgba("#57d3c4", 230 if on else 90), 2))
        save(name, out)

    size = 256
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    d.ellipse([8, 8, 248, 248], fill=rgba("#0e1e2a", 245), outline=rgba("#57d3c4", 235), width=4)
    d.ellipse([26, 26, 230, 230], outline=rgba("#57d3c4", 70), width=2)
    d.arc([44, 44, 212, 212], 210, 330, fill=rgba("#9ff2e8", 90), width=6)
    save("c_build", out)

    size = (960, 116)
    out = Image.new("RGBA", size, rgba("#0b141c", 225))
    out.alpha_composite(outline_img(out, 16, 3, rgba("#2e5560", 160), 2))
    draw = ImageDraw.Draw(out)
    draw.rectangle([0, 8, 5, size[1] - 8], fill=rgba("#57d3c4", 220))
    draw.line([(16, 14), (size[0] - 16, 14)], fill=rgba("#9ff2e8", 45), width=1)
    save("c_hud", out)

    size = (900, 78)
    out = Image.new("RGBA", size, rgba("#0b141c", 224))
    out.alpha_composite(outline_img(out, 12, 2, rgba("#2e5560", 150), 2))
    draw = ImageDraw.Draw(out)
    draw.rectangle([10, 20, 18, 58], fill=rgba("#57d3c4", 220))
    save("c_banner", out)


# ---------------------------------------------------------------- helpers

def outline_img(img, radius, inset, color, width):
    w, h = img.size
    big = (w * SS, h * SS)
    layer = Image.new("RGBA", big, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle(
        [inset * SS, inset * SS, big[0] - 1 - inset * SS, big[1] - 1 - inset * SS],
        radius=radius * SS, outline=color, width=width * SS,
    )
    return layer.resize(img.size, Image.LANCZOS)


def save(name, img, border=0):
    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / (name + ".png")
    img.save(path)
    write_meta(path, border)
    print("saved", path.name, img.size, "border", border)


def write_meta(path, border):
    meta = path.with_suffix(".png.meta")
    guid = hashlib.md5(path.name.encode()).hexdigest()
    sprite_id = hashlib.md5((path.name + "-sprite").encode()).hexdigest()[:32]
    border4 = f"{{x: {border}, y: {border}, z: {border}, w: {border}}}"
    meta.write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {border4}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
""", encoding="utf-8")


def icons():
    def icon(name, painter):
        size = 128
        big = size * SS
        img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        painter(d, big)
        img = img.resize((size, size), Image.LANCZOS)
        save(name, img)

    def house(d, s):
        w = s / 128.0
        d.line([(18 * w, 62 * w), (64 * w, 22 * w), (110 * w, 62 * w)], fill=(255, 255, 255, 255), width=int(7 * w))
        d.rounded_rectangle([30 * w, 60 * w, 98 * w, 108 * w], radius=4 * w, outline=(255, 255, 255, 255), width=int(7 * w))
        d.rectangle([56 * w, 80 * w, 72 * w, 108 * w], fill=(255, 255, 255, 210))

    def farm(d, s):
        w = s / 128.0
        for cx in (40, 64, 88):
            d.line([(cx * w, 106 * w), (cx * w, 58 * w)], fill=(255, 255, 255, 255), width=int(6 * w))
            d.arc([(cx - 16) * w, 44 * w, (cx + 16) * w, 78 * w], 180, 360, fill=(255, 255, 255, 255), width=int(6 * w))
            d.arc([(cx - 22) * w, 58 * w, (cx + 22) * w, 94 * w], 180, 360, fill=(255, 255, 255, 255), width=int(6 * w))
        d.line([(24 * w, 108 * w), (104 * w, 108 * w)], fill=(255, 255, 255, 220), width=int(5 * w))

    def shop(d, s):
        w = s / 128.0
        d.rounded_rectangle([26 * w, 54 * w, 102 * w, 108 * w], radius=4 * w, outline=(255, 255, 255, 255), width=int(6 * w))
        for i in range(5):
            x = (26 + i * 16) * w
            d.polygon([(x, 54 * w), (x + 10 * w, 30 * w), (x + 20 * w, 30 * w), (x + 16 * w, 54 * w)],
                      fill=(255, 255, 255, 255))
        d.rectangle([54 * w, 78 * w, 74 * w, 108 * w], fill=(255, 255, 255, 210))

    def tree(d, s):
        w = s / 128.0
        d.line([(64 * w, 108 * w), (64 * w, 70 * w)], fill=(255, 255, 255, 255), width=int(8 * w))
        for cx, cy, r in ((64, 48, 28), (42, 62, 20), (86, 62, 20)):
            d.ellipse([(cx - r) * w, (cy - r) * w, (cx + r) * w, (cy + r) * w],
                      fill=(255, 255, 255, 225))
        d.line([(38 * w, 108 * w), (90 * w, 108 * w)], fill=(255, 255, 255, 200), width=int(5 * w))

    def road(d, s):
        w = s / 128.0
        d.line([(48 * w, 112 * w), (60 * w, 40 * w), (96 * w, 20 * w)], fill=(255, 255, 255, 230), width=int(18 * w))
        d.line([(48 * w, 112 * w), (60 * w, 40 * w), (96 * w, 20 * w)], fill=(30, 40, 46, 255), width=int(8 * w))
        for x, y in ((50, 96), (58, 66), (76, 36)):
            d.ellipse([(x - 4) * w, (y - 4) * w, (x + 4) * w, (y + 4) * w], fill=(255, 255, 255, 200))

    icon("ic_house", house)
    icon("ic_farm", farm)
    icon("ic_shop", shop)
    icon("ic_deco", tree)
    icon("ic_road", road)


def sign_scribbles():
    w, h = 640, 400
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    rng = random.Random(1919)
    ink = (52, 38, 27, 205)
    red = (148, 48, 35, 210)
    for row in range(6):
        y = 40 + row * 58
        x = 44 + rng.uniform(-10, 10)
        for _ in range(rng.randint(3, 6)):
            length = rng.uniform(38, 78)
            pts = []
            for i in range(7):
                pts.append((x + i * length / 6,
                            y + math.sin(i * 1.9 + rng.uniform(-0.6, 0.6)) * rng.uniform(5, 14)))
            if rng.random() < 0.35:
                pts.reverse()
            d.line(pts, fill=ink, width=rng.choice([3, 3, 4, 5]))
            x += length + rng.uniform(12, 26)
            if x > w - 90:
                break
        if row in (1, 3):
            cx = rng.uniform(150, w - 160)
            s = rng.uniform(20, 28)
            d.line([(cx - s, y - s + 6), (cx + s, y + s + 6)], fill=red, width=5)
            d.line([(cx + s, y - s + 6), (cx - s, y + s + 6)], fill=red, width=5)
    # small red stamp inside the board
    d.ellipse([w - 122, h - 116, w - 50, h - 44], outline=(148, 48, 35, 180), width=3)
    d.line([(w - 104, h - 98), (w - 68, h - 62)], fill=(148, 48, 35, 180), width=4)
    d.line([(w - 68, h - 98), (w - 104, h - 62)], fill=(148, 48, 35, 180), width=4)
    save("sign_scribbles", img)


def contact_sheet():
    names = ["a_panel_9s", "a_card_9s", "a_tab_on", "a_tab_off", "a_build", "a_hud", "a_banner",
             "b_panel_9s", "b_card_9s", "b_tab_on", "b_tab_off", "b_build", "b_hud", "b_banner",
             "c_panel_9s", "c_card_9s", "c_tab_on", "c_tab_off", "c_build", "c_hud", "c_banner",
             "ic_house", "ic_farm", "ic_shop", "ic_deco", "ic_road"]
    cell = 200
    cols = 7
    rows = math.ceil(len(names) / cols)
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (40, 38, 36, 255))
    for i, name in enumerate(names):
        img = Image.open(OUT / (name + ".png")).convert("RGBA")
        img.thumbnail((cell - 16, cell - 16), Image.LANCZOS)
        x = (i % cols) * cell + (cell - img.width) // 2
        y = (i // cols) * cell + (cell - img.height) // 2
        sheet.alpha_composite(img, (x, y))
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    sheet.save(EVIDENCE / "ui19_contact.png")
    print("contact", EVIDENCE / "ui19_contact.png")


if __name__ == "__main__":
    theme_a()
    theme_a_compact()
    theme_b()
    theme_c()
    icons()
    sign_scribbles()
    contact_sheet()
