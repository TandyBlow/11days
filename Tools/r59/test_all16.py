# -*- coding: utf-8 -*-
"""16 款 × 2 朝向逐项真实输入复测：选卡→预览→放置→连续建造→移动→拆除→保存→重启→读取。
用法：test_all16.py [states_limit]（隔离存档，仅真实 OS 鼠标键盘）"""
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

CAM = C.cell_corner_world(22, 47)
ORTHO = 8.0

# R59 卡片在住宅页签中的序号（按字母序，1 起）与滚轮格数
CARD_K = {"10": 16, "12": 17, "09": 18, "01": 19, "03": 20, "08": 21, "07": 22,
          "16": 23, "05": 24, "15": 25, "11": 26, "14": 27, "04": 28, "06": 29,
          "02": 30, "13": 31}
for _n, _k in CARD_K.items():
    _c = max(0, min(11, round((_k - 3) * 3 / 8)))
    assert 0 <= _c <= 11, (_n, _c)

SCRATCH = (20, 67)
SCRATCH_MOVE = (28, 67)


def card_x(k, c):
    s = min(c, 12) * 8.0 / 3.0
    return int(round(394.5 + (k - 1 - s) * 173.3))


def card_c(k):
    return max(0, min(11, round((k - 3) * 3 / 8)))


def slot(i):
    r, c = divmod(i, 5)
    return 4 + 8 * c, 19 + 8 * r


def state_list(limit):
    out = []
    for st in (0, 1):
        for num in sorted(C.ASSETS):
            out.append((num, st))
    return [(num, st, *slot(i)) for i, (num, st) in enumerate(out)][:limit]


def cs(gx, gy):
    return D.cell_screen(gx, gy, CAM[0], CAM[1], ortho=ORTHO)


def layout(save):
    return D.read_layout(save) or []


def wait_for(save, pred, timeout=3.0, step=0.15):
    t0 = time.time()
    while time.time() - t0 < timeout:
        rows = layout(save)
        if pred(rows):
            return rows
        time.sleep(step)
    return layout(save)


def pick_card(g, num, first):
    k = CARD_K[num]
    c = card_c(k)
    x = card_x(k, c)
    g.click(1178, 829, wait=1.3 if first else 0.85)
    g.click(353, 519, wait=0.8 if first else 0.5)
    g.wheel_n(120, 14, 750, 610, gap=0.04, wait=0.55)
    if c:
        g.wheel_n(-120, c, 750, 610, gap=0.05, wait=0.4)
    g.click(x, 615, wait=0.7)


def main():
    save = OUT / "save"
    logp = OUT / "player.log"
    g = D.Game(save, logp, extra=("-r59cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r59ortho", str(ORTHO)))
    results = []
    real_before = D.real_hashes()
    first = True
    for idx, (num, st, ax, ay) in enumerate(state_list(LIMIT)):
        tag = C.ASSETS[num]["tag"]
        rec = {"num": num, "tag": tag, "state": st, "ax": ax, "ay": ay, "cardK": CARD_K[num], "cardC": card_c(CARD_K[num])}
        print(f"[{idx+1}] {num} o{st} {tag} @({ax},{ay}) card k={CARD_K[num]} c={rec['cardC']}", flush=True)
        pick_card(g, num, first)
        first = False
        p = cs(ax + 1, ay + 1)
        g.move(p[0], p[1], dur=0.35)
        time.sleep(0.45)
        if st == 1:
            g.key(0x52, wait=0.35)
        g.snap(SHOTS / f"{num}_o{st}_preview.jpg")
        g.click(p[0], p[1], wait=0.5)
        rows = wait_for(save, lambda r: any(x[0] == tag and x[1] == ax and x[2] == ay and x[3] == st for x in r))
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
        # 连续建造：不重新选卡，在暂存槽再放一座同款
        sp = cs(SCRATCH[0] + 1, SCRATCH[1] + 1)
        g.move(sp[0], sp[1], dur=0.35)
        time.sleep(0.4)
        g.click(sp[0], sp[1], wait=0.5)
        rows = wait_for(save, lambda r: sum(1 for x in r if x[0] == tag and x[1] == SCRATCH[0] and x[2] == SCRATCH[1]) == 1)
        cont = any(x[0] == tag and x[1] == SCRATCH[0] and x[2] == SCRATCH[1] for x in rows)
        rec["continuous"] = cont
        g.click(1150, 560, button="right", wait=0.45)
        # 移动暂存副本到 SCRATCH_MOVE
        if cont:
            grab_cell = cs(SCRATCH[0] + 1, SCRATCH[1] + 1)
            tgt_cell = cs(SCRATCH_MOVE[0] + 1, SCRATCH_MOVE[1] + 1)
            moved = False
            for off in (-30, -45, -55, -20, -70, -85):
                g.click(935, 771, wait=0.55)
                g.drag(grab_cell[0], grab_cell[1] + off, tgt_cell[0], tgt_cell[1] + off, dur=1.0, hold=0.15, wait=0.35)
                rows = wait_for(save, lambda r: any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in r), timeout=1.2)
                if any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in rows):
                    moved = True
                    rec["moveOff"] = off
                    break
                g.click(1150, 560, button="right", wait=0.35)
            rec["moved"] = moved
            if not moved:
                rec["moveLast"] = rows[-1] if rows else None
                g.snap(SHOTS / f"{num}_o{st}_FAIL_move.jpg")
            if moved:
                demo = False
                for off in (-30, -45, -55, -20, -70, -85):
                    g.click(1053, 828, wait=0.55)
                    g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
                    g.click(tgt_cell[0], tgt_cell[1] + off, wait=0.38)
                    rows = wait_for(save, lambda r: not any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in r), timeout=1.2)
                    if not any(x[0] == tag and x[1] == SCRATCH_MOVE[0] and x[2] == SCRATCH_MOVE[1] for x in rows):
                        demo = True
                        rec["demoOff"] = off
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
    saved = layout(save)
    saved_file = D.read_layout(save, "freebuild_saved.json")
    g.close()
    time.sleep(0.8)
    g2 = D.Game(save, OUT / "player_restart.log",
                extra=("-r59cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r59ortho", str(ORTHO)),
                fresh=False, wait=11.5)
    g2.snap(SHOTS / "restart_start.jpg")
    g2.click(1247, 771, wait=1.2)
    g2.snap(SHOTS / "restart_loaded.jpg")
    time.sleep(0.4)
    loaded = layout(save)
    g2.close()
    real_after = D.real_hashes()
    main_rows = [(r["tag"], r["ax"], r["ay"], r["state"]) for r in results if r.get("placed")]
    missing = [m for m in main_rows if m not in set(loaded)]
    extra_rows = [m for m in loaded if m not in set(main_rows)]
    summary = {
        "input": "real OS mouse/keyboard; isolated -savedir; camera override -r59cam/-r59ortho",
        "camera": {"camX": CAM[0], "camY": CAM[1], "ortho": ORTHO},
        "states": len(results),
        "placed": sum(1 for r in results if r.get("placed")),
        "continuous": sum(1 for r in results if r.get("continuous")),
        "moved": sum(1 for r in results if r.get("moved")),
        "demolished": sum(1 for r in results if r.get("demolished")),
        "savedCount": len(saved),
        "savedFileCount": len(saved_file) if saved_file is not None else None,
        "loadedCount": len(loaded),
        "loadedMissing": missing[:8],
        "loadedExtra": extra_rows[:8],
        "loadedMatch": len(missing) == 0 and len(loaded) == len(main_rows),
        "realBefore": real_before, "realAfter": real_after, "realUnchanged": real_before == real_after,
    }
    (OUT / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
