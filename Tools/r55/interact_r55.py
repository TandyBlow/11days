# -*- coding: utf-8 -*-
"""R55 real-mouse interaction: build R55 assets, rotate bench, move, save, demolish, load."""
import argparse, sys, time, threading
from pathlib import Path
try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass
sys.path.insert(0, str(Path(__file__).resolve().parent))
import mouse_lib as ml
from recorder import Recorder
from PIL import ImageGrab
import numpy as np

BUILD_BTN = (1233, 898)
TAB_DECOR = (680, 579)
TAB_ROAD = (780, 579)
MOVE_BTN = (997, 843)
DEMOLISH_BTN = (1115, 898)
SAVE_BTN = (1236, 843)
LOAD_BTN = (1341, 843)

U = (13.57, -6.79)
V = (-13.57, -6.79)
B0 = (708.5, 566.9)


def cell(gx, gy):
    return (B0[0] + U[0] * (gx + 0.5) + V[0] * (gy + 0.5),
            B0[1] + U[1] * (gx + 0.5) + V[1] * (gy + 0.5))


# target cells (gridX, gridY)
P_BENCH1 = (10, -4)
P_BENCH2 = (14, -4)
P_BUSHA = (10, -7)
P_BUSHB = (12, -7)
P_DAISY = (14, -8)
P_HYD = (18, -8)
P_TULIP = (22, -8)
P_LAMP = (18, -4)
P_BROAD_MED = (26, -8)
P_BROAD_BIG = (32, -8)
P_ORANGE = (24, -4)
P_PINE = (28, -4)
P_BOARD = (5, -5)
P_DAISY_NEW = (18, -12)


def _kill_drive_toasts():
    import ctypes, ctypes.wintypes as wt
    u = ctypes.windll.user32
    while True:
        try:
            hit = []
            @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
            def cb(hwnd, lp):
                if u.IsWindowVisible(hwnd):
                    cls = ctypes.create_unicode_buffer(128)
                    u.GetClassNameW(hwnd, cls, 128)
                    if cls.value == "DriveFsRoundedFrame":
                        hit.append(hwnd)
                return True
            u.EnumWindows(cb, 0)
            for h in hit:
                u.ShowWindow(h, 0)
                u.PostMessageW(h, 0x0010, 0, 0)
        except Exception as e:
            print("[toast-kill]", e, flush=True)
        time.sleep(0.8)


