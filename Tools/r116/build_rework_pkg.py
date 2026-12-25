# -*- coding: utf-8 -*-
"""R11.6 美术返修输入包：逐项当前原画、目标网格模板、游戏内截图、地面轮廓叠加、朝向/溢出标注、错误与建议。"""
import csv, json, math, os, shutil, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
OUT = ROOT / 'Tools/r116/out'
RUNS = ROOT / '_r116/runs'
PKG = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / '_r116/cloud/R11.6_美术返修输入'
CELL = 70.710678
HALF = 35.355339
CANVAS = 1200
AX, AY = 600.0, 1150.0


def font(size):
    for p in [r'C:\Windows\Fonts\msyh.ttc', r'C:\Windows\Fonts\simhei.ttf']:
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def uv2px(u, v):
    return AX + (u - v) * CELL, AY - (u + v) * HALF


def load_json(name, default=None):
    p = OUT / name
    return json.load(open(p, encoding='utf-8')) if p.exists() else default


def poly_from_rect(r):
    u0, v0, u1, v1 = r
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def draw_grid_template(entry, m, dst, title):
    im = Image.new('RGB', (CANVAS, CANVAS), (247, 246, 242))
    d = ImageDraw.Draw(im)
    w, h = entry['logicalW'], entry['logicalH']
    f = font(26)
    fs = font(18)
    # paving cells
    for u in range(-1, w + 2):
        for v in range(-1, h + 2):
            pts = [uv2px(u, v), uv2px(u + 1, v), uv2px(u + 1, v + 1), uv2px(u, v + 1)]
            fill = (230, 226, 214) if (0 <= u < w and 0 <= v < h) else (240, 238, 232)
            d.polygon(pts, fill=fill, outline=(188, 184, 172))
    # tolerance band 0.15 cell outside logical rect
    t = 0.15
    d.polygon([uv2px(-t, -t), uv2px(w + t, -t), uv2px(w + t, h + t), uv2px(-t, h + t)], outline=(220, 120, 60))
    # logical rect
    d.polygon([uv2px(0, 0), uv2px(w, 0), uv2px(w, h), uv2px(0, h)], outline=(30, 120, 40))
    # measured design/ground poly (current art, map-plane cells)
    if m:
        poly = None
        if entry['cls'] == 'bench':
            sub = m.get('sub') or {}
            poly = sub.get('feet')
        elif m.get('design_kind') == 'well_platform' and m.get('design_rect'):
            poly = poly_from_rect(m['design_rect'])
        else:
            poly = m.get('plot_quad')
        if poly:
            p = [uv2px(q[0], q[1]) for q in poly]
            if len(p) >= 3:
                d.polygon(p, outline=(200, 160, 20))
    # anchor / center
    ax, ay = uv2px(0, 0)
    d.line([(ax - 22, ay), (ax + 22, ay)], fill=(40, 40, 40), width=3)
    d.line([(ax, ay - 16), (ax, ay + 16)], fill=(40, 40, 40), width=3)
    cx, cy = uv2px(w * 0.5, h * 0.5)
    d.ellipse([cx - 7, cy - 7, cx + 7, cy + 7], outline=(140, 30, 140), width=3)
    d.text((24, 18), title, font=f, fill=(30, 30, 30))
    d.text((24, 56), '逻辑占地 %d×%d 格；绿色=逻辑矩形(0..%d, 0..%d)；橙色=0.15格容差带；黄色=当前原画实测接地轮廓' % (w, h, w, h), font=fs, fill=(60, 60, 60))
    d.text((24, 82), '锚点(0,0)=左前角 (600,1150)px；每格在图上= 141.4px 宽 × 70.7px 高；像素坐标按 2:1 等距投影', font=fs, fill=(60, 60, 60))
    d.text((24, CANVAS - 34), '目标网格模板 · %s' % title, font=fs, fill=(120, 120, 120))
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst)


