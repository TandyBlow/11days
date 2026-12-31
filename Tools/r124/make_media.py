# -*- coding: utf-8 -*-
"""Assemble R12.4 review images and videos from _r124verify outputs."""
import argparse, glob, hashlib, json, os, subprocess, sys
from PIL import Image, ImageDraw, ImageFont


def font(sz):
    try:
        return ImageFont.load_default(size=sz)
    except TypeError:
        return ImageFont.load_default()


def load_rec(d):
    p = os.path.join(d, "r123_record.json")
    if not os.path.exists(p):
        return None
    return json.load(open(p, encoding="utf-8-sig"))


def frame_at(rec, name):
    for m in rec.get("marks", []):
        if m["name"] == name:
            return int(m["frame"])
    return None


def frames_on_disk(d):
    return sorted(glob.glob(os.path.join(d, "f_*.jpg")))


def open_frame(d, idx):
    p = os.path.join(d, "f_%05d.jpg" % idx)
    if not os.path.exists(p):
        fs = frames_on_disk(d)
        if not fs:
            return None
        p = fs[min(idx, len(fs) - 1)]
    return Image.open(p).convert("RGB")


def encode_ffmpeg(frames_dir, start, end, out, crf=26):
    n = end - start + 1
    if n <= 0:
        raise RuntimeError("empty range %s %s-%s" % (frames_dir, start, end))
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-start_number", str(start),
           "-i", os.path.join(frames_dir, "f_%05d.jpg"), "-frames:v", str(n),
           "-c:v", "libx264", "-preset", "medium", "-crf", str(crf), "-pix_fmt", "yuv420p",
           "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True)


def fit(im, w, h):
    r = min(w / im.width, h / im.height)
    return im.resize((max(1, int(im.width * r)), max(1, int(im.height * r))), Image.LANCZOS)


