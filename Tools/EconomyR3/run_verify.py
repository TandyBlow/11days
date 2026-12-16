# -*- coding: utf-8 -*-
"""Runs the R3 player verification scenarios and prints check summaries."""
import io
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
EXE = os.path.join(ROOT, 'Builds', 'Windows_EconomyR3', '11days_economy_r3.exe')
FIX = os.path.join(HERE, 'fixtures', 'realmap')
OUT = os.path.join(HERE, 'out', 'verify')


def W(*p):
    return os.path.join(ROOT, *p)


PRESETS = {
    'behavior': dict(scenario='behavior', savedir='save_behavior', graphics=False),
    'parity_p1': dict(scenario='parity', fixture='real_p1_9day.json', timescale='32', savedir='save_parity_p1'),
    'parity_p2': dict(scenario='parity', fixture='real_p2_9day.json', timescale='32', savedir='save_parity_p2'),
    'parity_all32': dict(scenario='parity', fixture='real_all32.json', timescale='32', savedir='save_parity_all32'),
    'save_write': dict(scenario='save_write', fixture='real_save_restore.json', timescale='32', savedir='save_pair_day'),
    'save_resume': dict(scenario='save_resume', fixture='real_save_restore.json', timescale='32', savedir='save_pair_day'),
    'quickexit': dict(scenario='quickexit', fixture='real_save_mid.json', timescale='16', savedir='save_pair_mid'),
    'save_resume_mid': dict(scenario='save_resume', fixture='real_save_mid.json', timescale='32', savedir='save_pair_mid'),
    'fps30': dict(scenario='fps', fixture='real_p1_9day.json', fps='30', timescale='20', savedir='save_fps30'),
    'fps60': dict(scenario='fps', fixture='real_p1_9day.json', fps='60', timescale='20', savedir='save_fps60'),
    'fps120': dict(scenario='fps', fixture='real_p1_9day.json', fps='120', timescale='20', savedir='save_fps120'),
    'speed8': dict(scenario='speed', fixture='real_p1_9day.json', timescale='8', savedir='save_speed8'),
    'speed20': dict(scenario='speed', fixture='real_p1_9day.json', timescale='20', savedir='save_speed20'),
    'speed32': dict(scenario='speed', fixture='real_p1_9day.json', timescale='32', savedir='save_speed32'),
    'fallback_legacy': dict(scenario='load_fallback', expect='legacy', timescale='1', savedir='save_fallback_legacy'),
    'fallback_corrupt': dict(scenario='load_fallback', expect='corrupt', timescale='1', savedir='save_fallback_corrupt'),
    'nine_day': dict(scenario='nine_day', fixture='real_p1_9day.json', timescale='16', savedir='save_nine_day', graphics=True),
    'ngplus': dict(scenario='ngplus', fixture='real_p2_9day.json', timescale='16', savedir='save_ngplus', graphics=True),
    'ui_check': dict(scenario='ui_check', ng=True, timescale='1', savedir='save_ui_check', graphics=True),
    'perf20': dict(scenario='perf', ng=True, perf='-r3perf', perfN='20', timescale='1', savedir='save_perf20', graphics=True),
    'perf50': dict(scenario='perf', ng=True, perf='-r3perf', perfN='50', timescale='1', savedir='save_perf50', graphics=True),
    'perf80': dict(scenario='perf', ng=True, perf='-r3perf', perfN='80', timescale='1', savedir='save_perf80', graphics=True),
    'perf120': dict(scenario='perf', ng=True, perf='-r3perf', perfN='120', timescale='1', savedir='save_perf120', graphics=True),
    'video': dict(scenario='video', timescale='1', savedir='save_video', graphics=True),
    'prologue': dict(scenario='prologue', timescale='1', savedir='save_prologue', graphics=True),
}


