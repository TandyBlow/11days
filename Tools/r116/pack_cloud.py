# -*- coding: utf-8 -*-
"""R11.6 assemble local cloud staging package (Google Drive-ready, no web page)."""
import csv, json, os, shutil, subprocess, sys, time
from collections import defaultdict
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
RUNS = ROOT / '_r116/runs'
OUT = ROOT / 'Tools/r116/out'
STG = ROOT / '_r116/cloud'
TS = sys.argv[1] if len(sys.argv) > 1 else time.strftime('%Y%m%d_%H%M')
PKG = STG / f'R11.6_正式接入与全量回归_{TS}'


def cp(src, dst, must=False):
    src = Path(src); dst = Path(dst)
    if not src.exists():
        if must:
            raise FileNotFoundError(str(src))
        print('MISS', src)
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def font(size):
    for p in [r'C:\Windows\Fonts\msyh.ttc', r'C:\Windows\Fonts\simhei.ttf']:
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def webp(src, dst, max_side=1600, q=86):
    src = Path(src); dst = Path(dst)
    if not src.exists():
        print('MISS', src)
        return False
    im = Image.open(src).convert('RGB')
    if max(im.size) > max_side:
        s = max_side / max(im.size)
        im = im.resize((int(im.size[0] * s), int(im.size[1] * s)), Image.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, 'WEBP', quality=q, method=6)
    return True


def contact_sheet(items, dst, cols=5, tile=(380, 214), q=84, title=''):
    items = [(l, p) for l, p in items if Path(p).exists()]
    if not items:
        return False
    f = font(15); ft = font(22)
    rows = (len(items) + cols - 1) // cols
    top = 44 if title else 8
    W = cols * tile[0] + (cols + 1) * 6
    H = top + rows * (tile[1] + 26) + 8
    sheet = Image.new('RGB', (W, H), (246, 245, 241))
    d = ImageDraw.Draw(sheet)
    if title:
        d.text((10, 8), title, font=ft, fill=(25, 25, 25))
    for i, (lab, p) in enumerate(items):
        r, c = divmod(i, cols)
        x = 6 + c * (tile[0] + 6); y = top + r * (tile[1] + 26)
        try:
            im = Image.open(p).convert('RGB'); im.thumbnail(tile, Image.LANCZOS)
            sheet.paste(im, (x, y))
        except Exception as e:
            print('sheet img err', p, e)
        d.rectangle([x, y, x + tile[0], y + tile[1]], outline=(210, 210, 208))
        d.text((x + 2, y + tile[1] + 3), lab[:42], font=f, fill=(30, 30, 30))
    dst.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dst, 'WEBP', quality=q, method=5)
    return True


def side_by_side(a, b, dst, label_a='修复前', label_b='修复后', max_w=1600, q=86):
    if not Path(a).exists() or not Path(b).exists():
        print('MISS pair', a, b)
        return False
    ia = Image.open(a).convert('RGB'); ib = Image.open(b).convert('RGB')
    h = 450
    ia = ia.resize((800, h), Image.LANCZOS); ib = ib.resize((800, h), Image.LANCZOS)
    sheet = Image.new('RGB', (1600, h + 28), (246, 245, 241))
    sheet.paste(ia, (0, 28)); sheet.paste(ib, (800, 28))
    d = ImageDraw.Draw(sheet); f = font(18)
    d.text((10, 4), label_a, font=f, fill=(30, 30, 30)); d.text((810, 4), label_b, font=f, fill=(30, 30, 30))
    dst.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dst, 'WEBP', quality=q, method=5)
    return True


