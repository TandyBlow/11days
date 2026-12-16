# -*- coding: utf-8 -*-
import sys, time, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_verify_sel"
OUT.mkdir(parents=True, exist_ok=True)
cam_w = C.cell_corner_world(40, 45)
g = D.Game(OUT / "save", OUT / "player.log",
           extra=("-r60cam", f"{cam_w[0]:.3f},{cam_w[1]:.3f}", "-r60ortho", "5.0"))

# (num, expected tag, tab_x, wheel_n, slot_x, anchor_x, anchor_y)
RECIPES = [
    ("01", "r60_seafood_restaurant", 543, 8, 906, 24, 30),
    ("02", "r60_ice_cream", 543, 8, 387, 33, 30),
    ("03", "r60_wine_bar", 543, 10, 783, 42, 30),
    ("04", "r60_dessert_house", 543, 5, 1005, 51, 30),
    ("05", "r60_tailor", 543, 10, 610, 24, 38),
    ("06", "r60_barber", 543, 5, 486, 33, 38),
    ("07", "r60_herbalist", 543, 5, 1140, 42, 38),
    ("08", "r60_clock_shop", 543, 5, 832, 51, 38),
    ("09", "r60_pottery", 543, 8, 733, 24, 46),
    ("10", "r60_carpenter", 543, 5, 659, 33, 46),
    ("11", "r60_instrument_shop", 543, 8, 562, 42, 46),
    ("12", "r60_shell_souvenir", 543, 8, 1079, 51, 46),
    ("13", "r60_lemonade_cart", 638, 11, 983, 24, 54),
    ("14", "r60_flower_cart", 638, 11, 810, 33, 54),
    ("15", "r60_fish_stall", 638, 11, 637, 42, 54),
    ("16", "r60_vegetable_stall", 638, 11, 1140, 51, 54),
]

res = []
for num, exp, tab, n, slot, ax, ay in RECIPES:
    g.click(1178, 829, wait=0.9)
    g.click(tab, 519, wait=0.7)
    g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.3)
    g.wheel_n(-120, n, 750, 610, gap=0.03, wait=0.25)
    g.click(slot, 615, wait=0.7)
    p = D.cell_screen(ax + 1, ay + 1, cam_w[0], cam_w[1], ortho=5.0)
    g.move(p[0], p[1], dur=0.35)
    time.sleep(0.4)
    g.click(p[0], p[1], wait=0.7)
    rows = D.read_layout(g.save) or []
    last = rows[-1] if rows else None
    ok = bool(last and last[0] == exp and last[1] == ax and last[2] == ay)
    res.append((num, exp, last, ok))
    print(num, exp, "->", last, "OK" if ok else "MISMATCH", flush=True)
    if not ok:
        g.snap(OUT / f"fail_{num}.jpg")
    g.click(1150, 560, button="right", wait=0.45)
g.snap(OUT / "final.jpg")
g.close()
(OUT / "result.json").write_text(json.dumps(res, ensure_ascii=False, indent=1), encoding="utf-8")
print("ok", sum(1 for r in res if r[3]), "/", len(res))
