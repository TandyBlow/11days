# -*- coding: utf-8 -*-
"""R11.6 建筑占地检查器真实键盘操作录制（-r115inspect，隔离存档）。"""
import json, shutil, sys, time
from pathlib import Path
import numpy as np

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
sys.path.insert(0, str(ROOT / "_r11work/r111"))
sys.path.insert(0, str(ROOT / "_r11work"))
import r11drive as R, r111drive as D

OUT = ROOT / "_r116/inspect"
if OUT.exists():
    shutil.rmtree(OUT)
OUT.mkdir(parents=True)
SAVE = ROOT / "_r116/inspect_save"
if SAVE.exists():
    shutil.rmtree(SAVE)
SAVE.mkdir(parents=True)
real_before = R.real_hashes()
g = R.Game(width=1600, height=900, save_dir=SAVE, extra=["-r115inspect"])
shots = []
try:
    time.sleep(3.5)
    g.fg()
    D.set_client_origin(g, 120, 80)
    time.sleep(1.0)

    def shot(name):
        g.fg(); time.sleep(0.35)
        p = OUT / name
        try:
            im = D.screen_capture(g.origin[0], g.origin[1], 1600, 900, str(p), cursor=True)
        except Exception as e:
            im = R.capture(g.hwnd); im.save(p)
            print("fallback capture", e, flush=True)
        a = np.asarray(im.convert("L"))
        print("SHOT", name, im.size, round(float(a.mean()), 1), round(float(a.std()), 1), flush=True)
        shots.append(name)
        return p

    shot("01_initial.png")
    rec = D.start_rec(str(OUT / "inspect_ops.mp4"), g.origin[0], g.origin[1], 1600, 900, fps=15, crf=24)
    time.sleep(0.6)
    g.key(0x09); time.sleep(0.8); shot("02_tab_select.png")
    g.key(0x42); time.sleep(0.7); shot("03_annot_toggle.png")
    g.key(0x4F); time.sleep(0.8); shot("04_original_toggle.png")
    g.key(0x4F); time.sleep(0.5)
    g.key(0x52); time.sleep(0.8); shot("05_rotate.png")
    g.key(0x56); time.sleep(0.8); shot("06_variant.png")
    g.key(0x47); time.sleep(0.6); shot("07_grid_off.png")
    g.key(0x47); time.sleep(0.6)
    g.key(0x46); time.sleep(0.6); shot("08_fit_toggle.png")
    g.key(0x46); time.sleep(0.4)
    g.key(0x33); time.sleep(0.9); shot("09_category_commerce.png")
    g.key(0x09); time.sleep(0.3); g.key(0x09); time.sleep(0.3); g.key(0x09); time.sleep(0.5); shot("10_commerce_select.png")
    g.key(0x51); time.sleep(0.5); g.key(0x45); time.sleep(0.5)
    g.key(0x38); time.sleep(0.9); shot("11_ngplus.png")
    g.key(0x31); time.sleep(0.9); shot("12_category_residence.png")
    g.key(0x09); time.sleep(0.6); shot("13_residence_select.png")
    g.key(0x33); time.sleep(0.8); shot("14_category_commerce2.png")
    g.click(300, 30); time.sleep(0.8); shot("15_click_button.png")
    g.key(0x42); time.sleep(0.6); shot("16_annot_catalog.png")
    g.key(0x42); time.sleep(0.4)
    time.sleep(0.5)
    rc = D.stop_rec(rec)
    print("REC rc", rc, flush=True)
finally:
    try:
        g.close()
    except Exception as e:
        print("close", e)
real_after = R.real_hashes()
log = Path(g.log_path)
excs = []
if log.exists():
    excs = [l for l in log.read_text(encoding="utf-8", errors="replace").splitlines() if "Exception" in l]
res = {"shots": shots, "log_exceptions": excs[:5], "real_unchanged": real_before == real_after,
       "video": str(OUT / "inspect_ops.mp4"), "video_exists": (OUT / "inspect_ops.mp4").exists(),
       "raw_before": real_before, "raw_after": real_after}
json.dump(res, open(OUT / "inspect_real.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("RESULT", json.dumps({k: res[k] for k in ("log_exceptions", "real_unchanged", "video_exists")}, ensure_ascii=False), flush=True)
