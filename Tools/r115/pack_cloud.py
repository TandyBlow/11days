# -*- coding: utf-8 -*-
"""Assemble R11.5 local cloud staging package (no upload)."""
import csv, json, os, shutil, subprocess, sys, time
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
RUNS = ROOT / '_r115/runs'
STG = ROOT / '_r115/cloud'
TS = sys.argv[1] if len(sys.argv) > 1 else time.strftime('%Y%m%d_%H%M')
PKG = STG / f'R11.5_建筑真实占地校准_{TS}'

def cp(src, dst, must=False):
    src = Path(src); dst = Path(dst)
    if not src.exists():
        if must: raise FileNotFoundError(str(src))
        print('MISS', src); return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True

def font(size):
    for p in [r'C:\Windows\Fonts\msyh.ttc', r'C:\Windows\Fonts\simhei.ttf']:
        if os.path.exists(p): return ImageFont.truetype(p, size)
    return ImageFont.load_default()

def webp(src, dst, max_side=1280, q=82):
    src = Path(src); dst = Path(dst)
    if not src.exists(): return False
    im = Image.open(src).convert('RGB')
    if max(im.size) > max_side:
        s = max_side / max(im.size); im = im.resize((int(im.size[0] * s), int(im.size[1] * s)), Image.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, 'WEBP', quality=q, method=6)
    return True

def contact_sheet(items, dst, cols=6, tile=(320, 180), q=80, title=''):
    """items: list of (label, image_path)."""
    items = [(l, p) for l, p in items if Path(p).exists()]
    if not items: return False
    f = font(15); ft = font(22)
    rows = (len(items) + cols - 1) // cols
    top = 44 if title else 8
    W = cols * tile[0] + (cols + 1) * 6; H = top + rows * (tile[1] + 24) + 8
    sheet = Image.new('RGB', (W, H), (246, 245, 241))
    d = ImageDraw.Draw(sheet)
    if title: d.text((10, 8), title, font=ft, fill=(25, 25, 25))
    for i, (lab, p) in enumerate(items):
        r, c = divmod(i, cols)
        x = 6 + c * (tile[0] + 6); y = top + r * (tile[1] + 24)
        try:
            im = Image.open(p).convert('RGB'); im.thumbnail(tile, Image.LANCZOS)
            sheet.paste(im, (x, y))
        except Exception:
            pass
        d.rectangle([x, y, x + tile[0], y + tile[1]], outline=(210, 210, 205))
        d.text((x + 2, y + tile[1] + 2), lab[:34], font=f, fill=(30, 30, 30))
    dst.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dst, 'WEBP', quality=q, method=5)
    return True

def git(*args):
    r = subprocess.run(['git'] + list(args), cwd=str(ROOT), capture_output=True, text=True, encoding='utf-8', errors='replace')
    return r.stdout.strip()

