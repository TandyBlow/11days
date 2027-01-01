# -*- coding: utf-8 -*-
"""Assemble R12.4.2 review images and videos from final outputs."""
import argparse, glob, io, json, os, shutil, subprocess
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
    dr.text((72, 240), title, fill=(30, 44, 56), font=font(52))
    if sub:
        dr.text((76, 342), sub, fill=(60, 80, 92), font=font(30))
    if note:
        dr.text((76, 404), note, fill=(110, 120, 124), font=font(22))
    return im


def build_grid(panels, out_path, cols=2, cell_w=620, cell_h=349, title=None):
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
        dr.text((pad + 6, 14), title, fill=(240, 238, 230), font=font(30))
    f = font(19)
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
    cv.save(out_path, optimize=True)
    return canvas_w, canvas_h


class Stage:
    def __init__(self, root, name):
        self.dir = os.path.join(root, "media_frames", name)
        if os.path.isdir(self.dir):
            shutil.rmtree(self.dir)
        os.makedirs(self.dir, exist_ok=True)
        self.n = 0
        self.slide_times = []

    def add(self, im, hold=1, label=None):
        if im is None:
            return
        if label:
            self.slide_times.append({"title": label, "t": round(self.n / 30.0, 2)})
        im = fit(im, W, H)
        for _ in range(max(1, hold)):
            im.save(os.path.join(self.dir, "%05d.jpg" % self.n), quality=92)
            self.n += 1

    def slide(self, title, sub="", note="", hold=45):
        self.slide_times.append({"title": title, "t": round(self.n / 30.0, 2)})
        self.add(caption_slide(title, sub, note), hold)

    def sample_dir(self, d, want=24, hold=1, max_sec=6):
        fs = sorted(glob.glob(os.path.join(d, "f_*.jpg")))
        if not fs:
            return 0
        step = max(1, len(fs) // want)
        max_hold = max(1, int(max_sec * 30 / max(1, want)))
        hold_use = max(1, min(step, max_hold))
        used = 0
        for p in fs[::step][:want]:
            self.add(Image.open(p).convert("RGB"), hold_use)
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
    ap.add_argument("--fin", default=os.path.join(ROOT, "_r1242verify", "final"))
    ap.add_argument("--old", default=os.path.join(ROOT, "_r1241verify", "final_r1241b"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--crf", type=int, default=26)
    a = ap.parse_args()
    FIN, OLD = a.fin, a.old
    vid_dir = os.path.join(a.out, "video")
    scr_dir = os.path.join(a.out, "screens")
    os.makedirs(vid_dir, exist_ok=True)
    os.makedirs(scr_dir, exist_ok=True)
    rep = {}

    # before/after comparison
    build_grid([
        ("修前 F22：屏幕左缘近景标注被任务面板压住", old("labels", "r1241_labels", "label_zoom_near.png")),
        ("修后 F22：同场景标注避让 HUD 且位于目标上方", new("labels", "r1241_labels", "label_zoom_near.png")),
        ("修前 F19：1280x720 左上 Day 2 被资源条压住", old("reg_time", "r1237_time", "time_1x_day2.png")),
        ("修后 F19：Day 2 与资源条无重叠", new("reg_time", "r1237_time", "time_1x_day2.png")),
        ("修前 F05：建筑贴广场侧无地砖衔接（同场景仅道路）", old("plaza", "r1241_plaza", "plaza_e.png")),
        ("修后 F05：stall 贴广场生成地砖衔接条", new("plaza", "r1241_plaza", "plaza_building.png")),
    ], os.path.join(scr_dir, "before_after.png"), cols=2, cell_w=620, cell_h=349,
        title="R12.4.2 修前 → 修后（基线 a59c5107 vs 本轮构建）")
    build_grid([
        ("修后 F13：掉落飞向资源条并入账", new("r1242", "r1242_drop", "r1242_drop_done.png")),
        ("修后 F07：宽楼施工烟尘覆盖整栋（宽高比>1.3）", new("construction", "r1241_construction", "construction_wide_swap.png")),
        ("修后 F05：道路四向/并接/直路", new("plaza", "r1241_plaza", "plaza_corner.png")),
        ("修后 F05：非相邻道路无突刺（gap 候选）", new("plaza", "r1241_plaza", "plaza_straight.png")),
        ("修后 F22：种植中农田作物名 + 倒计时", new("labels", "r1241_labels", "label_farm_growing.png")),
        ("修后 F19：清晨播报 Day 2", new("reg_save", "r1237_save2", "save_continue_day2.png")),
    ], os.path.join(scr_dir, "fixed_overview.png"), cols=2, cell_w=620, cell_h=349,
        title="R12.4.2 修复项实机概览")

    # 01_intro.mp4
    st = Stage(FIN, "01_intro")
    st.slide("R12.4.2 进岛与序章（实机录制抽帧）", "菜单扭曲淡入黑屏 → 序章 → 岛屿；新档 / 继续 / 中段跳过", "独立 -savedir；自动化注入，非真实 OS 鼠标", 50)
    st.slide("新档：菜单扭曲淡入黑屏", "r1241_transition new", "逐帧检查无割裂背景/闪帧；旧动画不再播放", 30)
    st.sample_dir(os.path.join(FIN, "core", "r1241_transition", "frames_transition_new"), want=30, max_sec=4)
    st.slide("继续：菜单 → Day 2 岛屿", "r1241_transition continue", "", 30)
    st.sample_dir(os.path.join(FIN, "core", "r1241_transition", "frames_transition_continue"), want=30, max_sec=4)
    st.slide("序章开头跳过 / 中段跳过（CG3）/ 自然结束", "r1241_skip cold / mid / natural", "逐帧无旧岛贴图闪现；落地后可交互", 30)
    for m in ("cold", "mid", "natural"):
        st.sample_dir(os.path.join(FIN, "skip_" + m, "r1241_skip", "frames_skip_" + m), want=20, max_sec=4)
    st.slide("新档连续录制：菜单 → 序章 → 跳过 → 岛屿 → 落地可交互", "r1242_intro", "投放前 2.5s 内点击建造按钮推进教程", 30)
    st.sample_dir(os.path.join(FIN, "r1242", "r1242_intro", "frames_intro_new"), want=30, max_sec=8)
    st.add(new("r1242", "r1242_intro", "intro_island.png"), 30)
    st.slide("琪拉眨眼：闲置 / 连续对话 / 快速翻页", "r1236_blink idle / dialog / rapid", "睁眼出场，前 5 秒内首次眨眼，独立计时不被讲话打断", 30)
    for m in ("idle", "normal", "rapid"):
        st.sample_dir(os.path.join(FIN, "blink_rec_" + m), want=18, max_sec=5)
    rep["01_intro.mp4"] = st.encode(os.path.join(vid_dir, "01_intro.mp4"), a.crf)

    # 02_town.mp4
    st = Stage(FIN, "02_town")
    st.slide("R12.4.2 城镇：广场 / 标注 / 摆放 / 施工 / 掉落", "全部来自本轮交付构建实机", "", 45)
    st.slide("F05 广场衔接：四向接路、并接、直路、拆建、变焦", "r1241_plaza / r123_seams", "新增：建筑贴广场地砖填缝、非相邻道路无跨草突刺", 30)
    for nm in ("plaza_e.png", "plaza_n.png", "plaza_w.png", "plaza_s.png", "plaza_corner.png", "plaza_straight.png", "plaza_demolish.png", "plaza_rebuild.png", "plaza_zoom_in.png", "plaza_zoom_out.png", "plaza_building.png"):
        st.add(new("plaza", "r1241_plaza", nm), 22, label=nm)
    st.slide("F06 摆放：拖岛跨格 / 旋转 / 边界 / 跨日", "r1241_placement", "中心吸附、框与建筑同步、左叉右勾、道路锁起点直线", 30)
    for nm in ("placement_valid.png", "placement_edge.png", "placement_rotated.png", "placement_invalid.png", "placement_crossday_blocked.png"):
        st.add(new("placement", "r1241_placement", nm), 24)
    st.slide("F22 标注：首行建筑/作物名，状态第二行，无右侧面板", "r1241_labels", "避让 HUD；文字不拦截点击", 30)
    for nm in ("label_house_progress.png", "label_house_collect.png", "label_farm_growing.png", "label_farm_ripe.png", "label_site.png", "label_edge.png", "label_zoom_near.png", "label_zoom_far.png"):
        st.add(new("labels", "r1241_labels", nm), 24)
    st.slide("F07 施工：首帧工地、每击一段、3 秒烟尘、宽楼多层覆盖", "r1241_construction", "4/5 段大楼缺 04/05 阶段图（已给绘制单）", 30)
    for nm in ("construction_smoke_060.png", "construction_hold_120.png", "construction_swap_065.png", "construction_wide_swap.png", "construction_final.png"):
        st.add(new("construction", "r1241_construction", nm), 24)
    st.slide("F13 掉落：金币/货物/经验 → 对应资源条；冻结至数字动画结束", "r1242_drop", "同源合并领取；重叠拾取叠加冻结后恢复原速", 30)
    st.add(new("r1242", "r1242_drop", "r1242_drop_done.png"), 30)
    st.sample_dir(os.path.join(FIN, "spec_media", "r124_media", "frames_collect"), want=24, max_sec=6)
    st.sample_dir(os.path.join(FIN, "spec_media", "r124_media", "frames_shop"), want=20, max_sec=5)
    rep["02_town.mp4"] = st.encode(os.path.join(vid_dir, "02_town.mp4"), a.crf)

    # 03_ui.mp4
    st = Stage(FIN, "03_ui")
    st.slide("R12.4.2 界面：倍速 / 设置 / 日结 / 拆除 / 日期 / 琪拉 / 海水 / 阴影", "r1241_speed / r1241_settings / r1241_demolish / r1237_*", "", 45)
    st.slide("F08 倍速：0/1/2 循环、设置隐藏教程与目标、关闭恢复", "r1241_speed", "", 28)
    for nm in ("speed0_tutorial.png", "speed0_settings_open.png", "speed0_after_close.png", "speed1_settings_open.png", "speed2_after_close.png"):
        st.add(new("speed", "r1241_speed", nm), 24)
    st.slide("F10 日结设置：无经营数据、自动保存提示、返回确认", "r1241_settings", "取消保留现场；确认回退当日；继续由日结进入次日", 28)
    for nm in ("settings_panel_1280.png", "settings_panel_1920.png", "settings_narrow.png", "settings_quit_confirm.png"):
        st.add(new("settings", "r1241_settings", nm), 24)
    st.slide("F19 日期：左上与晨间播报均为 Day X，无多余副标题", "r1237_time / r1237_save2", "左上日期牌与资源条避让修复", 28)
    for tag, sc, nm in (("reg_time", "r1237_time", "time_1x_day2.png"), ("reg_save", "r1237_save2", "save_continue_day2.png")):
        st.add(new(tag, sc, nm), 28)
    st.slide("F21 拆除：左侧拆除与设置同排；取消无损；保护喷泉", "r1241_demolish", "", 28)
    for nm in ("demolish_mode_on.png", "demolish_confirm_modal.png", "demolish_done.png", "demolish_drop_preserved.png", "demolish_protected.png"):
        st.add(new("demolish", "r1241_demolish", nm), 24)
    st.slide("F20 琪拉 / F17 海水 / F23 阴影", "r1237_kira / r1237_ocean / r1241_shadows", "", 28)
    for tag, sc, nm in (("reg_kira", "r1237_kira", "catalog_public_first_playthrough.png"),
                        ("reg_ocean", "r1237_ocean", "ocean_0x_t0.png"), ("reg_ocean", "r1237_ocean", "ocean_edge_t0.png"),
                        ("shadows", "r1241_shadows", "shadow_pan.png"), ("shadows", "r1241_shadows", "shadow_final.png")):
        st.add(new(tag, sc, nm), 24)
    st.slide("F11 设置水纹/音量、F12 成长、F14 装饰、F15 周期", "r1237_settings / r1236_menu / r61_formal / r124_media", "明细见 feedback.csv", 28)
    for tag, sc, nm in (("settings", "r1237_settings", "settings_panel_1280.png"),
                        ("reg_tut", "r123_tutorial_manual", "tut_step0.png"),
                        ("spec_media", "r124_media", "r124_bonus_detail.png")):
        st.add(new(tag, sc, nm), 24)
    rep["03_ui.mp4"] = st.encode(os.path.join(vid_dir, "03_ui.mp4"), a.crf)

    io.open(os.path.join(a.out, "data", "media_times.json"), "w", encoding="utf-8").write(
        json.dumps({k: v for k, v in rep.items() if k.endswith(".mp4")}, ensure_ascii=False, indent=1))
    print(json.dumps(rep, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
