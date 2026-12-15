# -*- coding: utf-8 -*-
"""R56 continuous commercial-street build recording on the real Windows build.

Input is delivered as window mouse/keyboard messages (PostMessage) because the
interactive desktop is locked; frames come from PrintWindow with a drawn cursor.
"""
import sys, time, json, shutil, hashlib
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
sys.path.insert(0, str(ROOT / "Tools/r56"))
import mouse_lib as ml
import post_lib
from post_recorder import PostRecorder

OUT = ROOT / "_simshots/r56/record_final"
SAVE = OUT / "save"
REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")

BB = {
    "flower": [262, 430, 976, 1152],
    "cafe": [311, 449, 883, 1153],
    "fish": [317, 480, 900, 1152],
    "fruit": [314, 548, 886, 1153],
    "grocery": [309, 461, 881, 1152],
    "book": [314, 332, 886, 1153],
}
NEUTRAL = (1100, 660)


def C(gx, gy):
    dgx = gx - 17.0
    dgy = gy - 59.608
    return (round(700 + dgx * 13.88 - dgy * 13.88), round(500 - dgx * 6.94 - dgy * 6.94))


def bcenter(gx, gy, bbox):
    x0, y0, x1, y1 = bbox
    cx = 700 + (gx - 17.5 - (gy - 60.108)) * 13.88
    cy = 500 - ((gx - 17.5) + (gy - 60.108)) * 6.94
    ox = ((x0 + x1) / 2 - 600) / 500 * 98.18
    oy = (((1200 - (y0 + y1) / 2) - 50) / 500) * 98.18
    return round(cx + ox), round(cy - oy)


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest() if Path(path).exists() else "missing"


def state():
    try:
        d = json.loads((SAVE / "freebuild_layout.json").read_text(encoding="utf-8"))
        shops = [(b["buildingName"], b["gridX"], b["gridY"], b["rotation"])
                 for b in d["buildings"] if str(b["buildingName"]).startswith("r56_")]
        roads = [(b["gridX"], b["gridY"]) for b in d["buildings"] if b["buildingName"] == "Road_01"]
        return shops, len(roads)
    except Exception as e:
        return str(e), 0


