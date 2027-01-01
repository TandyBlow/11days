# -*- coding: utf-8 -*-
"""Assemble R12.4.1-B review images and videos from final_r1241b outputs."""
import argparse, csv, glob, io, json, os, shutil, subprocess, sys
from PIL import Image, ImageDraw, ImageFont

ROOT = r"D:\others\TapTapGameJam\11days_r123"
FONT_CAND = [os.path.join(ROOT, "Assets", "MaoKenZhuYuanTi-MaokenZhuyuanTi-2.ttf"),
             os.path.join(ROOT, "Assets", "Waterline", "Resources", "Waterline", "Fonts", "NotoSerifCJKsc-Light.otf")]
W, H = 1280, 720
FIN = ""
OLD = ""


def font(sz):
    for p in FONT_CAND:
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, sz)
            except Exception:
                pass
    return ImageFont.load_default()


def shot(base, tag, scenario, name):
    p = os.path.join(base, tag, scenario, name)
    if not os.path.exists(p):
        return None
    try:
        return Image.open(p).convert("RGB")
    except Exception:
        return None


def new(tag, scenario, name):
    return shot(FIN, tag, scenario, name)


def old(tag, scenario, name):
    return shot(OLD, tag, scenario, name)


def frame_img(frames_dir, idx):
    fs = sorted(glob.glob(os.path.join(frames_dir, "f_*.jpg")))
    if not fs:
        return None
    return Image.open(fs[min(idx, len(fs) - 1)]).convert("RGB")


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
    dr.text((72, 240), title, fill=(30, 44, 56), font=font(56))
    if sub:
        dr.text((76, 342), sub, fill=(60, 80, 92), font=font(32))
    if note:
        dr.text((76, 404), note, fill=(110, 120, 124), font=font(24))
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
        dr.text((pad + 6, 14), title, fill=(240, 238, 230), font=font(32))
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
        self.slide_times = []

    def add(self, im, hold=1):
        if im is None:
            return
        im = fit(im, W, H)
        for _ in range(max(1, hold)):
            im.save(os.path.join(self.dir, "%05d.jpg" % self.n), quality=92)
            self.n += 1

    def slide(self, title, sub="", note="", hold=45):
        self.slide_times.append({"title": title, "t": round(self.n / 30.0, 2)})
        self.add(caption_slide(title, sub, note), hold)

    def sample_dir(self, d, want=24, hold=1):
        fs = sorted(glob.glob(os.path.join(d, "f_*.jpg")))
        if not fs:
            return 0
        step = max(1, len(fs) // want)
        used = 0
        for p in fs[::step][:want]:
            self.add(Image.open(p).convert("RGB"), hold)
            used += 1
        return used

    def encode(self, out, crf=26):
        cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-start_number", "0",
               "-i", os.path.join(self.dir, "%05d.jpg"), "-c:v", "libx264", "-preset", "medium",
               "-crf", str(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", out]
        subprocess.run(cmd, check=True)
        return {"frames": self.n, "seconds": round(self.n / 30.0, 2), "size": os.path.getsize(out),
                "slides": self.slide_times}


def main():
    global FIN, OLD
    ap = argparse.ArgumentParser()
    ap.add_argument("--fin", default=os.path.join(ROOT, "_r1241verify", "final_r1241b"))
    ap.add_argument("--old", default=os.path.join(ROOT, "_r1241verify", "final"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--crf", type=int, default=26)
    a = ap.parse_args()
    FIN, OLD = a.fin, a.old
    img_dir = os.path.join(a.out, "images")
    vid_dir = os.path.join(a.out, "video")
    os.makedirs(img_dir, exist_ok=True)
    os.makedirs(vid_dir, exist_ok=True)
    rep = {}

    # images
    lc = {}
    with io.open(os.path.join(FIN, "labels", "r1241_labels", "label_cases.csv"), encoding="utf-8-sig") as f:
        for row in csv.DictReader(f):
            lc[row.get("case", "")] = (float(row.get("label_x") or 0), float(row.get("label_y") or 0))

    def crop_label(case, name):
        im = new("labels", "r1241_labels", name)
        if im is None:
            return None
        cx, cy = lc.get(case, (im.width / 2, im.height / 2))
        # label_cases 为 1920x1080 画布坐标（y 向上），换算到屏幕像素
        sc = im.height / 1080.0
        cx, cy = cx * sc, im.height - cy * sc
        hw, hh = 230, 78
        x0 = max(0, min(im.width - 2 * hw, int(cx - hw)))
        y0 = max(0, min(im.height - 2 * hh, int(cy - hh)))
        return im.crop((x0, y0, x0 + 2 * hw, y0 + 2 * hh))

    p = os.path.join(img_dir, "01_labels.png")
    rep["01_labels.png"] = build_grid([
        ("修前：路边摊（同地点同倍率）", old("labels", "r1241_labels", "label_shop.png")),
        ("修后：路边摊（同地点同倍率）", new("labels", "r1241_labels", "label_stall_open.png")),
        ("局部放大：路边摊 营业中", crop_label("shop_open", "label_stall_open.png")),
        ("修后：住宅 可收取", new("labels", "r1241_labels", "label_house_collect.png")),
        ("修后：农田 距离成熟", new("labels", "r1241_labels", "label_farm_growing.png")),
        ("局部放大：住宅 可收取", crop_label("house_collect", "label_house_collect.png")),
        ("修后：工地 施工中", new("labels", "r1241_labels", "label_site.png")),
        ("局部放大：农田 距离成熟", crop_label("farm_growing", "label_farm_growing.png")),
        ("修后：屏幕边缘", new("labels", "r1241_labels", "label_edge.png")),
    ], p, cols=3, cell_w=560, cell_h=315, title="两行建筑标注：无底板白字深描边，首行名称 + 第二行状态（含局部放大）")

    p = os.path.join(img_dir, "02_settings.png")
    rep["02_settings.png"] = build_grid([
        ("修前：设置（同地点同倍率）", old("settings", "r1241_settings", "settings_panel_1280.png")),
        ("修后：设置（隐藏任务条/气泡减半/按钮放大）", new("settings", "r1241_settings", "settings_panel_1280.png")),
        ("修后：1920×1080", new("settings", "r1241_settings", "settings_panel_1920.png")),
        ("修后：窄屏", new("settings", "r1241_settings", "settings_narrow.png")),
        ("修后：退出确认", new("settings", "r1241_settings", "settings_quit_confirm.png")),
        ("修后：0× 设置隐藏教程", new("speed", "r1241_speed", "speed0_settings_open.png")),
    ], p, cols=3, cell_w=560, cell_h=315, title="水彩设置：气泡密度减半、按钮与热区放大、任务条/教程隐藏与恢复")

    p = os.path.join(img_dir, "03_seams.png")
    rep["03_seams.png"] = build_grid([
        ("双朝向店面", new("seams", "r123_seams", "seams/shop_orientations.png")),
        ("路缘人行道", new("seams", "r123_seams", "seams/sidewalk_matrix.png")),
        ("相邻建筑 1 格间隙", new("seams", "r123_seams", "seams/gap_apron.png")),
        ("路端端帽", new("seams", "r123_seams", "seams/road_end_caps.png")),
        ("多尺寸占地", new("seams", "r123_seams", "seams/sizes.png")),
        ("广场与道路衔接", new("seams", "r123_seams", "seams/plaza_cluster_mid.png")),
    ], p, cols=3, cell_w=560, cell_h=315, title="接缝复验（r123_seams 24/24；79 合法放置 + 4 非法拒绝）")

    p = os.path.join(img_dir, "04_tutorial.png")
    rep["04_tutorial.png"] = build_grid([
        ("步骤0 举牌与建造按钮", new("tutpause", "r1237b_tutorial_pause", "tut_0x_step0_board.png")),
        ("步骤1 目录 · 设置隐藏教程", new("tutpause", "r1237b_tutorial_pause", "tut_0x_settings_step1_catalog.png")),
        ("正常领取掉落", new("tutpause", "r1237b_tutorial_pause", "tut_collect_drop_pending.png")),
        ("步骤4 营业中（0× 探针）", new("tutpause", "r1237b_tutorial_pause", "tut_0x_CollectShop.png")),
        ("退出教程后 0× 目录可用", new("tutpause", "r1237b_tutorial_pause", "tut_after_exit_0x.png")),
        ("0× 打开设置", new("speed", "r1241_speed", "speed0_settings_open.png")),
    ], p, cols=3, cell_w=560, cell_h=315, title="教程：正常领取掉落、设置隐藏与恢复、退出后 0× 可用")

    # 01_ui.mp4
    st = Stage(FIN, "01_ui")
    st.slide("R12.4.1-B 界面修复实机对照", "两行建筑标注 / 设置面板 / 教程退出流程", "交付构建实机截图；1280×720 或 1600×900", 50)
    st.slide("两行建筑标注：修前 → 修后", "同地点同倍率：路边摊", "首行建筑名，第二行一个当前状态；无底板白字深描边", 34)
    st.add(old("labels", "r1241_labels", "label_shop.png"), 42)
    st.add(new("labels", "r1241_labels", "label_stall_open.png"), 42)
    st.slide("住宅 / 农田 / 工地 / 屏幕边缘", "文字不拦截点击，不遮状态图标，不越屏", "", 28)
    for nm in ("label_house_collect.png", "label_farm_growing.png", "label_site.png", "label_edge.png"):
        st.add(new("labels", "r1241_labels", nm), 26)
    st.slide("设置面板：修前 → 修后", "同地点同倍率；任务条隐藏、单位面积气泡减半、按钮与热区放大", "", 34)
    st.add(old("settings", "r1241_settings", "settings_panel_1280.png"), 42)
    st.add(new("settings", "r1241_settings", "settings_panel_1280.png"), 42)
    for nm in ("settings_panel_1920.png", "settings_narrow.png", "settings_quit_confirm.png"):
        st.add(new("settings", "r1241_settings", nm), 28)
    st.slide("设置隐藏教程与任务条，关闭恢复；0× 仍保留教程", "退出确认期间保持隐藏", "", 28)
    for nm in ("speed0_tutorial.png", "speed0_settings_open.png", "speed0_after_close.png"):
        st.add(new("speed", "r1241_speed", nm), 28)
    st.slide("教程：真实领取掉落 → 教程结束 → 退出后 0× 目录可用", "CollectDrop 点击掉落节点入账；设置隐藏不丢进度", "", 30)
    for tag, sc, nm in (("tutpause", "r1237b_tutorial_pause", "tut_collect_drop_pending.png"),
                        ("tutpause", "r1237b_tutorial_pause", "tut_0x_settings_step1_catalog.png"),
                        ("tutpause", "r1237b_tutorial_pause", "tut_0x_CollectShop.png"),
                        ("tutpause", "r1237b_tutorial_pause", "tut_after_exit_0x.png")):
        st.add(new(tag, sc, nm), 34)
    rep["01_ui.mp4"] = st.encode(os.path.join(vid_dir, "01_ui.mp4"), a.crf)

    # 02_regression.mp4
    st = Stage(FIN, "02_regression")
    st.slide("R12.4.1-B 回归与对照记录", "双击 / 边缘 / 近远镜头 / 分辨率 / 修前修后 / 九日到 Day10", "交付构建 + 独立 -savedir；真实存档只读", 50)
    st.slide("连续双击：施工每下推进一段；确认双击只扣一次/放一座", "r1236_click 46/0：count 2→3，fundsΔ=-83，cost=83；两次均命中 Confirm", "若扣两次款或放两座则 countΔ=2 / fundsΔ=-166 必失败", 40)
    st.add(new("reg_click", "r1236_click", "click_smoke_0.png"), 26)
    st.add(new("reg_click", "r1236_click", "click_house_built.png"), 26)
    st.slide("边缘与近远镜头", "摆放边缘格 / 图标近中远 / 农田近中远", "", 28)
    st.add(new("placement", "r1241_placement", "placement_edge.png"), 28)
    for nm in ("icons_near.png", "icons_mid.png", "icons_far.png"):
        st.add(new("reg_icons", "r1236_icons", nm), 24)
    for nm in ("farm_zoom_near.png", "farm_zoom_far.png"):
        st.add(new("reg_b_icons", "r1237b_icons", nm), 24)
    st.slide("1280×720 / 1920×1080 / 窄屏", "设置面板布局与文字不越屏", "", 26)
    for nm in ("settings_panel_1280.png", "settings_panel_1920.png", "settings_narrow.png"):
        st.add(new("settings", "r1241_settings", nm), 28)
    st.slide("同地点同倍率：路边摊与设置（修前 → 修后）", "", "", 26)
    st.add(old("labels", "r1241_labels", "label_shop.png"), 28)
    st.add(new("labels", "r1241_labels", "label_stall_open.png"), 28)
    st.add(old("settings", "r1241_settings", "settings_panel_1280.png"), 28)
    st.add(new("settings", "r1241_settings", "settings_panel_1280.png"), 28)
    st.slide("施工三秒烟尘 / 道路两阶段 / 拆除保留掉落", "既有流程无新增回归", "", 28)
    for tag, sc, nm in (("construction", "r1241_construction", "construction_smoke_060.png"),
                        ("construction", "r1241_construction", "construction_swap_065.png"),
                        ("construction", "r1241_construction", "construction_done.png"),
                        ("placement", "r1241_placement", "placement_road_locked.png"),
                        ("demolish", "r1241_demolish", "demolish_mode_on.png"),
                        ("demolish", "r1241_demolish", "demolish_drop_preserved.png")):
        st.add(new(tag, sc, nm), 24)
    st.slide("掉落领取与商店结算（录制帧抽样）", "r124_media 实机帧", "", 26)
    for sub in ("frames_collect", "frames_shop"):
        d = os.path.join(FIN, "spec_media", "r124_media", sub)
        st.sample_dir(d, want=24, hold=1)
    st.slide("教程 / 存档 / 九日到 Day10", "r1237b_tutorial_pause 113/0；store/continue 检查；full9_balanced 3→10", "", 30)
    for tag, sc, nm in (("tutpause", "r1237b_tutorial_pause", "tut_after_exit_0x.png"),
                        ("reg_save", "r1237_save2", "save_continue_day2.png"),
                        ("route_full9_balanced", "r123_full9_manual", "full9_day03_town.png"),
                        ("route_full9_balanced", "r123_full9_manual", "full9_day09_town_end.png"),
                        ("route_full9_balanced", "r123_full9_manual", "full9_day10_enter.png")):
        st.add(new(tag, sc, nm), 28)
    rep["02_regression.mp4"] = st.encode(os.path.join(vid_dir, "02_regression.mp4"), a.crf)

    os.makedirs(os.path.join(a.out, "data"), exist_ok=True)
    io.open(os.path.join(a.out, "data", "media_times.json"), "w", encoding="utf-8").write(
        json.dumps({k: v for k, v in rep.items() if k.endswith(".mp4")}, ensure_ascii=False, indent=1))
    print(json.dumps(rep, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
