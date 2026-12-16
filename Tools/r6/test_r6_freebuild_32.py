# -*- coding: utf-8 -*-
"""R6 freebuild real-input validation (OS mouse events, isolated save, default -freebuild product path).

Phases:
  r59: 16 R59 residences x 2 orientations = 32 states (matches R59 32/32 baseline)
  r60: 16 R60 commercial assets x 2 orientations = 32 states
Usage: python Tools/r6/test_r6_freebuild_32.py [r59|r60|all]
"""
import hashlib
import json
import math
import os
import shutil
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import r6_window as W

ROOT = Path(__file__).resolve().parents[2]
PROBE = ROOT / '_r6verify' / 'r6_fb_probe_default' / 'freebuild_probe.json'
OUT_ROOT = ROOT / '_r6verify'
REAL_SAVE = Path(r'C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日')
VK_ESCAPE = 0x1B


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else 'missing'


def real_hashes():
    return {f: sha(REAL_SAVE / f) for f in ('savegame.json', 'freebuild_layout.json', 'freebuild_saved.json')}


class Phase:
    def __init__(self, name, phase_ids):
        self.name = name
        self.out = OUT_ROOT / ('fb32_' + name)
        self.save = self.out / 'save'
        self.log = self.out / 'player.log'
        self.shots = self.out / 'shots'
        shutil.rmtree(self.out, ignore_errors=True)
        self.out.mkdir(parents=True)
        self.shots.mkdir(parents=True)
        self.pr = json.load(open(PROBE, encoding='utf-8-sig'))
        self.W = self.pr['width']; self.H = self.pr['height']
        self.cam = self.pr['cam']; self.ppu = self.H / (2.0 * self.cam['size'])
        self.sxk = self.W / self.pr['metaW']; self.syk = self.H / self.pr['metaH']
        self.wx, self.wy = self.cam['x'], self.cam['y']
        lx = (self.wx + 2.0 * self.wy) / math.sqrt(2.0)
        ly = (2.0 * self.wy - self.wx) / math.sqrt(2.0)
        self.cgx = (lx + 4.10) / 0.2
        self.cgy = (ly + 12.422) / 0.2
        self.items = {}
        for cat, c in self.pr['cats'].items():
            for it in c['skinItems']:
                self.items[it['id']] = dict(it, cat=cat, pages=c['pages'])
        self.phase_ids = phase_ids
        self.states = []
        for sid in phase_ids:
            self.states.append((sid, 0))
            self.states.append((sid, 1))
        self.fixed_ui = [(0, self.H - 180, self.W, self.H), (900, 0, self.W, 210), (0, 0, 310, 290)]
        self.bounds = (5, 22, 64, 74)
        self.occ = []
        self.scratch = self.choose(8, 8)
        if self.scratch: self.occ.append((self.scratch[0], self.scratch[1], 8))
        self.movep = self.choose(8, 8)
        if self.movep: self.occ.append((self.movep[0], self.movep[1], 8))
        self.planned = {}
        for sid, st in sorted(self.states, key=lambda s: -(self.items[s[0]]['w'] + self.items[s[0]]['h'])):
            it = self.items[sid]
            b = self.choose(it['w'], it['h'])
            if b:
                self.planned[(sid, st)] = (b[0], b[1])
                self.occ.append((b[0], b[1], max(it['w'], it['h'])))
        self.page_by_cat = {}
        self.cur_cat = None
        self.catalog_open = False
        self.d = None
        self.hwnd = None

    def cs(self, gx, gy):
        lx = -4.10 + 0.2 * gx; ly = -12.422 + 0.2 * gy
        wx = (lx - ly) / math.sqrt(2.0); wy = (lx + ly) / math.sqrt(2.0) * 0.5
        return (self.W / 2.0 + (wx - self.cam['x']) * self.ppu,
                self.H / 2.0 + (wy - self.cam['y']) * self.ppu)

    def inside(self, p, r, m=8):
        return r[0] - m <= p[0] <= r[2] + m and r[1] - m <= p[1] <= r[3] + m

    def safe(self, x, y, w, h):
        m = max(w, h)
        pts = [self.cs(x, y), self.cs(x + m, y), self.cs(x, y + m), self.cs(x + m, y + m)]
        bx = (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))
        if bx[0] < 30 or bx[2] > self.W - 30 or bx[1] < 170 or bx[3] > self.H - 180:
            return False
        ax = self.cs(x + w / 2.0, y + h / 2.0)[0]
        ay = self.cs(x, y)[1]
        conf = (ax + 90 * self.sxk, ay - 90 * 0.72 * self.syk)
        canc = (ax - 90 * self.sxk, ay - 90 * 0.72 * self.syk)
        fpx, fpy = self.cs(x + 0.5, y + 0.5)
        fing = (fpx, fpy - 0.085 * self.H)
        pts2 = [conf, canc, fing, self.cs(x + w / 2.0, y + h / 2.0), self.cs(x + h / 2.0, y + w / 2.0)]
        for p in pts2:
            if not (15 < p[0] < self.W - 15 and 15 < p[1] < self.H - 15):
                return False
            for r in self.fixed_ui:
                if self.inside(p, r, 10):
                    return False
        return True

    def collides(self, x, y, m, occ=None):
        occ = self.occ if occ is None else occ
        return any(not (x + m + 1 <= ox or ox + om + 1 <= x or y + m + 1 <= oy or oy + om + 1 <= y)
                   for ox, oy, om in occ)

    def choose(self, w, h, occ=None):
        occ = self.occ if occ is None else occ
        m = max(w, h)
        gx0, gy0, gx1, gy1 = self.bounds
        best = None
        for y in range(gy0, gy1 - m + 1):
            for x in range(gx0, gx1 - m + 1):
                if self.collides(x, y, m, occ):
                    continue
                if not self.safe(x, y, w, h):
                    continue
                d = (x + m / 2.0 - self.cgx) ** 2 + (y + m / 2.0 - self.cgy) ** 2
                if best is None or d < best[0]:
                    best = (x, y, d)
        return (best[0], best[1]) if best else None

    def layout(self):
        p = self.save / 'freebuild_layout.json'
        for _ in range(3):
            try:
                return json.load(open(p, encoding='utf-8-sig')).get('buildings', [])
            except Exception:
                time.sleep(0.05)
        return []

    def wait_rows(self, pred, timeout=1.6):
        t0 = time.time()
        while True:
            rows = self.layout()
            if pred(rows):
                return rows
            if time.time() - t0 > timeout:
                return rows
            time.sleep(0.08)

    def click(self, x, y, wait=0.5, button='left'):
        self.d.click(int(round(x)), int(round(self.H - 1 - y)), button=button)
        time.sleep(wait)

    def click_probe(self, p, wait=0.5, button='left'):
        self.click(p['x'], p['y'], wait=wait, button=button)

    def snap(self, path, small=False):
        im = W.snap(self.hwnd, str(path))
        if small and im is not None:
            im.resize((768, 432)).save(str(path).replace('.jpg', '_s.jpg'), quality=80)
        return im

    def button_pts(self, x, y, w, h):
        px, py = self.cs(x + 0.5, y + 0.5)
        anchor_x = self.cs(x + w / 2.0, y + h / 2.0)[0]
        anchor_y = self.cs(x, y)[1]
        conf = (anchor_x + 90 * self.sxk, anchor_y - 90 * 0.72 * self.syk)
        canc = (anchor_x - 90 * self.sxk, anchor_y - 90 * 0.72 * self.syk)
        return (px, py - 0.085 * self.H), conf, canc

    def launch(self, fresh):
        if fresh:
            shutil.rmtree(self.save, ignore_errors=True)
        self.save.mkdir(parents=True, exist_ok=True)
        proc, self.hwnd = W.launch(self.save, self.log, width=self.W, height=self.H)
        t0 = time.time()
        while time.time() - t0 < 40:
            if self.log.exists() and '[FreeBuild]' in self.log.read_text(encoding='utf-8', errors='replace'):
                break
            time.sleep(0.25)
        time.sleep(3.0)
        self.d = W.RealDriver(self.hwnd)
        return proc

    def close(self):
        try:
            W.close_player()
        except Exception:
            pass
        time.sleep(0.6)

    def select_card(self, sid, st):
        it = self.items[sid]
        cat, page, slot, w, h = it['cat'], it['page'], it['slot'], it['w'], it['h']
        if not self.catalog_open:
            self.click_probe(self.pr['bounds']['action.build'], wait=0.8)
            self.catalog_open = True
            self.cur_cat = None
        if self.cur_cat != cat:
            self.click_probe(self.pr['tabs'][cat], wait=0.45)
            self.cur_cat = cat
            cur_page = self.page_by_cat.get(cat, 0)
        else:
            cur_page = self.page_by_cat.get(cat, 0)
        vp = self.pr['viewport']
        tries = 0
        while cur_page != page and tries < 12:
            tries += 1
            if cur_page < page:
                self.d.drag(*self.cc(vp['right']), *self.cc(vp['left']), dur=0.32, hold=0.04)
                cur_page += 1
            else:
                self.d.drag(*self.cc(vp['left']), *self.cc(vp['right']), dur=0.32, hold=0.04)
                cur_page -= 1
            time.sleep(0.5)
        self.page_by_cat[cat] = cur_page
        sc = self.pr['cats'][cat]['slotCenters'][slot]
        self.click_probe(sc, wait=0.8)
        self.catalog_open = False
        if st == 1:
            self.click_probe(self.pr['placementBounds']['placement.chip.Chip_rotate'], wait=0.35)

    def cc(self, p):
        return int(round(p['x'])), int(round(self.H - 1 - p['y']))

    def place_at(self, sid, st, x, y, w, h, before_n):
        finger, conf, _ = self.button_pts(x, y, w, h)
        self.click(finger[0], finger[1], wait=0.42)
        self.click(conf[0], conf[1], wait=0.0)
        rows = self.wait_rows(lambda r: len(r) == before_n + 1 and any(
            b.get('buildingName') == sid and b.get('gridX') == x and b.get('gridY') == y and b.get('rotation') == st
            for b in r), timeout=1.5)
        ok = any(b.get('buildingName') == sid and b.get('gridX') == x and b.get('gridY') == y and b.get('rotation') == st
                 for b in rows) and len(rows) == before_n + 1
        return ok, rows

    def run_state(self, idx, sid, st, results):
        it = self.items[sid]
        w, h = it['w'], it['h']
        now = time.time()
        self.select_card(sid, st)
        rec = {'idx': idx, 'id': sid, 'state': st, 'w': w, 'h': h, 'cat': it['cat']}
        # primary placement (with retry on alternate cells)
        origin = self.planned.get((sid, st))
        before_n = len(self.layout())
        placed = False
        rows = []
        for attempt in range(12):
            if origin is None:
                origin = self.choose(w, h)
                if origin is None:
                    break
                self.planned[(sid, st)] = origin
                self.occ.append((origin[0], origin[1], max(w, h)))
            placed, rows = self.place_at(sid, st, origin[0], origin[1], w, h, before_n)
            if placed:
                break
            # remove failed slot and try another cell
            failed = origin
            self.occ = [o for o in self.occ if not (o[0] == failed[0] and o[1] == failed[1])]
            self.planned[(sid, st)] = None
            origin = None
        rec['primary'] = origin
        rec['placed'] = placed
        if not placed:
            rec['rowsAfterPlace'] = rows[-3:]
            self.snap(self.shots / f'{idx:02d}_{sid}_o{st}_FAIL_place.jpg')
            results.append(rec)
            # try to reset via right clicks
            self.click(self.W * 0.5, self.H * 0.5, wait=0.4, button='right')
            self.click(self.W * 0.5, self.H * 0.5, wait=0.4, button='right')
            return
        self.snap(self.shots / f'{idx:02d}_{sid}_o{st}_placed.jpg')
        # continuous placement at scratch
        sx, sy = self.scratch
        before_n = len(self.layout())
        finger, conf, canc = self.button_pts(sx, sy, w, h)
        self.click(finger[0], finger[1], wait=0.42)
        self.click(conf[0], conf[1], wait=0.0)
        rows = self.wait_rows(lambda r: len(r) == before_n + 1 and any(
            b.get('buildingName') == sid and b.get('gridX') == sx and b.get('gridY') == sy and b.get('rotation') == st
            for b in r), timeout=1.5)
        rec['continuous'] = len(rows) == before_n + 1 and any(
            b.get('buildingName') == sid and b.get('gridX') == sx and b.get('gridY') == sy and b.get('rotation') == st
            for b in rows)
        if not rec['continuous']:
            rec['rowsAfterCont'] = rows[-3:]
            self.snap(self.shots / f'{idx:02d}_{sid}_o{st}_FAIL_cont.jpg')
            results.append(rec)
            return
        # cancel placement -> catalog reopens; close catalog
        self.click(canc[0], canc[1], wait=0.75)
        self.click_probe(self.pr['close'], wait=0.55)
        self.catalog_open = False
        # move via detail panel
        mx, my = self.movep
        pick_pts = self.pick_points(sx, sy, w, h, st)
        moved = False
        for pick in pick_pts:
            self.click(pick[0], pick[1], wait=0.7)
            dm = self.pr['detailBounds']['detail.move']
            self.click_probe(dm, wait=0.65)
            tx, ty = self.cs(mx + 0.5, my + 0.5)
            self.click(tx, ty, wait=0.42)
            ax_s = self.cs(mx + w / 2.0, my + h / 2.0)[0]
            ay_s = self.cs(mx, my)[1]
            mconf = (ax_s + 90 * self.sxk, ay_s - 90 * 0.72 * self.syk)
            self.click(mconf[0], mconf[1], wait=0.0)
            rows = self.wait_rows(lambda r: any(
                b.get('buildingName') == sid and b.get('gridX') == mx and b.get('gridY') == my and b.get('rotation') == st
                for b in r), timeout=1.4)
            if any(b.get('buildingName') == sid and b.get('gridX') == mx and b.get('gridY') == my and b.get('rotation') == st
                   for b in rows):
                moved = True
                break
            # reset move attempt via Esc/right click
            self.d.key(VK_ESCAPE); time.sleep(0.35)
            self.click(self.W * 0.5, self.H * 0.65, wait=0.35, button='right')
            self.click(self.W * 0.5, self.H * 0.65, wait=0.35, button='right')
        rec['moved'] = moved
        rec['moveCell'] = [mx, my]
        if not moved:
            self.snap(self.shots / f'{idx:02d}_{sid}_o{st}_FAIL_move.jpg')
            results.append(rec)
            return
        self.snap(self.shots / f'{idx:02d}_{sid}_o{st}_moved.jpg')
        # demolish moved building
        demo = False
        for pick in self.pick_points(mx, my, w, h, st):
            self.click(pick[0], pick[1], wait=0.7)
            dd = self.pr['detailBounds']['detail.demolish']
            self.click_probe(dd, wait=0.6)
            modal_x = self.W / 2.0 + 114.0 * self.sxk
            modal_y = self.H / 2.0 + (-150.0 + 82.0) * self.syk
            self.click(modal_x, modal_y, wait=0.0)
            rows = self.wait_rows(lambda r: not any(
                b.get('buildingName') == sid and b.get('gridX') == mx and b.get('gridY') == my for b in r), timeout=1.5)
            if not any(b.get('buildingName') == sid and b.get('gridX') == mx and b.get('gridY') == my for b in rows):
                demo = True
                break
            self.d.key(VK_ESCAPE); time.sleep(0.35)
            self.click(self.W * 0.5, self.H * 0.65, wait=0.35, button='right')
            self.click(self.W * 0.5, self.H * 0.65, wait=0.35, button='right')
        rec['demolished'] = demo
        if not demo:
            self.snap(self.shots / f'{idx:02d}_{sid}_o{st}_FAIL_demolish.jpg')
        rec['sec'] = round(time.time() - now, 2)
        results.append(rec)
        (self.out / 'progress.json').write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding='utf-8')
        print(f"[{idx+1}/{len(self.states)}] {sid} o{st} placed={placed} cont={rec['continuous']} moved={moved} demo={demo} ({rec['sec']}s)", flush=True)

    def pick_points(self, x, y, w, h, st):
        fw, fh = (h, w) if st == 1 else (w, h)
        m = max(w, h)
        pts = [self.cs(x + fw / 2.0, y + fh / 2.0),
               self.cs(x + w / 2.0, y + h / 2.0),
               self.cs(x + h / 2.0, y + w / 2.0),
               self.cs(x + m / 2.0, y + m / 2.0)]
        out = []
        for p in pts:
            if not any(abs(p[0] - q[0]) < 4 and abs(p[1] - q[1]) < 4 for q in out):
                out.append(p)
        return out

    def run(self):
        real_before = real_hashes()
        proc = self.launch(fresh=True)
        self.snap(self.out / 'start.jpg', small=True)
        results = []
        if not self.scratch or not self.movep:
            print('planner failed reserve', self.scratch, self.movep)
        print(f'phase {self.name} states={len(self.states)} scratch={self.scratch} move={self.movep} planned={len(self.planned)}', flush=True)
        for idx, (sid, st) in enumerate(self.states):
            self.run_state(idx, sid, st, results)
            (self.out / 'progress.json').write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding='utf-8')
        rows = self.layout()
        saved_rows = [(b.get('buildingName'), b.get('gridX'), b.get('gridY'), b.get('rotation')) for b in rows]
        self.snap(self.out / 'final.jpg', small=True)
        self.close()
        # restart and reload
        self.launch(fresh=False)
        self.snap(self.out / 'restart_loaded.jpg', small=True)
        rows2 = self.layout()
        loaded_rows = [(b.get('buildingName'), b.get('gridX'), b.get('gridY'), b.get('rotation')) for b in rows2]
        logtxt = self.log.read_text(encoding='utf-8', errors='replace')
        loaded_n = 0
        for line in logtxt.splitlines():
            if '[FreeBuild] 进入自由建造：' in line:
                try:
                    loaded_n = int(line.split('：')[1].split(' ')[0])
                except Exception:
                    pass
        self.close()
        real_after = real_hashes()
        summary = {
            'phase': self.name,
            'input': 'OS mouse events (SetCursorPos + mouse_event) on foreground game window; no SetForegroundWindow call',
            'build': 'default -freebuild product path (no r59/r60 lab flags, no R5 scenario runner)',
            'camera': self.cam,
            'states': len(results),
            'placed': sum(1 for r in results if r.get('placed')),
            'continuous': sum(1 for r in results if r.get('continuous')),
            'moved': sum(1 for r in results if r.get('moved')),
            'demolished': sum(1 for r in results if r.get('demolished')),
            'savedCount': len(rows),
            'loadedCount': len(rows2),
            'logLoadedCount': loaded_n,
            'loadedMatch': saved_rows == loaded_rows and len(saved_rows) > 0,
            'failed': [r for r in results if not (r.get('placed') and r.get('continuous') and r.get('moved') and r.get('demolished'))],
            'realBefore': real_before, 'realAfter': real_after, 'realUnchanged': real_before == real_after,
            'results': results,
        }
        (self.out / 'summary.json').write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding='utf-8')
        print(json.dumps({k: summary[k] for k in ('phase', 'states', 'placed', 'continuous', 'moved', 'demolished',
                                                   'savedCount', 'loadedCount', 'logLoadedCount', 'loadedMatch', 'realUnchanged')},
                         ensure_ascii=False), flush=True)
        return summary


def main():
    which = sys.argv[1] if len(sys.argv) > 1 else 'all'
    # probe data order is authoritative for ids/categories
    pr = json.load(open(PROBE, encoding='utf-8-sig'))
    ids = []
    for cat in ('residence', 'commerce', 'scenery'):
        for it in pr['cats'][cat]['skinItems']:
            ids.append(it['id'])
    r59_ids = sorted([i for i in ids if i.startswith('r59_')])
    r60_ids = sorted([i for i in ids if i.startswith('r60_')])
    print('ids r59', len(r59_ids), 'r60', len(r60_ids), flush=True)
    summaries = []
    if which in ('r59', 'all'):
        summaries.append(Phase('r59', r59_ids).run())
    if which in ('r60', 'all'):
        summaries.append(Phase('r60', r60_ids).run())
    (OUT_ROOT / 'fb32_summary.json').write_text(json.dumps(summaries, ensure_ascii=False, indent=1), encoding='utf-8')


if __name__ == '__main__':
    main()