def main():
    if PKG.exists(): shutil.rmtree(PKG)
    PKG.mkdir(parents=True)
    vf = json.load(open(ROOT / 'Tools/r115/out/R115_visual_fit.json', encoding='utf-8'))['entries']
    vf_by = {e['id']: e for e in vf}
    summary = json.load(open(ROOT / 'Tools/r115/out/summary.json', encoding='utf-8'))
    shots_dir = RUNS / 'catalog'
    shots = json.load(open(shots_dir / 'r114_catalog_shots.json', encoding='utf-8')) if (shots_dir / 'r114_catalog_shots.json').exists() else json.load(open(ROOT / '_r114/catalog_after/r114_catalog_shots.json', encoding='utf-8'))
    if not (shots_dir / 'r114_catalog_shots.json').exists(): shots_dir = ROOT / '_r114/catalog_after'
    old_shots_dir = ROOT / '_r114/catalog_after'
    shot_map = {}
    for r in shots['rows']:
        shot_map[(r['id'], bool(r.get('isTrue')), r.get('orient', 0), r.get('variant', 0))] = r

    # ---------- 01 data ----------
    d01 = PKG / '01_量化验收数据'; d01.mkdir()
    cp(ROOT / 'Tools/r115/out/R115_visual_fit.json', d01 / 'R115_visual_fit.json', True)
    cp(ROOT / 'Tools/r115/out/R115_art_todo.csv', d01 / 'R115_art_todo.csv', True)
    cp(ROOT / 'Tools/r115/out/summary.json', d01 / 'summary.json', True)
    cp(ROOT / 'Tools/r115/out/数据说明.md', d01 / '数据说明.md', True)
    # 02 annotations
    d02 = PKG / '02_接地轮廓标注'; d02.mkdir()
    cp(ROOT / 'Tools/r115/out/R115_ground_annotations.json', d02 / 'R115_ground_annotations.json', True)
    (d02 / '标注方法摘要.md').write_text(
        '# 接地轮廓标注方法摘要\n\n'
        '- 对每张原画（1200×1200）识别实际接地实体（墙脚、台阶、露台、庭院、围栏、椅脚、摊位车轮/货架），排除屋顶/烟囱/招牌/树冠/雨棚/投影/透明留白。\n'
        '- 标注为地图格坐标多边形（`groundVerticesCells`，u 右下、v 左下，锚点 (600,1150)px 上原点）；优先取制作脚本/打包目标 cells 与 R60 `CUT_POLY` 多边形，其次按底边接地线 RANSAC + 墙脚人工核对。\n'
        '- 完整字段、可信度、依据见 `R115_ground_annotations.json`（158 条：114 high、36 medium、8 placeholder）；逐项可视化标注图见 `07_美术重绘输入包/` 中 19 项 `ground_annotation.png` 与 8 项占位 `target_grid.png`。\n'
        '- 量化规则与投影换算见 `01_量化验收数据/数据说明.md`。\n', encoding='utf-8')
    # CSV with evidence filled
    rows = list(csv.DictReader(open(ROOT / 'Tools/r115/out/R115_footprint_audit.csv', encoding='utf-8-sig')))
    def grp(id_):
        return '01_住宅' if id_ in ('stone_house', 'row_house', 'r59_flower_vine_cabin', 'r59_color_terrace', 'r59_white_stone_cottage') else ('03_公共与装饰' if id_ == 'bench' else '02_商铺')
    for r in rows:
        rid = r['resource_id']; base = rid[:-5] if rid.endswith('_True') else rid
        st = r['status']; o = int(r['orientation'] or 0); vv = (r['variant'] or '').strip(); v = 1 if vv == 'v1' else (2 if vv == 'v2' else 0); is_true = r['mode'] == 'NG+'
        if st == 'needs_redraw':
            r['evidence'] = f"07_美术重绘输入包/{grp(base)}/{base}/" + ('ground_annotation_o1.webp' if o == 1 else 'ground_annotation.png')
        elif st == 'missing_art':
            r['evidence'] = f"07_美术重绘输入包/90_缺失美术_无原画/{base}/target_grid.png"
        else:
            sr = shot_map.get((base, is_true, o, v)) or shot_map.get((base, is_true, o, 0)) or shot_map.get((base, False, o, v)) or shot_map.get((base, False, o, 0))
            if sr:
                r['evidence'] = '03_修复前后对比/实机全目录_修复后/' + Path(sr['cleanPng']).name.replace('_clean.png', '.webp')
    with open(d01 / 'R115_footprint_audit.csv', 'w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)

    # ---------- 03 before/after ----------
    d03 = PKG / '03_修复前后对比'; d03.mkdir()
    cat_after = d03 / '实机全目录_修复后'; cat_after.mkdir()
    for r in shots['rows']:
        src = shots_dir / r['cleanPng']
        if src.exists(): webp(src, cat_after / (Path(r['cleanPng']).name.replace('_clean.png', '.webp')))
    # overview sheets (normal non-true o0v0 + all)
    base_rows = [r for r in shots['rows'] if not r.get('isTrue') and r.get('orient', 0) == 0 and r.get('variant', 0) == 0]
    items = [(f"{r['displayId']} ({r['name']})", shots_dir / r['cleanPng']) for r in base_rows]
    for i in range(0, len(items), 40):
        contact_sheet(items[i:i + 40], d03 / f'全目录修复后_总览_{i // 40 + 1}.webp', cols=5, tile=(360, 203),
                      title=f'R11.5 全目录修复后实机（普通目录朝向0 外观0，{i + 1}-{min(i + 40, len(items))} / {len(items)}）')
    # R11.4 vs R11.5 representative pairs
    pairs = ['harbor_hut', 'garden_cabin', 'courtyard_house', 'r59_grape_courtyard', 'r60_barber', 'r60_fish_stall', 'r61_bike_rack', 'apartment', 'stone_house', 'fish_shop', 'cafe', 'r59_color_terrace']
    pair_items = []
    for pid in pairs:
        sr = shot_map.get((pid, False, 0, 0))
        if not sr: continue
        after_p = shots_dir / sr['cleanPng']; before_p = old_shots_dir / sr['cleanPng']
        if not after_p.exists(): continue
        a = Image.open(after_p).convert('RGB'); b = Image.open(before_p).convert('RGB') if before_p.exists() else Image.new('RGB', a.size, (230, 230, 230))
        w = 800; h = int(a.size[1] * w / a.size[0])
        a = a.resize((w, h), Image.LANCZOS); b = b.resize((w, h), Image.LANCZOS)
        out = Image.new('RGB', (w * 2 + 8, h + 30), (245, 245, 245)); dd = ImageDraw.Draw(out)
        out.paste(b, (0, 30)); out.paste(a, (w + 8, 30))
        ff = font(17)
        dd.text((6, 4), f'{pid}  R11.4（左） vs R11.5（右）', font=ff, fill=(20, 20, 20))
        p = d03 / f'对比_{pid}.webp'; out.save(p, 'WEBP', quality=84, method=6); pair_items.append((pid, p))
    contact_sheet(pair_items, d03 / '修复前后代表对比_总览.webp', cols=2, tile=(760, 230), q=86, title='R11.4（左） vs R11.5（右）同机位实机对比（12 项代表，含 7 项 R11.4 错判）')
    cp(shots_dir / 'r114_catalog_shots.json', d03 / 'R115_catalog_shots.json')
    # inspector
    insp = ROOT / '_r115/inspect'
    if insp.exists():
        di = d03 / '检查入口R11.5'; di.mkdir()
        for p in sorted(insp.glob('*.png')):
            webp(p, di / (p.stem + '.webp'), max_side=1600, q=84)
        for p in sorted(insp.glob('*.mp4')):
            cp(p, di / p.name)
    (d03 / '对比说明.md').write_text(
        '# 修复前后对比说明\n\n'
        '- `实机全目录_修复后/`：R11.5 Release Player `r114_catalog` 全目录 208 个状态（96 普通 + 48 NG+ + 外观/朝向变体）实机截图 WebP；原始 PNG 与逐镜头元数据留在本地 `_r115/runs/catalog/`（`r114_clean/`、`r114_grid/`、`r114_catalog_shots.json` 副本见本目录）。\n'
        '- `全目录修复后_总览_*.webp`：普通目录朝向 0/外观 0 的 96 项目录联系表（含 8 个占位）。\n'
        '- `对比_*.webp` 与 `修复前后代表对比_总览.webp`：同一目录镜头 R11.4 构建（左，旧 fit）与 R11.5 构建（右，R115 配置）对比；含 7 项 R11.4 错判（stone_house、fish_shop、cafe、r59_color_terrace 等在右图保留自然比例并标为待重绘）。\n'
        '- `检查入口R11.5/`：`-r115inspect` 独立检查入口的截图与操作录像（通过窗口消息驱动、非真实鼠标；桌面锁屏期间采集，已如实标注）。\n', encoding='utf-8')
    # 04 real town
    d04 = PKG / '04_真实城镇验证'; d04.mkdir()
    towns = d04 / '历史城镇_R8_R9_R10'; towns.mkdir()
    for t in ['r8', 'r9', 'r10']:
        rdir = RUNS / f'town_{t}'
        before_log = ROOT / f'_r114/town_after_{t}'  # R11.4 after as "before" for R11.5
        for p in sorted(rdir.glob('*.png')):
            webp(p, towns / (p.stem + '.webp'), max_side=1600, q=84)
        for p in sorted(rdir.glob('*.json')):
            if p.name.startswith('town_') or p.name.startswith('result_') or p.name == '_run.json':
                cp(p, towns / p.name)
        if before_log.exists():
            for p in sorted(before_log.glob('*.png')):
                webp(p, towns / ('R11.4_' + p.stem + '.webp'), max_side=1600, q=82)
    lays = d04 / '布局A-I'; lays.mkdir()
    lay_items = []
    for L in 'ABCDEFGHI':
        rdir = RUNS / f'layout_{L}'
        for p in sorted(rdir.glob('*.png')):
            webp(p, lays / (p.stem + '.webp'), max_side=1600, q=84)
        for p in sorted(rdir.glob('*.json')):
            cp(p, lays / p.name)
        cl = rdir / f'layout_{L}_clean.png'
        if cl.exists(): lay_items.append((f'布局{L}', cl))
    contact_sheet(lay_items, d04 / '布局A-I_总览.webp', cols=3, tile=(520, 293), q=84, title='布局 A–I 实机总览（住宅密集/混排/商业街/生产/相邻/转角/广场外缘/装饰/NG+）')
    flowd = d04 / '流程与存读档'; flowd.mkdir()
    for rn in ['flow', 'reload']:
        rdir = RUNS / rn
        for p in sorted(rdir.glob('*.png')):
            webp(p, flowd / (p.stem + '.webp'), max_side=1600, q=84)
        for p in sorted(rdir.glob('*.json')):
            cp(p, flowd / (rn + '_' + p.name))
    d10 = d04 / '第十日'; d10.mkdir()
    cr = RUNS / 'day10_collapse_show'
    for p in sorted(cr.glob('r8_show_*.png')):
        if any(k in p.stem for k in ['_0_intact', '_1_first', '_3_mid', '_4_late', '_5_ruin']):
            webp(p, d10 / (p.stem + '.webp'), max_side=1280, q=82)
    for p in sorted(cr.glob('*.json')):
        cp(p, d10 / ('collapse_' + p.name))
    br = RUNS / 'day10_battle_full9'
    for p in sorted(br.glob('*.png')):
        webp(p, d10 / (p.stem + '.webp'), max_side=1280, q=84)
    for p in sorted(br.glob('*.json')):
        cp(p, d10 / ('battle_' + p.name))
    (d04 / '验证说明.md').write_text(
        '# 真实游戏验证说明\n\n'
        '- 全部截图/报告来自 R11.5 Windows Release Player（1600×900，`-savedir` 隔离目录；真实存档目录前后哈希一致，见各 `_run.json` 的 `real_before/real_after/real_unchanged`）。\n'
        '- 历史城镇：R8/R9/R10 历史存档副本（`_r114/historical_saves/`），`r114_town` 场景；同时保留 R11.4 同名截图（`R11.4_*`）作为修复前对比。\n'
        '- 布局 A–I：住宅密集(A)、住宅混排(B)、商业街(C)、农田生产(D)、住宅/商铺/公共/装饰相邻(E)、道路转角(F)、喷泉广场外缘(G)、装饰(H)、NG+(I)。\n'
        '- 流程与存读档：`r114_flow`（预览/落成/旋转/移动/选中）与 `r114_reload`（存档重载后 sprite/collider/PPU/视觉中心一致，含 R11.5 新增断言）。\n'
        '- 第十日：`r8_show` 四朝向倒塌 3D 序列（首帧/中段/末帧/废墟）与 `r7_battle` formal_natural_full9 冒烟（victory/good/好结局）。\n'
        '- 说明：桌面锁屏期间自动化采集；检查入口操作由窗口消息驱动，不等同真实鼠标验收。\n', encoding='utf-8')
    # 05 tests
    d05 = PKG / '05_测试回归'; d05.mkdir()
    for src, dst in [(ROOT / 'Tools/r115/out/R115_regression.md', d05 / 'R115_regression.md'),
                     (ROOT / 'Logs/cli/r115_editmode_run.txt', d05 / 'r115_editmode_full.txt'),
                     (ROOT / 'Logs/cli/r115_buildspec_run.txt', d05 / 'r115_buildspec_only.txt'),
                     (ROOT / 'Logs/cli/r115_playmode_final.txt', d05 / 'r115_playmode_full.txt')]:
        cp(src, dst)
    allruns = json.load(open(RUNS / '_all.json', encoding='utf-8')) if (RUNS / '_all.json').exists() else []
    json.dump(allruns, open(d05 / 'scenarios_summary.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    (d05 / '代码与提交.md').write_text(
        f"# 代码与提交\n\n- 分支：`{git('rev-parse','--abbrev-ref','HEAD')}`\n- HEAD：`{git('rev-parse','HEAD')}`\n- 基线：`f4ed91d0`\n\n## 本次提交\n```\n{git('log','--oneline','f4ed91d0..HEAD')}\n```\n\n## 变更文件\n```\n{git('diff','--stat','f4ed91d0..HEAD')}\n```\n", encoding='utf-8')
    # 06 placeholder
    d06 = PKG / '06_占位建筑调查'; d06.mkdir()
    cp(ROOT / 'Tools/r115/out/R115_placeholder_audit.md', d06 / 'R115_placeholder_audit.md', True)
    pitems = []
    for pid in ['apartment', 'orchard', 'fishery', 'ranch', 'well', 'clinic', 'market', 'clock_tower']:
        sr = shot_map.get((pid, False, 0, 0))
        if sr and (shots_dir / sr['cleanPng']).exists(): pitems.append((pid, shots_dir / sr['cleanPng']))
        sr2 = shot_map.get((pid, True, 0, 0))
        if sr2 and (shots_dir / sr2['cleanPng']).exists(): pitems.append((pid + '_True', shots_dir / sr2['cleanPng']))
    contact_sheet(pitems, d06 / '占位实机_8项.webp', cols=3, tile=(520, 293), q=84, title='正式目录占位菱形实机（8 项 + apartment_True）')
    # 07 redraw
    rp = ROOT / '_r115/redraw/R11.5_美术重绘输入包'
    if rp.exists(): shutil.copytree(rp, PKG / '07_美术重绘输入包')
    # README with git sha + stats
    tpl = ROOT / 'Tools/r115/out/README_R115.md'
    if tpl.exists():
        sha = git('rev-parse', 'HEAD')
        txt = tpl.read_text(encoding='utf-8').replace('{{SHA}}', sha).replace('{{TS}}', TS).replace('{{STATS}}', 'PENDING')
        (PKG / 'README.md').write_text(txt, encoding='utf-8')
        files = [p for p in PKG.rglob('*') if p.is_file()]
        tot = sum(p.stat().st_size for p in files)
        stats = f'{len(files)} 个文件 / {tot / 1048576:.2f} MiB（含 07 重绘包原始美术 PNG 与 1200×1200 目标网格模板 PNG；实际统计于本地打包）'
        (PKG / 'README.md').write_text(txt.replace('PENDING', stats), encoding='utf-8')
    # sizes
    files = [p for p in PKG.rglob('*') if p.is_file()]
    tot = sum(p.stat().st_size for p in files)
    print('PKG', PKG, 'files', len(files), 'MB', round(tot / 1048576, 2))

if __name__ == '__main__':
    main()
