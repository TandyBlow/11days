# -*- coding: utf-8 -*-
"""续跑 test_all16：完成 14/15 两个 o1 状态，并对 32 个主陈列状态做保存/重启/读取比对。"""
import json
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C
import test_all16 as T

OUT = T.OUT
SAVE = OUT / "save"
T.SAVE = SAVE


def main():
    real_before = D.real_hashes()
    results = json.loads((OUT / "result.json").read_text(encoding="utf-8"))
    results = [r for r in results if not (r["num"] in ("14", "15") and r["state"] == 1)]
    g = D.Game(SAVE, OUT / "finish.log", extra=("-r60cam", f"{T.CAM[0]:.3f},{T.CAM[1]:.3f}", "-r60ortho", str(T.ORTHO)),
               fresh=False, wait=11.5)
    rows = T.layout()
    print("resume rows", len(rows), flush=True)
    # 完成 14 o1：暂存副本已在 (28,64)，续做移动/拆除
    grab_cell = T.cs(T.SCRATCH[0] + 1, T.SCRATCH[1] + 1)
    tgt_cell = T.cs(T.SCRATCH_MOVE[0] + 1, T.SCRATCH_MOVE[1] + 1)
    tag14 = C.ASSETS["14"]["tag"]
    has_main = any(x[0] == tag14 and x[1] == 35 and x[2] == 58 and x[3] == 1 for x in rows)
    has_dup = any(x[0] == tag14 and x[1] == T.SCRATCH[0] and x[2] == T.SCRATCH[1] for x in rows)
    moved = False
    if has_dup:
        for off in (-55, -30, -20, -45, -70, -85):
            g.click(935, 771, wait=0.55)
            g.drag(grab_cell[0], grab_cell[1] + off, tgt_cell[0], tgt_cell[1] + off, dur=1.0, hold=0.15, wait=0.35)
            rows = T.wait_for(lambda r: any(x[0] == tag14 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in r), timeout=1.2)
            if any(x[0] == tag14 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in rows):
                moved = True
                break
            g.click(1150, 560, button="right", wait=0.35)
    demo = False
    if moved:
        for off in (-55, -30, -20, -45, -70, -85):
            g.click(1053, 828, wait=0.55)
            g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
            g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
            rows = T.wait_for(lambda r: not any(x[0] == tag14 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in r), timeout=1.2)
            if not any(x[0] == tag14 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in rows):
                demo = True
                break
            g.click(1150, 560, button="right", wait=0.35)
    g.click(1150, 560, button="right", wait=0.4)
    results.append({"num": "14", "tag": tag14, "state": 1, "ax": 35, "ay": 58,
                    "placed": has_main, "continuous": has_dup, "moved": moved, "demolished": demo})
    print("14 o1", has_main, has_dup, moved, demo, flush=True)

    # 状态 32：15 o1 @(38,58)
    num, st, ax, ay = "15", 1, 38, 58
    tag15 = C.ASSETS[num]["tag"]
    T.pick_card(g, num, first=False)
    p = T.cs(ax + 1, ay + 1)
    g.move(p[0], p[1], dur=0.35)
    time.sleep(0.4)
    g.key(0x52, wait=0.35)
    g.snap(T.SHOTS / f"{num}_o{st}_preview.jpg")
    g.click(p[0], p[1], wait=0.5)
    rows = T.wait_for(lambda r: any(x[0] == tag15 and x[1] == ax and x[2] == ay and x[3] == st for x in r))
    placed = any(x[0] == tag15 and x[1] == ax and x[2] == ay and x[3] == st for x in rows)
    g.snap(T.SHOTS / f"{num}_o{st}_placed.jpg")
    sp = T.cs(T.SCRATCH[0] + 1, T.SCRATCH[1] + 1)
    g.move(sp[0], sp[1], dur=0.35)
    time.sleep(0.35)
    g.click(sp[0], sp[1], wait=0.5)
    rows = T.wait_for(lambda r: any(x[0] == tag15 and x[1] == T.SCRATCH[0] and x[2] == T.SCRATCH[1] for x in r))
    cont = any(x[0] == tag15 and x[1] == T.SCRATCH[0] and x[2] == T.SCRATCH[1] for x in rows)
    g.click(1150, 560, button="right", wait=0.45)
    moved = False
    if cont:
        for off in (-55, -30, -20, -45, -70, -85):
            g.click(935, 771, wait=0.55)
            g.drag(sp[0], sp[1] + off, tgt_cell[0], tgt_cell[1] + off, dur=1.0, hold=0.15, wait=0.35)
            rows = T.wait_for(lambda r: any(x[0] == tag15 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in r), timeout=1.2)
            if any(x[0] == tag15 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in rows):
                moved = True
                break
            g.click(1150, 560, button="right", wait=0.35)
    demo = False
    if moved:
        for off in (-55, -30, -20, -45, -70, -85):
            g.click(1053, 828, wait=0.55)
            g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
            g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
            rows = T.wait_for(lambda r: not any(x[0] == tag15 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in r), timeout=1.2)
            if not any(x[0] == tag15 and x[1] == T.SCRATCH_MOVE[0] and x[2] == T.SCRATCH_MOVE[1] for x in rows):
                demo = True
                break
            g.click(1150, 560, button="right", wait=0.35)
    g.click(1150, 560, button="right", wait=0.45)
    results.append({"num": "15", "tag": tag15, "state": 1, "ax": ax, "ay": ay,
                    "placed": placed, "continuous": cont, "moved": moved, "demolished": demo})
    print("15 o1", placed, cont, moved, demo, flush=True)
    (OUT / "result.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    # 保存 -> 退出 -> 重启 -> 读取
    g.snap(T.SHOTS / "final_before_save.jpg")
    g.click(1155, 771, wait=1.0)
    g.snap(T.SHOTS / "final_saved.jpg")
    time.sleep(0.5)
    saved = T.layout()
    saved_file = D.read_layout(SAVE, "freebuild_saved.json")
    g.close()
    time.sleep(0.8)
    g2 = D.Game(SAVE, OUT / "player_restart.log", extra=("-r60cam", f"{T.CAM[0]:.3f},{T.CAM[1]:.3f}", "-r60ortho", str(T.ORTHO)),
                fresh=False, wait=11.5)
    g2.snap(T.SHOTS / "restart_start.jpg")
    g2.click(1247, 771, wait=1.2)
    g2.snap(T.SHOTS / "restart_loaded.jpg")
    time.sleep(0.5)
    loaded = T.layout()
    g2.close()
    real_after = D.real_hashes()
    expected = []
    for st, slots in ((0, T.SLOTS0), (1, T.SLOTS1)):
        for num, ax, ay in slots:
            expected.append((C.ASSETS[num]["tag"], ax, ay, st))
    loaded_set = set(loaded)
    missing = [m for m in expected if m not in loaded_set]
    summary = {
        "input": "real OS mouse/keyboard; isolated -savedir; camera override -r60cam/-r60ortho",
        "states": len(results),
        "placed": sum(1 for r in results if r.get("placed")),
        "continuous": sum(1 for r in results if r.get("continuous")),
        "moved": sum(1 for r in results if r.get("moved")),
        "demolished": sum(1 for r in results if r.get("demolished")),
        "savedCount": len(saved),
        "savedFileCount": len(saved_file) if saved_file is not None else None,
        "loadedCount": len(loaded),
        "loadedMissing": missing[:8],
        "loadedMatch": len(missing) == 0 and len(loaded) == len(expected),
        "realBefore": real_before, "realAfter": real_after, "realUnchanged": real_before == real_after,
    }
    (OUT / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({k: v for k, v in summary.items() if "Before" not in k and "After" not in k}, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
