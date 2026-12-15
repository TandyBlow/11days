# -*- coding: utf-8 -*-
"""R54 自由建造真实鼠标操作录像：建街、连续铺路、移动、拆除、存读档。"""
import argparse, sys, time
from pathlib import Path
try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass
sys.path.insert(0, str(Path(__file__).resolve().parent))
import mouse_lib as ml
from recorder import Recorder

TAB = {"住宅": (372, 579), "农田": (473, 579), "商业": (581, 579), "装饰": (680, 579), "道路": (780, 579)}
CARD = {1: (425, 690), 2: (588, 690), 3: (750, 690), 4: (913, 690), 5: (1075, 690)}
BUILD_BTN = (1233, 898)
MOVE_BTN = (997, 843)
SAVE_BTN = (1236, 843)
LOAD_BTN = (1341, 843)
DEMOLISH_BTN = (1115, 898)
# 相机正交 96px/world：U/V 为 +1 格屏幕步长，B0 为路起点格角点
U = (13.57, -6.79)
V = (-13.57, -6.79)
B0 = (708.5, 566.9)


def center(a, b):
    # 相对路起点格 (0,0) 偏移 (a,b) 的格子中心
    return (B0[0] + U[0] * (a + 0.5) + V[0] * (b + 0.5),
            B0[1] + U[1] * (a + 0.5) + V[1] * (b + 0.5))


E2 = (27.15, -13.57)
N2 = (-27.15, -13.57)
ROAD0 = (720, 560)


def road(k):
    return (ROAD0[0] + E2[0] * k, ROAD0[1] + E2[1] * k)


def north(k):
    p = road(k)
    return (p[0] + N2[0], p[1] + N2[1])


