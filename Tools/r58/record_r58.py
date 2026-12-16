# -*- coding: utf-8 -*-
"""R58 real-input recording on the real Windows build (foreground window, isolated save).

Sessions:
  edge   : east cliff boundary — 3x3 oak denied on rock / placed on legal edge cell, 1x1 maple edge, road drag to boundary, road removal
  treesA : decor catalog + place maple/cypress/oak/pink via real clicks, save
  treesB : relaunch same save, load layout, move maple, demolish cypress, save
"""
import hashlib
import json
import shutil
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r58 as m
import win_cap as wc
import real_input as ri
from post_recorder import PostRecorder

ROOT = Path(r"D:/others/TapTapGameJam/11days_r58")
OUT = ROOT / "_simshots/r58/record/final"
SHOTS = OUT / "snaps"
REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")
W, H = 1536, 864


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else "missing"


def real_hashes():
    res = {}
    for f in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json"):
        p = REAL_SAVE / f
        res[f] = {"sha256": sha(p), "size": p.stat().st_size if p.exists() else None}
    return res


def read_layout(path):
    p = Path(path)
    if not p.exists():
        return None
    d = json.loads(p.read_text(encoding="utf-8"))
    return [(b["buildingName"], b["gridX"], b["gridY"], b.get("rotation")) for b in d.get("buildings", [])]


def launch(args, save, log_name):
    u = m.user32
    orig = u.GetForegroundWindow()
    cmd = [m.exe_path(), "-freebuild", "-r58", "-savedir", str(Path(save).resolve())] + list(args) + [
        "-screen-width", str(W), "-screen-height", str(H), "-screen-fullscreen", "0",
        "-logFile", str(Path(OUT / (log_name + ".log")).resolve())]
    proc = subprocess.Popen(cmd, cwd=str(m.BUILD))
    hwnd = None
    t0 = time.time()
    while time.time() - t0 < 45:
        wins = m.find_windows()
        if wins:
            hwnd = wins[0][0]
            if m.client_size(hwnd) == (W, H):
                break
        time.sleep(0.3)
    return proc, hwnd, orig


def finish(hwnd, orig, proc):
    try:
        m.close_r58()
    except Exception:
        pass
    time.sleep(1.5)
    try:
        if orig:
            m.user32.SetForegroundWindow(orig)
    except Exception:
        pass
    time.sleep(0.5)


def cell_screen(gx, gy, camx, camy, ortho):
    # cell (gx,gy) center -> screen
    from math import sqrt
    lx = 0.2 * (gx + 0.5) - 4.10
    ly = 0.2 * (gy + 0.5) - 12.422
    wx = (lx - ly) / sqrt(2.0)
    wy = (lx + ly) / sqrt(2.0) * 0.5
    s = H / (2.0 * ortho)
    return int(round(W / 2 + (wx - camx) * s)), int(round(H / 2 - (wy - camy) * s))


def foot_screen(gx, gy, w, h, camx, camy, ortho):
    pts = [cell_screen(gx + dx, gy + dy, camx, camy, ortho) for dx in range(w) for dy in range(h)]
    return int(round(sum(p[0] for p in pts) / len(pts))), int(round(sum(p[1] for p in pts) / len(pts)))


class Session:
    def __init__(self, name, hwnd, save):
        self.name = name
        self.hwnd = hwnd
        self.save = Path(save)
        self.d = ri.RealDriver(hwnd)
        self.d.ensure_fg()
        self.rec = PostRecorder(hwnd, self.d, OUT / ("video_" + name), fps=8)
        self.meta = {"name": name, "snaps": {}, "events": []}

    def start(self):
        self.rec.start()

    def cap(self, text):
        self.rec.set_caption(text)
        self.meta["events"].append({"t": round(time.time(), 2), "caption": text})

    def snap(self, name):
        im = wc.capture_window_rect(self.hwnd)
        if im is not None:
            im.save(SHOTS / (self.name + "_" + name + ".jpg"), quality=90)
            self.meta["snaps"][name] = str((SHOTS / (self.name + "_" + name + ".jpg")).name)
        lay = read_layout(self.save / "freebuild_layout.json")
        if lay is not None:
            self.meta["layout_" + name] = lay
        return im

    def stop(self):
        n, dur = self.rec.stop()
        self.meta["frames"] = n
        self.meta["seconds"] = round(dur, 1)
        self.meta["final_layout"] = read_layout(self.save / "freebuild_layout.json")
        self.meta["saved_layout"] = read_layout(self.save / "freebuild_saved.json")


