# -*- coding: utf-8 -*-
"""Assemble R12.4.1 review images and videos from _r1241verify/final outputs."""
import argparse, glob, io, json, os, shutil, subprocess, sys
from PIL import Image, ImageDraw, ImageFont

ROOT = r"D:\others\TapTapGameJam\11days_r123"
FIN = os.path.join(ROOT, "_r1241verify", "final")
FONT_CAND = [os.path.join(ROOT, "Assets", "MaoKenZhuYuanTi-MaokenZhuyuanTi-2.ttf"),
             os.path.join(ROOT, "Assets", "Waterline", "Resources", "Waterline", "Fonts", "NotoSerifCJKsc-Light.otf")]
W, H = 1280, 720


def font(sz):
    for p in FONT_CAND:
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, sz)
            except Exception:
                pass
    return ImageFont.load_default()


def load_json(p):
    try:
        return json.loads(io.open(p, encoding="utf-8-sig").read())
    except Exception:
        return None


def scen_dir(tag, scenario):
    return os.path.join(FIN, tag, scenario)


def shot(tag, scenario, name):
    p = os.path.join(scen_dir(tag, scenario), name)
    return Image.open(p).convert("RGB") if os.path.exists(p) else None


def frame_img(frames_dir, idx):
    p = os.path.join(frames_dir, "f_%05d.jpg" % idx)
    if not os.path.exists(p):
        fs = sorted(glob.glob(os.path.join(frames_dir, "f_*.jpg")))
        if not fs:
            return None
        p = fs[min(idx, len(fs) - 1)]
    return Image.open(p).convert("RGB")


