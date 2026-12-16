# -*- coding: utf-8 -*-
"""R57 free-build interaction recording on the real Windows build.

Real OS mouse/keyboard input (game window must be foreground); frames from PrintWindow with cursor overlay.
Covers: build-then-road, road drag/turn/cross, road-then-build, decor preview/axis-switch/flip, move, demolish,
road hole + patch, building on old road cell, decor demolish, save / relaunch / load, real save hash unchanged.
"""
import sys, time, json, shutil, hashlib
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
sys.path.insert(0, str(ROOT / "Tools/r57"))
import post_lib, win_cap as wc, real_input as ri
from post_recorder import PostRecorder

OUT = ROOT / "_simshots/r57/record_final"
SAVE = OUT / "save"
SHOTS = OUT / "shots"
REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")
NEUTRAL = (1100, 660)


def C(gx, gy):
    dgx = gx - 17.0
    dgy = gy - 59.608
    return (round(700 + dgx * 13.88 - dgy * 13.88), round(500 - dgx * 6.94 - dgy * 6.94))


def gdelta(dx, dy):
    # screen delta for grid delta (dx, dy)
    return dx * 13.88 - dy * 13.88, -(dx + dy) * 6.94


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest() if Path(path).exists() else "missing"


def real_hashes():
    return {f.name: sha(f) for f in REAL_SAVE.glob("*.json") if f.name in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}


def read_layout(fname):
    p = SAVE / fname
    if not p.exists():
        return None
    d = json.loads(p.read_text(encoding="utf-8"))
    return [(b["buildingName"], b["gridX"], b["gridY"], b.get("rotation")) for b in d.get("buildings", [])]


