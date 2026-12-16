# -*- coding: utf-8 -*-
"""Live-mode real-cursor occlusion fade recording for R58 trees."""
import sys, time, subprocess, json
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, 'Tools/r58'); sys.path.insert(0, 'Tools/r57')
import mouse_r58 as m, win_cap as wc, real_input as ri
from post_recorder import PostRecorder

ROOT = Path(r'D:/others/TapTapGameJam/11days_r58')
OUT = ROOT / '_simshots/r58/record/final/occlusion'
OUT.mkdir(parents=True, exist_ok=True)
SAVE = OUT / 'save'
LAYOUT = ROOT / '_simshots/r58/layouts_gen/r58_multi_tree_mix.json'
W, H = 1536, 864
CAM = (4.2, 1.3, 1.5)

def scr(wx, wy):
    s = H / (2 * CAM[2])
    return int(round(W/2 + (wx - CAM[0]) * s)), int(round(H/2 - (wy - CAM[1]) * s))

def main():
    SAVE.mkdir(parents=True, exist_ok=True)
    u = m.user32; orig = u.GetForegroundWindow()
    cmd = [m.exe_path(), '-freebuild', '-r58', '-savedir', str(SAVE.resolve()), '-r58layout', str(LAYOUT.resolve()),
           '-r58cam', f'{CAM[0]},{CAM[1]}', '-r58ortho', str(CAM[2]),
           '-screen-width', str(W), '-screen-height', str(H), '-screen-fullscreen', '0',
           '-logFile', str((OUT/'occ.log').resolve())]
    proc = subprocess.Popen(cmd, cwd=str(m.BUILD))
    hwnd = None; t0 = time.time()
    while time.time() - t0 < 45:
        w = m.find_windows()
        if w and m.client_size(w[0][0]) == (W, H):
            hwnd = w[0][0]; break
        time.sleep(0.3)
    print('hwnd', hwnd)
    time.sleep(14.0)
    d = ri.RealDriver(hwnd); d.ensure_fg()
    rec = PostRecorder(hwnd, d, OUT/'video_occ', fps=8)
    rec.start()
    rec.set_caption('树冠遮挡淡出：真实鼠标移动到树冠后面的建筑')
    d.move(80, 760, dur=0.3); time.sleep(1.0)
    base = wc.capture_window_rect(hwnd).convert('RGB'); base.save(OUT/'occ_0_base.png')
    a0 = np.asarray(base).astype(int)
    pts = {
        'jacaranda_house': (4.2, 1.9),
        'house_mid': (4.1, 1.7),
        'house_left': (3.65, 1.65),
        'house_right': (4.65, 1.75),
        'oak_front': (4.1, 1.0),
        'pink_front': (4.35, 1.0),
    }
    meta = {'points': {}}
    best = None
    for k, (wx, wy) in pts.items():
        sx, sy = scr(wx, wy)
        d.move(sx, sy, dur=0.4)
        time.sleep(1.1)
        im = wc.capture_window_rect(hwnd).convert('RGB')
        im.save(OUT / ('occ_' + k + '.png'))
        a = np.asarray(im).astype(int)
        diff = int((np.abs(a - a0).sum(2) > 40).sum())
        meta['points'][k] = {'world': [wx, wy], 'screen': [sx, sy], 'changedPx': diff}
        print(k, sx, sy, 'changed', diff)
        if best is None or diff > best[1]:
            best = (k, diff)
    d.move(80, 760, dur=0.35); time.sleep(1.2)
    im = wc.capture_window_rect(hwnd).convert('RGB'); im.save(OUT/'occ_9_release.png')
    a = np.asarray(im).astype(int)
    meta['release'] = {'changedPx': int((np.abs(a - a0).sum(2) > 40).sum())}
    print('release changed', meta['release']['changedPx'])
    n, dur = rec.stop()
    meta['frames'] = n; meta['seconds'] = round(dur, 1); meta['best'] = best[0] if best else None
    json.dump(meta, open(OUT/'occ_meta.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    m.close_r58()
    try: u.SetForegroundWindow(orig)
    except Exception: pass

if __name__ == '__main__':
    main()
