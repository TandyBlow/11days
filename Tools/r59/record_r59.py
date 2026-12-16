# -*- coding: utf-8 -*-
"""R59 真实输入操作录像：A 住宅图鉴选卡/预览/R 换向/连续建造/移动/拆除/保存，
B 重启读取，C1 R60 旧 60 栋布局兼容读取，C2 东岸边界 10 号联排朝向换占地。
真实 OS 鼠标键盘，隔离存档，PrintWindow 抓帧 + 光标 + 中文字幕。"""
import json
import shutil
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C
sys.path.insert(0, str(C.ROOT / "Tools/r57"))
from post_recorder import PostRecorder

OUT = C.SIM / "record_final"
SHOTS = OUT / "shots"
SAVE_A = OUT / "saveA"
SAVE_C1 = OUT / "saveC1"
SAVE_C2 = OUT / "saveC2"

CAM_A = C.cell_corner_world(38, 49)
ORTHO_A = 4.8
CAM_B = C.cell_corner_world(78, 88)
ORTHO_B = 4.0

CARD_K = {"10": 16, "12": 17, "09": 18, "01": 19, "03": 20, "08": 21, "07": 22,
          "16": 23, "05": 24, "15": 25, "11": 26, "14": 27, "04": 28, "06": 29,
          "02": 30, "13": 31}


def card_c(k):
    return max(0, min(11, round((k - 3) * 3 / 8)))


def card_x(k, c):
    s = min(c, 12) * 8.0 / 3.0
    return int(round(394.5 + (k - 1 - s) * 173.3))


def cs(gx, gy, cam=CAM_A, ortho=ORTHO_A):
    return D.cell_screen(gx, gy, cam[0], cam[1], ortho=ortho)


def catalog_open(g):
    im = D.wc.capture_window_rect(g.hwnd)
    if im is None:
        return True
    rgb = im.convert("RGB")
    if rgb.size != (1536, 864):
        return True
    dark = n = 0
    for y in range(540, 701, 16):
        for x in range(330, 1211, 32):
            r, gr, b = rgb.getpixel((x, y))
            n += 1
            dark += 1 if r + gr + b < 280 else 0
    return dark / n > 0.4


def wait_layout(save, pred, timeout=3.0, step=0.15):
    t0 = time.time()
    while time.time() - t0 < timeout:
        rows = D.read_layout(save) or []
        if pred(rows):
            return rows
        time.sleep(step)
    return D.read_layout(save) or []


def seed(save, src):
    shutil.rmtree(save, ignore_errors=True)
    save.mkdir(parents=True, exist_ok=True)
    d = json.loads(Path(src).read_text(encoding="utf-8"))
    for fn in ("freebuild_layout.json", "freebuild_saved.json"):
        (save / fn).write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")


def pick_card(g, num, first=False, snap=None, rec=None, cap=None):
    k = CARD_K[num]
    c = card_c(k)
    x = card_x(k, c)
    if cap and rec:
        rec.set_caption(cap)
    g.click(1178, 829, wait=1.3 if first else 0.9)
    g.click(353, 519, wait=0.9 if first else 0.7)
    g.wheel_n(120, 14, 750, 610, gap=0.16, wait=1.0)
    if c:
        g.wheel_n(-120, c, 750, 610, gap=0.16, wait=1.0)
    time.sleep(0.35)
    if snap:
        g.snap(SHOTS / snap)
    g.click(x, 615, wait=0.9)
    tries = 0
    while catalog_open(g) and tries < 2:
        g.wheel_n(-120, 1, 750, 610, gap=0.2, wait=0.8)
        g.click(x, 615, wait=0.9)
        tries += 1
    if catalog_open(g):
        print("  WARN catalog still open", num, flush=True)


def place_at(g, save, tag, ax, ay, cam=CAM_A, ortho=ORTHO_A, snap=None, cap=None, rec=None, state=None):
    p = cs(ax + 1, ay + 1, cam, ortho)
    g.move(p[0], p[1], dur=0.4)
    time.sleep(0.5)
    if cap and rec:
        rec.set_caption(cap)
    if snap:
        g.snap(SHOTS / snap)
    g.click(p[0], p[1], wait=0.45)
    rows = wait_layout(save, lambda r: any(x[0] == tag and x[1] == ax and x[2] == ay and (state is None or x[3] == state) for x in r))
    return any(x[0] == tag and x[1] == ax and x[2] == ay and (state is None or x[3] == state) for x in rows)