def draw_overlay(src_png, entry, m, dst, title, angle_note=''):
    im = Image.open(src_png).convert('RGBA')
    bg = Image.new('RGBA', im.size, (246, 245, 241, 255))
    bg.alpha_composite(im)
    d = ImageDraw.Draw(bg)
    w, h = entry['logicalW'], entry['logicalH']
    f = font(22)
    fs = font(16)
    # logical rect
    d.polygon([uv2px(0, 0), uv2px(w, 0), uv2px(w, h), uv2px(0, h)], outline=(30, 120, 40, 255))
    t = 0.15
    d.polygon([uv2px(-t, -t), uv2px(w + t, -t), uv2px(w + t, h + t), uv2px(-t, h + t)], outline=(220, 120, 60, 255))
    if m:
        if entry['cls'] == 'bench':
            poly = (m.get('sub') or {}).get('feet')
        elif m.get('design_kind') == 'well_platform' and m.get('design_rect'):
            poly = poly_from_rect(m['design_rect'])
        else:
            poly = m.get('plot_quad')
        if poly:
            p = [uv2px(q[0], q[1]) for q in poly]
            if len(p) >= 3:
                d.polygon(p, outline=(210, 160, 20, 255))
        br = m.get('body_rect')
        if br:
            d.polygon([uv2px(br[0], br[1]), uv2px(br[2], br[1]), uv2px(br[2], br[3]), uv2px(br[0], br[3])], outline=(40, 90, 200, 255))
        des = m.get('design') or {}
        lines = [
            '宽度误差 %+.1f%%  深度误差 %+.1f%%  中心偏移 %.3f格  最大越界 %.2f格  IoU %.3f' % (
                des.get('werr', 0) * 100, des.get('derr', 0) * 100, des.get('center_offset', 0), des.get('max_overflow', 0), des.get('iou', 0)),
        ]
    else:
        lines = []
    flags = (m or {}).get('blank_flags') or []
    if flags:
        lines.append('空白底板: ' + '；'.join(flags))
    if angle_note:
        lines.append(angle_note)
    y = 14
    d.rectangle([10, 8, CANVAS - 10, 16 + 26 * (len(lines) + 1)], fill=(255, 255, 255, 215))
    d.text((18, y), title, font=f, fill=(30, 30, 30, 255))
    y += 30
    for l in lines:
        d.text((18, y), l[:150], font=fs, fill=(60, 60, 60, 255))
        y += 24
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.suffix.lower() == '.webp':
        bg.convert('RGB').save(dst, 'WEBP', quality=90)
    else:
        bg.convert('RGB').save(dst)


