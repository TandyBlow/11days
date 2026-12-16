# -*- coding: utf-8 -*-
"""16 款 × 2 朝向逐项真实输入复测：选卡→预览→放置→连续建造→移动→拆除→保存→重启→读取。
用法：test_all16.py [states_limit]  （隔离存档，仅真实 OS 鼠标键盘）"""
import json
import sys
import time
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "test_all16"
OUT.mkdir(parents=True, exist_ok=True)
SHOTS = OUT / "shots"
SHOTS.mkdir(parents=True, exist_ok=True)
LIMIT = int(sys.argv[1]) if len(sys.argv) > 1 else 32

CAM = C.cell_corner_world(40, 45)
ORTHO = 5.0

# 资产编号 -> (选卡页签x, 滚轮格数, 卡片x)
PICK = {
    "01": (543, 8, 906), "02": (543, 8, 387), "03": (543, 10, 783), "04": (543, 5, 1005),
    "05": (543, 10, 610), "06": (543, 5, 486), "07": (543, 5, 1140), "08": (543, 5, 832),
    "09": (543, 8, 733), "10": (543, 5, 659), "11": (543, 8, 562), "12": (543, 8, 1079),
    "13": (638, 11, 983), "14": (638, 11, 810), "15": (638, 11, 637), "16": (638, 11, 1140),
}

# 主陈列槽（set 0/1 各 6 行带），(编号, 锚点x, 锚点y)
SLOTS0 = [
    ("01", 24, 30), ("10", 31, 30), ("07", 38, 30), ("09", 44, 30), ("03", 50, 30),
    ("04", 24, 37), ("05", 29, 37), ("08", 34, 37), ("11", 39, 37), ("12", 44, 37), ("16", 49, 37),
    ("02", 24, 42), ("06", 28, 42), ("13", 32, 42), ("14", 35, 42), ("15", 38, 42),
]
SLOTS1 = [
    ("01", 24, 46), ("10", 31, 46), ("07", 38, 46), ("09", 44, 46), ("03", 50, 46),
    ("04", 24, 53), ("05", 29, 53), ("08", 34, 53), ("11", 39, 53), ("12", 44, 53), ("16", 49, 53),
    ("02", 24, 58), ("06", 28, 58), ("13", 32, 58), ("14", 35, 58), ("15", 38, 58),
]
SCRATCH = (28, 64)
SCRATCH_MOVE = (34, 64)


def cs(gx, gy):
    return D.cell_screen(gx, gy, CAM[0], CAM[1], ortho=ORTHO)


def layout():
    return D.read_layout(SAVE) or []


def wait_for(pred, timeout=3.0, step=0.15):
    t0 = time.time()
    while time.time() - t0 < timeout:
        rows = layout()
        if pred(rows):
            return rows
        time.sleep(step)
    return layout()


def state_list(limit):
    out = []
    for st, slots in ((0, SLOTS0), (1, SLOTS1)):
        for num, ax, ay in slots:
            out.append((num, st, ax, ay))
    return out[:limit]


def pick_card(g, num, first):
    tab, n, slot = PICK[num]
    g.click(1178, 829, wait=1.4 if first else 0.9)
    g.click(tab, 519, wait=0.9 if first else 0.7)
    g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.3)
    g.wheel_n(-120, n, 750, 610, gap=0.03, wait=0.25)
    g.click(slot, 615, wait=0.75)