def hstack(ims, w, h, bg=(20, 20, 20)):
    canvas = Image.new("RGB", (w * len(ims), h), bg)
    for i, im in enumerate(ims):
        if im is None:
            continue
        f = fit(im, w, h)
        canvas.paste(f, (i * w + (w - f.width) // 2, (h - f.height) // 2))
    return canvas


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--verify", default=r"D:\others\TapTapGameJam\11days_r123\_r124verify")
    ap.add_argument("--assets", default=r"D:\others\TapTapGameJam\11days_r123\Assets\Resources\R124\Drops")
    ap.add_argument("--out", required=True)
    ap.add_argument("--crf", type=int, default=26)
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    img_dir = os.path.join(a.out, "images")
    vid_dir = os.path.join(a.out, "video")
    os.makedirs(img_dir, exist_ok=True)
    os.makedirs(vid_dir, exist_ok=True)
    media = os.path.join(a.verify, "r124_media")
    fc = os.path.join(media, "frames_collect")
    fs = os.path.join(media, "frames_shop")
    rc = load_rec(fc)
    rs = load_rec(fs)
    rep = {}

    def want(k):
        return not a.only or k in a.only.split(",")

    # videos
    if want("v"):
        if rc and frames_on_disk(fc):
            total = len(frames_on_disk(fc))
            s = frame_at(rc, "ready")
            s = 0 if s is None else max(0, s - 6)
            out = os.path.join(vid_dir, "01_collect.mp4")
            encode_ffmpeg(fc, s, total - 1, out, a.crf)
            rep["01_collect.mp4"] = {"start": s, "end": total - 1, "frames": total - s, "size": os.path.getsize(out)}
        if rs and frames_on_disk(fs):
            total = len(frames_on_disk(fs))
            s = frame_at(rs, "ready")
            s = 0 if s is None else max(0, s - 6)
            out = os.path.join(vid_dir, "02_shop.mp4")
            encode_ffmpeg(fs, s, total - 1, out, a.crf)
            rep["02_shop.mp4"] = {"start": s, "end": total - 1, "frames": total - s, "size": os.path.getsize(out)}

    if want("01"):
        W, H = 1920, 900
        cv = Image.new("RGB", (W, H), (246, 241, 230))
        dr = ImageDraw.Draw(cv)
        f14, f18 = font(18), font(22)
        names = ["drop_coin.png", "drop_goods.png", "drop_xp.png"]
        for i, nm in enumerate(names):
            x0 = 40 + i * 620
            p = os.path.join(a.assets, nm)
            im = Image.open(p).convert("RGBA")
            sha = hashlib.sha256(open(p, "rb").read()).hexdigest()
            big = im.resize((256, 256), Image.LANCZOS)
            cv.paste(big, (x0, 50), big)
            dr.text((x0, 16), "%s  256x256 RGBA  sha256:%s" % (nm, sha[:12]), fill=(30, 30, 30), font=f18)
            dr.rounded_rectangle([x0, 330, x0 + 560, 420], 10, fill=(255, 255, 255), outline=(170, 160, 140))
            dr.text((x0 + 8, 334), "1:1 light", fill=(60, 60, 60), font=f14)
            x = x0 + 110
            for sz in (64, 48, 32):
                t = im.resize((sz, sz), Image.LANCZOS)
                cv.paste(t, (x, 330 + (80 - sz) // 2), t)
                dr.text((x + sz + 2, 388), "x%d" % sz, fill=(60, 60, 60), font=f14)
                x += sz + 46
            dr.rounded_rectangle([x0, 435, x0 + 560, 525], 10, fill=(38, 42, 54))
            dr.text((x0 + 8, 439), "1:1 dark", fill=(230, 230, 230), font=f14)
            x = x0 + 110
            for sz in (64, 48, 32):
                t = im.resize((sz, sz), Image.LANCZOS)
                cv.paste(t, (x, 435 + (80 - sz) // 2), t)
                x += sz + 46
        inimg = None
        if rc:
            idx = frame_at(rc, "drop_visible")
            if idx is not None:
                inimg = open_frame(fc, idx)
        if inimg is not None:
            f = fit(inimg, 760, 340)
            cv.paste(f, ((W - f.width) // 2, 545))
            dr.text((24, 548), "in-game drop (r124_media frames_collect, mark drop_visible)", fill=(30, 30, 30), font=f14)
        cv.save(os.path.join(img_dir, "01_assets.png"), optimize=True)
        rep["01_assets.png"] = {"size": os.path.getsize(os.path.join(img_dir, "01_assets.png"))}

    def png(name):
        p = os.path.join(media, name)
        return Image.open(p).convert("RGB") if os.path.exists(p) else None

    if want("02"):
        ims = [x for x in (png("r124_tasks_panel.png"), png("r124_tasks_screen.png")) if x is not None]
        if ims:
            out = hstack(ims, 960, 540) if len(ims) > 1 else fit(ims[0], 1920, 1080)
            out.save(os.path.join(img_dir, "02_tasks.png"), optimize=True)
            rep["02_tasks.png"] = {"src": len(ims), "size": os.path.getsize(os.path.join(img_dir, "02_tasks.png"))}

    if want("03"):
        ims = [png("r124_collect_drop.png")]
        if rc:
            idx = frame_at(rc, "drop_visible_2")
            if idx is None:
                idx = frame_at(rc, "drop_visible")
            if idx is not None:
                ims.append(open_frame(fc, idx))
        ims = [x for x in ims if x is not None]
        if ims:
            out = hstack(ims, 960, 540) if len(ims) > 1 else fit(ims[0], 1920, 1080)
            out.save(os.path.join(img_dir, "03_drops.png"), optimize=True)
            rep["03_drops.png"] = {"src": len(ims), "size": os.path.getsize(os.path.join(img_dir, "03_drops.png"))}

    if want("04"):
        im = png("r124_bonus_detail.png")
        if im is not None:
            fit(im, 1920, 1080).save(os.path.join(img_dir, "04_bonus.png"), optimize=True)
            rep["04_bonus.png"] = {"size": os.path.getsize(os.path.join(img_dir, "04_bonus.png"))}

    if want("05"):
        ims = [x for x in (png("r124_shop_soldout.png"), png("r124_shop_drop.png")) if x is not None]
        if rs:
            idx = frame_at(rs, "drop_visible")
            if idx is not None:
                ims.append(open_frame(fs, idx))
        if ims:
            if len(ims) == 1:
                out = fit(ims[0], 1920, 1080)
            else:
                out = hstack(ims, 1920 // len(ims), 540)
            out.save(os.path.join(img_dir, "05_shop.png"), optimize=True)
            rep["05_shop.png"] = {"src": len(ims), "size": os.path.getsize(os.path.join(img_dir, "05_shop.png"))}

    print(json.dumps(rep, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
