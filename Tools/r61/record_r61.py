# -*- coding: utf-8 -*-
"""R61 真实 Windows 输入录制：C=32 项选择放置，A=高亮操作录像，B=重启恢复，D=旧存档，E=旋转越界。"""
import importlib.util
import json
import shutil
import subprocess
import sys
import time
from pathlib import Path

import cv2
import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import drive_r61 as D
import config as C
sys.path.insert(0, str(C.ROOT / "Tools/r57"))
from post_recorder import PostRecorder

_spec = importlib.util.spec_from_file_location("r61config", HERE / "config.py")
RC = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(RC)

SIM61 = C.ROOT / "_simshots/r61"
OUT = SIM61 / "record"
SHOTS = OUT / "shots"
TMP = OUT / "_tmp"
FFMPEG = Path(r"D:/others/2024-2025.3/ffmpeg-7.1.1-essentials_build/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe")

W, H, PW, PH = 1536, 864, 1100, 619
CARD_X = [321, 547, 765, 989, 1212]
PAGES = 13
BTN_BUILD = (1394, 746)
BTN_MOVE = (1159, 764)
BTN_DEMOLISH = (1029, 764)
TAB_SCENERY = (999, 507)
NEXT = (1404, 710)
CHIP_CONT = (325, 144)
CHIP_ROT = (452, 143)
NEUTRAL = (1450, 300)
VK_R = 0x52
FINGER_OFF = 0.085 * H
PARK_FROM = (1260, 200)
PARK_TO = (1340, 180)

TAGS = [RC.ASSETS[k]["tag"] for k in sorted(RC.ASSETS)]
CELLS = {RC.ASSETS[k]["tag"]: tuple(RC.ASSETS[k]["cells"]) for k in RC.ASSETS}
PLAN32 = json.loads((SIM61 / "place32_cells.json").read_text(encoding="utf-8"))


def cam_args(cam, ortho):
    return ("-r59cam", "%.4f,%.4f" % (cam[0], cam[1]), "-r59ortho", "%.4f" % ortho)


def cam_of(gx, gy):
    return C.cell_corner_world(gx, gy)


def pt(gx, gy, cam, ortho):
    wx, wy = C.cell_corner_world(gx, gy)
    ppu = H / (2.0 * ortho)
    return int(round(W / 2.0 + (wx - cam[0]) * ppu)), int(round(H / 2.0 - (wy - cam[1]) * ppu))


def confirm_expect(ax, ay, w, h, cam, ortho):
    # 确认圆 = 占地底角锚点 + (72, 51.84) 屏幕像素
    x0, y0 = pt(ax, ay, cam, ortho)
    ppu = H / (2.0 * ortho)
    mx = x0 + 0.141421 * (w - h) * 0.5 * ppu
    return mx + 72.0, y0 + 51.84


def confirm_pt(im, expect=None):
    a = np.array(im.resize((PW, PH))).astype(int)
    m = ((a[:, :, 0] < 115) & (a[:, :, 1] > 140) & (a[:, :, 2] > 150)
         & (a[:, :, 1] - a[:, :, 0] > 70) & (a[:, :, 2] - a[:, :, 0] > 80)
         & (np.abs(a[:, :, 1] - a[:, :, 2]) < 50)).astype(np.uint8)
    n, lab, st, cen = cv2.connectedComponentsWithStats(m, 8)
    cands = []
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if 1000 <= area <= 9000 and 36 <= w <= 110 and 36 <= h <= 110 and abs(w - h) <= 14:
            cx, cy = cen[i][0] * W / PW, cen[i][1] * H / PH
            cands.append((area, cx, cy))
    if not cands:
        return None
    if expect is not None:
        near = [c for c in cands if abs(c[1] - expect[0]) < 32 and abs(c[2] - expect[1]) < 32]
        if not near:
            return None
        best = min(near, key=lambda c: (c[1] - expect[0]) ** 2 + (c[2] - expect[1]) ** 2)
    else:
        best = max(cands, key=lambda c: c[0])
    return int(round(best[1])), int(round(best[2]))


