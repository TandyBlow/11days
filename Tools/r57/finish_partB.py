# -*- coding: utf-8 -*-
"""R57 Part B: relaunch with existing isolated save, load layout, zoom close-up, finalize metadata."""
import sys, time, json, hashlib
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


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest() if Path(path).exists() else "missing"


def real_hashes():
    return {f.name: sha(f) for f in REAL_SAVE.glob("*.json") if f.name in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}


def read_layout(fname):
    p = SAVE / fname
    d = json.loads(p.read_text(encoding="utf-8"))
    return [(b["buildingName"], b["gridX"], b["gridY"], b.get("rotation")) for b in d.get("buildings", [])]


def launch_fg(logname, tries=3):
    last = None
    for _ in range(tries):
        post_lib.close_all()
        time.sleep(1.0)
        proc, hwnd = post_lib.launch(1536, 864, log_name=str(OUT / logname), args=("-savedir", str(SAVE)))
        time.sleep(11.0)
        d = ri.RealDriver(hwnd)
        t0 = time.time()
        while time.time() - t0 < 6:
            if ri.u.GetForegroundWindow() == hwnd:
                d.ensure_fg()
                return proc, hwnd, d
            time.sleep(0.3)
        last = f"foreground={ri.u.GetForegroundWindow()} game={hwnd}"
        print("retry launch:", last)
    raise RuntimeError(last)


def main():
    real_before = real_hashes()
    print("real now", real_before)
    meta_path = OUT / "interact_meta.json"
    meta = json.loads(meta_path.read_text(encoding="utf-8")) if meta_path.exists() else {}
    meta["input"] = "real OS mouse/keyboard (SetCursorPos + mouse_event + keybd_event), game window verified foreground before each action"
    meta["partA_layout"] = read_layout("freebuild_layout.json")
    meta["partA_saved"] = read_layout("freebuild_saved.json")

    proc, hwnd, d = launch_fg("recordB.log")
    rec = PostRecorder(hwnd, d, OUT / "videoB", fps=8)

    def cap(t):
        rec.set_caption(t)

    def snap(name):
        wc.capture_window_rect(hwnd).save(SHOTS / (name + ".jpg"), quality=90)

    cap("重新启动同一隔离存档 → 读取布局：道路/人行道/十字路口/矮篱转角/旋转花箱/移动后的书店全部恢复")
    rec.start()
    time.sleep(2.0)
    d.click(1268, 774)
    time.sleep(1.8)
    snap("b1_loaded")
    d.move(*NEUTRAL, dur=0.25)
    time.sleep(0.2)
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
    meta["partB_equals_saved"] = meta.get("partA_saved") == meta.get("partB_layout")
    print("real after", real_after, "unchanged", meta["real_unchanged"], "layout_eq", meta["partB_equals_saved"])
    (OUT / "real_save_hash.txt").write_text(
        "before=" + json.dumps(real_before, ensure_ascii=False) + "\nafter=" + json.dumps(real_after, ensure_ascii=False) +
        "\nunchanged=" + str(meta["real_unchanged"]) + "\n", encoding="utf-8")
    meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