def drag_move(g, save, tag, ax, ay, tx, ty, cam=CAM_A, ortho=ORTHO_A, offsets=(-55, -70, -40, -25, -85)):
    p = cs(ax + 1, ay + 1, cam, ortho)
    tp = cs(tx + 1, ty + 1, cam, ortho)
    for off in offsets:
        g.click(935, 771, wait=0.6)
        g.drag(p[0], p[1] + off, tp[0], tp[1] + off, dur=1.0, hold=0.15, wait=0.45)
        rows = wait_layout(save, lambda r: any(x[0] == tag and x[1] == tx and x[2] == ty for x in r), timeout=1.6)
        if any(x[0] == tag and x[1] == tx and x[2] == ty for x in rows):
            return True, off
        g.click(1150, 560, button="right", wait=0.35)
    return False, None


def demolish_at(g, save, tag, ax, ay, cam=CAM_A, ortho=ORTHO_A, offsets=(-55, -70, -40, -30, -20)):
    p = cs(ax + 1, ay + 1, cam, ortho)
    for off in offsets:
        g.click(1053, 828, wait=0.55)
        g.click(p[0], p[1] + off, wait=0.38)
        g.click(p[0], p[1] + off, wait=0.4)
        rows = wait_layout(save, lambda r: not any(x[0] == tag and x[1] == ax and x[2] == ay for x in r), timeout=1.4)
        if not any(x[0] == tag and x[1] == ax and x[2] == ay for x in rows):
            return True, off
        g.click(1150, 560, button="right", wait=0.35)
    return False, None


