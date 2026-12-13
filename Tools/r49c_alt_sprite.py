# -*- coding: utf-8 -*-
"""Cut out an alternative model render and fit it to the R02 guide canvas."""
import argparse
from pathlib import Path

from PIL import Image
from rembg import new_session, remove

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
GUIDE = ROOT / "ArtSource/R49C/resident02fix/resident02fix_color.png"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("source")
    ap.add_argument("output")
    ap.add_argument("--no-matting", action="store_true")
    args = ap.parse_args()
    src, out = Path(args.source), Path(args.output)
    im = Image.open(src).convert("RGB")
    session = new_session("isnet-general-use")
    if args.no_matting:
        cut = remove(im, session=session, post_process_mask=True)
    else:
        cut = remove(im, session=session, alpha_matting=True,
                     alpha_matting_foreground_threshold=240,
                     alpha_matting_background_threshold=15,
                     alpha_matting_erode_size=8, post_process_mask=True)
    cut.save(out.with_name(out.stem + "_cutout.png"))
    box = cut.getchannel("A").getbbox()
    c = cut.crop(box)
    g = Image.open(GUIDE).convert("RGBA")
    target = g.getchannel("A").getbbox()
    tw, th = target[2] - target[0], target[3] - target[1]
    s = min(tw / c.width, th / c.height)
    c = c.resize((round(c.width * s), round(c.height * s)), Image.LANCZOS)
    canvas = Image.new("RGBA", (640, 800), (0, 0, 0, 0))
    x = target[0] + (tw - c.width) // 2
    y = target[3] - c.height
    canvas.alpha_composite(c, (x, y))
    out.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out)
    print(out, canvas.getchannel("A").getbbox(), "scale", round(s, 3))


if __name__ == "__main__":
    main()