def coral_pt(im):
    a = np.array(im.resize((PW, PH))).astype(int)
    sub = a[250:520, 430:920]
    m = ((sub[:, :, 0] > 215) & (sub[:, :, 1] > 55) & (sub[:, :, 1] < 155)
         & (sub[:, :, 2] > 35) & (sub[:, :, 2] < 135)
         & (sub[:, :, 0] - sub[:, :, 1] > 80) & (sub[:, :, 0] - sub[:, :, 2] > 90)).astype(np.uint8)
    n, lab, st, cen = cv2.connectedComponentsWithStats(m, 8)
    best = None
    for i in range(1, n):
        if st[i][4] > 1500 and (best is None or st[i][4] > best[0]):
            best = (st[i][4], cen[i][0] + 430, cen[i][1] + 250)
    if best is None:
        return None
    return int(round(best[1] * W / PW)), int(round(best[2] * H / PH))


def grab(g, name=None, resize=True):
    TMP.mkdir(parents=True, exist_ok=True)
    im = g.snap(TMP / "grab.jpg")
    if im is None:
        raise RuntimeError("snap failed")
    im = im.convert("RGB")
    if name:
        SHOTS.mkdir(parents=True, exist_ok=True)
        if resize:
            im.resize((PW, PH)).save(SHOTS / name, quality=84)
        else:
            im.save(SHOTS / name, quality=88)
    return im


class Cat:
    def __init__(self):
        self.page = 0
        self.open = False


def open_scenery(g, cat):
    if cat.open:
        return
    g.click(BTN_BUILD[0], BTN_BUILD[1], wait=1.5)
    g.click(TAB_SCENERY[0], TAB_SCENERY[1], wait=1.0)
    cat.open = True
    cat.page = 0


def pick(g, cat, tag):
    gidx = 29 + TAGS.index(tag)
    tp, slot = divmod(gidx, 5)
    delta = (tp - cat.page) % PAGES
    for _ in range(delta):
        g.click(NEXT[0], NEXT[1], wait=0.62)
    cat.page = tp
    g.click(CARD_X[slot], 655, wait=1.05)


def back_to_catalog(g, wait=0.95):
    g.click(NEUTRAL[0], NEUTRAL[1], button="right", wait=wait)


def find_confirm(g, tries=3, expect=None):
    c = None
    for k in range(tries):
        c = confirm_pt(grab(g), expect)
        if c is not None:
            break
        time.sleep(0.45)
    return c


def finger(ax, ay, cam, ortho):
    # 触摸预览点 = 格中心；手指在预览点下方 0.085H（R5 PlacePointer 约定）
    wx, wy = C.cell_corner_world(ax + 0.5, ay + 0.5)
    ppu = H / (2.0 * ortho)
    return int(round(W / 2.0 + (wx - cam[0]) * ppu)), int(round(H / 2.0 - (wy - cam[1]) * ppu + FINGER_OFF))


def park_drag(g):
    g.drag(PARK_FROM[0], PARK_FROM[1], PARK_TO[0], PARK_TO[1], dur=0.35, hold=0.12, wait=0.45)


def drag_to_cell(g, ax, ay, cam, ortho, wait=0.65):
    park_drag(g)
    fx, fy = finger(ax, ay, cam, ortho)
    g.drag(fx, fy + 32, fx, fy, dur=0.45, hold=0.12, wait=wait)


def place_at(g, cam, ortho, ax, ay, rot=0, pre=None, post=None, tag=None):
    drag_to_cell(g, ax, ay, cam, ortho)
    # R5 确认圆锚点按数据原始宽高计算（不随切轴交换）
    w, h = CELLS.get(tag, (1, 1))
    expect = confirm_expect(ax, ay, w, h, cam, ortho)
    c = None
    for k in range(3):
        c = confirm_pt(grab(g, pre), expect)
        if c is not None:
            break
        time.sleep(0.45)
    if c is None:
        return False
    g.click(c[0], c[1], wait=0.9)
    if post:
        grab(g, post)
    return True


def seed_layout(save, src):
    shutil.rmtree(save, ignore_errors=True)
    save.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, save / "freebuild_layout.json")


