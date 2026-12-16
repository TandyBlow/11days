# -*- coding: utf-8 -*-
"""Generates the R4 32-building mapping report from the formal economy config and watercolor map."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
CFG = os.path.join(ROOT, 'Assets', 'Resources', 'EconomyR3', 'r2_rec_config.json')
MAP = os.path.join(ROOT, 'Assets', 'Resources', 'EconomyR3', 'watercolor_building_map.json')
OUT_MD = os.path.join(ROOT, 'docs', 'mapping_r4.md')
OUT_JSON = os.path.join(ROOT, '_r4verify', 'mapping_r4.json')

PLACEHOLDERS = {
    'garden_cabin', 'apartment', 'bakery', 'flower_shop', 'orchard', 'fishery', 'ranch',
    'well', 'clinic', 'market', 'clock_tower', 'flowerbed', 'bench', 'lamp',
}

CAT_CN = {
    'residence': '住宅', 'commerce': '商铺', 'production': '生产',
    'public': '公共', 'scenery': '景观', 'road': '道路',
}


def defense_role(bid, cat):
    if cat == 'road':
        return '不参战（not_combat）'
    if bid == 'fountain':
        return '喷泉：非目标减速光环（Slow，doesNotBecomeTower）'
    if bid == 'heart_of_sea':
        return '海洋之心：核心地标/净化（heart_landmark，1300 HP）'
    if bid == 'big_tree':
        return '大树：兼容 Single 单体塔'
    if bid == 'lookout':
        return '瞭望塔：兼容 Aoe 范围塔'
    if bid in ('well', 'clinic'):
        return '兼容 Protect（治疗/防护光环，R4 新增）'
    if bid == 'bench':
        return '兼容 Protect（防护，R4 新增）'
    if bid in ('market', 'flowerbed', 'lamp'):
        return '兼容 Support（增益光环，R4 新增）'
    if bid == 'clock_tower':
        return '兼容 Slow（减速光环，R4 新增）'
    if cat in ('residence', 'commerce'):
        return '普通：建筑本体（body）；真版：兼容 Protect/Support 塔'
    return '待 R3 专属技能（pending；不参战）'


def main():
    cfg = json.load(open(CFG, encoding='utf-8'))
    mp = json.load(open(MAP, encoding='utf-8'))
    entries = {e['id']: e for e in mp['entries']}
    rows = []
    for i, b in enumerate(cfg['buildings'], 1):
        bid = b['id']
        ent = entries.get(bid)
        mapped = bool(ent and ent.get('prefab'))
        if mapped:
            art = '正式水彩（%s）' % ent['source']
            prefab = ent['prefab']
            sprite = ent.get('visualName', '')
            batch = ent.get('source', '')
            vw, vh = ent.get('visualWidth', b['w']), ent.get('visualHeight', b['h'])
            note = ent.get('note', '')
        elif bid == 'road':
            art = '正式水彩道路（R54/R56 着色器）'
            prefab = 'R3 road prefab（保留）'
            sprite = 'R54/R56 16 态道路贴图'
            batch = 'R54/R56'
            vw, vh = 2, 2
            note = '逻辑 2×2；道路表面由着色器接管'
        else:
            is_ph = bid in PLACEHOLDERS
            art = '临时占位（R3 Placeholder）' if is_ph else 'R3 旧水彩/既有 prefab（未替换）'
            prefab = 'R3Placeholder_%s.prefab' % bid if is_ph else 'TownArt（R3 既有）'
            sprite = 'R3 占位图' if is_ph else 'R3 既有贴图'
            batch = 'R3' if is_ph else '既有 R3'
            vw, vh = b['w'], b['h']
            note = '未映射水彩；保留独立占位资源' if is_ph else '未映射水彩；沿用 R3 既有资源'
        rows.append({
            'index': i,
            'id': bid,
            'name': b['name'],
            'cat': CAT_CN.get(b['cat'], b['cat']),
            'cat_id': b['cat'],
            'logical': '%d×%d' % (b['w'], b['h']),
            'unlock_day': b['day'],
            'prefab': prefab,
            'sprite': sprite,
            'source': batch,
            'visual': '%d×%d' % (vw, vh),
            'status': art,
            'formal': mapped or bid == 'road',
            'placeholder': (bid in PLACEHOLDERS) and not mapped,
            'true_eligible': bool(b.get('true_eligible')),
            'ng_only': bool(b.get('ng_only')),
            'gift': bool(b.get('gift')),
            'defense': defense_role(bid, b['cat']),
            'note': note,
        })
    formal = sum(1 for r in rows if r['formal'])
    mapped_prefab = sum(1 for r in rows if r['formal'] and r['id'] != 'road')
    placeholder = sum(1 for r in rows if r['placeholder'])
    legacy = sum(1 for r in rows if not r['formal'] and not r['placeholder'])
    data = {
        'schema': 'r4-mapping-report-1',
        'counts': {
            'total': len(rows), 'formal': formal, 'mapped_watercolor_prefabs': mapped_prefab,
            'road_shader': 1, 'legacy_r3_existing': legacy, 'placeholder': placeholder,
        },
        'rows': rows,
    }
    os.makedirs(os.path.dirname(OUT_MD), exist_ok=True)
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    json.dump(data, open(OUT_JSON, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    lines = [
        '# R4 正式模式 32 建筑映射表',
        '',
        '来源：`Assets/Resources/EconomyR3/r2_rec_config.json`（r2_rec 基准，规则未改）与 `Assets/Resources/EconomyR3/watercolor_building_map.json`。',
        '',
        '统计：32 项；正式水彩 %d 项（14 个 R54/R53/R55/R56 prefab + 1 条 R54/R56 着色器道路）；R3 既有资源未替换 %d 项；临时占位 %d 项。'
        % (formal, legacy, placeholder),
        '',
        '逻辑占地 = R3 放置/碰撞/连通判定；视觉占地 = 水彩贴图占地。逻辑与视觉不一致时保留逻辑规则并记录兼容映射（不改经济规则、不压扁贴图）。',
        '',
        '| # | 经济 ID | 中文名 | 类别 | 逻辑占地 | 视觉占地 | 解锁日 | 建筑 prefab / 视觉 | 来源批次 | 正式/占位 | 真版 | 第10日角色 |',
        '|---|---|---|---|---|---|---|---|---|---|---|---|',
    ]
    for r in rows:
        state = '正式水彩' if r['formal'] else ('临时占位' if r['placeholder'] else 'R3 既有（未替换）')
        prefab = '`%s`<br>%s' % (r['prefab'], r['sprite'])
        true = '可（NG+ ×1.15）' if r['true_eligible'] else ('仅 NG+ 可造（7000）' if r['ng_only'] else '否')
        row = dict(r)
        row.update({'state_display': state, 'prefab_display': prefab, 'true_display': true})
        lines.append('| {index} | `{id}` | {name} | {cat} | {logical} | {visual} | {unlock_day} | {prefab_display} | {source} | {state_display} | {true_display} | {defense} |'.format(**row))
    lines.append('')
    lines.append('备注：')
    lines.append('- 逻辑/视觉不一致项：`harbor_hut` 4×4→6×6；`fish_shop` 4×6→4×4；`flower_shop` 4×4→5×5；`cafe` 6×6→4×4。均由映射表驱动视觉显示与阴影占地，经济判定保持逻辑尺寸。')
    lines.append('- 临时占位 8 项（R4 替换 6 个 R3 占位后剩余）：`apartment`、`orchard`、`fishery`、`ranch`、`well`、`clinic`、`market`、`clock_tower`。其中 `well/clinic/bench/market/flowerbed/lamp/clock_tower` 的第 10 日兼容角色由 R4 运行时覆盖，其余仍为 R3 pending。')
    lines.append('- 真版与普通版共用同一水彩资产；NG+ 真版通过 `_True` 数据条目与塔角色生效，经济价格按 R3 规则 ×1.15。')
    open(OUT_MD, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    print(json.dumps(data['counts'], ensure_ascii=False))


if __name__ == '__main__':
    main()
