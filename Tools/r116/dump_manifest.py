# -*- coding: utf-8 -*-
import json, glob, sys
out = {}
for p in glob.glob(r'G:/我的云端硬盘/11days-review/02_开发任务/R11.6-*/manifest.json'):
    d = json.load(open(p, encoding='utf-8'))
    b = p.split('R11.6-')[1][0]
    out[b] = d
json.dump(out, open(r'D:/others/TapTapGameJam/11days_U6_R11/_r116/manifests.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
for b, d in out.items():
    print('=====', b, {k: v for k, v in d.items() if k != 'files'})
    fs = d['files']
    if isinstance(fs, dict):
        fs = list(fs.values())
    print(' n=', len(fs), 'keys=', list(fs[0].keys()))
    for f in fs[:3]:
        print(json.dumps(f, ensure_ascii=False))
