# -*- coding: utf-8 -*-
"""R11.6 probe: continue showcase seed, open catalog, screenshot tabs (real mouse)."""
import json, shutil, sys, time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
sys.path.insert(0, str(ROOT / "_r11work/r111"))
sys.path.insert(0, str(ROOT / "_r11work"))
import r11drive as R, r111drive as D, r11lib as L
from common_r111 import continue_game, menu_click, old_tab_centers, old_card_center

OUT = ROOT / "_r116/realops/probe"
OUT.mkdir(parents=True, exist_ok=True)
SEED = ROOT / "_r116/seeds/showcase"
SAVE = ROOT / "_r116/realops/probe_save"
if SAVE.exists():
    shutil.rmtree(SAVE)
SAVE.mkdir(parents=True)
for f in ("savegame.json", "savegame.json.bak", "ngplus.unlocked"):
    if (SEED / f).exists():
        shutil.copy2(SEED / f, SAVE / f)
before = R.real_hashes()
W, H = 1600, 900
g = R.Game(W, H, save_dir=SAVE, log_name="player.log")
try:
    print("save0", json.dumps(L.read_save(SAVE), ensure_ascii=False)[:400], flush=True)
    assert g.wait_menu(45), "menu timeout"
    time.sleep(3.2); g.fg()
    D.set_client_origin(g, 121, 98); time.sleep(0.3); g.fg()
    ok = continue_game(g, W, H, timeout=40)
    print("continue", ok, flush=True)
    time.sleep(1.0); g.fg()
    D.snap_print(g, "probe_00_ingame.png")
    bx, by = D.build_btn_xy(W, H)
    g.click(bx, by, hold=0.1, pre=0.3, wait=1.6)
    D.snap_print(g, "probe_01_catalog.png")
    tabs = old_tab_centers(W, H)
    for c in range(6):
        g.click(tabs[c][0], tabs[c][1], hold=0.09, pre=0.25, wait=1.0)
        D.snap_print(g, "probe_tab%d.png" % c)
    print("tabs", tabs, "cards", [old_card_center(W, H, i) for i in range(5)], flush=True)
    print("log tail", g.log_tail(6), flush=True)
finally:
    g.close()
print("real_unchanged", before == R.real_hashes(), flush=True)
