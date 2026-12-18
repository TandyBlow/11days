# -*- coding: utf-8 -*-
"""Build R7.2 Gaze resources from the provided pack: copy crowd/face, composite close-ups, blacken baker gaze eyes."""
import os
import shutil
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "docs", "r72_gazekit", "Gaze")
DST = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "R72", "Gaze")


def enhance_far_crowd(src_path, dst_path):
    """Brighten pale faces and contrast so the static crowd reads from the island view."""
    im = Image.open(src_path).convert("RGBA")
    a = np.array(im).astype(np.float32)
    al = a[:, :, 3:4] / 255.0
    rgb = a[:, :, :3]
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]
    skin = (al[:, :, 0] > 0.4) & (r > 135) & (r > g + 5) & (g >= b - 4) & (r - b > 10) & (r < 250)
    skin[300:, :] = False
    skin = ndi.binary_opening(skin, iterations=1)
    lab, n = ndi.label(skin)
    sizes = ndi.sum(skin, lab, range(1, n + 1))
    k = int(np.argmax(sizes)) + 1
    ys, xs = np.where(lab == k)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    cx, cy = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    rx, ry = (x1 - x0) * 0.66, (y1 - y0) * 0.66
    yy, xx = np.mgrid[0:im.height, 0:im.width]
    ell = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    skinlike = (r > g + 3) & (g >= b - 8) & (r - b > 6) & (lum > 105)
    fm = ell & skinlike & (al[:, :, 0] > 0.4)
    bright = np.clip(255.0 * np.power(np.clip(rgb / 255.0, 0, 1), 0.42) * 1.03 + 14, 0, 255)
    dmask = ell & (lum < 112) & (al[:, :, 0] > 0.4) & ~skinlike
    new = rgb.copy()
    new = np.where(fm[:, :, None], bright, new)
    new = np.where(dmask[:, :, None], rgb * 0.36, new)
    gl = np.clip(255.0 * np.power(np.clip(rgb / 255.0, 0, 1), 0.84) * 1.10, 0, 255)
    new = np.where((~ell & ~fm)[:, :, None], gl, new)
    out = np.dstack([np.clip(new, 0, 255), a[:, :, 3]]).astype(np.uint8)
    Image.fromarray(out, "RGBA").save(dst_path)


def main():
    os.makedirs(os.path.join(DST, "Crowd"), exist_ok=True)
    os.makedirs(os.path.join(DST, "Face"), exist_ok=True)
    os.makedirs(os.path.join(DST, "Close"), exist_ok=True)
    for i in range(1, 7):
        enhance_far_crowd(os.path.join(SRC, "Crowd", "%02d.png" % i), os.path.join(DST, "Crowd", "crowd_%02d.png" % i))
        shutil.copyfile(os.path.join(SRC, "Face", "%02d.png" % i), os.path.join(DST, "Face", "face_%02d.png" % i))
    shutil.copyfile(os.path.join(SRC, "Close", "Body.png"), os.path.join(DST, "Close", "body.png"))
    shutil.copyfile(os.path.join(SRC, "Close", "Heads.png"), os.path.join(DST, "Close", "heads_raw.png"))

    # Close-up cut composites: Torso upper body (3x2 cells) + Face head (.68, neck-centered per cell).
    torsos = Image.open(os.path.join(SRC, "Close", "Torsos.png")).convert("RGBA")
    neckx = [272, 276, 250, 278, 260, 260]
    face_bottom_y = 160
    torso_top = 230
    W, H = 512, 736
    for i in range(1, 7):
        t = torsos.crop((((i - 1) % 3) * 512, ((i - 1) // 3) * 512, ((i - 1) % 3 + 1) * 512, ((i - 1) // 3 + 1) * 512))
        f = Image.open(os.path.join(SRC, "Face", "%02d.png" % i)).convert("RGBA")
        sc = 0.68
        fw, fh = int(round(f.width * sc)), int(round(f.height * sc))
        fs = f.resize((fw, fh), Image.LANCZOS)
        canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        canvas.alpha_composite(t, (0, torso_top))
        ox = int(round(neckx[i - 1] - fw * 0.5))
        oy = torso_top + face_bottom_y - fh
        canvas.alpha_composite(fs, (ox, oy))
        canvas.save(os.path.join(DST, "Close", "cut_%02d.png" % i))

    # Baker gaze heads: darken visible irises on turn/front frames 5-9 to match black-pupil crowd.
    heads = Image.open(os.path.join(SRC, "Close", "Heads.png")).convert("RGBA").copy()
    spec = {
        5: [(317, 183, 15, 8.5, 312, 180)],
        6: [(278, 184, 16, 8.5, 273, 181), (337, 181, 13, 7, 333, 179)],
        7: [(267, 174, 15, 8, 262, 171), (332, 164, 13, 7, 328, 162)],
        8: [(211, 192, 15, 8, 206, 189), (297, 183, 13, 7, 293, 181)],
        9: [(160, 202, 17, 9, 154, 198.5), (278, 201, 16, 8.5, 273, 198)],
    }
    for f, eyes in spec.items():
        ox = ((f - 1) % 3) * 418
        oy = ((f - 1) // 3) * 418
        cell = heads.crop((ox, oy, ox + 418, oy + 418))
        ov = Image.new("RGBA", (418, 418), (0, 0, 0, 0))
        d = ImageDraw.Draw(ov)
        for cx, cy, rx, ry, hx, hy in eyes:
            d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(20, 16, 19, 255))
            d.ellipse([hx - 2.6, hy - 2.6, hx + 2.6, hy + 2.6], fill=(246, 243, 240, 255))
            d.ellipse([hx - 1.3, hy - 1.3, hx + 1.3, hy + 1.3], fill=(255, 255, 255, 255))
        heads.paste(Image.alpha_composite(cell, ov), (ox, oy))
    heads.save(os.path.join(DST, "Close", "heads_gaze.png"))
    os.remove(os.path.join(DST, "Close", "heads_raw.png"))
    print("gaze resources ->", DST)


if __name__ == "__main__":
    main()