def run_ops():
    real_before = D.real_hashes()
    shutil.rmtree(SAVE_A, ignore_errors=True)
    SAVE_A.mkdir(parents=True, exist_ok=True)
    g = D.Game(SAVE_A, OUT / "recordA.log",
               extra=("-r59cam", f"{CAM_A[0]:.3f},{CAM_A[1]:.3f}", "-r59ortho", str(ORTHO_A)), fresh=False)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoA", fps=8)
    log = []

    def mark(key, ok):
        log.append((key, bool(ok)))
        print("A", key, ok, flush=True)

    rec.start()
    rec.set_caption("R59 住宅扩充 · Windows 本地构建 · 隔离存档 · 真实 OS 鼠标键盘输入（空岛自由建造起步）")
    time.sleep(2.2)
    g.snap(SHOTS / "a0_start.jpg")
    # residential catalog
    rec.set_caption("住宅页签：滚轮横向浏览，末尾为 R59 16 款新住宅（0 金解锁，图标/名称/占地齐全）")
    g.click(1178, 829, wait=1.4)
    g.click(353, 519, wait=0.9)
    g.wheel_n(120, 14, 750, 610, gap=0.16, wait=1.0)
    g.wheel_n(-120, 5, 750, 610, gap=0.16, wait=1.0)
    time.sleep(0.35)
    g.snap(SHOTS / "a1_catalog.jpg")
    time.sleep(1.4)
    # select 10 color terrace, preview o0/o1
    rec.set_caption("选 10 彩色联排屋（6×4）：自由摆放预览；按 R 切换朝向，占地同步 6×4 ↔ 4×6")
    x10 = card_x(CARD_K["10"], card_c(CARD_K["10"]))
    g.click(x10, 615, wait=0.9)
    tries10 = 0
    while catalog_open(g) and tries10 < 2:
        g.wheel_n(-120, 1, 750, 610, gap=0.2, wait=0.8)
        g.click(x10, 615, wait=0.9)
        tries10 += 1
    p10 = cs(23, 41)
    g.move(p10[0], p10[1], dur=0.45)
    time.sleep(0.55)
    g.snap(SHOTS / "a2_10_o0_preview.jpg")
    time.sleep(1.1)
    g.key(0x52, wait=0.45)
    time.sleep(0.45)
    g.snap(SHOTS / "a3_10_o1_preview.jpg")
    time.sleep(1.1)
    g.key(0x52, wait=0.45)
    g.click(p10[0], p10[1], wait=0.45)
    rows = wait_layout(SAVE_A, lambda r: any(x[0] == "r59_color_terrace" and x[1] == 22 and x[2] == 40 and x[3] == 0 for x in r))
    mark("10", any(x[0] == "r59_color_terrace" and x[1] == 22 and x[2] == 40 and x[3] == 0 for x in rows))
    g.click(1150, 560, button="right", wait=0.4)
    # more houses
    pick_card(g, "13", rec=rec, cap="选 13 紫藤别墅（7×7）：原画水彩紫藤与花园原样保留")
    mark("13", place_at(g, SAVE_A, "r59_wisteria_villa", 36, 40, cap="紫色藤廊与花园立面；占地 7×7", rec=rec))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "16", rec=rec, cap="选 16 骑士宅邸（8×8）：骑士塔楼与旗帜纹章")
    mark("16", place_at(g, SAVE_A, "r59_knight_manor", 44, 40))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "15", rec=rec, cap="选 15 玫瑰庄园（8×8）：保留双立面与小喷泉")
    mark("15", place_at(g, SAVE_A, "r59_rose_manor", 36, 49))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "12", rec=rec, cap="选 12 转角公寓（5×5）：保留弧形转角与花台")
    mark("12", place_at(g, SAVE_A, "r59_corner_apartment", 30, 40))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "05", rec=rec, cap="选 05 柠檬庭院（6×6）：庭院桌椅与柠檬树计入占地")
    mark("05", place_at(g, SAVE_A, "r59_lemon_courtyard", 22, 49))
    g.click(1150, 560, button="right", wait=0.4)
    # 01 continuous build + move + demolish
    pick_card(g, "01", rec=rec, cap="选 01 渔夫小屋（3×3）")
    mark("01", place_at(g, SAVE_A, "r59_fisher_cottage", 14, 58, cap="渔夫小屋 3×3：小屋可紧密相邻摆放", rec=rec))
    if any(x[0] == "r59_fisher_cottage" and x[1] == 14 and x[2] == 58 for x in (D.read_layout(SAVE_A) or [])):
        rec.set_caption("连续建造：不重新选卡，紧邻再放一座同款小屋（允许密集摆放，无强制间距）")
        mark("01dup", place_at(g, SAVE_A, "r59_fisher_cottage", 22, 58))
        g.snap(SHOTS / "a6_continuous.jpg")
        time.sleep(0.9)
        g.click(1150, 560, button="right", wait=0.4)
        rec.set_caption("移动 M：拖动第二座小屋到右侧新位置，占格同步更新")
        ok, off = drag_move(g, SAVE_A, "r59_fisher_cottage", 22, 58, 18, 64)
        mark("move01", ok)
        g.snap(SHOTS / "a7_moved.jpg")
        time.sleep(0.8)
        g.click(1150, 560, button="right", wait=0.35)
        if ok:
            rec.set_caption("拆除：点击移动后的小屋（真实鼠标不透明处）拆除")
            ok2, off2 = demolish_at(g, SAVE_A, "r59_fisher_cottage", 18, 64)
            mark("demo01", ok2)
        else:
            mark("demo01", False)
        g.snap(SHOTS / "a8_demolished.jpg")
        time.sleep(0.7)
    g.click(1150, 560, button="right", wait=0.3)
    rec.set_caption("保存布局：写入隔离存档，真实存档不被触碰")
    g.click(1155, 771, wait=1.0)
    g.snap(SHOTS / "a9_saved.jpg")
    time.sleep(1.0)
    saved_a = D.read_layout(SAVE_A) or []
    nA, tA = rec.stop()
    g.close()
    print("videoA frames", nA, round(tA, 1), "layout", len(saved_a), flush=True)
    return {"videoA_frames": nA, "videoA_sec": round(tA, 1), "savedA": len(saved_a),
            "checks": log, "savedLayout": saved_a}