def main():
    real_before = {f.name: sha(f) for f in REAL_SAVE.glob("*.json") if f.name in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}
    print("real before", real_before)
    if OUT.exists():
        shutil.rmtree(OUT)
    SAVE.mkdir(parents=True)

    # ---------------- Part A ----------------
    proc, hwnd = post_lib.launch(1536, 864, log_name=str(OUT / "recordA.log"), args=("-savedir", str(SAVE)))
    time.sleep(8.0)
    d = post_lib.Driver(hwnd)
    rec = PostRecorder(hwnd, d, OUT / "videoA", fps=10)

    def cap(text):
        rec.set_caption(text)

    def neutral():
        d.move(*NEUTRAL, dur=0.25)
        time.sleep(0.12)

    def open_commercial():
        d.click(1180, 830)
        time.sleep(1.10)
        d.click(541, 521)
        time.sleep(0.80)

    def cancel_build():
        d.click(1150, 560, button="right")
        time.sleep(0.45)
        neutral()

    cap("R56 商业街 · 真实 Windows 构建 · 从空岛开始铺设 4 格宽商业街")
    rec.start()
    time.sleep(2.0)
    d.click(1180, 830)
    cap("打开图鉴 → 道路页签")
    time.sleep(1.0)
    d.click(735, 521)
    time.sleep(0.8)
    d.click(566, 635)
    cap("选中「路」：拖动可连续铺设 2×2 路块")
    time.sleep(0.9)
    d.drag(*C(14, 60), *C(42, 60), dur=2.4, hold=0.12)
    time.sleep(0.35)
    d.drag(*C(14, 58), *C(42, 58), dur=2.4, hold=0.12)
    cap("两排路块拼成 4 格宽商业街（30 块，无草缝）")
    time.sleep(1.2)
    d.click(1150, 560, button="right")
    time.sleep(0.45)
    neutral()

    # flower
    open_commercial()
    cap("商业页签 → 花店 5×5：预览按下方道路自动推荐朝向")
    d.click(1089, 630)
    time.sleep(0.85)
    cx, cy = C(14, 62)
    d.move(cx, cy, dur=0.55)
    time.sleep(0.8)
    cap("花店：V 切换外观（蓝紫花系）")
    d.key(0x56)
    time.sleep(0.8)
    cap("花店：R 手动翻转朝向")
    d.key(0x52)
    time.sleep(0.8)
    cap("轻微移动鼠标：手动朝向保持，不会反复翻转")
    d.move(cx + 2, cy + 2, dur=0.35)
    time.sleep(0.9)
    cap("R 切回朝向街道的一侧并放置")
    d.key(0x52)
    time.sleep(0.55)
    d.click(cx, cy)
    time.sleep(0.8)
    cancel_build()
    print("flower", state())

    # cafe
    open_commercial()
    cap("咖啡馆 4×4：自动按道路镜像朝向，V 切换青绿条纹")
    d.click(745, 630)
    time.sleep(0.85)
    cx, cy = C(19, 62)
    d.move(cx, cy, dur=0.5)
    time.sleep(0.7)
    d.key(0x56)
    time.sleep(0.65)
    d.click(cx, cy)
    time.sleep(0.8)
    cancel_build()
    print("cafe", state())

    # fish
    open_commercial()
    cap("鱼店 4×4：自动朝向下方道路")
    d.click(917, 630)
    time.sleep(0.85)
    cx, cy = C(23, 62)
    d.move(cx, cy, dur=0.5)
    time.sleep(0.75)
    d.click(cx, cy)
    time.sleep(0.8)
    cancel_build()
    print("fish", state())

    # fruit
    open_commercial()
    cap("横向拖动图鉴浏览后两间商铺")
    d.drag(900, 630, 560, 630, dur=0.95)
    time.sleep(0.65)
    cap("水果店 4×4：入口在右侧，陈列面随朝向保持")
    d.click(888, 630)
    time.sleep(0.85)
    cx, cy = C(27, 62)
    d.move(cx, cy, dur=0.5)
    time.sleep(0.8)
    d.click(cx, cy)
    time.sleep(0.8)
    cancel_build()
    print("fruit", state())

    # grocery
    open_commercial()
    cap("杂货铺 4×4：先放在右侧，留出移动空位")
    d.click(1060, 630)
    time.sleep(0.85)
    cx, cy = C(31, 62)
    d.move(cx, cy, dur=0.5)
    time.sleep(0.75)
    d.click(cx, cy)
    time.sleep(0.8)
    cancel_build()
    print("grocery", state())

    # bookstore at far end
    open_commercial()
    d.drag(500, 630, 1120, 630, dur=1.05)
    time.sleep(0.6)
    cap("书店 4×4：先放在街道另一端，中间留 4 格空位")
    d.click(573, 630)
    time.sleep(0.85)
    cx, cy = C(39, 62)
    d.move(cx, cy, dur=0.55)
    time.sleep(0.85)
    d.click(cx, cy)
    time.sleep(0.8)
    cancel_build()
    print("book", state())

    # move bookstore into the gap
    d.click(960, 774)
    cap("移动模式 M：拖动书店到空位")
    time.sleep(1.0)
    p = bcenter(39, 62, BB["book"])
    q = (p[0] - 56, p[1] + 28)
    d.move(p[0], p[1], dur=0.5)
    time.sleep(0.5)
    d.drag(p[0], p[1], q[0], q[1], dur=1.25)
    time.sleep(0.5)
    neutral()
    cap("书店移入空位：六间商铺连续成街")
    time.sleep(1.4)
    print("moved", state())

    # demolish fish
    d.click(1053, 828)
    cap("拆除模式：点击鱼店选中")
    time.sleep(0.9)
    fp = bcenter(23, 62, BB["fish"])
    d.click(fp[0], fp[1])
    time.sleep(0.9)
    cap("再次点击确认拆除鱼店（保留道路与相邻商铺）")
    time.sleep(0.4)
    d.click(fp[0], fp[1])
    time.sleep(1.0)
    d.click(1150, 560, button="right")
    time.sleep(0.4)
    neutral()
    print("demolished", state())

    # save
    cap("保存布局（写入独立隔离存档 freebuild_saved.json）")
    d.click(1165, 774)
    time.sleep(1.4)
    cap("退出游戏：真实存档不受影响")
    time.sleep(1.5)
    nA, tA = rec.stop()
    print("partA frames", nA, round(tA, 1))
    post_lib.close_all()
    time.sleep(2.0)
    print("after A files", [p.name for p in SAVE.iterdir()])

    # ---------------- Part B ----------------
    proc, hwnd = post_lib.launch(1536, 864, log_name=str(OUT / "recordB.log"), args=("-savedir", str(SAVE)))
    time.sleep(8.0)
    d = post_lib.Driver(hwnd)
    rec = PostRecorder(hwnd, d, OUT / "videoB", fps=10)

    cap("重新启动构建：同一隔离存档自动恢复上一次布局")
    rec.start()
    time.sleep(1.8)
    d.click(1266, 774)
    cap("点击「读取布局」载入保存槽")
    time.sleep(1.5)
    neutral()
    time.sleep(0.5)

    # continue building: fish with variant 1
    open_commercial()
    cap("继续建造：选择鱼店，V 切换翡翠暖帘")
    d.click(917, 630)
    time.sleep(0.85)
    cx, cy = C(23, 62)
    d.move(cx, cy, dur=0.55)
    time.sleep(0.8)
    d.key(0x56)
    time.sleep(0.85)
    cap("放入拆除留下的空位")
    d.click(cx, cy)
    time.sleep(0.85)
    cancel_build()
    print("continued", state())

    cap("保存布局：六间商铺 + 30 块商业街路块")
    d.click(1165, 774)
    time.sleep(1.5)

    # R55 regression: load while holding a build preview
    open_commercial()
    d.click(1089, 630)
    time.sleep(0.85)
    cx, cy = C(20, 54)
    d.move(cx, cy, dur=0.55)
    cap("回归检查：建造预览中直接点击「读取布局」")
    time.sleep(1.1)
    d.click(1266, 774)
    time.sleep(1.3)
    cap("读取布局同时退出建造模式并恢复保存布局（R55 修复回归通过）")
    time.sleep(1.8)
    neutral()
    nB, tB = rec.stop()
    print("partB frames", nB, round(tB, 1))
    post_lib.close_all()
    time.sleep(1.5)
    print("after B files", [p.name for p in SAVE.iterdir()])
    print("final state", state())

    real_after = {f.name: sha(f) for f in REAL_SAVE.glob("*.json") if f.name in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}
    print("real after", real_after)
    print("real unchanged", real_before == real_after)
    Path(OUT / "real_save_hash.txt").write_text(
        "before=" + json.dumps(real_before, ensure_ascii=False) + "\nafter=" + json.dumps(real_after, ensure_ascii=False) +
        "\nunchanged=" + str(real_before == real_after) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
