# -*- coding: utf-8 -*-
"""R11.6 Release-player scenario driver: isolated saves, real-save hash guard."""
import hashlib, json, os, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
EXES = {
    'new': ROOT / 'Builds/Windows_Unity6/第十一日.exe',
    'r115': ROOT / 'Builds/Windows_Unity6_R115/第十一日.exe',
    'r116': ROOT / 'Builds/Windows_Unity6_R116_backup/第十一日.exe',
}
REAL_SAVE = Path(os.path.expanduser(r'~\AppData\LocalLow\玉振翼工作室\第十一日'))
OUTROOT = ROOT / '_r1161/runs'
SAVES = ROOT / '_r1161/saves'
SEEDS = ROOT / '_r1161/seeds'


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
                out[p.name] = {'sha256': sha(p), 'size': p.stat().st_size, 'mtime': p.stat().st_mtime}
    return out


def main():
    spec_path = Path(sys.argv[1])
    specs = json.load(open(spec_path, encoding='utf-8'))
    OUTROOT.mkdir(parents=True, exist_ok=True)
    SAVES.mkdir(parents=True, exist_ok=True)
    only = set(sys.argv[2:])
    results_path = OUTROOT / '_all.json'
    results = json.load(open(results_path, encoding='utf-8')) if results_path.exists() else []
    results = [r for r in results if r.get('name') not in only]
    for sp in specs:
        name = sp['name']
        if only and name not in only:
            continue
        out = OUTROOT / name
        if out.exists():
            shutil.rmtree(out)
        out.mkdir(parents=True)
        save = SAVES / sp.get('save_name', name + '_save')
        if sp.get('keep_save'):
            save.mkdir(parents=True, exist_ok=True)
        else:
            if save.exists():
                shutil.rmtree(save)
            save.mkdir(parents=True)
        seed = sp.get('seed')
        if seed:
            src = ROOT / seed
            for f in ['savegame.json', 'savegame.json.bak', 'ngplus.unlocked', 'freebuild_layout.json']:
                if (src / f).exists():
                    shutil.copy2(src / f, save / f)
        if sp.get('unlock_ngplus'):
            (save / 'ngplus.unlocked').write_text('1')
        exe = EXES[sp.get('exe', 'new')]
        w = sp.get('width', 1600)
        h = sp.get('height', 900)
        args = [str(exe), '-screen-fullscreen', '0', '-screen-width', str(w), '-screen-height', str(h),
                '-r5scenario', sp['scenario'], '-r5out', str(out), '-savedir', str(save),
                '-logFile', str(out / 'player.log')] + sp.get('args', [])
        if sp.get('plan'):
            plan_path = out / 'plan.json'
            json.dump(sp['plan'], open(plan_path, 'w', encoding='utf-8'), ensure_ascii=False)
            args += ['-r7plan', str(plan_path)]
        rb = real_hashes()
        t0 = time.time()
        try:
            p = subprocess.run(args, cwd=str(exe.parent), timeout=sp.get('timeout', 600),
                               stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            rc = p.returncode
        except subprocess.TimeoutExpired:
            rc = -9
        sec = round(time.time() - t0, 1)
        ra = real_hashes()
        res = None
        for f in sorted(out.glob('result_*.json')):
            try:
                res = json.load(open(f, encoding='utf-8-sig'))
            except Exception:
                pass
        if res is None:
            res = {'pass': 0, 'fail': 0, 'fails': []}
        if sp.get('publish_seed'):
            dst = SEEDS / sp['publish_seed']
            dst.mkdir(parents=True, exist_ok=True)
            srcs = []
            for root_dir in (save, out):
                for f in root_dir.glob('savegame*.json'):
                    shutil.copy2(f, dst / f.name)
                    srcs.append(str(f))
            if (save / 'ngplus.unlocked').exists():
                shutil.copy2(save / 'ngplus.unlocked', dst / 'ngplus.unlocked')
            res['published_seed'] = {'to': str(dst), 'from': srcs}
        rec = {'name': name, 'scenario': sp['scenario'], 'exe': str(exe), 'exe_kind': sp.get('exe', 'new'),
               'args': args, 'rc': rc, 'seconds': sec, 'out': str(out), 'save': str(save),
               'result': {k: res.get(k) for k in ('pass', 'fail', 'elapsed_seconds')},
               'fails': res.get('fails', []), 'published_seed': res.get('published_seed'),
               'real_before': rb, 'real_after': ra, 'real_unchanged': rb == ra,
               'time': time.strftime('%Y-%m-%d %H:%M:%S')}
        json.dump(rec, open(out / '_run.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        results.append(rec)
        json.dump(results, open(results_path, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        print(f"[{name}] exe={rec['exe_kind']} rc={rc} pass={rec['result'].get('pass')} fail={rec['result'].get('fail')} sec={sec} real_unchanged={rec['real_unchanged']} fails={str(rec['fails'])[:160]}", flush=True)


if __name__ == '__main__':
    main()