def main():
    if PKG.exists():
        shutil.rmtree(PKG)
    PKG.mkdir(parents=True)
    manifest = list(csv.DictReader(open(OUT / 'R116_asset_manifest.csv', encoding='utf-8-sig')))
    meas = load_json('measure_new.json', {})
    rework = list(csv.DictReader(open(OUT / 'R116_art_rework.csv', encoding='utf-8-sig')))
    d10 = load_json('day10_audit.json', {})
    orient = {r['uid']: r for r in csv.DictReader(open(OUT / 'R116_orientation_audit.csv', encoding='utf-8-sig'))}
    vf = {e['id']: e for e in load_json('R116_visual_fit.json', {}).get('entries', [])}
    ver = json.load(open(ROOT / '_r116/input_verify.json', encoding='utf-8'))
    file_src = {it['file']: it['src'] for b in ver['batches'].values() for it in b['files']}
    shots_dir = RUNS / 'catalog'
    shot_rows = []
    sp = shots_dir / 'r114_catalog_shots.json'
    if sp.exists():
        shot_rows = json.load(open(sp, encoding='utf-8'))['rows']
    shot_idx = {}
    for r in shot_rows:
        shot_idx.setdefault((r['id'], bool(r.get('isTrue'))), []).append(r)

    # group items from rework rows
    items = {}
    for r in rework:
        base = r['id']
        it = items.setdefault(base, {'id': base, 'issues': []})
        it['issues'].append(r)
    # tags per base id from measure json
    tags_by = {}
    for tag, m in meas.items():
        tags_by.setdefault(m['id'], []).append(tag)

    manifest_by_id = {}
    for r in manifest:
        if r['mode'] == 'normal':
            manifest_by_id.setdefault(r['resource_id'], r)

    def group_of(id_):
        if id_.startswith('r59_') or id_ in ('stone_house', 'row_house', 'apartment'):
            return '01_住宅'
        if id_.startswith('r60_') or id_ in ('fish_shop', 'flower_shop', 'cafe', 'pottery_shop', 'coastal_restaurant'):
            return '02_商铺'
        return '03_公共与装饰'

    def features(id_):
        base = {
            'style': '保持现有 R11.6 新原画的水彩手绘风格、配色与光影方向（上左下右光源、柔和轮廓）',
            'anchor': '保持 1200×1200 透明画布、锚点 (600,1150) 与 2:1 等距投影，不改建筑主体位置与比例',
        }
        if id_ in ('r59_flower_vine_cabin',):
            base['keep'] = '木屋主体、花藤、屋顶与门窗；缩小或功能化前方/侧方大面积空白铺装（可改为庭院植物/围栏/小径，不计入设计用地）'
        elif id_ in ('r60_clock_shop', 'r60_instrument_shop', 'r60_wine_bar'):
            base['keep'] = '店铺主体、招牌、门窗与橱窗陈列；将无用途的纯铺装底板压缩为窄人行道或改为有功能的室外陈设（花箱/长椅/自行车）'
        elif id_ == 'clinic':
            base['keep'] = '诊所主体、门窗与屋顶标识；纯铺装空白改为有用途的入口台阶/候诊座椅/绿植或缩小底板'
        else:
            base['keep'] = '当前新原画的建筑轮廓、配色、门窗与屋顶细节；受损/废墟帧需与正常帧保持同一轮廓与光源'
        return base

    index_rows = []
    for id_, it in sorted(items.items()):
        g = group_of(id_)
        d = PKG / g / id_
        d.mkdir(parents=True, exist_ok=True)
        mrow = manifest_by_id.get(id_, {})
        e = vf.get(id_, {})
        tags = sorted(tags_by.get(id_, []))
        # current art PNGs (only those actually referenced by runtime rows)
        src_paths = sorted({r['sprite_path'] for r in manifest if r['resource_id'] == id_ and r['mode'] == 'normal' and r.get('sprite_path')})
        copied = []
        for sp_ in src_paths:
            src = ROOT / sp_
            if src.exists() and src.suffix.lower() == '.png':
                dst = d / ('current_' + src.name)
                shutil.copy2(src, dst)
                copied.append(dst.name)
        # templates/overlays per tag
        tmpls = []
        overlays = []
        for tag in tags:
            m = meas[tag]
            o = m['o']
            tname = 'target_grid_o%d.png' % o
            draw_grid_template(e, m, d / tname, '%s  朝向%d（逻辑 %d×%d）' % (id_, o, e.get('logicalW1' if o else 'logicalW', m['logical'][0]), e.get('logicalH1' if o else 'logicalH', m['logical'][1])))
            tmpls.append(tname)
            orow = orient.get(tag, {})
            anote = '朝向: %s %s' % (orow.get('status', ''), orow.get('note', ''))
            oname = 'ground_outline_o%d%s%s.webp' % (o, ('_' + m['v']) if m.get('v') else '', '')
            draw_overlay(Path(file_src.get(m['file'], str(ROOT / m['file']))), e, m, d / oname, '%s  原画 + 实测轮廓 (朝向%d)' % (id_, o), anote)
            overlays.append(oname)
        # in-game shots
        shots = []
        for r in shot_idx.get((id_, False), []):
            for key in ('cleanPng', 'gridPng'):
                src = shots_dir / r[key]
                if src.exists():
                    dst = d / ('ingame_' + Path(r[key]).stem + '.webp')
                    im = Image.open(src).convert('RGB')
                    im.thumbnail((1280, 1280))
                    im.save(dst, 'WEBP', quality=85)
                    shots.append(dst.name)
        # brief.md
        lines = ['# %s 返修输入' % id_, '',
                 '- 名称: %s；分组: %s；逻辑占地: %s×%s（朝向1: %s×%s）' % (mrow.get('name', ''), g, mrow.get('logical_w', ''), mrow.get('logical_h', ''), e.get('logicalW1', ''), e.get('logicalH1', '')),
                 '- 当前配置状态: %s（rule=%s，cls=%s，origin=%s）' % (e.get('status', ''), e.get('rule', ''), e.get('cls', ''), e.get('origin', '')),
                 '- 运行时参数: scale=%s dx=%s dy=%s / 朝向1 scale=%s dx=%s dy=%s（R11.6 新原画应为恒等）' % (e.get('scale'), e.get('dx'), e.get('dy'), e.get('scale1'), e.get('dx1'), e.get('dy1')), '']
        for issue in it['issues']:
            st = issue.get('status_cn') or ''
            lines += ['## 问题：%s' % st, '',
                      '- 问题类型: %s' % issue.get('issue_type', ''),
                      '- 证据/错误: %s' % issue.get('evidence', ''),
                      '- 需要保留的特征: %s' % features(id_)['keep'],
                      '- 建议修改方向: %s' % issue.get('required_change', ''),
                      '']
        lines += ['## 通用要求', '']
        fdict = features(id_)
        for k, v in fdict.items():
            lines.append('- %s: %s' % (k, v))
        for tag in tags:
            m = meas[tag]
            orow = orient.get(tag, {})
            lines.append('- 朝向%d 测量: 宽度误差 %+.1f%% 深度误差 %+.1f%% 中心偏移 %.3f 最大越界 %.2f IoU %.3f；朝向: %s' % (
                m['o'], m['design']['werr'] * 100, m['design']['derr'] * 100, m['design']['center_offset'], m['design']['max_overflow'], m['design']['iou'], orow.get('status', '')))
            if m.get('blank_flags'):
                lines.append('  - 空白底板: ' + '；'.join(m['blank_flags']))
        if id_ in d10.get('items', []) or any(x['id'] == id_ for x in d10.get('items', [])):
            di = next((x for x in d10.get('items', []) if x['id'] == id_), None)
            if di and di.get('attackable_day10') == 'yes':
                lines += ['', '## 第十日兼容（缺失资源需重制）', '',
                          '- 分类: %s' % di.get('classification'),
                          '- 缺失资源: %s' % di.get('missing_resources'),
                          '- 现有素材证据: %s' % di.get('evidence'),
                          '- 必须变更: %s' % di.get('required_change'),
                          '- 现有素材路径: damage=%s；ruin=%s；collapse=%s' % (di.get('existing_damage_paths'), di.get('existing_ruin_paths'), di.get('existing_collapse_paths')),
                          '- 开场遮罩: %s（现有: %s）' % (di.get('world_overlay_key'), di.get('world_overlay_states'))]
        lines += ['', '## 文件', '',
                  '- 当前原画: ' + (', '.join(copied) if copied else '（无）'),
                  '- 目标网格模板: ' + ', '.join(tmpls),
                  '- 地面轮廓叠加: ' + ', '.join(overlays),
                  '- 游戏内截图（普通/网格）: ' + (', '.join(shots) if shots else '（见 02_新资源实机截图）')]
        (d / 'brief.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
        for issue in it['issues']:
            index_rows.append(dict(id=id_, group=g, status=issue.get('status_cn', ''),
                                   issue=issue.get('issue_type', ''),
                                   files='%s/%s/' % (g, id_), brief='%s/%s/brief.md' % (g, id_)))
    # index
    with open(PKG / 'index.csv', 'w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=['id', 'group', 'status', 'issue', 'files', 'brief'])
        w.writeheader()
        for r in index_rows:
            w.writerow(r)
    ov = sum(1 for it in items.values() if {r.get('status_cn') for r in it['issues']} >= {'需要设计决定', '第十日仍需处理'})
    md = ['# R11.6 美术返修输入', '',
          '- 覆盖 %d 个返修项（设计决定 %d 项 + 第十日损伤/废墟 %d 项，其中 %d 项同时存在两类问题）。' % (
              len(items), sum(1 for r in rework if r.get('status_cn') == '需要设计决定'),
              sum(1 for r in rework if r.get('status_cn') == '第十日仍需处理'), ov),
          '- 每项目录含 `brief.md`（具体错误、需保留特征、建议修改方向）、`current_*.png`（当前原画）、`target_grid_o*.png`（目标网格模板）、`ground_outline_o*.png`（原画+实测接地轮廓叠加）、`ingame_*`（游戏内普通/网格截图）。',
          '- 索引见 `index.csv`。', '']
    (PKG / 'README.md').write_text('\n'.join(md) + '\n', encoding='utf-8')
    print('rework pkg:', PKG, 'items:', len(items), 'rows:', len(index_rows))


if __name__ == '__main__':
    main()
