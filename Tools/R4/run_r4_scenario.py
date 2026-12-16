# -*- coding: utf-8 -*-
"""Run R4 standalone player scenarios in isolated save/output dirs."""
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
EXE = os.path.join(ROOT, 'Builds', 'Windows_Integration_R4', '第十一日.exe')
OUT_ROOT = os.path.join(ROOT, '_r4verify')


def run(name, scenario, graphics=False, extra=None, savedir=None, out_name=None, timeout=1800, fresh_save=False, width=1280, height=720):
    out = os.path.join(OUT_ROOT, out_name or name)
    save = os.path.join(OUT_ROOT, savedir or ('save_' + name))
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    if fresh_save and os.path.isdir(save):
        shutil.rmtree(save)
    os.makedirs(save, exist_ok=True)
    args = [EXE]
    if graphics:
        args += ['-screen-fullscreen', '0', '-screen-width', str(width), '-screen-height', str(height)]
    else:
        args += ['-batchmode', '-nographics']
    args += ['-r3scenario', scenario, '-r3out', out, '-r3shotdir', os.path.join(out, 'shots'),
             '-savedir', save, '-logFile', os.path.join(out, 'player.log')]
    if extra:
        args += extra
    if graphics:
        si = subprocess.STARTUPINFO()
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = 6
        r = subprocess.run(args, timeout=timeout, startupinfo=si,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    else:
        r = subprocess.run(args, timeout=timeout,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    res_path = os.path.join(out, 'result_%s.json' % scenario)
    summary = {'name': name, 'rc': r.returncode, 'out': out}
    if os.path.exists(res_path):
        d = json.load(open(res_path, encoding='utf-8'))
        summary['pass'] = d.get('pass')
        summary['fail'] = d.get('fail')
        summary['elapsed'] = round(d.get('elapsed_seconds', 0), 1)
        summary['fails'] = [c for c in d.get('checks', []) if c.startswith('FAIL')]
        summary['checks'] = d.get('checks', [])
    else:
        summary['error'] = 'no result'
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return summary


if __name__ == '__main__':
    if len(sys.argv) < 3:
        print('usage: run_r4_scenario.py <name> <scenario> [--graphics] [--save DIR] [--fresh-save] [--timeout SEC] [extra args...]')
        sys.exit(2)
    name, scenario = sys.argv[1], sys.argv[2]
    rest = sys.argv[3:]
    graphics = '--graphics' in rest
    fresh = '--fresh-save' in rest
    savedir = None
    timeout = 1800
    out_name = None
    width = 1280
    height = 720
    args = []
    i = 0
    while i < len(rest):
        a = rest[i]
        if a == '--width' and i + 1 < len(rest):
            width = int(rest[i + 1]); i += 2; continue
        if a == '--height' and i + 1 < len(rest):
            height = int(rest[i + 1]); i += 2; continue
        if a == '--save' and i + 1 < len(rest):
            savedir = rest[i + 1]; i += 2; continue
        if a == '--timeout' and i + 1 < len(rest):
            timeout = int(rest[i + 1]); i += 2; continue
        if a == '--out' and i + 1 < len(rest):
            out_name = rest[i + 1]; i += 2; continue
        if a in ('--graphics', '--fresh-save'):
            i += 1; continue
        args.append(a); i += 1
    run(name, scenario, graphics=graphics, extra=args, savedir=savedir, out_name=out_name, timeout=timeout, fresh_save=fresh, width=width, height=height)
