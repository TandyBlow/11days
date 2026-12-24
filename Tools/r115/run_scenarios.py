# -*- coding: utf-8 -*-
"""Run R11.5 Release-player scenario suite with save protection and isolated desktop."""
import ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
EXE = ROOT / 'Builds/Windows_Unity6/第十一日.exe'
REAL_SAVE = Path(os.path.expanduser(r'~\AppData\LocalLow\玉振翼工作室\第十一日'))
OUTROOT = ROOT / '_r115/runs'

def sha(p):
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''):
            h.update(b)
    return h.hexdigest()

def real_hashes():
    out = {}
    if REAL_SAVE.exists():
        for p in sorted(REAL_SAVE.glob('*')):
            if p.is_file():
                out[p.name] = {'sha256': sha(p), 'mtime': p.stat().st_mtime}
    return out

def main():
    spec_path = Path(sys.argv[1])
    specs = json.load(open(spec_path, encoding='utf-8'))
    OUTROOT.mkdir(parents=True, exist_ok=True)
    only = set(sys.argv[2:])
    results = []
    for sp in specs:
        name = sp['name']
        if only and name not in only:
            continue
        out = OUTROOT / name
        if out.exists(): shutil.rmtree(out)
        out.mkdir(parents=True)
        save = ROOT / '_r115/saves' / (sp.get('save_name', name + '_save'))
        if sp.get('keep_save'):
            save.mkdir(parents=True, exist_ok=True)
        else:
            if save.exists(): shutil.rmtree(save)
            save.mkdir(parents=True)
        seed = sp.get('seed')
        if seed:
            src = ROOT / seed
            for f in ['savegame.json', 'savegame.json.bak', 'ngplus.unlocked', 'freebuild_layout.json']:
                if (src / f).exists(): shutil.copy2(src / f, save / f)
        if sp.get('unlock_ngplus'): (save / 'ngplus.unlocked').write_text('1')
        args = [str(EXE), '-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '900',
                '-r5scenario', sp['scenario'], '-r5out', str(out), '-savedir', str(save),
                '-logFile', str(out / 'player.log')] + sp.get('args', [])
        rb = real_hashes()
        t0 = time.time()
        try:
            p = subprocess.run(args, cwd=str(EXE.parent), timeout=sp.get('timeout', 600),
                               stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            rc = p.returncode
        except subprocess.TimeoutExpired:
            rc = -9
        sec = round(time.time() - t0, 1)
        ra = real_hashes()
        res = None
        for f in out.glob('result_*.json'):
            try:
                res = json.load(open(f, encoding='utf-8-sig'))
            except Exception:
                pass
        if res is None:
            res = {'pass': 0, 'fail': 0, 'fails': []}
            # parse fallback from result json in out root
            for f in out.glob('*.json'):
                if f.name.startswith('result'):
                    try: res = json.load(open(f, encoding='utf-8-sig'))
                    except Exception: pass
        rec = {'scenario': sp['scenario'], 'exe': str(EXE), 'args': args, 'rc': rc, 'seconds': sec,
               'out': str(out), 'save': str(save), 'result': {k: res.get(k) for k in ('pass', 'fail', 'elapsed_seconds')},
               'fails': res.get('fails', []), 'real_before': rb, 'real_after': ra, 'real_unchanged': rb == ra,
               'time': time.strftime('%Y-%m-%d %H:%M:%S')}
        json.dump(rec, open(out / '_run.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        results.append(rec)
        print(f"[{name}] rc={rc} pass={rec['result'].get('pass')} fail={rec['result'].get('fail')} sec={sec} real_unchanged={rec['real_unchanged']} fails={rec['fails'][:2]}", flush=True)
    json.dump(results, open(OUTROOT / '_all.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

if __name__ == '__main__':
    main()