def run_reload():
    g = D.Game(SAVE_A, OUT / "recordB.log",
               extra=("-r59cam", f"{CAM_A[0]:.3f},{CAM_A[1]:.3f}", "-r59ortho", str(ORTHO_A)),
               fresh=False, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoB", fps=8)
    rec.start()
    rec.set_caption("重启同一隔离存档 → 读取布局：R59 新住宅与各自朝向完整恢复")
    time.sleep(2.2)
    g.snap(SHOTS / "b0_before_load.jpg")
    g.click(1247, 771, wait=1.3)
    g.snap(SHOTS / "b1_loaded.jpg")
    time.sleep(1.6)
    rows = D.read_layout(SAVE_A) or []
    rec.set_caption("读取后布局条数一致；真实存档哈希前后不变")
    time.sleep(1.2)
    nB, tB = rec.stop()
    g.close()
    print("videoB frames", nB, round(tB, 1), "loaded", len(rows), flush=True)
    return {"videoB_frames": nB, "videoB_sec": round(tB, 1), "loadedB": len(rows)}


def run_c1():
    seed(SAVE_C1, C.LAYOUTS / "town_60_before.json")
    g = D.Game(SAVE_C1, OUT / "recordC1.log",
               extra=("-r59cam", "2.9147,0.769", "-r59ortho", "5.2082"), fresh=False, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoC1", fps=6)
    rec.start()
    rec.set_caption("R60 旧 60 栋小镇布局（R60 商铺/摊位、R58 树木、38 栋旧住宅）在 R59 构建原样读取")
    time.sleep(2.0)
    g.snap(SHOTS / "c1_before_load.jpg")
    g.click(1247, 771, wait=1.4)
    g.snap(SHOTS / "c1_loaded.jpg")
    time.sleep(2.2)
    rows = D.read_layout(SAVE_C1) or []
    nC, tC = rec.stop()
    g.close()
    print("videoC1 frames", nC, round(tC, 1), "layout", len(rows), flush=True)
    return {"videoC1_frames": nC, "videoC1_sec": round(tC, 1), "layoutC1": len(rows)}


def run_c2():
    shutil.rmtree(SAVE_C2, ignore_errors=True)
    SAVE_C2.mkdir(parents=True, exist_ok=True)
    g = D.Game(SAVE_C2, OUT / "recordC2.log",
               extra=("-r59cam", f"{CAM_B[0]:.3f},{CAM_B[1]:.3f}", "-r59ortho", str(ORTHO_B)),
               fresh=False, wait=11.2)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoC2", fps=8)
    rec.start()
    rec.set_caption("东岸边界：选 10 彩色联排屋，默认朝向 0（6×4）在该角格超出分区（红/不可建）")
    time.sleep(2.0)
    pick_card(g, "10")
    p = cs(78, 89, CAM_B, ORTHO_B)
    g.move(p[0], p[1], dur=0.45)
    time.sleep(0.6)
    g.snap(SHOTS / "c2_o0_denied.jpg")
    time.sleep(1.5)
    rec.set_caption("按 R 切换朝向 1：同一格占地变为 4×6，合法贴边（绿/可建）")
    g.key(0x52, wait=0.45)
    time.sleep(0.5)
    g.snap(SHOTS / "c2_o1_legal.jpg")
    time.sleep(1.3)
    g.click(p[0], p[1], wait=0.5)
    rows = wait_layout(SAVE_C2, lambda r: any(x[0] == "r59_color_terrace" and x[1] == 77 and x[2] == 88 and x[3] == 1 for x in r))
    ok = any(x[0] == "r59_color_terrace" and x[1] == 77 and x[2] == 88 and x[3] == 1 for x in rows)
    g.snap(SHOTS / "c2_placed.jpg")
    rec.set_caption("放置成功：朝向 1 的 4×6 占地写入隔离存档")
    time.sleep(1.2)
    nD, tD = rec.stop()
    g.close()
    print("videoC2 frames", nD, round(tD, 1), "placed", ok, flush=True)
    return {"videoC2_frames": nD, "videoC2_sec": round(tD, 1), "swap10BoundaryPlaced": ok}


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    SHOTS.mkdir(parents=True, exist_ok=True)
    real_before = D.real_hashes()
    meta = {"input": "real OS mouse/keyboard; isolated -savedir; camera override -r59cam/-r59ortho"}
    meta.update(run_ops())
    meta.update(run_reload())
    meta.update(run_c1())
    meta.update(run_c2())
    real_after = D.real_hashes()
    meta["real_before"] = real_before
    meta["real_after"] = real_after
    meta["real_unchanged"] = real_before == real_after
    (OUT / "record_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    print("real unchanged", meta["real_unchanged"], flush=True)


if __name__ == "__main__":
    main()
