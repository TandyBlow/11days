# -*- coding: utf-8 -*-
"""Generate R114 per-building visual fit config from the read-only catalog audit."""
import json, os, math

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CATALOG = os.path.join(ROOT, '_r114', 'audit', 'catalog.json')
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'R114', 'visual_fit.json')
CELL_H = 70.71067811865476
PX_WORLD = 0.002

# Base ids whose native art footprint differs from the logical footprint.
BASE_RAW = {
    'harbor_hut': (6, 6), 'stone_house': (4, 4), 'row_house': (4, 4),
    'stall': (4, 4), 'fish_shop': (4, 4), 'flower_shop': (5, 5),
    'cafe': (4, 4), 'pottery_shop': (4, 4), 'coastal_restaurant': (4, 4),
    'bench': (2, 2),
}
PLACEHOLDERS = {'apartment', 'orchard', 'fishery', 'ranch', 'well', 'clinic', 'market', 'clock_tower'}
PENDING_ASPECT = {'row_house', 'coastal_restaurant', 'bench'}
PENDING_RATIO = {'r59_flower_vine_cabin', 'r59_white_stone_cottage', 'r60_ice_cream', 'r60_dessert_house', 'cafe'}
PENDING_ART = {
    'row_house': '逻辑8×4，原画约4×4；等比只能补齐宽度、底部纵深多出1格。建议重画8×4原画或确认改占地。',
    'coastal_restaurant': '逻辑8×6，原画约4×4；等比1.75倍后纵深多0.5格。建议重画8×6原画或确认改占地。',
    'bench': '逻辑2×1，原画底宽约2×2；暂按2×2→2×1等比0.75并右移半格，请人工确认。',
    'r60_ice_cream': '逻辑继承6×6，原画按3×3绘制；等比2倍显示偏糊，建议按6×6重画或确认改占地3×3。',
    'r59_flower_vine_cabin': '逻辑继承6×6，原画按4×4绘制；等比1.5倍，建议按6×6重画。',
    'r60_dessert_house': '逻辑继承6×6，原画按4×4绘制；等比1.5倍，建议按6×6重画。',
    'r59_white_stone_cottage': '逻辑继承4×6，原画按3×3绘制；等比1.67倍，建议按4×6重画。',
    'cafe': '逻辑6×6，原画按4×4绘制；等比1.5倍，建议按6×6重画。',
    'stone_house': '逻辑4×6，旧原画按4×4绘制；等比1.25倍并对齐4×6中心，建议按4×6重画。',
    'pottery_shop': '逻辑6×4，旧原画按4×4绘制；等比1.25倍并对齐6×4中心，建议按6×4重画。',
    'stall': '逻辑2×2，旧原画按4×4绘制；等比0.5倍，建议按2×2重画或确认改占地。',
    'harbor_hut': '逻辑4×4，R54原画按6×6绘制；等比0.667倍，建议按4×4重画。',
}

def fit(wl, hl, wr, hr):
    s = (wl + hl) / float(wr + hr)
    dx = ((wl - hl) - s * (wr - hr)) * CELL_H * 0.5 * PX_WORLD
    dy = ((wl + hl) - s * (wr + hr)) * CELL_H * 0.25 * PX_WORLD
    return round(s, 6), round(dx, 6), round(dy, 6)

def main():
    rows = json.load(open(CATALOG, encoding='utf-8'))
    seen = set()
    entries = []
    for e in rows:
        if e['kind'] not in ('base', 'skin', 'r61'):
            continue
        cid = e['id']
        if cid in seen:
            continue
        seen.add(cid)
        wl, hl = e['defW'], e['defH']
        kind = e['kind']
        if kind == 'r61':
            wr, hr = wl, hl
        elif kind == 'skin':
            wr, hr = e['dataW'], e['dataH']
        else:
            wr, hr = BASE_RAW.get(cid, (wl, hl))
        swap = kind == 'r61' and e.get('swap') is True
        if kind == 'skin' and cid == 'r59_color_terrace':
            swap = True  # r59 color terrace is authored 6x4 / mirrored 4x6
        if swap:
            wl1, hl1 = hl, wl
            wr1, hr1 = hr, wr
        else:
            wl1, hl1, wr1, hr1 = wl, hl, wr, hr
        s, dx, dy = fit(wl, hl, wr, hr)
        s1, dx1, dy1 = fit(wl1, hl1, wr1, hr1)
        if cid == 'bench':
            dx1 = -dx  # R55Orientable 用 flipX 绕根锚点镜像，预补偿偏移方向
        status = 'aligned'
        note = ''
        if kind == 'base' and cid in PLACEHOLDERS:
            s = s1 = 1.0
            dx = round((wl - hl) * CELL_H * 0.5 * PX_WORLD, 6)
            dy = round((wl + hl) * CELL_H * 0.25 * PX_WORLD, 6)
            dx1 = dx; dy1 = dy
            wr = hr = wr1 = hr1 = 0
            status = 'placeholder'
            note = '正式目录仍为占位菱形；已移到占地中心。建议补正式建筑原画。'
        elif cid in BASE_RAW or cid in PENDING_RATIO or kind == 'base' and cid == 'harbor_hut':
            if cid in PLACEHOLDERS:
                pass
            elif cid in PENDING_ASPECT:
                status = 'pending_aspect'
                note = PENDING_ART.get(cid, '')
            elif cid in PENDING_RATIO:
                status = 'pending_ratio'
                note = PENDING_ART.get(cid, '')
            else:
                status = 'fit'
                note = PENDING_ART.get(cid, '')
        if status == 'aligned' and (s != 1.0 or s1 != 1.0 or abs(dx) > 1e-9 or abs(dy) > 1e-9 or abs(dx1) > 1e-9):
            status = 'fit'
        entries.append({
            'id': cid, 'name': e.get('name', ''), 'category': e.get('category', ''),
            'kind': kind, 'status': status, 'note': note,
            'logicalW': wl, 'logicalH': hl, 'rawW': wr, 'rawH': hr,
            'scale': s, 'dx': dx, 'dy': dy,
            'logicalW1': wl1, 'logicalH1': hl1, 'rawW1': wr1, 'rawH1': hr1,
            'scale1': s1, 'dx1': dx1, 'dy1': dy1,
        })
    out = {
        'schema': 1,
        'note': 'R114 建筑视觉对齐配置：逻辑占地不变，只调贴图等比缩放与锚点偏移（世界单位，原点=占地左下角锚点）。',
        'entries': entries,
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(out, f, ensure_ascii=False, indent=2)
        f.write('\n')
    changed = [x['id'] for x in entries if x['scale'] != 1 or x['scale1'] != 1 or x['dx'] or x['dy'] or x['dx1'] or x['dy1']]
    print('entries', len(entries), 'non-identity', len(changed), '->', OUT)
    for x in entries:
        if x['id'] in changed or x['status'] != 'aligned':
            print(f"{x['id']:28s} {x['status']:15s} raw={x['rawW']}x{x['rawH']} L={x['logicalW']}x{x['logicalH']} s={x['scale']} dx={x['dx']} s1={x['scale1']} dx1={x['dx1']} dy={x['dy']}")

if __name__ == '__main__':
    main()
