# -*- coding: utf-8 -*-
"""Cut out a generated R52 building image and fit it to the 1200x1200 sprite canvas.

Canonical canvas (matches R51 TownArtInstaller): 1200x1200, PPU 100, anchor (600, 1150).
Guide canvas is 1024 with anchor (512, 981.3) and 4x4 footprint diamond width 482.7 px.
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
GUIDE_W = 1024
GUIDE_ANCHOR = (512.0, 981.3)
GUIDE_BASE_W = 482.7
SPRITE_W = 1200
SPRITE_ANCHOR = (600.0, 1150.0)
SPRITE_BASE_W = 565.7


def rembg_alpha(im_rgb, alpha_matting=False):
    from rembg import new_session, remove
    session = new_session("isnet-general-use")
    kwargs = dict(session=session, post_process_mask=True)
    if alpha_matting:
        kwargs.update(alpha_matting=True, alpha_matting_foreground_threshold=240,
                      alpha_matting_background_threshold=15, alpha_matting_erode_size=8)
    cut = remove(im_rgb, **kwargs)
    return cut.getchannel("A")


def fit_to_sprite(rgba, anchor_found=None, width_found=None, out_size=SPRITE_W):
    """Scale/translate RGBA so the lawn diamond bottom tip sits on the sprite anchor and
    the footprint diamond spans SPRITE_BASE_W. Default measurement uses alpha bbox bottom."""
    a = np.asarray(rgba.getchannel("A"))
    ys, xs = np.where(a > 24)
    if len(xs) == 0:
        raise ValueError("empty alpha")
    if anchor_found is None:
        # bottom tip: average x of the lowest 3 rows
        y_max = ys.max()
        low = xs[ys >= y_max - 2]
        anchor_found = (float(low.mean()), float(y_max))
    if width_found is None:
        # horizontal extent of the lower band (footprint diamond rows)
        y0 = ys.max() - 130
        band = xs[(ys >= y0) & (ys <= ys.max() - 10)]
        width_found = float(band.max() - band.min()) if len(band) else float(xs.max() - xs.min())
    scale = SPRITE_BASE_W / max(1.0, width_found)
    W2, H2 = int(round(rgba.width * scale)), int(round(rgba.height * scale))
    r = rgba.resize((W2, H2), Image.LANCZOS)
    ox = int(round(SPRITE_ANCHOR[0] - anchor_found[0] * scale))
    oy = int(round(SPRITE_ANCHOR[1] - anchor_found[1] * scale))
    canvas = Image.new("RGBA", (out_size, out_size), (0, 0, 0, 0))
    canvas.alpha_composite(r, (ox, oy))
    return canvas, dict(scale=scale, anchor_found=anchor_found, width_found=width_found, ox=ox, oy=oy)


def guide_mask(guide_prefix, size=GUIDE_W, grow=6, feather=2.0):
    """Silhouette mask from the guide color image (non-white pixels)."""
    g = Image.open(str(guide_prefix) + "_color.png").convert("RGB")
    arr = np.asarray(g).astype(np.int16)
    nonwhite = (np.abs(arr - 255).sum(axis=2) > 12).astype(np.uint8) * 255
    m = Image.fromarray(nonwhite, "L")
    if grow:
        m = m.filter(ImageFilter.MaxFilter(grow * 2 + 1))
    if feather:
        m = m.filter(ImageFilter.GaussianBlur(feather))
    return m


def apply_mask(rgba, mask):
    out = rgba.copy()
    a = np.asarray(out.getchannel("A")).astype(np.float32)
    b = np.asarray(mask).astype(np.float32) / 255.0
    out.putalpha(Image.fromarray(np.clip(a * b, 0, 255).astype(np.uint8), "L"))
    return out


if __name__ == "__main__":
    src = Path(sys.argv[1])
    out = Path(sys.argv[2])
    bg = sys.argv[3] if len(sys.argv) > 3 else "rembg"
    im = Image.open(src).convert("RGB")
    if bg == "rembg":
        alpha = rembg_alpha(im)
        rgba = im.convert("RGBA")
        rgba.putalpha(alpha)
    else:
        gm = guide_mask(sys.argv[4])
        rgba = im.convert("RGBA")
        rgba.putalpha(gm)
    spr, info = fit_to_sprite(rgba)
    out.parent.mkdir(parents=True, exist_ok=True)
    spr.save(out)
    # preview on grass / dark / checker
    prev = Image.new("RGB", (1200, 1200), (138, 184, 96))
    prev.paste(spr, (0, 0), spr)
    prev.save(out.with_name(out.stem + "_preview.jpg"), quality=90)
    print(out, info)
