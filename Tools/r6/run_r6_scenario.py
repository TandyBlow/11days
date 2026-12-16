# -*- coding: utf-8 -*-
"""Run R6 standalone player scenarios with isolated save/output dirs.

Usage: python Tools/r6/run_r6_scenario.py <scenario> [--debug] [--nographics] [--width W --height H]
       [--fresh-save] [--out NAME] [--timeout SEC] [extra args...]
"""
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT_ROOT = os.path.join(ROOT, '_r6verify')
EXE = os.path.join(ROOT, 'Builds', 'Windows_R6', '第十一日.exe')
DEBUG_EXE = os.path.join(ROOT, 'Builds', 'Windows_R6_Debug', '第十一日_debug.exe')


def run(scenario, debug=False, graphics=True, width=1280, height=720, extra=None,
        out_name=None, timeout=1200, fresh_save=False, save_name=None):
    out = os.path.join(OUT_ROOT, out_name or scenario)
    save = os.path.join(OUT_ROOT, 'save_' + (save_name or out_name or scenario))
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    if fresh_save and os.path.isdir(save):
        shutil.rmtree(save)
    os.makedirs(save, exist_ok=True)
    exe = DEBUG_EXE if debug else EXE
    args = [exe]
    if graphics:
        args += ['-screen-fullscreen', '0', '-screen-width', str(width), '-screen-height', str(height)]
    else:
        args += ['-batchmode', '-nographics']
    args += ['-r5scenario', scenario, '-r5out', out, '-savedir', save,
             '-logFile', os.path.join(out, 'player.log')]
    if extra:
        args += extra
    if graphics:
        si = subprocess.STARTUPINFO()
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = 4
        r = subprocess.run(args, timeout=timeout, startupinfo=si,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    else:
        r = subprocess.run(args, timeout=timeout,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    res_path = os.path.join(out, 'result_%s.json' % scenario)
    summary = {'scenario': scenario, 'rc': r.returncode, 'out': out, 'save': save}
    if os.path.exists(res_path):
        d = json.load(open(res_path, encoding='utf-8-sig'))
        summary['pass'] = d.get('pass')
        summary['fail'] = d.get('fail')
        summary['elapsed'] = round(d.get('elapsed_seconds', 0), 1)
        summary['fails'] = [c for c in d.get('checks', []) if c.startswith('FAIL')]
    else:
        summary['error'] = 'no result'
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return summary


if __name__ == '__main__':
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(2)
    scenario = sys.argv[1]
    rest = sys.argv[2:]
    debug = '--debug' in rest
    graphics = '--nographics' not in rest
    fresh = '--fresh-save' in rest
    width, height, timeout = 1280, 720, 1800
    out_name = None
    save_name = None
    extra = []
    i = 0
    while i < len(rest):
        a = rest[i]
        if a == '--width' and i + 1 < len(rest):
            width = int(rest[i + 1]); i += 2; continue
        if a == '--height' and i + 1 < len(rest):
            height = int(rest[i + 1]); i += 2; continue
        if a == '--out' and i + 1 < len(rest):
            out_name = rest[i + 1]; i += 2; continue
        if a == '--save' and i + 1 < len(rest):
            save_name = rest[i + 1]; i += 2; continue
        if a == '--timeout' and i + 1 < len(rest):
            timeout = int(rest[i + 1]); i += 2; continue
        if a in ('--debug', '--release', '--graphics', '--nographics', '--fresh-save'):
            i += 1; continue
        extra.append(a); i += 1
    run(scenario, debug=debug, graphics=graphics, width=width, height=height,
        extra=extra, out_name=out_name, timeout=timeout, fresh_save=fresh, save_name=save_name)