def open_menu(d):
    d.click(1192, 820)
    time.sleep(1.1)


def cancel(d):
    d.click(1150, 560, button="right")
    time.sleep(0.45)


def scroll_to_end(d, n=5):
    for _ in range(n):
        d.drag(1120, 620, 340, 620, dur=0.9)
        time.sleep(0.65)


def back_pages(d, n=2):
    for _ in range(n):
        d.drag(340, 620, 700, 620, dur=0.7)
        time.sleep(0.75)


def open_decor_end(d, back=0):
    open_menu(d)
    d.click(638, 521)
    time.sleep(0.8)
    scroll_to_end(d, 5)
    if back:
        back_pages(d, back)


def run_edge(save):
    shutil.rmtree(save, ignore_errors=True)
    Path(save).mkdir(parents=True)
    camx, camy, ortho = 9.2, 1.2, 2.5
    proc, hwnd, orig = launch(("-r58cam", "9.2,1.2", "-r58ortho", "2.5"), save, "edge")
    time.sleep(12.0)
    s = Session("edge", hwnd, save)
    s.start()
    try:
        s.cap("R58 东岸崖岩边界 · 真实鼠标输入 · 隔离存档")
        time.sleep(1.2)
        s.snap("e0_start")
        # oak 3x3: invalid rock-touching anchor first
        open_decor_end(s.d, 2)
        s.cap("装饰页签滑到新树页：意大利柏树 / 蓝花楹 / 柠檬树 / 庭院红枫 / 遮阴橡树")
        time.sleep(1.6)
        s.snap("e1_tree_page")
        s.d.click(1057, 630)
        time.sleep(0.9)
        bad = cell_screen(66, 40, camx, camy, ortho)
        good = cell_screen(65, 40, camx, camy, ortho)
        s.cap("遮阴橡树 3×3：悬停在压到东侧崖岩的格子 → 预览红色禁止")
        s.d.move(*bad, dur=0.5)
        time.sleep(0.9)
        s.snap("e2_oak_denied_preview")
        s.d.click(*bad)
        time.sleep(0.8)
        s.snap("e3_oak_denied_click")
        s.cap("移到紧贴崖岩的合法草地格 → 预览绿色，点击落位")
        s.d.move(*good, dur=0.4)
        time.sleep(0.9)
        s.snap("e4_oak_legal_preview")
        s.d.click(*good)
        time.sleep(0.9)
        s.snap("e5_oak_placed")
        cancel(s.d)
        # maple 1x1: invalid then valid
        open_decor_end(s.d, 2)
        s.d.click(893, 630)
        time.sleep(0.9)
        bad1 = cell_screen(59, 31, camx, camy, ortho)
        good1 = cell_screen(58, 31, camx, camy, ortho)
        s.cap("庭院红枫 1×1：崖岩格预览红色禁止，紧邻草地格绿色落位")
        s.d.move(*bad1, dur=0.45)
        time.sleep(0.8)
        s.snap("e6_maple_denied_preview")
        s.d.click(*bad1)
        time.sleep(0.6)
        s.d.move(*good1, dur=0.3)
        time.sleep(0.8)
        s.snap("e7_maple_legal_preview")
        s.d.click(*good1)
        time.sleep(0.8)
        s.snap("e8_maple_placed")
        cancel(s.d)
        # road drag toward cliff
        open_menu(s.d)
        s.d.click(735, 521)
        time.sleep(0.8)
        s.d.click(512, 620)
        time.sleep(0.9)
        a = cell_screen(50, 36, camx, camy, ortho)
        b = cell_screen(67, 36, camx, camy, ortho)
        s.cap("道路 2×2：从草地连续拖向崖边，越过边界的格子不再铺路")
        s.d.drag(a[0], a[1], b[0], b[1], dur=2.2)
        time.sleep(0.9)
        s.snap("e9_road_drag")
        cancel(s.d)
        lay = read_layout(Path(save) / "freebuild_layout.json") or []
        roads = [(n, x, y) for n, x, y, _ in lay if n == "Road_01"]
        s.meta["roads_after_drag"] = roads
        if roads:
            mid = sorted(roads, key=lambda r: r[1])[len(roads) // 2]
            mx, my = foot_screen(mid[1], mid[2], 2, 2, camx, camy, ortho)
            s.d.click(1060, 820)
            time.sleep(0.8)
            s.cap("拆除模式：点掉道路中段一块 → 缺口两侧自动变路端踏石")
            s.d.click(mx, my)
            time.sleep(0.45)
            s.d.click(mx, my)
            time.sleep(1.0)
            s.snap("e10_road_removed")
            s.meta["road_removed_cell"] = [mid[1], mid[2]]
            s.d.click(1150, 560, button="right")
            time.sleep(0.5)
        time.sleep(1.0)
    finally:
        s.stop()
        finish(hwnd, orig, proc)
    return s.meta


def run_trees_a(save):
    shutil.rmtree(save, ignore_errors=True)
    Path(save).mkdir(parents=True)
    camx, camy, ortho = 0.552, 0.339, 4.4
    proc, hwnd, orig = launch(("-r58cam", "0.552,0.339", "-r58ortho", "4.4"), save, "treesA")
    time.sleep(12.0)
    s = Session("treesA", hwnd, save)
    s.start()
    try:
        s.cap("R58 八种新树 · 真实鼠标输入：图鉴浏览 / 选树 / 放置")
        time.sleep(1.2)
        s.snap("a0_start")
        open_decor_end(s.d, 2)
        s.cap("装饰页签 · 新树 1/2：意大利柏树 1×1、蓝花楹 2×2、柠檬树 2×2、庭院红枫 1×1、遮阴橡树 3×3")
        time.sleep(1.8)
        s.snap("a1_catalog_trees_1")
        s.d.click(638, 521)
        time.sleep(0.8)
        scroll_to_end(s.d, 5)
        s.cap("装饰页签 · 新树 2/2：海滨棕榈 2×2、粉花乔木 2×2、圆冠阔叶树 2×2（旧迎客松已不在图鉴）")
        time.sleep(1.8)
        s.snap("a2_catalog_trees_2")
        s.d.click(638, 521)
        time.sleep(0.8)
        scroll_to_end(s.d, 5)
        back_pages(s.d, 2)
        s.d.click(893, 630)
        time.sleep(0.9)
        p = cell_screen(18, 58, camx, camy, ortho)
        s.cap("选庭院红枫 1×1 → 放在草地格 (18,58)")
        s.d.move(*p, dur=0.5)
        time.sleep(0.8)
        s.snap("a3_maple_preview")
        s.d.click(*p)
        time.sleep(0.9)
        s.snap("a4_maple_placed")
        cancel(s.d)
        # cypress
        open_decor_end(s.d, 2)
        s.d.click(406, 630)
        time.sleep(0.9)
        p = cell_screen(21, 58, camx, camy, ortho)
        s.cap("选意大利柏树 1×1 → 放在 (21,58)")
        s.d.move(*p, dur=0.5)
        time.sleep(0.8)
        s.snap("a5_cypress_preview")
        s.d.click(*p)
        time.sleep(0.9)
        s.snap("a6_cypress_placed")
        cancel(s.d)
        # oak
        open_decor_end(s.d, 2)
        s.d.click(1057, 630)
        time.sleep(0.9)
        p = cell_screen(24, 58, camx, camy, ortho)
        s.cap("选遮阴橡树 3×3 → 放在 (24,58)")
        s.d.move(*p, dur=0.5)
        time.sleep(0.8)
        s.snap("a7_oak_preview")
        s.d.click(*p)
        time.sleep(0.9)
        s.snap("a8_oak_placed")
        cancel(s.d)
        # pink from end page
        open_decor_end(s.d, 0)
        s.d.click(600, 630)
        time.sleep(0.9)
        p = cell_screen(30, 58, camx, camy, ortho)
        s.cap("选粉花乔木 2×2 → 放在 (30,58)")
        s.d.move(*p, dur=0.5)
        time.sleep(0.8)
        s.snap("a9_pink_preview")
        s.d.click(*p)
        time.sleep(0.9)
        s.snap("a10_pink_placed")
        cancel(s.d)
        s.cap("保存布局：四棵新树（1×1 / 1×1 / 3×3 / 2×2）写入隔离存档")
        s.d.click(1187, 770)
        time.sleep(1.8)
        s.snap("a11_saved")
        time.sleep(1.0)
    finally:
        s.stop()
        finish(hwnd, orig, proc)
    return s.meta


def run_trees_b(save):
    camx, camy, ortho = 0.552, 0.339, 4.4
    proc, hwnd, orig = launch(("-r58cam", "0.552,0.339", "-r58ortho", "4.4"), save, "treesB")
    time.sleep(12.0)
    s = Session("treesB", hwnd, save)
    s.start()
    try:
        s.cap("重启同一隔离存档 → 读取布局：红枫 / 柏树 / 橡树 / 粉花全部按原树种与坐标恢复")
        time.sleep(1.0)
        s.d.click(1270, 770)
        time.sleep(2.0)
        s.snap("b1_loaded")
        time.sleep(1.4)
        s.cap("移动：把庭院红枫从 (18,58) 拖到 (16,60)")
        s.d.click(948, 770)
        time.sleep(0.8)
        p = cell_screen(18, 58, camx, camy, ortho)
        q = cell_screen(16, 60, camx, camy, ortho)
        s.d.drag(p[0], p[1], q[0], q[1], dur=1.2)
        time.sleep(1.0)
        s.snap("b2_maple_moved")
        time.sleep(0.8)
        s.cap("拆除：点掉意大利柏树 (21,58)")
        s.d.click(1060, 820)
        time.sleep(0.8)
        pc = cell_screen(21, 58, camx, camy, ortho)
        s.d.click(pc[0], pc[1] - 45)
        time.sleep(0.45)
        s.d.click(pc[0], pc[1] - 45)
        time.sleep(1.0)
        s.snap("b3_cypress_demolished")
        s.d.click(1150, 560, button="right")
        time.sleep(0.5)
        s.cap("再次保存：变更写回隔离存档")
        s.d.click(1187, 770)
        time.sleep(1.6)
        s.snap("b4_saved")
        time.sleep(0.8)
    finally:
        s.stop()
        finish(hwnd, orig, proc)
    return s.meta


def main():
    which = sys.argv[1] if len(sys.argv) > 1 else "all"
    OUT.mkdir(parents=True, exist_ok=True)
    SHOTS.mkdir(parents=True, exist_ok=True)
    meta_path = OUT / "record_meta.json"
    meta = json.loads(meta_path.read_text(encoding="utf-8")) if meta_path.exists() else {}
    meta["real_before"] = meta.get("real_before") or real_hashes()
    save_edge = OUT / "save_edge"
    save_trees = OUT / "save_trees"
    sessions = {"edge": lambda: run_edge(save_edge), "treesA": lambda: run_trees_a(save_trees), "treesB": lambda: run_trees_b(save_trees)}
    todo = ["edge", "treesA", "treesB"] if which == "all" else [which]
    for name in todo:
        print("== session", name)
        meta[name] = sessions[name]()
        print(name, "frames", meta[name]["frames"], "sec", meta[name]["seconds"])
        meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    meta["real_after"] = real_hashes()
    meta["real_unchanged"] = meta["real_before"] == meta["real_after"]
    meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    print("real_unchanged", meta["real_unchanged"])


if __name__ == "__main__":
    main()