def fit(im, w, h, bg=(18, 18, 22)):
    r = min(w / im.width, h / im.height)
    nw, nh = max(1, int(im.width * r)), max(1, int(im.height * r))
    out = Image.new("RGB", (w, h), bg)
    out.paste(im.resize((nw, nh), Image.LANCZOS), ((w - nw) // 2, (h - nh) // 2))
    return out


def caption_slide(title, sub, note=""):
    im = Image.new("RGB", (W, H), (246, 241, 230))
    dr = ImageDraw.Draw(im)
    dr.rectangle([0, 0, W, 14], fill=(64, 130, 140))
    dr.text((72, 250), title, fill=(30, 44, 56), font=font(62))
    if sub:
        dr.text((76, 350), sub, fill=(60, 80, 92), font=font(34))
    if note:
        dr.text((76, 410), note, fill=(110, 120, 124), font=font(26))
    return im


def build_grid(panels, out_path, cols=3, cell_w=560, cell_h=315, title=None):
    rows = (len(panels) + cols - 1) // cols
    pad = 16
    top = 64 if title else 12
    lab = 34
    cw = cell_w
    canvas_w = cols * cw + (cols + 1) * pad
    canvas_h = top + rows * (cell_h + lab + pad) + pad
    cv = Image.new("RGB", (canvas_w, canvas_h), (22, 24, 30))
    dr = ImageDraw.Draw(cv)
    if title:
        dr.text((pad + 6, 14), title, fill=(240, 238, 230), font=font(34))
    f = font(20)
    for i, (name, im) in enumerate(panels):
        r, c = divmod(i, cols)
        x = pad + c * (cw + pad)
        y = top + r * (cell_h + lab + pad)
        if im is not None:
            cv.paste(fit(im, cw, cell_h), (x, y))
        else:
            ImageDraw.Draw(cv).rectangle([x, y, x + cw, y + cell_h], fill=(60, 40, 40))
            ImageDraw.Draw(cv).text((x + 12, y + 12), "missing", fill=(255, 200, 200), font=f)
        dr.text((x + 4, y + cell_h + 5), name, fill=(224, 224, 216), font=f)
    cv.quantize(colors=256, method=Image.MEDIANCUT, dither=Image.Dither.NONE).save(out_path, optimize=True)
    return canvas_w, canvas_h


class Stage:
    def __init__(self, root, name):
        self.dir = os.path.join(root, "media_frames", name)
        if os.path.isdir(self.dir):
            shutil.rmtree(self.dir)
        os.makedirs(self.dir, exist_ok=True)
        self.n = 0

    def add(self, im, hold=1):
        im = fit(im, W, H)
        for _ in range(max(1, hold)):
            im.save(os.path.join(self.dir, "%05d.jpg" % self.n), quality=92)
            self.n += 1

    def slide(self, title, sub="", note="", hold=45):
        if not hasattr(self, "slide_times"):
            self.slide_times = []
        self.slide_times.append({"title": title, "t": round(self.n / 30.0, 2)})
        self.add(caption_slide(title, sub, note), hold)

    def encode(self, out, crf=26):
        cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-start_number", "0",
               "-i", os.path.join(self.dir, "%05d.jpg"), "-c:v", "libx264", "-preset", "medium",
               "-crf", str(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", out]
        subprocess.run(cmd, check=True)
        return {"frames": self.n, "seconds": round(self.n / 30.0, 2), "size": os.path.getsize(out)}


def mark_frame(rec, name, default=None):
    for m in (rec or {}).get("marks", []):
        if m.get("name") == name:
            return int(m.get("frame"))
    return default


def rec_frames(dirpath):
    return len(glob.glob(os.path.join(dirpath, "f_*.jpg")))


def detect_blink_cluster(bd, min_frame=80):
    from PIL import ImageChops
    box = (900, 200, 1400, 700)
    prev = None
    spikes = []
    for i in range(rec_frames(bd)):
        pth = os.path.join(bd, "f_%05d.jpg" % i)
        if not os.path.exists(pth):
            prev = None
            continue
        im = Image.open(pth).convert("L").crop(box)
        if prev is not None:
            h = ImageChops.difference(im, prev).histogram()
            spikes.append((i, sum(v * (k if k > 15 else 0) for k, v in enumerate(h))))
        prev = im
    cand = [(i, s) for i, s in spikes if i > min_frame]
    if not cand:
        return None
    mx = max(s for _, s in cand)
    first = next((i for i, s in cand if s > 0.5 * mx), None)
    if first is None:
        return None
    lo = hi = first
    for i, s in cand:
        if s > 0.3 * mx and lo <= i <= hi + 6:
            hi = i
    for i, s in cand:
        if s > 0.3 * mx and hi >= i >= lo - 6:
            lo = min(lo, i)
    return (lo, hi)


def add_recorder_frames(st, frames_dir, start=0, end=None, step_hold=1, limit=None):
    total = rec_frames(frames_dir)
    if total == 0:
        return 0
    end = total - 1 if end is None else min(end, total - 1)
    cnt = 0
    for i in range(max(0, start), end + 1):
        im = frame_img(frames_dir, i)
        if im is None:
            continue
        st.add(im, step_hold)
        cnt += 1
        if limit and cnt >= limit:
            break
    return cnt


def main():
    global FIN
    ap = argparse.ArgumentParser()
    ap.add_argument("--fin", default=FIN)
    ap.add_argument("--out", required=True)
    ap.add_argument("--crf", type=int, default=26)
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    FIN = a.fin
    img_dir = os.path.join(a.out, "images")
    vid_dir = os.path.join(a.out, "video")
    os.makedirs(img_dir, exist_ok=True)
    os.makedirs(vid_dir, exist_ok=True)
    rep = {}

    def want(k):
        return not a.only or k in a.only.split(",")

    def png_from(tag, scenario, name):
        return shot(tag, scenario, name)

    def rec(tag, scenario, sub):
        p = os.path.join(scen_dir(tag, scenario), sub, "r123_record.json")
        return load_json(p)

    # ---------------- images
    if want("01"):
        d = os.path.join(scen_dir("t_cont", "r1241_transition"), "frames_transition_continue")
        dn = os.path.join(scen_dir("t_new", "r1241_transition"), "frames_transition_new")
        panels = [
            ("继续: 点击前", png_from("t_cont", "r1241_transition", "menu_before_continue.png")),
            ("继续: 扭曲 (f19)", frame_img(d, 19)),
            ("继续: 揭示 Day2 (f34)", frame_img(d, 34)),
            ("继续: 完成 (f44)", frame_img(d, 44)),
            ("新游戏: 点击前", png_from("t_new", "r1241_transition", "menu_before_new.png")),
            ("新游戏: 结束对白", png_from("t_new", "r1241_transition", "transition_after_new.png")),
        ]
        out = os.path.join(img_dir, "01_transition.png")
        rep["01_transition.png"] = build_grid(panels, out, cols=2, cell_w=720, cell_h=405, title="菜单扭曲淡黑转场（实测帧）")
    if want("02"):
        bd = os.path.join(FIN, "blink_rec_idle")
        r = load_json(os.path.join(bd, "r123_record.json")) if os.path.isdir(bd) else None
        panels = []
        if r and rec_frames(bd) > 10:
            cl = detect_blink_cluster(bd)
            if cl:
                a0, b0 = cl
                mid = (a0 + b0) // 2
                picks = [(max(0, a0 - 4), "睁眼（前）"), (a0, "半闭 stage1"), (mid, "全闭 stage2"),
                         (min(b0, mid + 2), "半睁 stage3"), (min(rec_frames(bd) - 1, b0 + 1), "睁眼（后）")]
                seen = set()
                for pf, lab in picks:
                    if pf in seen:
                        continue
                    seen.add(pf)
                    im = frame_img(bd, pf)
                    if im is None:
                        continue
                    panels.append(("f%d %s" % (pf, lab), im.crop((820, 150, 1420, 690))))
        if not panels:
            panels = [("blink_rec_idle frame", Image.new("RGB", (W, H), (40, 40, 40)))]
        out = os.path.join(img_dir, "02_blink.png")
        rep["02_blink.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="琪拉眨眼（blink_rec_idle 面部裁切连续帧）")
    if want("03"):
        names = ["plaza_e.png", "plaza_n.png", "plaza_w.png", "plaza_s.png", "plaza_corner.png", "plaza_straight.png", "plaza_demolish.png", "plaza_rebuild.png", "plaza_zoom_in.png"]
        panels = [(n.replace(".png", ""), png_from("plaza", "r1241_plaza", n)) for n in names]
        out = os.path.join(img_dir, "03_plaza.png")
        rep["03_plaza.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="喷泉广场接路：四向/相邻/直行/拆建/缩放")
    if want("04"):
        names = ["placement_valid.png", "placement_invalid.png", "placement_rotated.png", "placement_edge.png", "placement_road_locked.png", "placement_crossday_retry.png"]
        panels = [(n.replace(".png", ""), png_from("placement", "r1241_placement", n)) for n in names]
        out = os.path.join(img_dir, "04_placement.png")
        rep["04_placement.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="摆放预览同步：合法/非法/旋转/边缘/道路锁定/跨日重试")
    if want("05"):
        names = ["settings_panel_1280.png", "settings_ch0_000.png", "settings_ch0_050.png", "settings_ch0_100.png", "settings_ch1_050.png", "settings_droplets.png"]
        panels = [(n.replace(".png", ""), png_from("settings", "r1241_settings", n)) for n in names]
        out = os.path.join(img_dir, "05_settings.png")
        rep["05_settings.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="水彩设置：面板/音量 0-50-100/通道/水滴")
    if want("06"):
        names = ["demolish_topbar_idle.png", "demolish_mode_on.png", "demolish_confirm_modal.png", "demolish_protected.png", "demolish_drop_preserved.png", "demolish_done.png"]
        panels = [(n.replace(".png", ""), png_from("demolish", "r1241_demolish", n)) for n in names]
        out = os.path.join(img_dir, "06_demolish.png")
        rep["06_demolish.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="拆除模式：顶栏锤/模式/确认/保护/掉落保留/完成")
    if want("07"):
        names = ["label_house.png", "label_farm.png", "label_shop.png", "label_site.png", "label_edge.png", "label_closed.png"]
        panels = [(n.replace(".png", ""), png_from("labels", "r1241_labels", n)) for n in names]
        out = os.path.join(img_dir, "07_labels.png")
        rep["07_labels.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="建筑上方文字：住宅/农田/商店/工地/屏幕边缘/关闭")
    if want("08"):
        names = ["shadow_center.png", "shadow_pan.png", "shadow_zoom_in.png", "shadow_cloud_on.png", "shadow_cloud_off.png", "shadow_final.png"]
        panels = [(n.replace(".png", ""), png_from("shadows", "r1241_shadows", n)) for n in names]
        out = os.path.join(img_dir, "08_shadows.png")
        rep["08_shadows.png"] = build_grid(panels, out, cols=3, cell_w=560, cell_h=315, title="世界阴影：居中/平移/缩放/云影开/云影关/结束")

    staging_root = os.path.join(FIN, "media_stage")
    os.makedirs(staging_root, exist_ok=True)

    # ---------------- 01_entry.mp4
    if want("v1"):
        st = Stage(staging_root, "01_entry")
        st.slide("R12.4.1 入口流程", "菜单扭曲淡黑 → 眨眼 → 跳过序章", "全部为交付构建实机录制帧", hold=40)
        cd = os.path.join(scen_dir("t_cont", "r1241_transition"), "frames_transition_continue")
        st.slide("① 继续游戏：菜单扭曲淡黑", "点击继续 Day 2，不换底图、不播旧下潜", "mark: menu_idle f11 / clicked f13 / distort_mid f19 / reveal f33 / done f46", hold=36)
        add_recorder_frames(st, cd, 8, 52, limit=60)
        nd = os.path.join(scen_dir("t_new", "r1241_transition"), "frames_transition_new")
        st.slide("① 新游戏：同一转场", "点击从头试玩，黑场后进入序章对白", "mark: distort_mid f19 / scene_switch f32 / done f58", hold=36)
        add_recorder_frames(st, nd, 8, 64, limit=60)
        bd = os.path.join(FIN, "blink_rec_idle")
        br = load_json(os.path.join(bd, "r123_record.json")) if os.path.isdir(bd) else None
        if br:
            cl = detect_blink_cluster(bd)
            bstart, bend = (max(0, cl[0] - 45), min(rec_frames(bd) - 1, cl[1] + 45)) if cl else (0, min(rec_frames(bd) - 1, 90))
            st.slide("② 琪拉眨眼", "idle 模式首次眨眼（≤5s），对白计时独立", "f%d..f%d 连续录制（30fps 实机帧）" % (bstart, bend), hold=36)
            add_recorder_frames(st, bd, bstart, bend, limit=120)
        for mode, label in (("cold", "③ 跳过序章：冷启动"), ("mid", "③ 跳过序章：对白中")):
            sd = os.path.join(scen_dir("skip_" + mode, "r1241_skip"), "frames_skip_" + mode)
            if os.path.isdir(sd):
                rr = load_json(os.path.join(sd, "r123_record.json"))
                st.slide(label, "遮罩覆盖旧场景直到正式岛可见，无旧岛/空白闪帧", "frames=%d fps≈%.1f" % (rec_frames(sd), 0), hold=36)
                add_recorder_frames(st, sd, 0, rec_frames(sd) - 1, limit=75)
        out = os.path.join(vid_dir, "01_entry.mp4")
        rep["01_entry.mp4"] = st.encode(out, a.crf)
        rep["01_entry.mp4"]["slides"] = getattr(st, "slide_times", [])

    # ---------------- 02_town.mp4
    if want("v2"):
        st = Stage(staging_root, "02_town")
        st.slide("R12.4.1 城镇交互", "施工烟尘 / 摆放同步 / 倍速与教程 / 设置水体 / 拆除 / 上方文字 / 世界阴影", "全部为交付构建实机截图与录像帧", hold=42)

        def stills(title, sub, items, sec=1.3):
            st.slide(title, sub, "", hold=28)
            for nm, im in items:
                if im is None:
                    continue
                st.add(im, int(sec * 30))

        cdir = os.path.join(scen_dir("construction", "r1241_construction"))
        cfr = os.path.join(cdir, "construction_frames")
        citems = [(n, Image.open(os.path.join(cdir, n)).convert("RGB")) for n in
                  ("construction_smoke_060.png", "construction_swap_065.png", "construction_hold_120.png", "construction_fade_240.png", "construction_done.png", "construction_wide_swap.png")
                  if os.path.exists(os.path.join(cdir, n))]
        if os.path.isdir(cfr) and rec_frames(cfr) > 0:
            # real recorded construction segment sampled every 3rd frame
            fs = sorted(glob.glob(os.path.join(cfr, "f_*.jpg")))
            step = max(1, len(fs) // 36)
            picked = fs[::step][:40]
            st.slide("工地动画：三秒烟尘", "落地首帧工地；0.6s 遮挡换图；1.9s 起消散；3.0s 结束（1× 速度）", "frames=%d sampled 1/%d" % (len(fs), step), hold=32)
            for p in picked:
                st.add(Image.open(p).convert("RGB"), 2)
        else:
            stills("工地动画：三秒烟尘", "0-0.6s 扬尘 / 0.6-1.9s 遮挡与换图 / 1.9-3.0s 消散", citems)

        pdir = os.path.join(scen_dir("placement", "r1241_placement"))
        stills("摆放预览每帧同步", "合法/非法颜色、旋转、边缘、道路锁定、跨日确认拦截与重试", [
            (n, Image.open(os.path.join(pdir, n)).convert("RGB") if os.path.exists(os.path.join(pdir, n)) else None) for n in
            ("placement_valid.png", "placement_invalid.png", "placement_rotated.png", "placement_crossday_blocked.png", "placement_crossday_retry.png", "placement_road_locked.png")], sec=1.3)

        sdir = os.path.join(scen_dir("speed", "r1241_speed"))
        stills("零倍速保留教程；设置隐藏教程与标记", "0× 显示教程、1× 隐藏、设置打开隐藏、关闭恢复 0× 教程", [
            (n, Image.open(os.path.join(sdir, n)).convert("RGB") if os.path.exists(os.path.join(sdir, n)) else None) for n in
            ("speed0_tutorial.png", "speed0_settings_open.png", "speed0_after_close.png")], sec=1.3)

        fdir = os.path.join(scen_dir("settings", "r1241_settings"))
        stills("水彩设置与动态水槽", "四条水槽：0/50/100 水位、各通道、回传确认", [
            (n, Image.open(os.path.join(fdir, n)).convert("RGB") if os.path.exists(os.path.join(fdir, n)) else None) for n in
            ("settings_panel_1280.png", "settings_ch0_000.png", "settings_ch0_050.png", "settings_ch0_100.png", "settings_ch3_050.png", "settings_droplets.png")], sec=1.3)

        ddir = os.path.join(scen_dir("demolish", "r1241_demolish"))
        stills("拆除模式", "锤在倍速左侧；模式反馈/确认/保护喷泉/掉落保留", [
            (n, Image.open(os.path.join(ddir, n)).convert("RGB") if os.path.exists(os.path.join(ddir, n)) else None) for n in
            ("demolish_topbar_idle.png", "demolish_mode_on.png", "demolish_confirm_modal.png", "demolish_protected.png", "demolish_drop_preserved.png", "demolish_done.png")], sec=1.3)

        ldir = os.path.join(scen_dir("labels", "r1241_labels"))
        stills("建筑上方运行时文字", "住宅/农田/商店/工地/屏幕边缘", [
            (n, Image.open(os.path.join(ldir, n)).convert("RGB") if os.path.exists(os.path.join(ldir, n)) else None) for n in
            ("label_house.png", "label_farm.png", "label_shop.png", "label_site.png", "label_edge.png", "label_closed.png")], sec=1.3)

        hdir = os.path.join(scen_dir("shadows", "r1241_shadows"))
        stills("世界阴影与云影", "世界空间定位：平移/缩放随岛移动；云影独立运动；界面不染色", [
            (n, Image.open(os.path.join(hdir, n)).convert("RGB") if os.path.exists(os.path.join(hdir, n)) else None) for n in
            ("shadow_center.png", "shadow_pan.png", "shadow_zoom_in.png", "shadow_cloud_on.png")], sec=1.3)
        out = os.path.join(vid_dir, "02_town.mp4")
        rep["02_town.mp4"] = st.encode(out, a.crf)
        rep["02_town.mp4"]["slides"] = getattr(st, "slide_times", [])

    os.makedirs(os.path.join(a.out, "data"), exist_ok=True)
    io.open(os.path.join(a.out, "data", "media_times.json"), "w", encoding="utf-8").write(
        json.dumps({k: {"seconds": v.get("seconds"), "slides": v.get("slides", [])} for k, v in rep.items() if k.endswith(".mp4")}, ensure_ascii=False, indent=1))
    print(json.dumps(rep, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