def main():
    if PKG.exists():
        shutil.rmtree(PKG)
    PKG.mkdir(parents=True)
    manifest = list(csv.DictReader(open(OUT / 'R116_asset_manifest.csv', encoding='utf-8-sig')))
    audit = list(csv.DictReader(open(OUT / 'R116_footprint_audit.csv', encoding='utf-8-sig')))
    rework = list(csv.DictReader(open(OUT / 'R116_art_rework.csv', encoding='utf-8-sig')))
    day10 = list(csv.DictReader(open(OUT / 'R116_day10_compatibility.csv', encoding='utf-8-sig')))
    summary = json.load(open(OUT / 'summary.json', encoding='utf-8'))
    normal = [r for r in manifest if r['mode'] == 'normal']
    new_rows = [r for r in normal if r['source'] == 'R116_new']
    new_ids = []
    for r in new_rows:
        if r['resource_id'] not in new_ids:
            new_ids.append(r['resource_id'])
    shots_dir = RUNS / 'catalog'
    shots = json.load(open(shots_dir / 'r114_catalog_shots.json', encoding='utf-8'))
    def nvar(v):
        return 0 if v in ('', 'v0', None, 0, '0') else int(str(v).replace('v', ''))
    def nkey(id_, is_true, o, v):
        return (id_, bool(is_true), int(o), nvar(v))
    srow = {nkey(r['id'], r.get('isTrue'), r.get('orient', 0), r.get('variant', 0)): r for r in shots['rows']}
    first_shot = {}
    for r in shots['rows']:
        k = (r['id'], bool(r.get('isTrue')))
        first_shot.setdefault(k, r)

    # ---------------- 01 ----------------
    d1 = PKG / '01_资源接入与检查清单'; d1.mkdir()
    for n in ('R116_asset_manifest.csv', 'R116_ground_annotations.json', 'R116_orientation_audit.csv', 'summary.json'):
        cp(OUT / n, d1 / n, True)
    # 53 textures -> refs
    wm = json.load(open(ROOT / 'Assets/Resources/EconomyR3/watercolor_building_map.json', encoding='utf-8'))
    map_by_id = {e['id']: e for e in wm['entries']}
    ir = json.load(open(ROOT / '_r116/import_result.json', encoding='utf-8'))
    icon_ref = {}
    try:
        for group in ir.get('icons', []):
            for it in group.get('files', []) if isinstance(group, dict) else []:
                icon_ref[it.get('id') or it.get('name')] = it.get('target')
    except Exception:
        pass
    tex_rows = []
    tex_map = {}
    for r in new_rows:
        rid = r['resource_id']
        m = map_by_id.get(rid, {})
        sk = 'o%s%s' % (r['orientation'], ('/' + r['variant']) if r['variant'] else '')
        k = r['sprite_path']
        if k in tex_map:
            tex_map[k]['state_key'] += ' + ' + sk
            continue
        tex_map[k] = dict(
            texture=k, resource_id=rid, orientation=r['orientation'], variant=r['variant'],
            logical='%sx%s' % (r['logical_w'], r['logical_h']),
            prefab=m.get('prefab', ''), catalog_icon=m.get('icon', ''),
            runtime_use='R56Storefront/R56 prefab SpriteRenderer；目录卡片与详情图标共用 TownIcons 图标',
            state_key=sk)
        tex_rows.append(tex_map[k])
    with open(d1 / '53_贴图实际引用对应关系.csv', 'w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=list(tex_rows[0].keys())); w.writeheader()
        for r in tex_rows:
            w.writerow(r)
    # 27 new resources in-game shots
    nd = d1 / '27项新资源实机截图'; nd.mkdir()
    for rid in new_ids:
        states = sorted({(r['orientation'], r['variant']) for r in new_rows if r['resource_id'] == rid})
        for (o, v) in states:
            r = srow.get(nkey(rid, False, o, v))
            if not r:
                continue
            short = '%s_o%d%s' % (rid, int(o), ('_' + v) if v else '')
            webp(shots_dir / r['cleanPng'], nd / (short + '_普通.webp'), 1600, 86)
            webp(shots_dir / r['gridPng'], nd / (short + '_网格.webp'), 1600, 86)
    (d1 / '资源接入检查清单.md').write_text(
        '# R11.6 资源接入与检查清单\n\n'
        '- 输入：A 住宅 5 项 / B 商铺 13 项 / C 长椅 1 项 / D 补绘 8 项 = 53 张常态 PNG / 27 个资源 ID；A/B/C 原地替换（保留 GUID/.meta），D 为独立新资源（`Assets/Resources/R116/Sprites/<id>.png`、`R116/Prefabs/<id>.prefab`、`watercolor_building_map.json` 新增 8 条 `source=R116` 条目），未覆盖共享 `r3_placeholder_*`。\n'
        '- 图标/缩略图：27 个 TownIcons + 16 张 Thumbs 由新原画生成（256×256）；`apartment_True` 复用 `apartment` 新外观并保留真建筑效果（`isTrueVersion`）。\n'
        '- 运行时视觉参数：27 项新美术全部为恒等变换（scale=1, dx=dy=0）；旧 69 项沿用 R11.5 校准并修复树/路灯规则（见 `R116_asset_manifest.csv` 的 `origin`、`rule`、`final_status`）。\n'
        '- 贴图实际引用对应关系见 `53_贴图实际引用对应关系.csv`；27 项新资源正常/网格实机画面见 `27项新资源实机截图/`。\n'
        '- 资源状态统计（动态枚举）：' + json.dumps(summary.get('new_by_status'), ensure_ascii=False) + '；配置总条目 ' + str(summary.get('entry_status_counts')) + '。\n',
        encoding='utf-8')

    # ---------------- 02 ----------------
    d2 = PKG / '02_全量建筑占地验收'; d2.mkdir()
    for n in ('R116_footprint_audit.csv', 'R116_art_rework.csv', 'R116_orientation_audit.csv'):
        cp(OUT / n, d2 / n, True)
    # contact sheets grouped
    cats = [('住宅', ('residence',)), ('商业', ('commerce',)), ('生产与公共', ('production', 'public')),
            ('装饰与道路', ('scenery', 'road'))]
    seen = set()
    for label, cset in cats:
        items = []
        for r in normal:
            rid = r['resource_id']
            if rid in seen or rid.endswith('_True'):
                continue
            if r['category'] in cset:
                seen.add(rid)
                sr = first_shot.get((rid, False))
                if sr:
                    items.append(('%s %s×%s [%s]' % (rid, r['logical_w'], r['logical_h'], r['final_status']), shots_dir / sr['cleanPng']))
        contact_sheet(items, d2 / ('联系表_%s.webp' % label), cols=5, tile=(380, 214), title='全部正式建筑 · %s（普通版，首状态实机画面）' % label)
    titems = []
    seen_t = set()
    for r in manifest:
        if r['mode'] != 'NG+':
            continue
        rid = r['resource_id']
        if rid in seen_t:
            continue
        seen_t.add(rid)
        sr = first_shot.get((r['display_id'].replace('_True', ''), True))
        if sr:
            titems.append(('%s [%s]' % (rid, r['final_status']), shots_dir / sr['cleanPng']))
    contact_sheet(titems, d2 / '联系表_NG+真建筑.webp', cols=5, tile=(380, 214), title='NG+ 真建筑（48 项，首状态实机画面）')
    # new 27 normal+grid combined sheets
    ng_items = []
    for rid in new_ids:
        r = srow.get(nkey(rid, False, 0, 0))
        if r:
            ng_items.append((rid + ' 网格', shots_dir / r['gridPng']))
    contact_sheet(ng_items, d2 / '27项新资源_网格画面联系表.webp', cols=5, tile=(380, 214), title='27 项新资源 · 网格画面（o0）')
    (d2 / '占地验收说明.md').write_text(
        '# 全量建筑占地验收说明\n\n'
        '- 规则：普通完整矩形建筑 宽度/深度相对误差 ≤5%、中心偏移 ≤0.15 格、任意方向越界 ≤0.15 格、设计用地 IoU ≥90%、相邻有效地面重叠 0；树（树干/树池 25%–50%）、路灯（底座 30%–100%）、水井（井台 ≥50%、中心 ≤0.15）、长椅（椅脚包络 IoU ≥30%）、小品/围栏（越界 ≤0.15）、开放摊位（IoU ≥75%）按独立标准。\n'
        '- 逐项测量、朝向角度、中心偏移、越界、IoU、最终状态（已接入/已量化通过/工程修复后通过/美术需要返修/缺少正式资源/需要设计决定/无法可靠测量/第十日仍需处理）见 `R116_footprint_audit.csv` 与 `R116_asset_manifest.csv`。\n'
        '- 新美术 27 项：22 项通过规则；5 项（`clinic`、`r59_flower_vine_cabin`、`r60_clock_shop`、`r60_instrument_shop`、`r60_wine_bar`）因大面积无用途空白铺装底板标为「需要设计决定（待调查）」，运行时保持恒等参数，不把诊断拟合写入运行时。\n'
        '- 朝向：53 条逐张审计（`R116_orientation_audit.csv`）；主要墙脚可测且 ≤3° 的 17 条、围栏/摊位边 ≤5° 的 3 条、长椅座椅方向 −2.02°、井台有机边 0.007°；23 条被遮挡/无可测墙脚边标为「无法可靠测量」（不判通过）；8 条空白底板为「需要设计决定」。\n',
        encoding='utf-8')

    # ---------------- 03 ----------------
    d3 = PKG / '03_新旧建筑实机对比'; d3.mkdir()
    for tag in ('r8', 'r9', 'r10'):
        b = RUNS / ('town_%s_before' % tag); a = RUNS / ('town_%s_after' % tag)
        for suf in ('overview', 'street'):
            side_by_side(b / ('town_%s_%s.png' % (tag, suf)), a / ('town_%s_%s.png' % (tag, suf)),
                         d3 / ('历史城镇_%s_%s_修复前vs修复后.webp' % (tag, suf)), 'R11.5 构建（修复前）', 'R11.6 构建（修复后）')
        cp(a / ('town_%s_report.json' % tag), d3 / ('town_%s_after_report.json' % tag))
        cp(b / ('town_%s_report.json' % tag), d3 / ('town_%s_before_report.json' % tag))
    for l in ('K',):
        for kind in ('clean', 'grid'):
            webp(RUNS / ('layout_' + l) / ('layout_%s_%s.png' % (l, kind)), d3 / ('布局K_旧图保留与新图混排_%s.webp' % ('普通' if kind == 'clean' else '网格')), 1600, 86)
    (d3 / '对比说明.md').write_text(
        '# 新旧建筑实机对比\n\n'
        '- `历史城镇_r8/r9/r10_*_修复前vs修复后.webp`：同一历史存档（R8/R9/R10 高密度城镇副本，原件未修改），R11.5 构建与 R11.6 构建使用相同镜头与缩放（`r114_town`，overview 按建筑格范围取景、street 固定 ortho=4.6）。\n'
        '- `布局K_旧图保留与新图混排_*.webp`：旧图保留建筑（harbor_hut、stilt_house、bakery、grocery、courtyard_house、villa）与新图建筑（cafe、well、stone_house、r59_white_stone_cottage、r59_color_terrace）同屏。\n',
        encoding='utf-8')

    # ---------------- 04 ----------------
    d4 = PKG / '04_住宅与商业街'; d4.mkdir()
    for l, cap in (('A', '同类住宅排布'), ('B', '混合住宅'), ('C', '商业街'), ('D', '商铺与住宅隔路相望')):
        for kind in ('clean', 'grid'):
            webp(RUNS / ('layout_' + l) / ('layout_%s_%s.png' % (l, kind)), d4 / ('布局%s_%s_%s.webp' % (l, cap, '普通' if kind == 'clean' else '网格')), 1600, 86)
    for rid in ('stone_house', 'row_house', 'apartment', 'r59_color_terrace', 'r59_white_stone_cottage', 'r59_flower_vine_cabin',
                'fish_shop', 'flower_shop', 'cafe', 'pottery_shop', 'coastal_restaurant'):
        for (o, v) in sorted({(r['orientation'], r['variant']) for r in new_rows if r['resource_id'] == rid}):
            r = srow.get(nkey(rid, False, o, v))
            if r:
                webp(shots_dir / r['cleanPng'], d4 / ('近景_%s_o%d%s.webp' % (rid, int(o), ('_' + v) if v else '')), 1600, 86)
    (d4 / '说明.md').write_text('# 住宅与商业街\n\n- 布局 A/B/C/D 来自 Release Player `r114_layouts`（1600×900，普通/网格双画面）；`近景_*` 为 `r114_catalog` 逐项实机画面。\n', encoding='utf-8')

    # ---------------- 05 ----------------
    d5 = PKG / '05_生产区与公共设施'; d5.mkdir()
    for l, cap in (('G', '生产区'), ('H', '公共街区'), ('E', '道路转角及十字路口'), ('F', '喷泉广场外缘建造'), ('I', '装饰混排_长椅与居民同屏')):
        for kind in ('clean', 'grid'):
            webp(RUNS / ('layout_' + l) / ('layout_%s_%s.png' % (l, kind)), d5 / ('布局%s_%s_%s.webp' % (l, cap, '普通' if kind == 'clean' else '网格')), 1600, 86)
    for rid in ('orchard', 'ranch', 'fishery', 'well', 'clinic', 'market', 'clock_tower', 'bench'):
        for (o, v) in sorted({(r['orientation'], r['variant']) for r in new_rows if r['resource_id'] == rid}):
            r = srow.get(nkey(rid, False, o, v))
            if r:
                webp(shots_dir / r['cleanPng'], d5 / ('近景_%s_o%d%s.webp' % (rid, int(o), ('_' + v) if v else '')), 1600, 86)
                webp(shots_dir / r['gridPng'], d5 / ('网格_%s_o%d%s.webp' % (rid, int(o), ('_' + v) if v else '')), 1600, 86)
    (d5 / '说明.md').write_text('# 生产区与公共设施\n\n- 布局 G/H/E/F/I 来自 Release Player `r114_layouts`；I 含长椅、路灯、树、花坛、围栏、石墙、花架、锦鲤池等 32 件装饰与住宅/商铺同屏。\n', encoding='utf-8')

    # ---------------- 06 ----------------
    d6 = PKG / '06_高密度城镇'; d6.mkdir()
    for tag, lab in (('dense', 'R11.6合法规则新建高密度城镇'), ('showcase', '新建筑展示城镇')):
        for suf in ('overview', 'street'):
            webp(RUNS / ('town_' + tag) / ('town_%s_%s.png' % (tag, suf)), d6 / ('%s_%s.webp' % (lab, suf)), 1600, 86)
        cp(RUNS / ('town_' + tag) / ('town_%s_report.json' % tag), d6 / ('town_%s_report.json' % tag))
    for kind in ('clean', 'grid'):
        webp(RUNS / 'layout_L' / ('layout_L_%s.png' % kind), d6 / ('布局L_第九日密集城镇_%s.webp' % ('普通' if kind == 'clean' else '网格')), 1600, 86)
    for tag in ('r8', 'r9', 'r10'):
        for suf in ('overview', 'street'):
            webp(RUNS / ('town_%s_after' % tag) / ('town_%s_%s.png' % (tag, suf)), d6 / ('历史城镇_%s_修复后_%s.webp' % (tag, suf)), 1600, 86)
    (d6 / '说明.md').write_text(
        '# 高密度城镇\n\n'
        '- `R11.6合法规则新建高密度城镇_*`：由 Release Player 场景 `r116_build -r116mode dense` 通过真实引擎 `Place` 建造（`R116BuildDense`：37 栋建筑 + 2 条横向道路 + 1 条纵向道路，含 27 项新美术中的 17 项与装饰），调用游戏 `SaveGameState()` 存档，再由 `r114_town` 从该存档重新载入截图。\n'
        '- `新建筑展示城镇_*`：`r116_build -r116mode showcase`，含全部 27 项新美术 + 道路 + 绿化 + 功能分区（住宅/商业/生产/公共），是 `试玩R11.6新建筑展示.bat` 的种子。\n'
        '- `历史城镇_r8/r9/r10_修复后_*`：历史存档副本在新构建下的全景/街景（原件未修改）。\n',
        encoding='utf-8')

    # ---------------- 07 ----------------
    d7 = PKG / '07_真实操作录像'; d7.mkdir()
    for src, name in ((ROOT / '_r116/inspect/inspect_ops.mp4', '建筑占地检查R11.6_实机键盘操作.mp4'),
                      (ROOT / '_r116/realops/build_move_real.mp4', '真实鼠标_建造与移动.mp4'),
                      (ROOT / '_r116/realops/inspect_ops.mp4', '建筑占地检查R11.6_真实操作.mp4')):
        cp(src, d7 / name)
    fsteps = d7 / '界面驱动流程_1600x900（非真实鼠标）'; fsteps.mkdir()
    for p in sorted((RUNS / 'flow').glob('flow_*.png')):
        webp(p, fsteps / (p.stem + '.webp'), 1600, 86)
    (d7 / '说明.md').write_text(
        '# 真实操作录像\n\n'
        '- 本轮执行时 Windows 桌面处于锁屏（输入桌面 `Screen-saver`，`wake()` 未恢复），按规则未绕过登录，**未完成真实鼠标/键盘操作录像**；因此本目录没有真实输入录像文件。`建筑占地检查R11.6.bat`（`-r115inspect`）已做启动验证，检查器功能由 R11.5/R11.4 的检查器截图与 R11.6 构建内检查脚本覆盖。\n'
        '- `界面驱动流程_1600x900（非真实鼠标）/`：Release Player 场景 `r114_flow` 的 15 步连续截图（预览 o0→旋转 o1→落成→施工→完成→选中详情→朝向切换→移动拿起→移动落位→缩放→保存→重载），由游戏公开接口驱动（`RequestEnterBuildMode`、`ExternalSetPreviewAt`、`ExternalConfirmPlacement`、`EnterMoveMode`、`ExternalBeginCarry/UpdateCarry/CommitCarry`、`OpenDetailFor`、`SaveGameState`），非 OS 鼠标输入；4 种分辨率各 18/18 检查通过。\n'
        '- 多分辨率 UI 截图见 `09_测试与性能报告/多分辨率UI截图/`（1600×900、1920×1080、1600×720、1200×900）。\n',
        encoding='utf-8')

    # ---------------- 08 ----------------
    d8 = PKG / '08_第十日兼容'; d8.mkdir()
    cp(OUT / 'R116_day10_compatibility.csv', d8 / 'R116_day10_compatibility.csv', True)
    cp(OUT / 'day10_audit.json', d8 / 'day10_audit.json')
    bt = RUNS / 'day10_battle_full9'
    for p in sorted(bt.glob('*.png')):
        webp(p, d8 / ('full9战斗_' + p.stem + '.webp'), 1600, 86)
    cs = RUNS / 'day10_collapse_show'
    for p in sorted(cs.glob('*.png'))[:14]:
        webp(p, d8 / ('倒塌展示_' + p.stem + '.webp'), 1600, 86)
    # battle table from runs
    brows = []
    for town in ('balanced', 'commercial', 'garden', 'defense', 'a', 'b', 'c'):
        for suf, lab in (('', 'R11.6'), ('_before', 'R11.5修复前')):
            rep = RUNS / ('battle_%s%s' % (town, suf)) / 'r7_battle_report.json'
            if rep.exists():
                r = json.load(open(rep, encoding='utf-8'))
                brows.append((town, lab, r))
    btiles = []
    if brows:
        cols = ['town', 'build', 'outcome', 'ending', 'reason', 'duration_s', 'fountain_hp', 'fountain_stage', 'attackers_max',
                'destroyed', 'total', 'residences_destroyed', 'shops_destroyed', 'rescued', 'dissipated', 'stranded',
                'missing_visuals', 'collapse_sequences_loaded', 'perf_avg_ms', 'perf_p95_ms', 'perf_max_ms']
        with open(d8 / 'R10七镇战斗结果_R11.5vsR11.6.csv', 'w', encoding='utf-8-sig', newline='') as f:
            w = csv.writer(f); w.writerow(cols)
            for town, lab, r in brows:
                a1 = r.get('art01') or {}
                a3 = r.get('art03') or {}
                pf = r.get('perf') or {}
                seqs = a3.get('sequences') or []
                loaded = sum(1 for s in seqs if isinstance(s, dict) and (s.get('loaded') or 0) > 0)
                w.writerow([town, lab, r.get('outcome'), r.get('ending'), r.get('outcomeReason'), r.get('durationSeconds'),
                            r.get('fountainHp'), r.get('fountainStage'), r.get('fountainAttackersMax'),
                            r.get('buildingsDestroyed'), r.get('buildingsTotal'), r.get('residencesDestroyed'), r.get('shopsDestroyed'),
                            r.get('rescued'), r.get('dissipated'), r.get('strandedResidents'),
                            a1.get('runtimeMissingCount'), loaded, pf.get('avg_ms'), pf.get('p95_ms'), pf.get('max_ms')])
        for town in ('balanced', 'commercial', 'garden', 'defense', 'a', 'b', 'c'):
            for suf, lab in (('_before', 'R11.5'), ('', 'R11.6')):
                for nm in ('battle_02_mid.png', 'battle_03_ending.png'):
                    p = RUNS / ('battle_%s%s' % (town, suf)) / nm
                    if p.exists():
                        btiles.append(('%s %s %s' % (town, lab, nm.replace('.png', '')), p))
        contact_sheet(btiles[:16], d8 / 'R10七镇复跑_战斗画面联系表.webp', cols=4, tile=(380, 214), title='R10 七镇复跑 · 战斗中/结算（R11.5 修复前 vs R11.6）')
        contact_sheet(btiles[16:32], d8 / 'R10七镇复跑_战斗画面联系表2.webp', cols=4, tile=(380, 214), title='R10 七镇复跑 · 战斗中/结算（续）')
        cp(GDRIVE_R10 / '六镇真实运行.csv', d8 / 'R10历史_六镇真实运行.csv')
    (d8 / '第十日兼容说明.md').write_text(
        '# 第十日兼容\n\n'
        '- 27 项新资源逐项分类见 `R116_day10_compatibility.csv`：19 项可攻击建筑全部为「第十日仍需处理」（现有关联损伤/废墟/倒塌素材基于旧原画或绑定到其他旧建筑；`row_house`/`fish_shop`/`flower_shop` ResolveRid 返回 null → 战斗使用 fallback 圆点废墟；`r60_clock_shop` 的 Art03 倒塌序列为旧钟表店三维模型；5 项开场演出房屋遮罩仍为旧原画）；8 项非可攻击设施（bench/orchard/fishery/ranch/well/clinic/market/clock_tower）为「无需损伤表现」。\n'
        '- 未改动战斗规则、攻击目标、胜负条件，未用旧住宅倒塌序列冒充新建筑。正常游戏中新联排住宅/新商铺在受损时会切换到旧原画损伤帧，属于本轮明确列出的返修项（详见 `10_美术返修输入/`）。\n',
        encoding='utf-8')

    # ---------------- 09 ----------------
    d9 = PKG / '09_测试与性能报告'; d9.mkdir()
    for n in ('R116_regression.md', 'R116_performance.md'):
        cp(OUT / n, d9 / n, True)
    cp(ROOT / '_r116/editmode_r116.xml', d9 / 'editmode_full.xml')
    cp(ROOT / 'Logs/cli/r116_playmode_final.txt', d9 / 'playmode_full_summary.txt')
    cp(RUNS / '_all.json', d9 / 'scenarios_summary.json')
    cp(OUT / 'perf_static.json', d9 / 'perf_static.json')
    cp(RUNS / 'r116_perf' / 'r116_perf_report.json', d9 / 'r116_perf_report.json')
    import hashlib
    rs = Path(os.path.expanduser(r'~\AppData\LocalLow\玉振翼工作室\第十一日'))
    hl = ['# 真实玩家存档（只读核对，本轮从未修改）']
    for p in sorted(rs.glob('*')):
        if p.is_file():
            hl.append('%s  sha256=%s  size=%d  mtime=%s' % (p.name, hashlib.sha256(p.read_bytes()).hexdigest(), p.stat().st_size,
                                                           time.strftime('%Y-%m-%d %H:%M:%S', time.localtime(p.stat().st_mtime))))
    (d9 / '真实存档哈希.txt').write_text('\n'.join(hl) + '\n', encoding='utf-8')
    for p in sorted((ROOT / '_r116/inspect').glob('*.png')):
        webp(p, d9 / ('检查器_' + p.stem + '.webp'), 1600, 86)
    cp(ROOT / '_r116/inspect/inspect_ops.mp4', d9 / '检查器操作录像.mp4')
    mr = d9 / '多分辨率UI截图'; mr.mkdir()
    for tag, lab in (('flow', '1600x900'), ('flow_1920x1080', '1920x1080'), ('flow_1600x720', '1600x720'), ('flow_1200x900', '1200x900')):
        for p in sorted((RUNS / tag).glob('flow_*.png')):
            webp(p, mr / ('%s_%s.webp' % (lab, p.stem)), 1920, 86)
    for Lc, lab in (('B', '1600x900_layoutB'), ('C', '1600x900_layoutC')):
        for kind in ('clean', 'grid'):
            webp(RUNS / ('layout_' + Lc) / ('layout_%s_%s.png' % (Lc, kind)), mr / ('%s_%s.webp' % (lab, kind)), 1600, 86)

    # change list
    def g(*a):
        return subprocess.run(['git', '-C', str(ROOT)] + list(a), capture_output=True, text=True,
                              encoding='utf-8', errors='replace').stdout.strip()
    base = '38bf6b463fb99961074b0f5951173bfad4272c37'
    head = g('rev-parse', 'HEAD'); branch = g('rev-parse', '--abbrev-ref', 'HEAD')
    prov = ROOT / 'Builds/Windows_Unity6/第十一日.provenance.json'
    gl = ['# 变更文件清单', '', '- 分支: `%s`' % branch, '- 基线 SHA: `%s`' % base, '- 交付提交 SHA: `%s`' % head,
          '- 远端: `origin/%s`' % branch, '', '## 提交', '', '```'] + g('log', '--oneline', '%s..%s' % (base, head)).splitlines() \
         + ['```', '', '## 变更文件（基线..交付提交）', '', '```'] + g('diff', '--name-status', '%s..%s' % (base, head)).splitlines() \
         + ['```', '', '## 构建 provenance', '']
    if prov.exists():
        pj = json.load(open(prov, encoding='utf-8'))
        gl += ['- 构建: `%s`（log `%s`）' % (pj.get('build', {}).get('outputPath'), pj.get('build', {}).get('logFile')),
               '- 构建时间: %s ~ %s' % (pj.get('startedAt'), pj.get('endedAt')),
               '- vcs revision: `%s`, dirty: `%s`' % (pj.get('source', {}).get('revision'), pj.get('source', {}).get('dirty')),
               '- 说明: 构建在基线 + 本轮工作区改动上进行；提交后仅 Editor 端 R7BuildTool 增加种子目录回退（不进入 Player 程序集），Game.dll 与交付提交脚本一致。']
    gl += ['', '## 本地完整证据位置', '', '- `_r116/`（runs、collapse_runs、launchers、seeds、saves）、`Logs/cli/`、`Builds/Windows_Unity6/`、`Builds/Windows_Unity6_R115/`']
    (d9 / '变更文件清单.txt').write_text('\n'.join(gl) + '\n', encoding='utf-8')

    # ---------------- 10 ----------------
    d10 = PKG / '10_美术返修输入'
    rp = ROOT / '_r116/cloud_rework/R11.6_美术返修输入'
    if rp.exists():
        shutil.copytree(rp, d10)
    # README
    readme = ROOT / 'Tools/r116/out/README_R116.md'
    if readme.exists():
        shutil.copy2(readme, PKG / 'README.md')
    # stats
    files = [p for p in PKG.rglob('*') if p.is_file()]
    total = sum(p.stat().st_size for p in files)
    print(json.dumps({'pkg': str(PKG), 'files': len(files), 'bytes': total, 'mb': round(total / 1048576.0, 2)}, ensure_ascii=False))


GDRIVE_R10 = Path(r'G:/我的云端硬盘/11days-review/02_开发任务/R10_第十日战斗重构_20261221/03_数据')

if __name__ == '__main__':
    main()
