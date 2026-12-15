# -*- coding: utf-8 -*-
"""Side-by-side review crops: alpha clean effect and grid alignment before/after."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
EX = WORK / "review"
EX.mkdir(parents=True, exist_ok=True)
FONT = r"C:/Windows/Fonts/msyh.ttc"


def lab(im, text, xy=(10, 8), sz=26):
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype(FONT, sz)
    w = d.textlength(text, font=f)
    d.rectangle([xy[0] - 6, xy[1] - 4, xy[0] + w + 8, xy[1] + sz + 8], fill=(20, 20, 20))
    d.text(xy, text, font=f, fill=(255, 235, 160))
    return im


def hcat(items, gap=12, bg=(24, 24, 24)):
    h = max(i.height for i in items)
    w = sum(i.width for i in items) + gap * (len(items) - 1)
    out = Image.new("RGB", (w, h), bg)
    x = 0
    for i in items:
        out.paste(i, (x, 0)); x += i.width + gap
    return out


def main():
    base = ROOT / "_simshots/r53/baseline"
    clean = ROOT / "_simshots/r53/clean04"
    warp = ROOT / "_simshots/r53/warp04"

    # 1) in-engine three-way crop (roofline + right fence): raw04 vs clean04 vs warp04, same camera
    box = (520, 230, 1420, 950)
    p_raw = Image.open(base / "single_8x8.png").convert("RGB").crop(box)
    p_cln = Image.open(clean / "single_8x8_clean.png").convert("RGB").crop(box)
    p_wrp = Image.open(warp / "single_8x8.png").convert("RGB").crop(box)
    sheet = hcat([lab(p_raw.copy(), "① 原图直入（彩边/硬边）"), lab(p_cln.copy(), "② 去彩边 alpha"), lab(p_wrp.copy(), "③ A+C 网格修正成品")])
    sheet.save(EX / "inengine_3way.jpg", quality=90)
    # zoom on the same roof-left edge in all three
    zb = (120, 60, 560, 400)
    z = hcat([lab(a.crop(zb).resize((880, 680), Image.Resampling.LANCZOS), t) for a, t in
              ((p_raw, "原图 2x"), (p_cln, "去彩边 2x"), (p_wrp, "成品 2x"))])
    z.save(EX / "inengine_3way_zoom.jpg", quality=92)

    # 2) master-res original vs cleaned on grass (shows fringe removal)
    orig = Image.open(WORK / "ref04.png").convert("RGBA")
    cln = Image.open(WORK / "ref04_clean_alpha.png").convert("RGBA")
    bgc = (139, 174, 66, 255)
    o1 = Image.alpha_composite(Image.new("RGBA", orig.size, bgc), orig).convert("RGB")
    o2 = Image.alpha_composite(Image.new("RGBA", cln.size, bgc), cln).convert("RGB")
    cb = (260, 900, 700, 1200)
    zz = hcat([lab(o1.crop(cb).resize((880, 600), Image.Resampling.LANCZOS), "原图透明边缘 2x"), lab(o2.crop(cb).resize((880, 600), Image.Resampling.LANCZOS), "去彩边后 2x")])
    zz.save(EX / "alpha_clean_compare.jpg", quality=92)

    # 3) grid overlay before/after: raw04 grid vs warp04 grid (same orbit crop)
    gb = (560, 200, 1360, 1000)
    g1 = Image.open(base / "single_8x8_grid.png").convert("RGB").crop(gb)
    g2 = Image.open(warp / "single_8x8_grid.png").convert("RGB").crop(gb)
    hcat([lab(g1, "原图：围栏角高于绿色网格约 34px"), lab(g2, "成品：围栏与 2:1 网格重合")]).save(EX / "grid_before_after.jpg", quality=90)

    # 4) yard original vs warped (master res)
    c1 = Image.open(WORK / "solo_orig_yard.jpg").convert("RGB")
    c2 = Image.open(WORK / "solo_warp_yard.jpg").convert("RGB")
    hcat([lab(c1.copy(), "参考原图庭院"), lab(c2.copy(), "A+C 庭院（谐波变形，住宅刚性）")]).save(EX / "yard_before_after.jpg", quality=90)

    # 5) fence/gate zoom original vs warped
    f1 = Image.open(WORK / "ref04_clean_on_grass.jpg").convert("RGB").crop((100, 820, 470, 1220))
    f2 = Image.open(WORK / "warp_on_grass.jpg").convert("RGB").crop((100, 820, 470, 1220))
    hcat([lab(f1, "原图 31.8°"), lab(f2, "成品 26.5°")]).save(EX / "gate_before_after.jpg", quality=92)

    # 6) clean vs raw sprite-level (transparent background checker)
    print("extras ok", [p.name for p in EX.iterdir()])


if __name__ == "__main__":
    main()
