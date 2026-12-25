# -*- coding: utf-8 -*-
"""Generate scenarios_r116.json and copy R10 battle saves from the R10 drive package (read-only)."""
import json, shutil
from pathlib import Path

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
R10 = Path(r'G:/我的云端硬盘/11days-review/02_开发任务/R10_第十日战斗重构_20261221/04_存档/存档')

specs = []


def S(name, scenario, args, **kw):
    d = {'name': name, 'scenario': scenario, 'args': args}
    d.update(kw)
    specs.append(d)


S('catalog', 'r114_catalog', ['-r61formal', '1'], timeout=900)
for L in 'ABCDEFGHIJKL':
    S('layout_' + L, 'r114_layouts', ['-r61formal', '1', '-r114layout', L], timeout=360)
S('flow', 'r114_flow', ['-r61formal', '1'], save_name='flow_save', timeout=360)
S('reload', 'r114_reload', ['-r61formal', '1'], save_name='flow_save', keep_save=True, timeout=300)
for tag in ('r8', 'r9', 'r10'):
    S('town_%s_before' % tag, 'r114_town', ['-r61formal', '1', '-r114tag', tag], exe='r115',
      seed='_r114/historical_saves/' + tag, timeout=360)
    S('town_%s_after' % tag, 'r114_town', ['-r61formal', '1', '-r114tag', tag],
      seed='_r114/historical_saves/' + tag, timeout=360)
S('build_showcase', 'r116_build', ['-r61formal', '1', '-r116mode', 'showcase'], save_name='seed_showcase',
  publish_seed='showcase', timeout=420)
S('build_dense', 'r116_build', ['-r61formal', '1', '-r116mode', 'dense'], save_name='seed_dense',
  publish_seed='dense', timeout=420)
S('town_showcase', 'r114_town', ['-r61formal', '1', '-r114tag', 'showcase'], seed='_r116/seeds/showcase', timeout=360)
S('town_dense', 'r114_town', ['-r61formal', '1', '-r114tag', 'dense'], seed='_r116/seeds/dense', timeout=360)
for wh in ((1920, 1080), (1600, 720), (1200, 900)):
    S('flow_%dx%d' % wh, 'r114_flow', ['-r61formal', '1'], width=wh[0], height=wh[1],
      save_name='flow_%dx%d' % wh, timeout=360)

# R10 battle towns: same day-9 saves, unchanged params / economy / win rules
saves_dir = ROOT / '_r116/r10_saves'
saves_dir.mkdir(parents=True, exist_ok=True)
for town in ('balanced', 'commercial', 'garden', 'defense', 'a', 'b', 'c'):
    src = R10 / (town + '_savegame.json')
    dst = saves_dir / town / 'savegame.json'
    dst.parent.mkdir(parents=True, exist_ok=True)
    if src.exists():
        shutil.copy2(src, dst)
    plan = {'town': town + '_battle', 'mode': 'battle', 'days': [], 'shots': [], 'stop': {}}
    S('battle_' + town, 'r7_town', ['-r72ignorefocus', '-r10ignoreinput'], plan=plan,
      seed='_r116/r10_saves/' + town, timeout=420)
    S('battle_' + town + '_before', 'r7_town', ['-r72ignorefocus', '-r10ignoreinput'], plan=plan, exe='r115',
      seed='_r116/r10_saves/' + town, timeout=420)
S('r116_perf', 'r116_perf', ['-r61formal', '1'], timeout=420)

S('day10_collapse_show', 'r7_r8', ['-r7Town', 'debug_CollapseStreet', '-r8mode', 'show'], timeout=360)
S('day10_battle_full9', 'r7_battle', ['-r7Town', 'formal_natural_full9', '-r7Speed', '2', '-r7Expect', 'victory',
                                       '-r7ExpectEnding', 'good', '-r7ExpectTitle', '好结局'], timeout=600)

json.dump(specs, open(ROOT / 'Tools/r116/scenarios_r116.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(len(specs), 'specs written; r10 saves:',
      [p.name for p in saves_dir.iterdir() if p.is_dir()])