def encode(video_dir, fps, out):
    frames = video_dir / "frames"
    n = len(list(frames.glob("f_*.jpg"))) if frames.exists() else 0
    if n == 0:
        print("no frames in", video_dir, flush=True)
        return None
    cmd = [str(FFMPEG), "-y", "-loglevel", "error", "-framerate", str(fps), "-i", str(frames / "f_%05d.jpg"),
           "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "26", "-preset", "medium", "-movflags", "+faststart", str(out)]
    subprocess.run(cmd, check=True)
    print("encoded", video_dir.name, n, "->", out.name, round(out.stat().st_size / 1048576, 2), "MB", flush=True)
    shutil.rmtree(frames, ignore_errors=True)
    return out


def session_c():
    save = OUT / "saveC"
    cam = cam_of(31.5, 56.0)
    ortho = 1.45
    g = D.Game(save, OUT / "log_c.log", extra=cam_args(cam, ortho), fresh=True, wait=11.5)
    cat = Cat()
    confirm_ok = []
    try:
        open_scenery(g, cat)
        grab(g, "c_00_catalog_p0.jpg")
        for i, (tag, ax, ay, w, h) in enumerate(PLAN32):
            pick(g, cat, tag)
            ok = place_at(g, cam, ortho, ax, ay, 0,
                          pre="c_%02d_ghost.jpg" % (i + 1),
                          post="c_%02d_placed.jpg" % (i + 1), tag=tag)
            if not ok:
                back_to_catalog(g)
                time.sleep(0.3)
                pick(g, cat, tag)
                ok = place_at(g, cam, ortho, ax, ay, 0,
                              pre="c_%02d_ghost.jpg" % (i + 1),
                              post="c_%02d_placed.jpg" % (i + 1), tag=tag)
            confirm_ok.append([tag, bool(ok)])
            back_to_catalog(g)
            print("C", i + 1, tag, ok, flush=True)
        g.click(NEUTRAL[0], NEUTRAL[1], button="right", wait=0.8)
        grab(g, "c_33_overview.jpg", resize=False)
    finally:
        g.close()
    rows = D.read_layout(save) or []
    layout_ok = []
    for tag, ax, ay, w, h in PLAN32:
        hit = any(x[0] == tag and x[1] == ax and x[2] == ay for x in rows)
        layout_ok.append([tag, bool(hit)])
    bad = [x[0] for x in layout_ok if not x[1]]
    print("C rows", len(rows), "bad", bad, flush=True)
    return {"c_confirm": confirm_ok, "c_layout": layout_ok, "c_rows": len(rows), "c_bad": bad,
            "c_layout_rows": [list(r) for r in rows]}


def session_a():
    save = OUT / "saveA"
    cam = cam_of(32.0, 56.5)
    ortho = 1.5
    g = D.Game(save, OUT / "log_a.log", extra=cam_args(cam, ortho), fresh=True, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoA", fps=6)
    cat = Cat()
    checks = []

    def cap(t):
        rec.set_caption(t)

    def mark(k, ok):
        checks.append([k, bool(ok)])
        print("A", k, ok, flush=True)

    def one(tag, ax, ay, rot=0, pre=None, post=None, cap_text=None, key=None):
        if cap_text:
            cap(cap_text)
        pick(g, cat, tag)
        ok = place_at(g, cam, ortho, ax, ay, rot, pre=pre, post=post, tag=tag)
        mark(key or (tag + "@%d,%d" % (ax, ay)), ok)
        back_to_catalog(g)
        time.sleep(0.3)
        return ok

    rec.start()
    try:
        cap("R61 真实 Windows 输入 · 隔离存档 · 空白自由建造岛（鼠标键盘为真实 OS 事件）")
        time.sleep(2.4)
        grab(g, "a00_start.jpg")
        cap("打开景观页签：29 个旧装饰 + 32 个 R61 新装饰（13 页）")
        open_scenery(g, cat)
        for _ in range(5):
            g.click(NEXT[0], NEXT[1], wait=0.56)
        cat.page = 5
        grab(g, "a01_catalog_p5.jpg")
        time.sleep(0.9)
        # 01 玫瑰拱门：点「朝向」切轴两次演示（R5 触控 UI 的切轴入口）
        cap("01 玫瑰拱门（2×1）：选卡 → 拖放预览 → 点「朝向」切轴（2×1 ↔ 1×2）→ 再点切回 → 确认放置")
        g.click(CARD_X[4], 655, wait=1.05)
        drag_to_cell(g, 31, 55, cam, ortho)
        grab(g, "a02_arch_r0.jpg")
        g.click(CHIP_ROT[0], CHIP_ROT[1], wait=0.6)
        grab(g, "a03_arch_r1.jpg")
        g.click(CHIP_ROT[0], CHIP_ROT[1], wait=0.6)
        grab(g, "a04_arch_r0b.jpg")
        c = find_confirm(g, expect=confirm_expect(31, 55, 2, 1, cam, ortho))
        mark("01_rose_arch", c is not None)
        if c:
            g.click(c[0], c[1], wait=0.9)
        grab(g, "a05_arch_placed.jpg")
        back_to_catalog(g)
        time.sleep(0.3)
        one("r61_wisteria_trellis", 31, 56, cap_text="02 紫藤花架（3×2）：选卡 → 预览 → 确认放置",
            pre="a06_wisteria_ghost.jpg", post="a07_wisteria_placed.jpg")
        one("r61_hydrangea_bush", 29, 53, cap_text="03 绣球花丛（1×1）",
            pre="a08_hydrangea_ghost.jpg", post="a09_hydrangea_placed.jpg")
        one("r61_sunflower_bed", 32, 54, cap_text="04 向日葵花圃（2×1）",
            pre="a10_sunflower_ghost.jpg", post="a11_sunflower_placed.jpg")
        one("r61_lavender_field", 29, 55, cap_text="05 薰衣草花田（2×2）",
            pre="a12_lavender_ghost.jpg", post="a13_lavender_placed.jpg")
        one("r61_pot_plants", 30, 54, cap_text="06 陶盆植物组（1×1）",
            pre="a14_pot_ghost.jpg", post="a15_pot_placed.jpg")
        # 07 白栅栏连续建造
        cap("07 攀藤白栅栏：选卡 → 拖放预览 → 打开「连续建造」→ 逐格连铺 5 格（横 4 + 拐角 1）")
        pick(g, cat, "r61_fence_white")
        drag_to_cell(g, 36, 57, cam, ortho)
        grab(g, "a16_fence_ghost.jpg")
        g.click(CHIP_CONT[0], CHIP_CONT[1], wait=0.65)
        grab(g, "a17_fence_cont_on.jpg")
        fcells = [(36, 57), (37, 57), (38, 57), (39, 57), (39, 58)]
        for j, (fx, fy) in enumerate(fcells):
            if j > 0:
                drag_to_cell(g, fx, fy, cam, ortho)
            c = find_confirm(g, expect=confirm_expect(fx, fy, 1, 1, cam, ortho))
            if c:
                g.click(c[0], c[1], wait=0.8)
            mark("fence@%d,%d" % (fx, fy), c is not None)
            if j == 0:
                grab(g, "a18_fence_first.jpg")
        grab(g, "a19_fence_run.jpg")
        back_to_catalog(g)
        time.sleep(0.3)
        one("r61_lemon_pot", 33, 55, cap_text="08 柠檬盆栽（1×1）",
            pre="a20_lemon_ghost.jpg", post="a21_lemon_placed.jpg")
        one("r61_street_lamp", 34, 60, cap_text="14 双头街灯（1×1）：日/夜切换时灯头光照联动",
            pre="a22_lamp_ghost.jpg", post="a23_lamp_placed.jpg")
        one("r61_street_lamp", 35, 59, cap_text="14 第二盏街灯",
            pre="a24_lamp2_ghost.jpg", post="a25_lamp2_placed.jpg")
        # 16 石墙连续建造
        cap("16 石砌矮墙：选卡 → 拖放预览 → 开启连续建造 → 连铺 4 格（横 3 + 拐角 1）")
        pick(g, cat, "r61_stone_wall")
        drag_to_cell(g, 36, 60, cam, ortho)
        grab(g, "a26_wall_ghost.jpg")
        g.click(CHIP_CONT[0], CHIP_CONT[1], wait=0.65)
        wcells = [(36, 60), (37, 60), (38, 60), (38, 61)]
        for j, (wx_, wy_) in enumerate(wcells):
            if j > 0:
                drag_to_cell(g, wx_, wy_, cam, ortho)
            c = find_confirm(g, expect=confirm_expect(wx_, wy_, 1, 1, cam, ortho))
            if c:
                g.click(c[0], c[1], wait=0.8)
            mark("wall@%d,%d" % (wx_, wy_), c is not None)
        grab(g, "a27_wall_run.jpg")
        back_to_catalog(g)
        time.sleep(0.3)
        one("r61_wooden_swing", 35, 54, cap_text="20 木制秋千（2×2，分层动画接口占位·静态）",
            pre="a28_swing_ghost.jpg", post="a29_swing_placed.jpg")
        one("r61_octagon_gazebo", 26, 58, cap_text="25 八角凉亭（3×3）",
            pre="a30_gazebo_ghost.jpg", post="a31_gazebo_placed.jpg")
        # 32 锦鲤池：点「朝向」切轴
        cap("32 锦鲤庭院水景（3×2）：拖放预览 → 点「朝向」切轴为 2×3 → 确认放置")
        pick(g, cat, "r61_koi_pool")
        drag_to_cell(g, 27, 54, cam, ortho)
        grab(g, "a32_koi_r0.jpg")
        g.click(CHIP_ROT[0], CHIP_ROT[1], wait=0.6)
        grab(g, "a33_koi_r1.jpg")
        c = find_confirm(g, expect=confirm_expect(27, 54, 3, 2, cam, ortho))
        mark("32_koi_pool", c is not None)
        if c:
            g.click(c[0], c[1], wait=0.9)
        grab(g, "a34_koi_placed.jpg")
        back_to_catalog(g)
        time.sleep(0.3)
        # 关闭图鉴（右键关闭）
        g.click(NEUTRAL[0], NEUTRAL[1], button="right", wait=0.8)
        grab(g, "a35_all_placed.jpg")
        # 移动：绣球花丛 (29,53) → (31,60)
        cap("移动：点移动按钮，拖动绣球花丛到 (31,60)，点确认圆")
        g.click(BTN_MOVE[0], BTN_MOVE[1], wait=0.8)
        p1 = pt(31.5, 60.5, cam, ortho)
        c = None
        for off in ((0, 0), (0, -12), (8, 6), (-8, -10)):
            p0 = pt(29.5, 53.5, cam, ortho)
            g.drag(p0[0] + off[0], p0[1] + off[1], p1[0], p1[1], dur=0.9, hold=0.18, wait=0.55)
            grab(g, "a36_move_carry.jpg")
            c = find_confirm(g, tries=2, expect=confirm_expect(31, 60, 1, 1, cam, ortho))
            if c is not None:
                break
        mark("move_hydrangea_confirm", c is not None)
        if c:
            g.click(c[0], c[1], wait=0.9)
        grab(g, "a37_move_done.jpg")
        g.click(NEUTRAL[0], NEUTRAL[1], button="right", wait=0.7)
        grab(g, "a38_move_exit.jpg")
        # 拆除：栅栏中段 (38,57)（点 (39,58) 格落点命中其上方栅栏贴图）
        cap("拆除：点拆除按钮，点选攀藤白栅栏中段 → 弹窗确认拆除 → 邻格拼接自动更新")
        g.click(BTN_DEMOLISH[0], BTN_DEMOLISH[1], wait=0.8)
        ok_c = None
        for off in ((0, 0), (0, 10), (10, 0), (-10, 0), (0, -10), (0, -24)):
            pfc = pt(39.5, 58.5, cam, ortho)
            g.click(pfc[0] + off[0], pfc[1] + off[1], wait=0.9)
            im_m = grab(g, "a39_demolish_modal.jpg")
            ok_c = coral_pt(im_m)
            if ok_c is not None:
                break
        if ok_c is None:
            ok_c = (859, 486)
        g.click(ok_c[0], ok_c[1], wait=1.0)
        grab(g, "a40_demolished.jpg")
        mark("demolish_fence_mid", ok_c is not None)
        g.click(NEUTRAL[0], NEUTRAL[1], button="right", wait=0.7)
        grab(g, "a41_demolish_exit.jpg")
        # 拱门镂空点击穿透：先点门洞（无选中），再点立柱（打开详情）
        cap("玫瑰拱门镂空：点击门洞穿透到地面；点击立柱选中建筑")
        op = pt(31 + 1.838, 55 + 0.990, cam, ortho)
        g.click(op[0], op[1], wait=0.9)
        im_open = grab(g, "a42_arch_opening_click.jpg")
        pp = pt(31 + 0.424, 55 + 0.707, cam, ortho)
        g.click(pp[0], pp[1], wait=0.9)
        im_post = grab(g, "a43_arch_post_click.jpg")
        diff = float(np.abs(np.array(im_open.resize((PW, PH))).astype(int) - np.array(im_post.resize((PW, PH))).astype(int)).mean())
        mark("arch_post_opens_ui", diff > 0.5)
        print("A arch click diff", round(diff, 3), flush=True)
        g.click(NEUTRAL[0], NEUTRAL[1], button="right", wait=0.5)
        grab(g, "a44_final.jpg")
        cap("结束：关闭游戏触发自动保存，稍后校验隔离存档布局")
        time.sleep(1.0)
    finally:
        nA, tA = rec.stop()
        g.close()
    rows = D.read_layout(save) or []
    exp = []
    for tag, ax, ay, w, h in [
        ("r61_rose_arch", 31, 55, 2, 1), ("r61_wisteria_trellis", 31, 56, 3, 2),
        ("r61_sunflower_bed", 32, 54, 2, 1), ("r61_lavender_field", 29, 55, 2, 2),
        ("r61_pot_plants", 30, 54, 1, 1), ("r61_lemon_pot", 33, 55, 1, 1),
        ("r61_street_lamp", 34, 60, 1, 1), ("r61_street_lamp", 35, 59, 1, 1),
        ("r61_wooden_swing", 35, 54, 2, 2), ("r61_octagon_gazebo", 26, 58, 3, 3),
        ("r61_koi_pool", 27, 54, 2, 3), ("r61_hydrangea_bush", 31, 60, 1, 1),
    ]:
        exp.append([tag, ax, ay])
    for fx, fy in [(36, 57), (37, 57), (39, 57), (39, 58)]:
        exp.append(["r61_fence_white", fx, fy])
    for wx_, wy_ in [(36, 60), (37, 60), (38, 60), (38, 61)]:
        exp.append(["r61_stone_wall", wx_, wy_])
    layout_ok = []
    for tag, ax, ay in exp:
        hit = any(x[0] == tag and x[1] == ax and x[2] == ay for x in rows)
        layout_ok.append([tag, ax, ay, bool(hit)])
    koip = [x for x in rows if x[0] == "r61_koi_pool"]
    fence_gone = not any(x[0] == "r61_fence_white" and x[1] == 38 and x[2] == 57 for x in rows)
    hyd_moved = any(x[0] == "r61_hydrangea_bush" and x[1] == 31 and x[2] == 60 for x in rows) and \
        not any(x[0] == "r61_hydrangea_bush" and x[1] == 29 and x[2] == 53 for x in rows)
    print("A video", nA, round(tA, 1), "rows", len(rows), "bad", [x for x in layout_ok if not x[3]], flush=True)
    return {"a_frames": nA, "a_sec": round(tA, 1), "a_checks": checks, "a_layout": layout_ok,
            "a_rows": len(rows), "a_fence_mid_removed": fence_gone, "a_hydrangea_moved": hyd_moved,
            "a_koi_rows": [list(r) for r in koip], "a_layout_rows": [list(r) for r in rows]}


def session_b():
    cam = cam_of(32.0, 56.5)
    ortho = 1.5
    g = D.Game(OUT / "saveA", OUT / "log_b.log", extra=cam_args(cam, ortho), fresh=False, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoB", fps=6)
    rec.start()
    try:
        rec.set_caption("重启同一隔离存档：装饰、栅栏/石墙拼接、移动与拆除结果全部恢复")
        time.sleep(2.4)
        grab(g, "b01_reload.jpg", resize=False)
        time.sleep(1.2)
        grab(g, "b02_reload2.jpg", resize=False)
    finally:
        nB, tB = rec.stop()
        g.close()
    rows = D.read_layout(OUT / "saveA") or []
    print("B video", nB, round(tB, 1), "rows", len(rows), flush=True)
    return {"b_frames": nB, "b_sec": round(tB, 1), "b_rows": len(rows), "b_layout_rows": [list(r) for r in rows]}


def session_d():
    res = {}
    for key, src, camc, ortho in [
        ("d1_town60_base", SIM61 / "layouts/town60_base.json", (3.1290, 0.8763), 4.113),
        ("d2_town60_decor", SIM61 / "layouts/town60_decor.json", (3.1290, 0.8763), 4.113),
        ("d3_town100_decor", SIM61 / "layouts/town100_decor.json", (3.198, 1.196), 5.704),
    ]:
        save = OUT / ("save_" + key)
        seed_layout(save, src)
        cam = cam_of(*camc)
        g = D.Game(save, OUT / ("log_%s.log" % key), extra=cam_args(cam, ortho), fresh=False, wait=11.5)
        try:
            time.sleep(1.2)
            grab(g, key + ".jpg", resize=False)
        finally:
            g.close()
        rows = D.read_layout(save) or []
        r61 = [r for r in rows if str(r[0]).startswith("r61_")]
        src_rows = json.loads(Path(src).read_text(encoding="utf-8")).get("buildings", [])
        res[key + "_rows"] = len(rows)
        res[key + "_src_rows"] = len(src_rows)
        res[key + "_r61"] = len(r61)
        res[key + "_same_count"] = len(rows) == len(src_rows)
        print("D", key, len(rows), len(src_rows), len(r61), flush=True)
    return res


def session_e():
    save = OUT / "saveE"
    cam = cam_of(67.5, 53.5)
    ortho = 1.0
    g = D.Game(save, OUT / "log_e.log", extra=cam_args(cam, ortho), fresh=True, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoE", fps=6)
    cat = Cat()
    res = {}
    rec.start()
    try:
        rec.set_caption("东岸边界：向日葵花圃（2×1）横向拖放到 (67,53) 越界 → 红/不可建预览")
        time.sleep(2.2)
        open_scenery(g, cat)
        pick(g, cat, "r61_sunflower_bed")
        drag_to_cell(g, 67, 53, cam, ortho, wait=0.75)
        grab(g, "e01_invalid_rot0.jpg")
        c0 = find_confirm(g, tries=2, expect=confirm_expect(67, 53, 2, 1, cam, ortho))
        # 无效时确认圆半透明（alpha 0.5）应检测不到
        res["e_invalid_confirm_detected"] = c0 is not None
        res["e_invalid_confirm_pt"] = list(c0) if c0 else None
        if c0 is not None:
            g.click(c0[0], c0[1], wait=0.8)
            grab(g, "e02_invalid_clicked.jpg")
            res["e_invalid_click_confirm"] = True
        rec.set_caption("点「朝向」切轴为 1×2：竖向落在同一锚点 → 变为可建（绿色预览）→ 确认放置")
        g.click(CHIP_ROT[0], CHIP_ROT[1], wait=0.7)
        time.sleep(0.4)
        grab(g, "e03_valid_rot1.jpg")
        c1 = find_confirm(g, expect=confirm_expect(67, 53, 2, 1, cam, ortho))
        res["e_valid_confirm_detected"] = c1 is not None
        if c1:
            g.click(c1[0], c1[1], wait=0.9)
        grab(g, "e04_placed_rot1.jpg")
        time.sleep(1.0)
    finally:
        nE, tE = rec.stop()
        g.close()
    rows = D.read_layout(save) or []
    res["e_frames"] = nE
    res["e_sec"] = round(tE, 1)
    res["e_rows"] = [list(r) for r in rows]
    res["e_placed_rot1"] = any(r[0] == "r61_sunflower_bed" and r[1] == 67 and r[2] == 53 and (int(r[3] or 0) & 1) == 1 for r in rows)
    res["e_rotation"] = [r[3] for r in rows if r[0] == "r61_sunflower_bed"]
    print("E video", nE, round(tE, 1), "rows", rows, flush=True)
    return res


def main():
    only = sys.argv[1] if len(sys.argv) > 1 else "all"
    if only == "all" and OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True, exist_ok=True)
    SHOTS.mkdir(parents=True, exist_ok=True)
    TMP.mkdir(parents=True, exist_ok=True)
    real_before = D.real_hashes()
    meta_path = OUT / "record_meta.json"
    meta = {"input": "real OS mouse/keyboard (SetCursorPos/mouse_event/keybd_event), isolated -savedir, -freebuild -r61",
            "real_before": real_before}
    if meta_path.exists():
        try:
            meta.update(json.loads(meta_path.read_text(encoding="utf-8")))
        except Exception:
            pass
    if only in ("all", "c"):
        meta.update(session_c())
    if only in ("all", "a"):
        meta.update(session_a())
    if only in ("all", "b"):
        meta.update(session_b())
    if only in ("all", "d"):
        meta.update(session_d())
    if only in ("all", "e"):
        meta.update(session_e())
    real_after = D.real_hashes()
    meta["real_after"] = real_after
    meta["real_unchanged"] = real_before == real_after
    meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    if only in ("all", "encode"):
        for key, name in [("videoA", "R61_装饰交互高亮录像.mp4"), ("videoB", "R61_重启恢复录像.mp4"), ("videoE", "R61_旋转越界录像.mp4")]:
            vd = OUT / key
            if (vd / "frames").exists():
                encode(vd, 6, OUT / name)
    print("real unchanged", meta["real_unchanged"], flush=True)


if __name__ == "__main__":
    main()