def run_one(name, graphics=False, keep_run=False):
    p = dict(PRESETS[name])
    scn = p['scenario']
    out = os.path.join(OUT, name)
    save = os.path.join(OUT, p.get('savedir', 'save_' + scn))
    if not keep_run:
        shutil.rmtree(out, ignore_errors=True)
        if name not in ('save_resume', 'save_resume_mid'):
            shutil.rmtree(save, ignore_errors=True)
    os.makedirs(out, exist_ok=True)
    args = [EXE]
    if graphics:
        args += ['-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720']
    else:
        args += ['-batchmode', '-nographics']
    args += ['-r3scenario', scn]
    if p.get('fixture'):
        args += ['-r3actions', os.path.join(FIX, p['fixture'])]
    for k in ('timescale',):
        if p.get(k):
            args += ['-r3timescale', p[k]]
    if p.get('fps'):
        args += ['-r3fps', p['fps']]
    if p.get('perfN'):
        args += ['-r3perfN', p['perfN']]
    if p.get('perf'):
        args += [p['perf']]
    if p.get('ng'):
        args += ['-r3ng']
    if p.get('expect'):
        args += ['-r3expect', p['expect']]
        if name == 'fallback_legacy':
            legacy = {'version': 4, 'day': 3, 'money': 500, 'goods': 40, 'population': 10,
                      'placedBuildings': [], 'unlockedBuildingNames': ['harbor_hut'],
                      'isNewGamePlus': False, 'suggestionCount': 0, 'misleadingSuggestionCount': 0,
                      'misleadingSuggestionTexts': [], 'economyR3State': ''}
            os.makedirs(save, exist_ok=True)
            for f in os.listdir(save):
                os.remove(os.path.join(save, f))
            io.open(os.path.join(save, 'savegame.json'), 'w', encoding='utf-8').write(json.dumps(legacy))
        elif name == 'fallback_corrupt':
            bad = {'r3_version': 1, 'map_hash': 'deadbeef0000', 'engine': {}}
            corrupt = {'version': 4, 'day': 2, 'money': 320, 'goods': 20, 'population': 4,
                       'placedBuildings': [], 'unlockedBuildingNames': [], 'isNewGamePlus': False,
                       'suggestionCount': 1, 'misleadingSuggestionCount': 0, 'misleadingSuggestionTexts': [],
                       'economyR3State': json.dumps(bad)}
            os.makedirs(save, exist_ok=True)
            for f in os.listdir(save):
                os.remove(os.path.join(save, f))
            io.open(os.path.join(save, 'savegame.json'), 'w', encoding='utf-8').write(json.dumps(corrupt))
    args += ['-r3out', out, '-r3shotdir', os.path.join(out, 'shots'),
             '-savedir', save, '-logFile', os.path.join(out, 'player.log')]
    if graphics:
        # run hidden so automated visuals do not pop to the foreground
        si = subprocess.STARTUPINFO()
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = 6
        r = subprocess.run(args, timeout=420, startupinfo=si, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    else:
        r = subprocess.run(args, timeout=420, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    save_file = os.path.join(save, 'savegame.json')
    if save_file.endswith('savegame.json') and os.path.exists(save_file) and name in ('quickexit',):
        shutil.copy(save_file, os.path.join(out, 'savegame_after_quit.json'))
    res_path = os.path.join(out, 'result_%s.json' % scn)
    summary = {'name': name, 'rc': r.returncode}
    if os.path.exists(res_path):
        d = json.load(io.open(res_path, encoding='utf-8'))
        summary['pass'] = d.get('pass')
        summary['fail'] = d.get('fail')
        summary['elapsed'] = round(d.get('elapsed_seconds', 0), 1)
        summary['fails'] = [c for c in d.get('checks', []) if c.startswith('FAIL')]
    else:
        summary['error'] = 'no result'
    print(json.dumps(summary, ensure_ascii=False))
    return summary


def main():
    argv = sys.argv[1:]
    graphics = False
    keep = False
    names = []
    for a in argv:
        if a == '--graphics':
            graphics = True
        elif a == '--keep':
            keep = True
        else:
            names.append(a)
    for n in names:
        run_one(n, graphics=graphics or PRESETS[n].get('graphics', False), keep_run=keep)


if __name__ == '__main__':
    main()