def main():
    global SAVE
    global_out = OUT
    SAVE = OUT / "save"
    logp = OUT / "player.log"
    g = D.Game(SAVE, logp, extra=("-r60cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r60ortho", str(ORTHO)))
    results = []
    real_before = D.real_hashes()
    first = True
    for idx, (num, st, ax, ay) in enumerate(state_list(LIMIT)):
        tag = C.ASSETS[num]["tag"]
        rec = {"num": num, "tag": tag, "state": st, "ax": ax, "ay": ay}
        print(f"[{idx+1}] {num} o{st} {tag} @({ax},{ay})", flush=True)
        pick_card(g, num, first)
        first = False
        p = cs(ax + 1, ay + 1)
        g.move(p[0], p[1], dur=0.35)
        time.sleep(0.4)
        if st == 1:
            g.key(0x52, wait=0.35)
        g.snap(SHOTS / f"{num}_o{st}_preview.jpg")
        g.click(p[0], p[1], wait=0.5)
        rows = wait_for(lambda r: any(x[0] == tag and x[1] == ax and x[2] == ay and x[3] == st for x in r))
        hit = any(x[0] == tag and x[1] == ax and x[2] == ay and x[3] == st for x in rows)
        rec["placed"] = hit
        if not hit:
            rec["last"] = rows[-1] if rows else None
            g.snap(SHOTS / f"{num}_o{st}_FAIL_place.jpg")
            print("  FAIL place", rows[-1] if rows else None, flush=True)
            results.append(rec)
            (OUT / "result.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
            g.click(1150, 560, button="right", wait=0.45)
            continue
        g.snap(SHOTS / f"{num}_o{st}_placed.jpg")
        # 连续建造：不重新选卡，直接在暂存区再放一座
        sp = cs(SCRATCH[0] + 1, SCRATCH[1] + 1)
        g.move(sp[0], sp[1], dur=0.35)
        time.sleep(0.35)
        g.click(sp[0], sp[1], wait=0.5)
        rows = wait_for(lambda r: sum(1 for x in r if x[0] == tag and x[1] == SCRATCH[0] and x[2] == SCRATCH[1]) == 1)
        cont = any(x[0] == tag and x[1] == SCRATCH[0] and x[2] == SCRATCH[1] for x in rows)
        rec["continuous"] = cont
        g.click(1150, 560, button="right", wait=0.45)
        # 移动暂存副本到右侧 (SCRATCH_MOVE)，按遮挡/透明多试几个抓取点
        if cont:
            grab_cell = cs(SCRATCH[0] + 1, SCRATCH[1] + 1)
            tgt_cell = cs(SCRATCH_MOVE[0] + 1, SCRATCH_MOVE[1] + 1)
            moved = False
            for off in (-55, -30, -20, -45, -70, -85):
                g.click(935, 771, wait=0.55)
                g.drag(grab_cell[0], grab_cell[1] + off, tgt_cell[0], tgt_cell[1] + off, dur=1.0, hold=0.15, wait=0.35)
                rows = wait_for(lambda r: any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in r), timeout=1.2)
                if any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in rows):
                    moved = True
                    break
                g.click(1150, 560, button="right", wait=0.35)
            rec["moved"] = moved
            if not moved:
                rec["moveLast"] = rows[-1] if rows else None
                g.snap(SHOTS / f"{num}_o{st}_FAIL_move.jpg")
            # 拆除移动后的暂存副本
            if moved:
                demo = False
                for off in (-55, -30, -20, -45, -70, -85):
                    g.click(1053, 828, wait=0.55)
                    g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
                    g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
                    rows = wait_for(lambda r: not any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in r), timeout=1.2)
                    if not any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in rows):
                        demo = True
                        break
                    g.click(1150, 560, button="right", wait=0.35)
                rec["demolished"] = demo
                if not demo:
                    g.snap(SHOTS / f"{num}_o{st}_FAIL_demolish.jpg")
        g.click(1150, 560, button="right", wait=0.45)
        if idx % 4 == 0:
            print("  ", {k: rec.get(k) for k in ("placed", "continuous", "moved", "demolished")}, flush=True)
        results.append(rec)
        (OUT / "result.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    # 保存 → 退出 → 重启 → 读取
    g.click(1150, 560, button="right", wait=0.3)
    g.snap(SHOTS / "final_before_save.jpg")
    g.click(1155, 771, wait=1.0)
    g.snap(SHOTS / "final_saved.jpg")
    saved = layout()
    saved_file = D.read_layout(SAVE, "freebuild_saved.json")
    g.close()
    time.sleep(0.8)
    g2 = D.Game(SAVE, OUT / "player_restart.log", extra=("-r60cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r60ortho", str(ORTHO)),
                fresh=False, wait=11.5)
    g2.snap(SHOTS / "restart_start.jpg")
    g2.click(1247, 771, wait=1.2)
    g2.snap(SHOTS / "restart_loaded.jpg")
    time.sleep(0.4)
    loaded = layout()
    g2.close()
    real_after = D.real_hashes()
    main_rows = [(r["tag"], r["ax"], r["ay"], r["state"]) for r in results if r.get("placed")]
    loaded_set = set(loaded)
    missing = [m for m in main_rows if m not in loaded_set]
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
        "loadedMatch": len(missing) == 0 and len(loaded) == len(main_rows),
        "realBefore": real_before, "realAfter": real_after, "realUnchanged": real_before == real_after,
    }
    (OUT / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
