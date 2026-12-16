# -*- coding: utf-8 -*-
"""R60 真实输入操作录像：A 商业街+集市（选卡/朝向/连续建造/移动/拆除/保存），
B 重启读取布局+移动+拆除+保存，C1 R58 旧布局读取（旧树/旧商铺），C2 东岸拒绝/合法贴边。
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

PICK = {
    "01": (543, 8, 906), "02": (543, 8, 387), "03": (543, 10, 783), "04": (543, 5, 1005),
    "05": (543, 10, 610), "06": (543, 5, 486), "07": (543, 5, 1140), "08": (543, 5, 832),
    "09": (543, 8, 733), "10": (543, 5, 659), "11": (543, 8, 562), "12": (543, 8, 1079),
    "13": (638, 11, 983), "14": (638, 11, 810), "15": (638, 11, 637), "16": (638, 11, 1140),
}

CAM_A = C.cell_corner_world(38, 50)
ORTHO_A = 5.0
CAM_C2 = C.cell_corner_world(69, 67)
ORTHO_C2 = 4.4


def cs(gx, gy, cam, ortho):
    return D.cell_screen(gx, gy, cam[0], cam[1], ortho=ortho)


def wait_layout(save, pred, timeout=3.0, step=0.15):
    t0 = time.time()
    while time.time() - t0 < timeout:
        rows = D.read_layout(save) or []
        if pred(rows):
            return rows
        time.sleep(step)
    return D.read_layout(save) or []


def seed(save, src, keep_road_only=False):
    shutil.rmtree(save, ignore_errors=True)
    save.mkdir(parents=True, exist_ok=True)
    d = json.loads(Path(src).read_text(encoding="utf-8"))
    if keep_road_only:
        d["buildings"] = [b for b in d["buildings"] if b.get("buildingName") == "Road_01"]
    for fn in ("freebuild_layout.json", "freebuild_saved.json"):
        (save / fn).write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")


def pick_card(g, num, reset=True, wheel_n=None, slot_x=None, snap=None, cap=None, rec=None):
    tab, n, sx = PICK[num]
    n = n if wheel_n is None else wheel_n
    sx = sx if slot_x is None else slot_x
    if cap and rec:
        rec.set_caption(cap)
    g.click(1178, 829, wait=1.0)
    g.click(tab, 519, wait=0.75)
    if reset:
        g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.25)
    g.wheel_n(-120, n, 750, 610, gap=0.03, wait=0.22)
    if snap:
        g.snap(SHOTS / snap)
    g.click(sx, 615, wait=0.75)


def place_at(g, save, tag, ax, ay, cam, ortho, snap=None, cap=None, rec=None):
    p = cs(ax + 1, ay + 1, cam, ortho)
    g.move(p[0], p[1], dur=0.4)
    time.sleep(0.45)
    if cap and rec:
        rec.set_caption(cap)
    if snap:
        g.snap(SHOTS / snap)
    g.click(p[0], p[1], wait=0.45)
    rows = wait_layout(save, lambda r: any(x[0] == tag and x[1] == ax and x[2] == ay for x in r))
    return any(x[0] == tag and x[1] == ax and x[2] == ay for x in rows)


def drag_move(g, save, tag, ax, ay, tx, ty, cam, ortho, offsets=(-55, -30, -80)):
    p = cs(ax + 1, ay + 1, cam, ortho)
    tp = cs(tx + 1, ty + 1, cam, ortho)
    for off in offsets:
        g.click(935, 771, wait=0.6)
        g.drag(p[0], p[1] + off, tp[0], tp[1] + off, dur=1.1, hold=0.15, wait=0.45)
        rows = wait_layout(save, lambda r: any(x[0] == tag and x[1] == tx and x[2] == ty for x in r), timeout=1.6)
        if any(x[0] == tag and x[1] == tx and x[2] == ty for x in rows):
            return True, off
        g.click(1150, 560, button="right", wait=0.35)
    return False, None


def demolish_at(g, save, tag, ax, ay, cam, ortho, offsets=(-30, -55, -20, -45, -70)):
    p = cs(ax + 1, ay + 1, cam, ortho)
    for off in offsets:
        g.click(1053, 828, wait=0.6)
        g.click(p[0], p[1] + off, wait=0.38)
        g.click(p[0], p[1] + off, wait=0.4)
        rows = wait_layout(save, lambda r: not any(x[0] == tag and x[1] == ax and x[2] == ay for x in r), timeout=1.4)
        if not any(x[0] == tag and x[1] == ax and x[2] == ay for x in rows):
            return True, off
        g.click(1150, 560, button="right", wait=0.35)
    return False, None


def run_ops():
    real_before = D.real_hashes()
    seed(SAVE_A, C.LAYOUTS / "street_straight_r60.json", keep_road_only=True)
    cam_arg = (f"{CAM_A[0]:.3f},{CAM_A[1]:.3f}",)
    g = D.Game(SAVE_A, OUT / "recordA.log",
               extra=("-r60cam", cam_arg[0], "-r60ortho", str(ORTHO_A)), fresh=False)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoA", fps=8)
    log = []

    def cap(t):
        rec.set_caption(t)

    def mark(key, ok):
        log.append((key, bool(ok)))
        print("A", key, ok, flush=True)

    rec.start()
    cap("R60 真实 Windows 构建 · 隔离存档 · 真实 OS 鼠标键盘输入（空街起步，预置道路）")
    time.sleep(2.2)
    g.snap(SHOTS / "a0_start.jpg")
    # catalog pages
    cap("商业页签：R60 新商铺与 R56 旧商铺同列（滚轮横向浏览）")
    g.click(1178, 829, wait=1.4)
    g.click(543, 519, wait=0.95)
    g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.25)
    g.wheel_n(-120, 8, 750, 610, gap=0.03, wait=0.3)
    g.snap(SHOTS / "a1_catalog_shops.jpg")
    time.sleep(1.4)
    # 01 seafood at 12,48 with R toggle demo
    cap("选 01 海鲜餐厅（6×6）：预览可离开道路自由摆放；按 R 切换入口朝向")
    g.click(906, 615, wait=0.75)
    p = cs(13, 49, CAM_A, ORTHO_A)
    g.move(p[0], p[1], dur=0.45)
    time.sleep(0.5)
    g.key(0x52, wait=0.45)
    g.snap(SHOTS / "a2_01_r_left.jpg")
    time.sleep(1.2)
    g.key(0x52, wait=0.45)
    g.snap(SHOTS / "a3_01_r_right.jpg")
    g.click(p[0], p[1], wait=0.45)
    rows = wait_layout(SAVE_A, lambda r: any(x[0] == "r60_seafood_restaurant" and x[1] == 12 and x[2] == 48 and x[3] == 0 for x in r))
    mark("01", any(x[0] == "r60_seafood_restaurant" and x[1] == 12 and x[2] == 48 for x in rows))
    g.click(1150, 560, button="right", wait=0.4)
    # 02 ice cream
    pick_card(g, "02", rec=rec, cap="选 02 冰淇淋店（3×3）放在海鲜餐厅旁：支持密集连续排布")
    mark("02", place_at(g, SAVE_A, "r60_ice_cream", 18, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 03 wine bar
    pick_card(g, "03", rec=rec, cap="选 03 葡萄酒馆（5×5）")
    mark("03", place_at(g, SAVE_A, "r60_wine_bar", 21, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 04 dessert
    pick_card(g, "04", rec=rec, cap="选 04 甜品屋（4×4）")
    mark("04", place_at(g, SAVE_A, "r60_dessert_house", 26, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 05 tailor
    pick_card(g, "05", rec=rec, cap="选 05 裁缝铺（4×4）")
    mark("05", place_at(g, SAVE_A, "r60_tailor", 30, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 06 barber
    pick_card(g, "06", rec=rec, cap="选 06 理发店（3×3）")
    mark("06", place_at(g, SAVE_A, "r60_barber", 34, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 07 herbalist
    pick_card(g, "07", rec=rec, cap="选 07 药草店（5×5）")
    mark("07", place_at(g, SAVE_A, "r60_herbalist", 37, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 08 clock shop + continuous duplicate
    pick_card(g, "08", rec=rec, cap="选 08 钟表店（4×4）：钟面朝向为不可逆细节；连续建造同款商铺")
    p8 = cs(43, 49, CAM_A, ORTHO_A)
    g.move(p8[0], p8[1], dur=0.4)
    time.sleep(0.45)
    g.snap(SHOTS / "a4_08_preview.jpg")
    g.click(p8[0], p8[1], wait=0.45)
    rows = wait_layout(SAVE_A, lambda r: any(x[0] == "r60_clock_shop" and x[1] == 42 and x[2] == 48 for x in r))
    mark("08", any(x[0] == "r60_clock_shop" and x[1] == 42 and x[2] == 48 for x in rows))
    cap("连续建造：不重新选卡，直接在同一排再放一座钟表店")
    place_at(g, SAVE_A, "r60_clock_shop", 46, 48, CAM_A, ORTHO_A)
    rows = D.read_layout(SAVE_A) or []
    mark("08dup", sum(1 for x in rows if x[0] == "r60_clock_shop") >= 2)
    g.snap(SHOTS / "a5_dense_row.jpg")
    g.click(1150, 560, button="right", wait=0.4)
    # 09 pottery
    pick_card(g, "09", rec=rec, cap="选 09 陶器工坊（5×5）")
    mark("09", place_at(g, SAVE_A, "r60_pottery", 51, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # 10 carpenter
    pick_card(g, "10", rec=rec, cap="选 10 木匠工坊（6×6）")
    mark("10", place_at(g, SAVE_A, "r60_carpenter", 56, 48, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    # stalls
    cap("装饰页签：四种 2×2 小摊位（烤鱼摊/鲜花推车/柠檬汽水车/蔬菜摊）")
    g.click(1178, 829, wait=1.0)
    g.click(638, 519, wait=0.75)
    g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.25)
    g.wheel_n(-120, 11, 750, 610, gap=0.03, wait=0.3)
    g.snap(SHOTS / "a6_catalog_stalls.jpg")
    time.sleep(1.2)
    g.click(637, 615, wait=0.75)
    mark("15", place_at(g, SAVE_A, "r60_fish_stall", 24, 36, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "14", rec=rec, cap="选 14 鲜花推车（2×2），服务面朝向可 R 切换")
    mark("14", place_at(g, SAVE_A, "r60_flower_cart", 26, 36, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "13", rec=rec, cap="选 13 柠檬汽水车（2×2）")
    mark("13", place_at(g, SAVE_A, "r60_lemonade_cart", 28, 36, CAM_A, ORTHO_A))
    g.click(1150, 560, button="right", wait=0.4)
    pick_card(g, "16", rec=rec, cap="选 16 蔬菜摊（2×2）：零碎草地即可组合成露天集市")
    mark("16", place_at(g, SAVE_A, "r60_vegetable_stall", 30, 36, CAM_A, ORTHO_A))
    cap("露天集市：四种小摊位 2×2 紧密相邻，不占道路、不依赖道路")
    time.sleep(1.2)
    g.snap(SHOTS / "a7_market.jpg")
    g.click(1150, 560, button="right", wait=0.4)
    # move barber
    cap("移动 M：拖动理发店到后排草地，占格随之更新")
    ok, off = drag_move(g, SAVE_A, "r60_barber", 34, 48, 34, 56, CAM_A, ORTHO_A)
    mark("move06", ok)
    g.snap(SHOTS / "a8_moved.jpg")
    time.sleep(0.8)
    g.click(1150, 560, button="right", wait=0.35)
    # demolish lemonade cart by clicking body/wheel
    cap("拆除：点击柠檬汽水车车身/车轮（不透明处）拆除；透明空隙不拦截点击")
    ok, off = demolish_at(g, SAVE_A, "r60_lemonade_cart", 28, 36, CAM_A, ORTHO_A)
    mark("demo13", ok)
    g.snap(SHOTS / "a9_demolished.jpg")
    g.click(1150, 560, button="right", wait=0.35)
    # save
    cap("保存布局：写入隔离存档")
    g.click(1155, 771, wait=1.0)
    g.snap(SHOTS / "a10_saved.jpg")
    time.sleep(1.0)
    saved_a = D.read_layout(SAVE_A) or []
    nA, tA = rec.stop()
    g.close()
    print("videoA frames", nA, round(tA, 1), "layout", len(saved_a), flush=True)
    return {"videoA_frames": nA, "videoA_sec": round(tA, 1), "savedA": len(saved_a), "checks": log, "savedLayout": saved_a}


def run_reload():
    cam_arg = f"{CAM_A[0]:.3f},{CAM_A[1]:.3f}"
    g = D.Game(SAVE_A, OUT / "recordB.log",
               extra=("-r60cam", cam_arg, "-r60ortho", str(ORTHO_A)), fresh=False, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoB", fps=8)
    rec.start()
    rec.set_caption("重启同一隔离存档 → 读取布局：街区与露天集市全部恢复")
    time.sleep(2.2)
    g.click(1247, 771, wait=1.3)
    g.snap(SHOTS / "b1_loaded.jpg")
    time.sleep(1.2)
    rows = D.read_layout(SAVE_A) or []
    loaded = len(rows)
    rec.set_caption("移动 M：拖动甜品屋到后排，再拆除一个摊位并保存")
    ok, off = drag_move(g, SAVE_A, "r60_dessert_house", 26, 48, 26, 56, CAM_A, ORTHO_A)
    g.click(1150, 560, button="right", wait=0.35)
    g.snap(SHOTS / "b2_moved.jpg")
    time.sleep(0.7)
    ok2, off2 = demolish_at(g, SAVE_A, "r60_vegetable_stall", 30, 36, CAM_A, ORTHO_A)
    g.click(1150, 560, button="right", wait=0.35)
    g.snap(SHOTS / "b3_demolished.jpg")
    time.sleep(0.7)
    rec.set_caption("再次保存布局：隔离存档；真实存档哈希前后一致")
    g.click(1155, 771, wait=1.0)
    g.snap(SHOTS / "b4_saved.jpg")
    time.sleep(0.8)
    final_b = D.read_layout(SAVE_A) or []
    nB, tB = rec.stop()
    g.close()
    print("videoB frames", nB, round(tB, 1), "loaded", loaded, "final", len(final_b), flush=True)
    return {"videoB_frames": nB, "videoB_sec": round(tB, 1), "loadedB": loaded, "finalB": len(final_b),
            "move04": ok, "demo16": ok2, "savedB": final_b}


def run_c1():
    seed(SAVE_C1, C.LAYOUTS / "ref_r58_town60_rev.json")
    g = D.Game(SAVE_C1, OUT / "recordC1.log",
               extra=("-r60cam", "2.844,1.5468", "-r60ortho", "6.4824"), fresh=False, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoC1", fps=6)
    rec.start()
    rec.set_caption("R58 修订小镇布局（含旧 R56 商铺、R58 树木）在 R60 构建读取：兼容加载")
    time.sleep(2.0)
    g.click(1247, 771, wait=1.4)
    g.snap(SHOTS / "c1_r58_town_loaded.jpg")
    time.sleep(2.2)
    g.snap(SHOTS / "c1_r58_town_loaded2.jpg")
    rows = D.read_layout(SAVE_C1) or []
    nC, tC = rec.stop()
    g.close()
    print("videoC1 frames", nC, round(tC, 1), "layout", len(rows), flush=True)
    return {"videoC1_frames": nC, "videoC1_sec": round(tC, 1), "layoutC1": len(rows)}


def run_c2():
    seed(SAVE_C2, C.LAYOUTS / "ref_r58_edge_snug.json")
    extra = ("-r60cam", f"{CAM_C2[0]:.3f},{CAM_C2[1]:.3f}", "-r60ortho", str(ORTHO_C2))
    g = D.Game(SAVE_C2, OUT / "recordC2.log", extra=extra, fresh=False, wait=11.5)
    rec = PostRecorder(g.hwnd, g.d, OUT / "videoC2", fps=8)
    rec.start()
    rec.set_caption("R58 合法贴边布局已加载；选 R60 摊位测试东岸分区边界")
    time.sleep(2.2)
    g.snap(SHOTS / "c2_edge_start.jpg")
    # pick lemonade cart
    g.click(1178, 829, wait=1.4)
    g.click(638, 519, wait=0.95)
    g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.25)
    g.wheel_n(-120, 11, 750, 610, gap=0.03, wait=0.25)
    g.click(983, 615, wait=0.75)
    before = len(D.read_layout(SAVE_C2) or [])
    deny_p = cs(72.5, 62.5, CAM_C2, ORTHO_C2)
    g.move(deny_p[0], deny_p[1], dur=0.5)
    time.sleep(0.5)
    rec.set_caption("东岸分区外：红/不可建预览（R58 全格分区拒绝）")
    g.snap(SHOTS / "c2_deny_preview.jpg")
    time.sleep(1.2)
    g.click(deny_p[0], deny_p[1], wait=0.6)
    time.sleep(0.5)
    rows = D.read_layout(SAVE_C2) or []
    deny_ok = len(rows) == before and not any(x[0] == "r60_lemonade_cart" for x in rows)
    g.snap(SHOTS / "c2_denied.jpg")
    # legal edge cell (70,62)
    ok_p = cs(71, 63, CAM_C2, ORTHO_C2)
    g.move(ok_p[0], ok_p[1], dur=0.5)
    time.sleep(0.5)
    rec.set_caption("合法贴边格：绿色预览可放置（不绕过碰撞与分区）")
    g.snap(SHOTS / "c2_legal_preview.jpg")
    time.sleep(1.2)
    g.click(ok_p[0], ok_p[1], wait=0.45)
    rows = wait_layout(SAVE_C2, lambda r: any(x[0] == "r60_lemonade_cart" and x[1] == 70 and x[2] == 62 for x in r))
    legal_ok = any(x[0] == "r60_lemonade_cart" and x[1] == 70 and x[2] == 62 for x in rows)
    g.snap(SHOTS / "c2_legal_placed.jpg")
    rec.set_caption("拆除边界测试摊位，保留原 R58 合法贴边内容")
    time.sleep(1.0)
    demo_ok, off = demolish_at(g, SAVE_C2, "r60_lemonade_cart", 70, 62, CAM_C2, ORTHO_C2)
    g.click(1150, 560, button="right", wait=0.35)
    g.snap(SHOTS / "c2_removed.jpg")
    time.sleep(0.8)
    final_rows = D.read_layout(SAVE_C2) or []
    nD, tD = rec.stop()
    g.close()
    print("videoC2 frames", nD, round(tD, 1), "deny", deny_ok, "legal", legal_ok, "demo", demo_ok, flush=True)
    return {"videoC2_frames": nD, "videoC2_sec": round(tD, 1), "denied": deny_ok, "legalEdge": legal_ok,
            "demolished": demo_ok, "finalC2": len(final_rows)}


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    SHOTS.mkdir(parents=True, exist_ok=True)
    real_before = D.real_hashes()
    meta = {"input": "real OS mouse/keyboard; isolated -savedir; camera override -r60cam/-r60ortho"}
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