GREEN = (891, 446)
BAKERY = (978.45, 403.73)
T_LARGE = center(32, -12)
T_SMALL_A = center(-3, 2)
T_SMALL_B = center(10, -10)
T_MED = center(24, -22)
H_R53 = center(20, -11)
H_R53_NEW = center(12, -23)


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
    import threading
    threading.Thread(target=_kill_drive_toasts, daemon=True).start()
    for hwnd, pid, title in ml.find_game_window()[1]:
        ml.user32.PostMessageW(hwnd, 0x0010, 0, 0)
    time.sleep(1.5)
    proc = ml.launch(1600, 900)
    hwnd = ml.wait_window(60)
    time.sleep(6.0)
    ml.focus(hwnd)
    rc = Recorder(hwnd)
    if not dry:
        rc.start()

    def cap(t):
        rc.set_caption(t)
        print("[cap]", t, flush=True)

    def snap(name):
        if dry:
            ml.grab(hwnd, str(ml.OUT / name))

    def wait(t):
        time.sleep(t)

    cap("① 自由建造 · 空岛开始")
    rc.move(820, 420, dur=0.6); wait(0.8)

    cap("② 点击「建造」打开建筑图鉴")
    rc.click(*BUILD_BTN); wait(1.2)
    rc.move(*CARD[1], dur=0.4); wait(0.5)
    rc.move(*CARD[2], dur=0.5); wait(0.4)
    cap("③ 选择「蓝瓦海风住宅」6×6")
    rc.click(*CARD[1]); wait(0.9)
    cap("④ 绿格合法预览 · 左键放置")
    rc.move(*north(0), dur=1.0); wait(0.9)
    snap("fin_01_blue_preview.png")
    rc.click(*north(0)); wait(1.0)
    rc.move(1180, 640, dur=0.6); wait(0.4)
    rc.click(1180, 640, button="right"); wait(0.8)

    cap("⑤ 道路页 · 选择石板路")
    rc.click(*BUILD_BTN); wait(1.0)
    rc.click(*TAB["道路"]); wait(0.8)
    rc.click(*CARD[1]); wait(0.9)
    cap("⑥ 按住左键拖拽 · 连续铺设 11 格直街")
    rc.move(*road(0), dur=0.8); wait(0.5)
    rc.drag(road(0)[0], road(0)[1], road(10)[0], road(10)[1], dur=2.0); wait(0.9)
    snap("fin_02_road_done.png")
    rc.move(1160, 660, dur=0.6); wait(0.3)
    rc.click(1160, 660, button="right"); wait(0.8)

    cap("⑦ 住宅页 · 选择「双山墙花园洋房」8×8")
    rc.click(*BUILD_BTN); wait(1.0)
    rc.click(*TAB["住宅"]); wait(0.7)
    rc.click(*CARD[2]); wait(0.9)
    rc.move(*north(3), dur=0.9); wait(0.9)
    snap("fin_03_garden_preview.png")
    rc.click(*north(3)); wait(1.0)
    rc.move(1160, 660, dur=0.5); wait(0.3)
    rc.click(1160, 660, button="right"); wait(0.7)

    cap("⑧ 商业页 · 选择「街角面包店」6×6")
    rc.click(*BUILD_BTN); wait(1.0)
    rc.click(*TAB["商业"]); wait(0.8)
    rc.click(*CARD[1]); wait(0.9)
    rc.move(*BAKERY, dur=0.9); wait(0.9)
    snap("fin_04_bakery_preview.png")
    rc.click(*BAKERY); wait(1.0)
    rc.move(1160, 660, dur=0.5); wait(0.3)
    rc.click(1160, 660, button="right"); wait(0.7)

    cap("⑨ 住宅页 · 选择「绿瓦木廊住宅」6×6")
    rc.click(*BUILD_BTN); wait(1.0)
    rc.click(*TAB["住宅"]); wait(0.7)
    rc.click(*CARD[3]); wait(0.9)
    rc.move(*GREEN, dur=0.9); wait(0.9)
    snap("fin_04b_green_preview.png")
    rc.click(*GREEN); wait(1.0)
    rc.move(1160, 660, dur=0.5); wait(0.3)
    rc.click(1160, 660, button="right"); wait(0.8)
    snap("fin_05_street_houses.png")

    cap("⑩ 装饰页 · 三种占地的海岛阔叶树")
    rc.click(*BUILD_BTN); wait(1.0)
    rc.click(*TAB["装饰"]); wait(0.8)
    rc.click(*CARD[1]); wait(0.9)
    rc.move(*T_LARGE, dur=0.8); wait(0.7)
    rc.click(*T_LARGE); wait(0.8)
    rc.move(1160, 660, dur=0.5); wait(0.25)
    rc.click(1160, 660, button="right"); wait(0.6)
    rc.click(*BUILD_BTN); wait(0.9)
    rc.click(*TAB["装饰"]); wait(0.7)
    rc.click(*CARD[2]); wait(0.8)
    rc.move(*T_MED, dur=0.9); wait(0.7)
    rc.click(*T_MED); wait(0.8)
    rc.move(1160, 660, dur=0.5); wait(0.25)
    rc.click(1160, 660, button="right"); wait(0.6)
    rc.click(*BUILD_BTN); wait(0.9)
    rc.click(*TAB["装饰"]); wait(0.7)
    rc.click(*CARD[3]); wait(0.8)
    rc.move(*T_SMALL_A, dur=0.8); wait(0.6)
    rc.click(*T_SMALL_A); wait(0.7)
    rc.move(*T_SMALL_B, dur=0.8); wait(0.6)
    rc.click(*T_SMALL_B); wait(0.8)
    rc.move(1160, 660, dur=0.5); wait(0.25)
    rc.click(1160, 660, button="right"); wait(0.7)
    snap("fin_06_trees.png")

    cap("⑪ 住宅页 · R53 庭院住宅 6×6")
    rc.click(*BUILD_BTN); wait(1.0)
    rc.click(*TAB["住宅"]); wait(0.7)
    rc.click(*CARD[4]); wait(0.9)
    rc.move(*H_R53, dur=0.9); wait(0.9)
    rc.click(*H_R53); wait(1.0)
    rc.move(1160, 660, dur=0.5); wait(0.3)
    rc.click(1160, 660, button="right"); wait(0.8)
    snap("fin_07_all_placed.png")

    cap("⑫ 移动 M · 拖动庭院住宅到新位置")
    rc.click(*MOVE_BTN); wait(0.9)
    rc.move(*H_R53, dur=0.6); wait(0.5)
    # 按住房体拖动到新落点
    gx, gy = rc.screen(H_R53[0], H_R53[1])
    ml.user32.SetCursorPos(gx, gy); time.sleep(0.1)
    rc.down(); time.sleep(0.15)
    nx, ny = rc.screen(*H_R53_NEW)
    steps = 40
    for i in range(1, steps + 1):
        ml.user32.SetCursorPos(int(gx + (nx - gx) * i / steps), int(gy + (ny - gy) * i / steps))
        time.sleep(0.03)
    time.sleep(0.5)
    snap("fin_08_carry.png")
    rc.up(); wait(1.0)
    snap("fin_09_moved.png")

    cap("⑬ 保存布局")
    rc.click(*SAVE_BTN); wait(1.2)
    snap("fin_10_saved.png")

    cap("⑭ 拆除 · 点一次选中、再点确认")
    rc.click(*DEMOLISH_BTN); wait(0.9)
    rc.click(*H_R53_NEW, pre=0.5); wait(1.0)
    snap("fin_11_demolish_selected.png")
    rc.click(*H_R53_NEW); wait(1.0)
    snap("fin_12_demolished.png")
    rc.click(1160, 660, button="right"); wait(0.6)

    cap("⑮ 读取布局 · 恢复保存的街区")
    rc.click(*LOAD_BTN); wait(1.3)
    rc.move(1300, 700, dur=0.5); wait(1.2)
    snap("fin_13_loaded.png")

    if dry:
        ml.grab(hwnd, str(ml.OUT / "fin_dry_end.png"))
        print("dry done")
    else:
        n, sec = rc.stop()
        print("frames", n, "sec", round(sec, 1), "fps", round(n / sec, 1))
        rc.move(1480, 130, dur=0.5); time.sleep(0.9)
        ml.grab(hwnd, str(ml.OUT / "final_scene.png"))
    return hwnd


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    args = ap.parse_args()
    run(dry=args.dry)