def run(dry=False):
    threading.Thread(target=_kill_drive_toasts, daemon=True).start()
    for hwnd, pid, title in ml.find_game_window()[1]:
        ml.user32.PostMessageW(hwnd, 0x0010, 0, 0)
    time.sleep(1.5)
    proc = ml.launch(1600, 900, log_name="interact_r55.log")
    hwnd = ml.wait_window(60)
    time.sleep(7.0)
    ml.focus(hwnd)
    rc = Recorder(hwnd)
    if not dry:
        rc.start()

    def cap(t):
        rc.set_caption(t)
        print("[cap]", t, flush=True)

    def snap(name):
        try:
            ml.grab(hwnd, str(ml.OUT / name))
        except Exception as e:
            print("[snap fail]", name, e, flush=True)

    def wait(t):
        time.sleep(t)

    def open_tab(tab):
        rc.click(*BUILD_BTN); wait(1.0)
        rc.click(*tab); wait(0.9)

    def scroll(n):
        rc.move(850, 690, dur=0.25); wait(0.15)
        for _ in range(n):
            rc.wheel(-300); wait(0.42)
        wait(0.3)

    def menu_open():
        try:
            l, t, r, b = ml.window_rect(hwnd)
            im = ImageGrab.grab(bbox=(l, t, r, b)).convert('RGB')
            a = np.asarray(im).astype(float)
            return a[620:740, 420:1100].mean() < 105
        except Exception:
            return None

    def pick(cx):
        rc.click(cx, 690); wait(0.8)
        st = menu_open()
        print(f"[pick] x={cx} menu_open={st}", flush=True)
        return st

    def place(ix, iy, preview=None):
        rc.move(ix, iy, dur=0.7); wait(0.6)
        if preview:
            snap(preview)
        rc.click(ix, iy); wait(0.8)
        rc.click(1150, 500, button="right"); wait(0.5)

    def cellpx(c):
        return cell(*c)

    cap("① 自由建造 · 空岛开始")
    rc.move(1000, 430, dur=0.6); wait(0.8)
    snap("r55_00_start.png")

    cap("② 打开建筑图鉴 · 装饰页（R55 长椅/灌木/花坛/街灯）")
    open_tab(TAB_DECOR)
    rc.move(850, 690, dur=0.4); wait(0.5)
    snap("r55_01_decor_catalog.png")

    cap("③ 选择长椅 2×1 · 绿格合法预览")
    pick(422)
    bx, by = cellpx(P_BENCH1)
    place(bx, by, "r55_02_bench_preview.png")

    cap("④ 再次选择长椅 · 按 R 旋转 90° 后放置")
    open_tab(TAB_DECOR)
    pick(422)
    bx2, by2 = cellpx(P_BENCH2)
    rc.move(bx2, by2, dur=0.7); wait(0.5)
    rc.key(0x52); wait(0.7)
    snap("r55_03_bench_rotated_preview.png")
    rc.click(bx2, by2); wait(0.8)
    rc.click(1150, 500, button="right"); wait(0.5)

    cap("⑤ 灌木 1×1：圆叶与粉花")
    open_tab(TAB_DECOR)
    pick(600)
    ax, ay = cellpx(P_BUSHA)
    place(ax, ay, "r55_04_bush_preview.png")
    open_tab(TAB_DECOR)
    pick(780)
    bx3, by3 = cellpx(P_BUSHB)
    place(bx3, by3)

    cap("⑥ 雏菊花坛 2×2")
    open_tab(TAB_DECOR)
    pick(1141)
    dx, dy = cellpx(P_DAISY)
    place(dx, dy, "r55_05_daisy_preview.png")

    cap("⑦ 横滚图鉴 · 绣球花坛与郁金香花坛（同为 2×2 / 0 金）")
    open_tab(TAB_DECOR)
    scroll(5)
    snap("r55_06_catalog_scrolled.png")
    pick(750)
    hx, hy = cellpx(P_HYD)
    place(hx, hy, "r55_07_hydrangea_preview.png")
    open_tab(TAB_DECOR)
    pick(930)
    tx, ty = cellpx(P_TULIP)
    place(tx, ty)

    cap("⑧ 街灯 1×1 · 绿格预览")
    open_tab(TAB_DECOR)
    pick(1113)
    lx, ly = cellpx(P_LAMP)
    place(lx, ly, "r55_08_lamp_preview.png")

    cap("⑨ 横滚到末尾 · 阔叶树 / 橙子树 / 海岸松 / 大阔叶树")
    open_tab(TAB_DECOR)
    scroll(5)
    snap("r55_09_catalog_trees.png")
    pick(754)  # 海岛阔叶树·中
    mx, my = cellpx(P_BROAD_MED)
    place(mx, my, "r55_10_broadleaf_med_preview.png")
    open_tab(TAB_DECOR)
    pick(934)  # 海岛阔叶树·大
    gx, gy = cellpx(P_BROAD_BIG)
    place(gx, gy, "r55_11_broadleaf_big_preview.png")
    open_tab(TAB_DECOR)
    pick(1112)  # 橙子树
    ox, oy = cellpx(P_ORANGE)
    place(ox, oy)
    open_tab(TAB_DECOR)
    pick(1245)  # 海岸松（右侧可见部分）
    px, py = cellpx(P_PINE)
    place(px, py)
    snap("r55_12_all_assets_placed.png")

    cap("⑩ 道路页 · 海边木栈道 2×2")
    open_tab(TAB_ROAD)
    snap("r55_13_road_catalog.png")
    pick(420)
    wx, wy = cellpx(P_BOARD)
    place(wx, wy, "r55_14_boardwalk_preview.png")
    snap("r55_15_before_move.png")

    cap("⑪ 移动 M · 拖动雏菊花坛到新位置")
    rc.click(*MOVE_BTN); wait(1.0)
    src = cellpx(P_DAISY)
    dst = cellpx(P_DAISY_NEW)
    s = (src[0], src[1] - 22)
    d = (dst[0], dst[1] - 22)
    rc.move(*s, dur=0.6); wait(0.4)
    sx, sy = rc.screen(*s)
    dxp, dyp = rc.screen(*d)
    ml.user32.SetCursorPos(sx, sy); time.sleep(0.15)
    rc.down(); time.sleep(0.25)
    for i in range(1, 41):
        ml.user32.SetCursorPos(int(round(sx + (dxp - sx) * i / 40)),
                               int(round(sy + (dyp - sy) * i / 40)))
        time.sleep(0.03)
    time.sleep(0.5)
    snap("r55_16_carry_preview.png")
    cap("⑪ 移动 M · 拖动花坛（半透明跟随）")
    rc.up(); wait(1.0)
    snap("r55_17_moved.png")
    rc.click(1150, 500, button="right"); wait(0.5)

    cap("⑫ 保存布局")
    rc.click(*SAVE_BTN); wait(1.4)
    snap("r55_18_saved.png")

    cap("⑬ 拆除 · 点选粉花灌木，再点确认")
    rc.click(*DEMOLISH_BTN); wait(1.0)
    bx3, by3 = cellpx(P_BUSHB)
    bb = (bx3, by3 - 14)
    rc.move(*bb, dur=0.6); wait(0.4)
    rc.click(*bb); wait(0.9)
    snap("r55_19_demolish_selected.png")
    rc.click(*bb); wait(1.0)
    snap("r55_20_demolished.png")
    rc.click(1150, 500, button="right"); wait(0.6)

    cap("⑭ 读取布局 · 恢复保存状态并退出建造模式")
    rc.click(*LOAD_BTN); wait(1.8)
    rc.move(1300, 700, dur=0.5); wait(1.2)
    snap("r55_21_loaded.png")
    cap("⑮ 完成 · R55 资产与花坛移动/存读档")
    rc.move(1150, 450, dur=0.5); wait(1.0)
    snap("r55_22_final.png")

    if dry:
        print("dry done", flush=True)
        try:
            proc.wait(timeout=2)
        except Exception:
            ml.close_running()
    else:
        n, sec = rc.stop()
        print("frames", n, "sec", round(sec, 1), "fps", round(n / sec, 1), flush=True)
        snap("r55_23_final_clean.png")
        try:
            proc.wait(timeout=2)
        except Exception:
            ml.close_running()
    return hwnd


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    args = ap.parse_args()
    run(dry=args.dry)