def main():
    real_before = real_hashes()
    print("real before", real_before)
    if OUT.exists():
        shutil.rmtree(OUT)
    SAVE.mkdir(parents=True)
    SHOTS.mkdir(parents=True)
    meta = {"input": "real OS mouse/keyboard (SetCursorPos + mouse_event + keybd_event), game window verified foreground before each action"}

    proc, hwnd = post_lib.launch(1536, 864, log_name=str(OUT / "recordA.log"), args=("-savedir", str(SAVE)))
    time.sleep(11.0)
    d = ri.RealDriver(hwnd)
    d.ensure_fg()
    rec = PostRecorder(hwnd, d, OUT / "videoA", fps=8)

    def cap(t):
        rec.set_caption(t)

    def snap(name):
        wc.capture_window_rect(hwnd).save(SHOTS / (name + ".jpg"), quality=90)

    def neutral():
        d.move(*NEUTRAL, dur=0.25)
        time.sleep(0.12)

    def cancel_build():
        d.click(1150, 560, button="right")
        time.sleep(0.45)
        neutral()

    def open_tab(tabx):
        d.click(1180, 830)
        time.sleep(1.0)
        d.click(tabx, 521)
        time.sleep(0.85)

    def open_decor_end():
        open_tab(638)
        for _ in range(4):
            d.drag(1120, 620, 340, 620, dur=0.9)
            time.sleep(0.75)
        d.drag(420, 620, 600, 620, dur=0.6)
        time.sleep(0.7)

    def log_state(tag):
        lay = read_layout("freebuild_layout.json") or []
        print(tag, "n=", len(lay), "last=", lay[-4:])
        return lay

    cap("R57 真实 Windows 构建 · 隔离存档 · 真实 OS 鼠标输入（游戏窗口前台）")
    rec.start()
    time.sleep(2.0)
    snap("a0_start")

    # A1 build-then-road: fish shop on empty grass
    open_tab(541)
    cap("先建后铺路：商业页签 → 鱼店 4×4，V 切换外观")
    d.click(886, 635)
    time.sleep(0.85)
    d.move(*C(23, 62), dur=0.55)
    time.sleep(0.8)
    d.key(0x56)
    time.sleep(0.75)
    cap("鱼店预览：未挨着路，落地会提示「没挨着路，没法营业」")
    time.sleep(0.7)
    d.click(*C(23, 62))
    time.sleep(1.0)
    snap("a1_fish_no_road")
    cap("先放鱼店（暂未接路）；随后铺路会自动接入并生成门前人行道")
    time.sleep(1.5)
    cancel_build()

    # A2 main street 4 cells wide
    open_tab(735)
    d.click(566, 635)
    time.sleep(0.9)
    cap("道路页签 → 路 2×2：按住左键拖动，连续铺两排 4 格宽主街")
    d.drag(*C(14, 60), *C(42, 60), dur=2.4)
    time.sleep(0.45)
    d.move(*C(14, 58), dur=0.35)
    time.sleep(0.2)
    d.drag(*C(14, 58), *C(42, 58), dur=2.4)
    time.sleep(0.7)
    snap("a2_main_street")
    cap("鱼店门前自动生成连续大板人行道 + 路沿；草边野花与路端踏石来自真实邻接")
    time.sleep(1.8)
    cancel_build()
    log_state("A2")

    # A3 perpendicular branches -> crossroads
    open_tab(735)
    d.click(566, 635)
    time.sleep(0.9)
    cap("支路：从主街向北、向南继续拖动延伸，构成十字路口")
    d.drag(*C(36, 56), *C(36, 40), dur=1.8)
    time.sleep(0.5)
    d.move(*C(36, 62), dur=0.35)
    time.sleep(0.2)
    d.drag(*C(36, 62), *C(36, 72), dur=1.8)
    time.sleep(0.8)
    snap("a3_cross")
    cap("十字路口四向连通；支路尽头圆角收尾并生成三块踏石")
    time.sleep(1.6)
    cancel_build()
    log_state("A3")

    # A4 road-then-build: flower / cafe / book
    open_tab(541)
    cap("先路后建：花店 5×5，V 切换蓝紫花系，自动朝向街道")
    d.click(1044, 635)
    time.sleep(0.85)
    d.move(*C(14, 62), dur=0.55)
    time.sleep(0.8)
    d.key(0x56)
    time.sleep(0.75)
    d.click(*C(14, 62))
    time.sleep(1.0)
    snap("a4_flower")
    cancel_build()

    open_tab(541)
    cap("咖啡馆 4×4：V 切换外观，落地后路沿与人行道贴合门前")
    d.click(728, 635)
    time.sleep(0.85)
    d.move(*C(19, 62), dur=0.55)
    time.sleep(0.8)
    d.key(0x56)
    time.sleep(0.75)
    d.click(*C(19, 62))
    time.sleep(1.0)
    snap("a4_cafe")
    cancel_build()

    open_tab(541)
    cap("书店 4×4 先放在右侧，留出空位稍后移动")
    d.click(570, 635)
    time.sleep(0.85)
    d.move(*C(39, 62), dur=0.55)
    time.sleep(0.8)
    d.click(*C(39, 62))
    time.sleep(1.0)
    snap("a4_book_right")
    cancel_build()
    log_state("A4")

    # A5 decor catalog + corner + continuous hedges
    open_decor_end()
    snap("a5_decor_catalog")
    cap("装饰页签：绣球矮篱（横/纵/转角）与石雕花箱，预览带网格对齐")
    d.click(478, 635)
    time.sleep(0.85)
    d.move(*C(14, 48), dur=0.55)
    time.sleep(0.8)
    d.click(*C(14, 48))
    time.sleep(0.7)
    cancel_build()

    open_decor_end()
    d.click(640, 635)
    time.sleep(0.85)
    cap("横向矮篱 4×1：连续摆放两段，与转角自然衔接")
    d.move(*C(16, 48), dur=0.5)
    time.sleep(0.7)
    d.click(*C(16, 48))
    time.sleep(0.6)
    d.move(*C(20, 48), dur=0.4)
    time.sleep(0.5)
    d.click(*C(20, 48))
    time.sleep(0.7)
    cap("按 R 旋转矮篱方向：横 4×1 ↔ 纵 1×4（占格同步切换）")
    d.move(*C(26, 48), dur=0.5)
    time.sleep(0.8)
    snap("a5_hedge_preview_x")
    d.key(0x52)
    time.sleep(0.9)
    snap("a5_hedge_R_switch")
    d.click(*C(26, 48))
    time.sleep(0.8)
    cancel_build()

    open_decor_end()
    d.click(802, 635)
    time.sleep(0.85)
    cap("纵向矮篱 1×4：沿转角另一侧连续排布")
    d.move(*C(14, 50), dur=0.5)
    time.sleep(0.7)
    d.click(*C(14, 50))
    time.sleep(0.6)
    d.move(*C(14, 54), dur=0.4)
    time.sleep(0.5)
    d.click(*C(14, 54))
    time.sleep(0.7)
    cancel_build()

    open_decor_end()
    d.click(964, 635)
    time.sleep(0.85)
    cap("石雕花箱 1×1：独立摆放，按 R 镜像翻转朝向")
    d.move(*C(20, 57), dur=0.5)
    time.sleep(0.8)
    d.key(0x52)
    time.sleep(0.8)
    d.click(*C(20, 57))
    time.sleep(0.6)
    d.move(*C(30, 57), dur=0.45)
    time.sleep(0.5)
    d.click(*C(30, 57))
    time.sleep(0.7)
    snap("a5_garden")
    cancel_build()
    log_state("A5")

    # A6 move book into gap -> sidewalk/curb follow
    cap("移动 M：拖动书店到空位，人行道与路沿随建筑位置自动重算")
    d.click(958, 774)
    time.sleep(0.9)
    p = C(39, 62)
    p = (p[0], p[1] - 70)
    dx, dy = gdelta(-12, 0)
    d.drag(p[0], p[1], round(p[0] + dx), round(p[1] + dy), dur=1.4)
    time.sleep(1.1)
    snap("a6_book_moved")
    neutral()
    time.sleep(0.8)
    log_state("A6-book")

    # move planter 2 cells right
    cap("装饰移动：花箱右移 2 格，不占道路/建筑格")
    d.click(958, 774)
    time.sleep(0.8)
    pp = C(30.5, 57.5)
    pp = (pp[0], pp[1] - 8)
    dx, dy = gdelta(2, 0)
    d.drag(pp[0], pp[1], round(pp[0] + dx), round(pp[1] + dy), dur=0.9)
    time.sleep(1.0)
    snap("a6_planter_moved")
    neutral()
    time.sleep(0.5)
    log_state("A6-planter")

    # A7 demolish middle road tile -> hole + stepping stones -> patch
    cap("拆除：点掉主街中间一块路，缺口两侧自动变为带踏石的路端")
    d.click(1053, 828)
    time.sleep(0.8)
    hole = C(29, 61)
    d.click(*hole)
    time.sleep(0.4)
    d.click(*hole)
    time.sleep(1.0)
    snap("a7_road_hole")
    log_state("A7-hole")
    cap("补丁：重新选路点回缺口，邻接立即无缝拼回并收回踏石")
    open_tab(735)
    d.click(566, 635)
    time.sleep(0.85)
    d.move(*C(28, 60), dur=0.45)
    time.sleep(0.7)
    d.click(*C(28, 60))
    time.sleep(1.0)
    snap("a7_road_patched")
    cancel_build()
    log_state("A7-patch")

    # A8 demolish branch end tile, put planter on old road cell
    cap("拆掉支路尽头一块路 → 在旧路位置直接摆放石雕花箱")
    d.click(1053, 828)
    time.sleep(0.8)
    endc = C(37, 73)
    d.click(*endc)
    time.sleep(0.4)
    d.click(*endc)
    time.sleep(0.9)
    snap("a8_end_removed")
    d.click(1150, 560, button="right")
    time.sleep(0.5)
    open_decor_end()
    d.click(964, 635)
    time.sleep(0.85)
    d.move(*C(36, 72), dur=0.5)
    time.sleep(0.8)
    d.click(*C(36, 72))
    time.sleep(0.9)
    snap("a8_planter_on_road")
    cancel_build()
    log_state("A8")

    # A9 demolish a placed decor (planter at 20,57)
    cap("拆除装饰：移除花箱，路面与相邻矮篱保持不变")
    d.click(1053, 828)
    time.sleep(0.8)
    dp = C(20.5, 57.5)
    dp = (dp[0], dp[1] - 10)
    d.click(*dp)
    time.sleep(0.4)
    d.click(*dp)
    time.sleep(0.9)
    snap("a9_decor_removed")
    d.click(1150, 560, button="right")
    time.sleep(0.4)
    neutral()
    log_state("A9")

    # A10 save
    cap("保存布局：写入隔离存档（含矮篱方向、花箱翻转、移动后的书店）")
    d.click(1165, 774)
    time.sleep(1.6)
    snap("a10_saved")
    time.sleep(0.8)
    meta["partA_layout"] = read_layout("freebuild_layout.json")
    meta["partA_saved"] = read_layout("freebuild_saved.json")
    print("saved files", sorted(p.name for p in SAVE.iterdir()))
    nA, tA = rec.stop()
    print("partA frames", nA, round(tA, 1))
    post_lib.close_all()
    time.sleep(2.0)

    # ---------------- Part B: relaunch + load ----------------
    proc, hwnd = post_lib.launch(1536, 864, log_name=str(OUT / "recordB.log"), args=("-savedir", str(SAVE)))
    time.sleep(11.0)
    d = ri.RealDriver(hwnd)
    d.ensure_fg()
    rec = PostRecorder(hwnd, d, OUT / "videoB", fps=8)
    cap("重新启动同一隔离存档 → 读取布局：道路/人行道/十字路口/矮篱转角/旋转花箱/移动后的书店全部恢复")
    rec.start()
    time.sleep(2.0)
    d.click(1268, 774)
    time.sleep(1.8)
    snap("b1_loaded")
    neutral()
    cap("加载完成：布局与保存前一致（隔离存档，不影响真实存档）")
    time.sleep(1.6)
    snap("b2_loaded_clean")
    cap("滚轮拉近：水彩砖路、连续人行道与路沿、草边野花、绣球矮篱与石雕花箱")
    zp = C(28, 56)
    d.move(*zp, dur=0.5)
    time.sleep(0.4)
    d.wheel(120, *zp)
    time.sleep(0.8)
    d.wheel(120, *zp)
    time.sleep(1.1)
    snap("b3_loaded_zoom")
    time.sleep(1.2)
    snap("b4_loaded_zoom")
    meta["partB_layout"] = read_layout("freebuild_layout.json")
    nB, tB = rec.stop()
    print("partB frames", nB, round(tB, 1))
    post_lib.close_all()
    time.sleep(1.5)

    real_after = real_hashes()
    meta["real_before"] = real_before
    meta["real_after"] = real_after
    meta["real_unchanged"] = real_before == real_after
    meta["partB_equals_saved"] = meta.get("partA_saved") == meta.get("partB_layout") or meta.get("partA_layout") == meta.get("partB_layout")
    print("real after", real_after, "unchanged", meta["real_unchanged"])
    (OUT / "real_save_hash.txt").write_text(
        "before=" + json.dumps(real_before, ensure_ascii=False) + "\nafter=" + json.dumps(real_after, ensure_ascii=False) +
        "\nunchanged=" + str(meta["real_unchanged"]) + "\n", encoding="utf-8")
    (OUT / "interact_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
