# -*- coding: utf-8 -*-
"""Build compact WebP review media into _r1162b/deliver_media from local raw runs."""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RUNS = os.path.join(ROOT, "_r1162b", "runs")
MEDIA = os.path.join(ROOT, "_r1162b", "deliver_media")
FONT = "C:/Windows/Fonts/msyhbd.ttc"

STRATS = [
    ("balanced_c", "均衡 balanced_c", "new_balanced_c", "balanced_c"),
    ("residence_c", "住宅 residence_c", "fix_new_residence_c", "residence_c"),
    ("commercial_c", "商业 commercial_c", "new_commercial_c", "commercial_c"),
    ("agriculture_c", "农业 agriculture_c", "fix_new_agriculture_c", "agriculture_c"),
    ("compact_c", "紧凑 compact_c", "new_compact_c", "compact_c"),
    ("beautify_c", "景观 beautify_c", "new_beautify_c", "beautify_c"),
    ("defense", "防御 defense", "new_defense", "defense"),
    ("organic", "自然 organic", "new_organic", "organic"),
    ("expansion", "扩张 expansion", "new_expansion", "expansion"),
    ("mixed_city", "混合 mixed_city", "new_mixed_city", "mixed_city"),
]

BUILD8 = {
    "apartment": "build8_c", "clock_tower": "build8_c",
    "clinic": "build8_b", "market": "build8_b", "ranch": "build8_b",
    "well": "build8_a", "orchard": "build8_a", "fishery": "build8_a",
}


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def fit(im, w, h):
    im = im.convert("RGB")
    r = min(w / im.width, h / im.height)
    nw, nh = int(im.width * r), int(im.height * r)
    im = im.resize((nw, nh), Image.LANCZOS)
    out = Image.new("RGB", (w, h), (229, 224, 210))
    out.paste(im, ((w - nw) // 2, (h - nh) // 2))
    return out


def sheet(items, cols, tw, th, out_path, q=84, label_h=26):
    rows = (len(items) + cols - 1) // cols
    w = cols * tw
    h = rows * (th + label_h) + (rows + 1) * 6
    im = Image.new("RGB", (w, h), (238, 233, 221))
    dr = ImageDraw.Draw(im)
    f = font(16)
    for i, (lab, path) in enumerate(items):
        if not os.path.exists(path):
            continue
        r, c = divmod(i, cols)
        x, y = c * tw, 6 + r * (th + label_h + 6)
        im.paste(fit(Image.open(path), tw - 6, th), (x + 3, y))
        dr.text((x + 8, y + th + 2), lab, font=f, fill=(25, 35, 48))
    im.save(out_path, "WEBP", quality=q, method=5)


def main():
    for sub in ["02_旧建筑美术返修输入", "04_真实经营与操作体验/建筑UI",
                "05_十种经营策略/接触表", "05_十种经营策略/第九日全岛", "05_十种经营策略/第九日街区",
                "08_第十日布局价值/十策略战斗", "08_第十日布局价值/配对布局"]:
        os.makedirs(os.path.join(MEDIA, sub), exist_ok=True)
    report = []
    for sid, label, run, pref in STRATS:
        d = os.path.join(RUNS, run)
        top = []
        for day in (1, 3, 5, 7, 9):
            top.append(("%s Day%d 全岛" % (label, day), os.path.join(d, "%s_d%d_panorama.png" % (pref, day))))
        bot = []
        for key, nm in [("coast", "海岸"), ("commercial", "商业街区"), ("farmland", "农田"), ("fountain", "喷泉广场"), ("residential", "住宅街区")]:
            p = os.path.join(d, "%s_d9_%s.png" % (pref, key))
            if os.path.exists(p):
                bot.append(("Day9 %s" % nm, p))
        items = top + bot
        outp = os.path.join(MEDIA, "05_十种经营策略/接触表", "%s_Day1-3-5-7-9.webp" % sid)
        sheet(items, 5, 384, 216, outp, q=84)
        p9 = os.path.join(d, "%s_d9_panorama.png" % pref)
        if os.path.exists(p9):
            im = Image.open(p9).convert("RGB")
            im = im.resize((1600, 900), Image.LANCZOS) if im.size != (1600, 900) else im
            im.save(os.path.join(MEDIA, "05_十种经营策略/第九日全岛", "%s_day9.webp" % sid), "WEBP", quality=88, method=5)
        for key, nm in [("coast", "coast"), ("commercial", "commercial"), ("farmland", "farmland"), ("fountain", "fountain"), ("residential", "residential")]:
            p = os.path.join(d, "%s_d9_%s.png" % (pref, key))
            if os.path.exists(p):
                Image.open(p).convert("RGB").save(os.path.join(MEDIA, "05_十种经营策略/第九日街区", "%s_d9_%s.webp" % (sid, nm)), "WEBP", quality=86, method=5)
        report.append((sid, len([x for x in items if os.path.exists(x[1])]), os.path.getsize(outp)))
    for bid, run in BUILD8.items():
        d = os.path.join(RUNS, run)
        items = []
        for suffix, nm in [("card", "卡面"), ("info", "说明弹窗"), ("preview", "预览"), ("placed", "落成"), ("detail", "详情"), ("demolish_modal", "拆除确认")]:
            items.append(("%s %s" % (bid, nm), os.path.join(d, "build8_%s_%s.png" % (bid, suffix))))
        outp = os.path.join(MEDIA, "04_真实经营与操作体验/建筑UI", "%s_六态.webp" % bid)
        sheet(items, 3, 640, 360, outp, q=84)
        p = os.path.join(d, "build8_%s_info.png" % bid)
        if os.path.exists(p):
            im = Image.open(p).convert("RGB").crop((390, 240, 1215, 585))
            im.save(os.path.join(MEDIA, "04_真实经营与操作体验/建筑UI", "%s_info文本_无损.webp" % bid), "WEBP", lossless=True)
    # overlay evidence (pixel-preserving lossless webp)
    ov = os.path.join(ROOT, "_r1162b", "orient", "old_overlays")
    tot = 0
    for fn in sorted(os.listdir(ov)):
        if not fn.lower().endswith(".jpg"):
            continue
        im = Image.open(os.path.join(ov, fn)).convert("RGB")
        p = os.path.join(MEDIA, "02_旧建筑美术返修输入", fn[:-4] + ".webp")
        im.save(p, "WEBP", lossless=True)
        tot += os.path.getsize(os.path.join(MEDIA, "02_旧建筑美术返修输入", fn[:-4] + ".webp"))
    # battles
    for sid, run, pref in [("balanced_c", "new_balanced_c", "balanced_c"), ("residence_c", "fix_new_residence_c", "residence_c"),
                           ("agriculture_c", "fix_new_agriculture_c", "agriculture_c"), ("organic", "new_organic", "organic"),
                           ("defense", "new_defense", "defense"), ("compact_c", "new_compact_c", "compact_c")]:
        for i, nm in [(1, "start"), (2, "mid"), (3, "ending")]:
            p = os.path.join(RUNS, run, "battle_%02d_%s.png" % (i, nm))
            if os.path.exists(p):
                Image.open(p).convert("RGB").save(os.path.join(MEDIA, "08_第十日布局价值/十策略战斗", "%s_%s.webp" % (sid, nm)), "WEBP", quality=86, method=5)
    for pair, arm, nm in [("conc", "concentrated", "concentrated"), ("conc", "dispersed", "dispersed"), ("route", "straight", "straight"),
                          ("route", "detour", "detour"), ("entry", "single", "single"), ("entry", "multi", "multi"),
                          ("def", "near", "near"), ("def", "far", "far")]:
        p = os.path.join(RUNS, "lpair_%s_%s" % (pair, arm), "bf_01_start.png")
        if os.path.exists(p):
            Image.open(p).convert("RGB").save(os.path.join(MEDIA, "08_第十日布局价值/配对布局", "%s_%s_start.webp" % (pair, arm)), "WEBP", quality=86, method=5)
    print("strategy sheets", report)
    print("overlays lossless MB", round(tot / 1e6, 2))
    t = sum(os.path.getsize(os.path.join(dp, f)) for dp, _, fs in os.walk(MEDIA) for f in fs)
    n = sum(len(fs) for _, _, fs in os.walk(MEDIA))
    print("media files", n, "bytes", t, "MB", round(t / 1e6, 2))


if __name__ == "__main__":
    main()
