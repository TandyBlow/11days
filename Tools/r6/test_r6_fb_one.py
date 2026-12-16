# -*- coding: utf-8 -*-
import json, math, os, shutil, sys, time
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import r6_window as W
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / '_r6verify' / 'fb_one3'
PROBE = ROOT / '_r6verify' / 'r6_fb_probe_default' / 'freebuild_probe.json'

def main():
    shutil.rmtree(OUT, ignore_errors=True); OUT.mkdir(parents=True)
    pr = json.load(open(PROBE, encoding='utf-8-sig'))
    Wd, Hd = pr['width'], pr['height']; cam = pr['cam']; ppu = Hd / (2.0 * cam['size'])
    metaW, metaH = pr['metaW'], pr['metaH']; sxk = Wd / metaW; syk = Hd / metaH
    def cs(gx, gy):
        lx = -4.10 + 0.2 * gx; ly = -12.422 + 0.2 * gy
        wx = (lx - ly) / math.sqrt(2.0); wy = (lx + ly) / math.sqrt(2.0) * 0.5
        return (Wd / 2.0 + (wx - cam['x']) * ppu, Hd / 2.0 + (wy - cam['y']) * ppu)
    def cxy(p): return (int(round(p['x'])), int(round(Hd - 1 - p['y'])))
    save = OUT / 'save'; log = OUT / 'player.log'
    proc, hwnd = W.launch(save, log, width=Wd, height=Hd)
    t0 = time.time()
    while time.time() - t0 < 35:
        if log.exists() and '[FreeBuild]' in log.read_text(encoding='utf-8', errors='replace'): break
        time.sleep(0.25)
    time.sleep(3.0); d = W.RealDriver(hwnd)
    def snap(n):
        im = W.snap(hwnd, OUT / (n + '.jpg'))
        if im: im.resize((900, 506)).save(OUT / (n + '_s.jpg'), quality=80)
    def layout():
        p = save / 'freebuild_layout.json'
        try: return json.load(open(p, encoding='utf-8')).get('buildings', [])
        except Exception: return []
    def click(x, y, wait=0.55, button='left'):
        d.click(int(round(x)), int(round(Hd - 1 - y)), button=button); time.sleep(wait)
    def act(ax, ay, w, h):
        px, py = cs(ax + 0.5, ay + 0.5)
        ax_s = cs(ax + w / 2.0, ay + h / 2.0)[0]
        ay_s = cs(ax, ay)[1]
        conf = (ax_s + 90 * sxk, ay_s - 90 * 0.72 * syk)
        canc = (ax_s - 90 * sxk, ay_s - 90 * 0.72 * syk)
        return (px, py - 0.085 * Hd), conf, canc
    snap('00_start')
    click(pr['bounds']['action.build']['x'], pr['bounds']['action.build']['y'], 0.9)
    click(pr['tabs']['residence']['x'], pr['tabs']['residence']['y'], 0.5)
    vp = pr['viewport']
    for i in range(4):
        d.drag(*cxy(vp['right']), *cxy(vp['left']), dur=0.35, hold=0.04); time.sleep(0.5)
    click(pr['cats']['residence']['slotCenters'][4]['x'], pr['cats']['residence']['slotCenters'][4]['y'], 0.9)
    w = h = 3
    # primary place
    finger, conf, canc = act(34, 50, w, h)
    click(finger[0], finger[1], 0.5); snap('01_preview1')
    click(conf[0], conf[1], 0.9); snap('02_placed1')
    print('after primary', layout())
    # continuous second
    finger, conf, canc = act(22, 32, w, h)
    click(finger[0], finger[1], 0.5); click(conf[0], conf[1], 0.9); snap('03_placed2')
    print('after cont', layout())
    # cancel to catalog
    click(canc[0], canc[1], 0.8); snap('04_catalog')
    click(pr['close']['x'], pr['close']['y'], 0.6); snap('05_normal')
    # click scratch building to open detail
    bx, by = cs(23.5, 33.5)
    click(bx, by, 0.8); snap('06_detail')
    dm = pr['detailBounds']['detail.move']
    click(dm['x'], dm['y'], 0.8); snap('07_move_mode')
    # click move target (30,36) center
    tx, ty = 30, 36
    mx, my = cs(tx + 0.5, ty + 0.5)
    click(mx, my, 0.5); snap('08_carry')
    ax_s = cs(tx + w / 2.0, ty + h / 2.0)[0]; ay_s = cs(tx, ty)[1]
    mc = (ax_s + 90 * sxk, ay_s - 90 * 0.72 * syk)
    click(mc[0], mc[1], 0.9); snap('09_moved')
    print('after move', layout())
    # demolish moved building
    bx, by = cs(tx + 1.5, ty + 1.5)
    click(bx, by, 0.8); snap('10_detail2')
    dd = pr['detailBounds']['detail.demolish']
    click(dd['x'], dd['y'], 0.7); snap('11_modal')
    # modal confirm
    mx = Wd / 2.0 + 114.0 * sxk; my = Hd / 2.0 + (-150.0 + 82.0) * syk
    click(mx, my, 0.9); snap('12_demolished')
    print('after demolish', layout())
    W.close_player(); time.sleep(0.4)

if __name__ == '__main__':
    main()
