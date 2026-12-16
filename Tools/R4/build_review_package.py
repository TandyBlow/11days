# -*- coding: utf-8 -*-
"""Builds the cloud R4 review package (Integration_R4_<timestamp>) from local verification evidence."""
import glob
import html
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
VERIFY = os.path.join(ROOT, '_r4verify')
CLOUD_ROOT = r'G:\我的云端硬盘\11days-review'

DIRS = [
    '00_验收摘要', '01_实际运行与入口', '02_32建筑映射与配置', '03_正式流程截图',
    '04_序章与教程', '05_九天经营与换日闪回', '06_第十日战斗与结局', '07_存档兼容测试',
    '08_回归测试', '09_性能测试', '10_经营界面与详情', '11_冲突解决记录',
    '12_测试日志与复现命令', '13_已知问题与临时美术', '14_后续建筑分支接入指南',
]


def load_result(folder, name=None):
    p = os.path.join(VERIFY, folder, name or ('result_' + folder + '.json'))
    if os.path.exists(p):
        return json.load(open(p, encoding='utf-8'))
    hits = glob.glob(os.path.join(VERIFY, folder, 'result_*.json'))
    if hits:
        return json.load(open(hits[0], encoding='utf-8'))
    return None


def copy(src, rel_dst):
    if not os.path.exists(src):
        return False
    dst = os.path.join(CLOUD_ROOT_PKG, rel_dst)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src, dst)
    return True


def shot(folder, name):
    return os.path.join(VERIFY, folder, 'shots', name + '.png')


def fmt(v, n=2):
    if v is None:
        return '-'
    if isinstance(v, float):
        return ('%.' + str(n) + 'f') % v
    return str(v)


def table(headers, rows):
    out = ['<table><thead><tr>' + ''.join('<th>%s</th>' % html.escape(h) for h in headers) + '</tr></thead><tbody>']
    for r in rows:
        out.append('<tr>' + ''.join('<td>%s</td>' % html.escape(str(c)) for c in r) + '</tr>')
    out.append('</tbody></table>')
    return '\n'.join(out)


def main():
    global CLOUD_ROOT_PKG
    stamp = sys.argv[1] if len(sys.argv) > 1 else '20261216_manual'
    pkg_name = 'Integration_R4_' + stamp
    CLOUD_ROOT_PKG = os.path.join(CLOUD_ROOT, pkg_name)
    if os.path.exists(CLOUD_ROOT_PKG):
        raise SystemExit('package exists: ' + CLOUD_ROOT_PKG)
    for d in DIRS:
        os.makedirs(os.path.join(CLOUD_ROOT_PKG, d), exist_ok=True)

    a = load_result('r4_accept_p1')
    fail = load_result('dev_fail_final') or load_result('dev_fail')
    ng = load_result('dev_p2_final') or load_result('dev_p2d')
    smoke = load_result('smoke_final') or load_result('smoke_smoke')

    # ---------- images ----------
    images = []

    def add_img(src, rel, title, provenance):
        if copy(src, rel):
            images.append({'rel': rel, 'title': title, 'provenance': provenance})

    if a:
        add_img(shot('r4_accept_p1', 'menu_after_ending'), '03_正式流程截图/01_主菜单_通关返回实拍.png',
                '水线主菜单（正常通关返回后实拍）', '正式玩家流程 / 正常倍率 / 自动合法操作')
        add_img(shot('r4_accept_p1', 'prologue_tutorial_r3'), '04_序章与教程/01_序章到教程水彩岛交接.png',
                '序章进入岛屿 → 教程（水彩岛 + 喷泉/住宅/商铺）', '正式玩家流程 / 正常倍率 / 自动合法操作')
        for d in (1, 3, 5, 7, 9):
            add_img(shot('r4_accept_p1', 'day%d_town' % d), '05_九天经营与换日闪回/第%d日_城镇.png' % d,
                    '第 %d 日水彩城镇（经营中）' % d, '正式玩家流程 / 正常倍率 / 自动合法操作')
        add_img(shot('r4_accept_p1', 'day10_battle'), '06_第十日战斗与结局/01_第十日实机战斗.png',
                '第 10 日在自己城镇上的实机战斗', '正式玩家流程 / 正常倍率 / 自动合法操作')
        add_img(shot('r4_accept_p1', 'ending_good'), '06_第十日战斗与结局/02_好结局.png',
                '第 11 日好结局（正常通关）', '正式玩家流程 / 正常倍率 / 自动合法操作')
        add_img(shot('r4_accept_p1', 'continue_after_ending_day9'), '06_第十日战斗与结局/03_通关后继续_第9日有效存档.png',
                '好结局返回菜单后点“继续”载入第 9 日有效存档', '正式玩家流程 / 正常倍率 / 自动合法操作')
    add_img(shot('smoke_final', 'r4_smoke_tutorial_town'), '04_序章与教程/02_正式入口冒烟_教程完成水彩城镇.png',
            '正式入口冒烟：序章/教程完成后的水彩城镇（r4_smoke，隔离存档）', '正式入口 / 自动合法操作 / 冒烟场景')
    if fail:
        add_img(shot('dev_fail_final', 'ending_bad'), '06_第十日战斗与结局/04_坏结局_失败路线.png',
                '失败路线坏结局（加速开发跑，单独统计）', '自动合法操作 / 加速开发跑（-r3timescale）')
        add_img(shot('dev_fail_final', 'day10_battle'), '06_第十日战斗与结局/05_失败路线战斗.png',
                '失败路线第 10 日战斗', '自动合法操作 / 加速开发跑')
    if ng:
        folder = 'dev_p2_final' if os.path.isdir(os.path.join(VERIFY, 'dev_p2_final')) else 'dev_p2d'
        add_img(shot(folder, 'day9_town'), '06_第十日战斗与结局/06_二周目真结局路线_第9日心之海.png',
                '二周目真结局路线第 9 日（含心之海/真版建筑）', '自动合法操作 / 加速开发跑 / 使用正常通关解锁')
        add_img(shot(folder, 'ending_true'), '06_第十日战斗与结局/07_真结局.png',
                '真结局（二周目心之海 + 居民存活）', '自动合法操作 / 加速开发跑 / 使用正常通关解锁')
    for nm, label in [('harbor_hut', '住宅详情_海滨渔屋'), ('stall', '商铺详情_路边摊'), ('farm', '农田详情_四作物'),
                      ('well', '公共_水井'), ('big_tree', '景观_大树'), ('heart_of_sea', '海洋之心')]:
        prov = '调试注入（UI 检查场景 free_mode/资金注入，非正常经营流程）'
        if nm == 'well':
            prov += ' / 临时占位建筑'
        add_img(shot('ui_check', 'ui_detail_' + nm), '10_经营界面与详情/' + label + '.png',
                label + '（详情面板）', prov)
    add_img(shot('ui_check', 'ui_detail_farm_carrot'), '10_经营界面与详情/农田_切换胡萝卜.png',
            '农田详情切换胡萝卜', '调试注入（UI 检查场景）')

    # ---------- 00 summary ----------
    summary = {
        'accepted_p1_normal': a,
        'dev_fail': fail,
        'ngplus': ng,
        'smoke': smoke,
    }
    json.dump(summary, open(os.path.join(CLOUD_ROOT_PKG, '00_验收摘要', 'key_results.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

    perf_rows = []
    perf_dir = os.path.join(VERIFY, 'perf_grid')
    for p in sorted(glob.glob(os.path.join(perf_dir, 'result_r4_perf*.json'))):
        try:
            d = json.load(open(p, encoding='utf-8'))
            pf = d.get('extra', {}).get('r4_perf')
            if pf:
                raw = os.path.basename(p)[:-5].split('_')[-1]
                win = pf.get('window') or ''
                pf['resolution_label'] = raw.replace('x', '×') if raw == win else '%s请求(实际%s)' % (raw.replace('x', '×'), win.replace('x', '×'))
                perf_rows.append((os.path.basename(p), pf))
        except Exception:
            pass

    def perf_table():
        rows = []
        for name, pf in perf_rows:
            e = pf.get('economy', {})
            c = pf.get('camera', {})
            tr = pf.get('transition', {})
            rows.append([
                pf.get('requested_n'), pf.get('resolution_label') or pf.get('window'), pf.get('target_fps'),
                fmt(e.get('avg_ms')), fmt(e.get('p95_ms')), fmt(e.get('p99_ms')), fmt(e.get('fps_avg'), 1),
                fmt(c.get('avg_ms')), fmt(c.get('p95_ms')), fmt(c.get('p99_ms')),
                fmt(pf.get('place_avg_ms')), fmt(pf.get('transition_real_ms'), 0),
                fmt(pf.get('save_load', {}).get('save_ms')), fmt(pf.get('save_load', {}).get('restore_engine_ms')),
                fmt(e.get('stutters')), fmt(pf.get('economy_gc', {}).get('gen0')),
                fmt(pf.get('economy_gc', {}).get('mem_start_kb')), fmt(pf.get('economy_gc', {}).get('mem_end_kb')),
            ])
        return table(['N', '分辨率', '目标FPS', '经营avg ms', '经营p95', '经营p99', '经营FPS', '相机avg ms',
                      '相机p95', '相机p99', '建造avg ms/栋', '换日真实ms', '存盘ms', '恢复引擎ms',
                      '经营卡顿', '经营GC0', '托管内存起KB', '托管内存止KB'], rows)

    def result_line(label, d):
        if d is None:
            return '<p>%s：无结果</p>' % html.escape(label)
        checks = d.get('checks', [])
        fails = [c for c in checks if c.startswith('FAIL')]
        return '<p><b>%s</b>：pass=%s fail=%s elapsed=%ss %s</p>' % (
            html.escape(label), d.get('pass'), d.get('fail'), fmt(d.get('elapsed_seconds'), 1),
            html.escape('；'.join(fails)))

    # copy docs
    for fn in ['mapping_r4.md', 'day-transition-r4.md', 'conflict-resolution-r4.md',
               'save-tests-r4.md', 'building-branch-advice-r4.md', 'acceptance_r4.md', 'performance_r4.md']:
        copy(os.path.join(ROOT, 'docs', fn), '00_验收摘要/' + fn)

    # copy result json / logs
    for folder, sub in [('r4_accept_p1', '03_正式流程截图'), ('dev_fail_final', '06_第十日战斗与结局'),
                        ('dev_p2_final', '06_第十日战斗与结局'), ('r4save_day1w', '07_存档兼容测试'),
                        ('r4save_day1l', '07_存档兼容测试'), ('r4save_day3w', '07_存档兼容测试'),
                        ('r4save_day3l', '07_存档兼容测试'), ('r4save_day5w', '07_存档兼容测试'),
                        ('r4save_day5l', '07_存档兼容测试'), ('r4save_day7w', '07_存档兼容测试'),
                        ('r4save_day7l', '07_存档兼容测试'), ('r4save_day9w', '07_存档兼容测试'),
                        ('r4save_day9l', '07_存档兼容测试'), ('r3_fallback_legacy', '07_存档兼容测试'),
                        ('r3_fallback_corrupt', '07_存档兼容测试'), ('r3_quickexit', '07_存档兼容测试'),
                        ('r3_save_resume_mid', '07_存档兼容测试'), ('smoke_final', '04_序章与教程')]:
        src = os.path.join(VERIFY, folder)
        if os.path.isdir(src):
            for f in glob.glob(os.path.join(src, 'result_*.json')):
                copy(f, os.path.join(sub, folder + '_' + os.path.basename(f)))
            lg = os.path.join(src, 'player.log')
            if os.path.exists(lg):
                copy(lg, os.path.join('12_测试日志与复现命令', folder + '_player.log'))
    for d in ['r3_parity_p1', 'r3_parity_p2', 'r3_parity_all32', 'ui_check', 'behavior']:
        src = os.path.join(VERIFY, d)
        if os.path.isdir(src):
            for f in glob.glob(os.path.join(src, 'result_*.json')):
                copy(f, os.path.join('08_回归测试', d + '_' + os.path.basename(f)))
    tests_dir = os.path.join(VERIFY, 'tests')
    for f in glob.glob(os.path.join(tests_dir, '*')):
        if os.path.isfile(f):
            copy(f, os.path.join('08_回归测试', os.path.basename(f)))
    for f in glob.glob(os.path.join(perf_dir, '*.json')):
        copy(f, os.path.join('09_性能测试', os.path.basename(f)))
    copy(os.path.join(ROOT, 'Tools', 'R4', 'run_r4_scenario.py'), '12_测试日志与复现命令/run_r4_scenario.py')
    copy(os.path.join(ROOT, 'Tools', 'R4', 'gen_mapping_report.py'), '12_测试日志与复现命令/gen_mapping_report.py')
    copy(os.path.join(ROOT, 'Assets', 'Resources', 'EconomyR3', 'watercolor_building_map.json'), '02_32建筑映射与配置/watercolor_building_map.json')
    copy(os.path.join(ROOT, 'Assets', 'Resources', 'EconomyR3', 'r2_rec_config.json'), '02_32建筑映射与配置/r2_rec_config.json')
    copy(os.path.join(VERIFY, 'mapping_r4.json'), '02_32建筑映射与配置/mapping_r4.json')

    # copy conflict / task docs if exist
    copy(os.path.join(ROOT, 'docs', 'conflict-resolution-r4.md'), '11_冲突解决记录/冲突解决记录.md')
    copy(os.path.join(ROOT, 'docs', 'performance_r4.md'), '09_性能测试/性能测试_r4.md')
    copy(os.path.join(ROOT, 'docs', 'save-tests-r4.md'), '07_存档兼容测试/存档测试_r4.md')
    copy(os.path.join(ROOT, 'docs', 'building-branch-advice-r4.md'), '14_后续建筑分支接入指南/后续建筑分支接入指南.md')
    copy(os.path.join(ROOT, 'docs', 'acceptance_r4.md'), '00_验收摘要/验收报告.md')
    copy(os.path.join(ROOT, 'docs', 'mapping_r4.md'), '02_32建筑映射与配置/mapping_r4.md')
    copy(os.path.join(ROOT, 'docs', 'mapping_r4.md'), '13_已知问题与临时美术/32建筑映射与占位清单.md')
    copy(os.path.join(VERIFY, 'failed_r4_accept_p1_normal_stall', 'result_r4_full_p1.json'),
         '13_已知问题与临时美术/失败尝试_首次正常倍率P1_结果.json')
    copy(os.path.join(VERIFY, 'r4_battle_ts1', 'result_r4_battle_ts1.json'),
         '08_回归测试/r4_battle_ts1_result.json')
    open(os.path.join(CLOUD_ROOT_PKG, '01_实际运行与入口', '入口说明.txt'), 'w', encoding='utf-8').write(
        '正常游玩：Builds\\Windows_Integration_R4\\第十一日.exe（无参数）\n'
        '启动完整游戏R4.bat：无参数启动正式游戏\n'
        '启动自由建造R4.bat：-freebuild -r56 自由建造\n'
        '启动调试R4.bat：Builds\\Windows_Integration_R4_Debug\\第十一日_debug.exe（独立 Debug 构建，隔离存档）\n'
        '快速流程验证R4.bat：r4_smoke 冒烟验证（隔离存档）\n')

    # ---------- index html ----------
    gallery = []
    for im in images:
        gallery.append('<figure><a href="%s"><img src="%s" alt="%s" loading="lazy"></a><figcaption><b>%s</b><br><span class="prov">%s</span></figcaption></figure>'
                       % (html.escape(im['rel']), html.escape(im['rel']), html.escape(im['title']),
                          html.escape(im['title']), html.escape(im['provenance'])))
    status_html = ''
    if a:
        ex = a.get('extra', {})
        end = ex.get('r4_engine_end', {})
        eng_daily = ex.get('r4_engine_daily', {})
        battle = ex.get('r4_battle', {})
        status_html += '<h2>正常倍率 P1 全流程（r4_accept_p1）</h2>'
        status_html += result_line('检查结果', a)
        status_html += '<p>耗时：%s 秒（约 %s 分钟） | 时间倍率：%s | 窗口：%s</p>' % (
            fmt(a.get('elapsed_seconds'), 1), fmt((a.get('elapsed_seconds') or 0) / 60.0, 1),
            fmt(ex.get('r4_perf_flow', {}).get('time_scale')), html.escape(str(ex.get('r4_perf_flow', {}).get('window'))))
        status_html += '<p>结束引擎快照：day=%s t=%s 资金=%s 库存=%s 人口=%s 建筑=%s NG=%s 真版=%s</p>' % (
            fmt(end.get('day')), fmt(end.get('t')), fmt(end.get('funds')), fmt(end.get('stock')),
            fmt(end.get('pop')), fmt(end.get('buildings')), fmt(end.get('ng')), fmt(end.get('true_building_count')))
        status_html += '<p>战斗：总建筑=%s 开战可战=%s 怪物HP=%s 伤害=%s 生成=%s 峰值同屏=%s 最低建筑=%s 结局=%s</p>' % (
            fmt(battle.get('total_buildings')), fmt(battle.get('active_buildings_at_start')),
            fmt(battle.get('monster_health')), fmt(battle.get('monster_damage')), fmt(battle.get('max_spawned')),
            fmt(battle.get('max_active_monsters')), fmt(battle.get('min_active_buildings')), fmt(battle.get('ending_title')))
        pe = ex.get('r4_perf_flow', {})
        def rowp(k, label):
            s = pe.get(k, {})
            return [label, s.get('frames', 0), fmt(s.get('avg_ms')), fmt(s.get('p95_ms')), fmt(s.get('p99_ms')),
                    fmt(s.get('max_ms')), fmt(s.get('fps_avg'), 1), s.get('stutters', '-')]
        status_html += table(['阶段', '帧数', 'avg ms', 'p95', 'p99', 'max', 'FPS', '卡顿'], [
            rowp('economy', '经营 Normal'), rowp('transition', '换日/闪回'), rowp('battle', '第10日战斗'), rowp('ending', '结局')])
    status_html += '<h2>失败路线（坏结局）</h2>' + result_line('dev_fail', fail)
    status_html += '<h2>二周目真结局（使用正常通关解锁）</h2>' + result_line('dev_p2', ng)
    status_html += '<h2>快速冒烟</h2>' + result_line('smoke', smoke)
    status_html += '<h2>性能矩阵（20/50/80/120 栋 × 三档分辨率）</h2>' + perf_table()
    status_html += '<p class="warn">分辨率备注：2560×1080 请求在本机隐藏最小化窗口下 Unity 实际报告窗口为 1920×1080（含额外 -popupwindow 测试），该行是 2560 请求替代测量，非真实 2560 像素渲染；1280×720 / 1920×1080 为实际对应窗口。</p>'
    status_html += '<h2>测试与回归</h2><p>全量 EditMode 455/456（唯一失败 <code>FarmLand_01</code> 规格为 R3 基线已知）；R3 定向 EditMode 9/9、PlayMode 5/5；全量 PlayMode 353/364，11 个失败均为基线/批处理测试环境问题（详见 <a href="00_验收摘要/验收报告.md">验收报告</a> 第 4 节）。</p><p><a href="00_验收摘要/验收报告.md">验收报告</a> · <a href="00_验收摘要/mapping_r4.md">32 建筑映射</a> · <a href="00_验收摘要/day-transition-r4.md">逐日换日表</a> · <a href="00_验收摘要/conflict-resolution-r4.md">冲突解决</a> · <a href="00_验收摘要/save-tests-r4.md">存档测试</a> · <a href="00_验收摘要/performance_r4.md">性能报告</a> · <a href="14_后续建筑分支接入指南/后续建筑分支接入指南.md">后续接入指南</a></p>'

    files_html = ''.join('<li><a href="%s">%s</a></li>' % (html.escape(d), html.escape(d)) for d in sorted(os.listdir(CLOUD_ROOT_PKG)) if os.path.isdir(os.path.join(CLOUD_ROOT_PKG, d)))

    index = f'''<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>第十一日 R4 水彩城镇×正式经营 · 验收索引</title>
<style>
:root{{--bg:#f6f3eb;--card:#fffdf7;--ink:#2a2722;--muted:#6f6658;--line:#e2d9c8;--accent:#2f6f6a}}
*{{box-sizing:border-box}} body{{margin:0;background:var(--bg);color:var(--ink);font:15px/1.65 "Microsoft YaHei",system-ui,sans-serif}}
header{{padding:28px 32px 18px;background:linear-gradient(120deg,#e8f1ea,#f6f0e3);border-bottom:1px solid var(--line)}}
h1{{margin:0 0 6px;font-size:26px}} h2{{margin:26px 0 10px;font-size:19px;color:#234d49}}
main{{max-width:1240px;margin:0 auto;padding:20px 28px 48px}} .card{{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:16px 18px;margin:12px 0}}
.prov{{display:inline-block;margin-top:4px;padding:2px 8px;border-radius:999px;background:#eef3f1;color:#2f5a56;font-size:12px}}
.grid{{display:grid;grid-template-columns:repeat(auto-fill,minmax(300px,1fr));gap:14px}}
figure{{margin:0;background:var(--card);border:1px solid var(--line);border-radius:10px;overflow:hidden}}
figure img{{display:block;width:100%;height:auto;background:#ddd}} figcaption{{padding:8px 10px;font-size:13px}}
table{{border-collapse:collapse;width:100%;font-size:12.5px;background:var(--card);margin:8px 0}}
th,td{{border:1px solid var(--line);padding:4px 7px;text-align:left;vertical-align:top}} th{{background:#efe9db}}
a{{color:var(--accent)}} code{{background:#eee8dc;padding:1px 4px;border-radius:4px}}
ul.dirs{{columns:2;}} .warn{{border-left:4px solid #c98b3c;padding-left:12px}}
</style></head><body>
<header><h1>第十一日 · R4 水彩城镇 × R3 正式经营整合</h1>
<div>独立工作树 <code>11days_integration_r4</code> · 分支 <code>integration/watercolor-economy-r4</code> · 基线 R56 <code>048565c</code> + R3 <code>55d1a4d</code>（共同祖先 <code>50387c7</code>，合并 <code>4e982dc</code>）</div></header>
<main>
<div class="card warn"><b>标签约定：</b>“正式玩家流程 / 正常倍率 / 自动合法操作”= 独立发行版从水线主菜单经序章与教程、正常 120 秒日长实跑，无资源注入/跳日/直接生成城镇/跳过战斗；“加速开发跑”= 仅为定位/复测用 <code>-r3timescale</code> 加速并单独统计；“调试注入”= UI 检查场景的 free_mode/资金注入，不代表正常经营。</div>
<h2>实际运行入口</h2><div class="card"><p>正常游玩：双击 <code>Builds\\Windows_Integration_R4\\第十一日.exe</code>（或 <code>启动完整游戏R4.bat</code>，无参数）。自由建造：<code>启动自由建造R4.bat</code>（<code>-freebuild -r56</code>）。调试：<code>启动调试R4.bat</code>（独立 Debug 构建，隔离存档）。快速流程验证：<code>快速流程验证R4.bat</code>。</p></div>
<h2>验收结论与关键结果</h2><div class="card">{status_html}</div>
<h2>实际画面（按来源标注）</h2><div class="grid">{''.join(gallery)}</div>
<h2>目录</h2><div class="card"><ul class="dirs">{files_html}</ul></div>
<h2>未完成/临时项</h2><div class="card"><ul>
<li>正式水彩 24 项（14 个水彩 prefab + 1 条道路着色器 + 9 个 R3 既有/未替换资源）；仍为临时占位 8 项：<code>apartment</code>、<code>orchard</code>、<code>fishery</code>、<code>ranch</code>、<code>well</code>、<code>clinic</code>、<code>market</code>、<code>clock_tower</code>。</li>
<li>生产/公共建筑的 R3 专属第 10 日技能仍为 <code>pending_r3_skill</code>（<code>well/clinic/bench/market/flowerbed/lamp/clock_tower</code> 已用兼容角色覆盖；<code>lookout Aoe</code>、<code>big_tree Single</code>、<code>heart_of_sea</code> 原有角色保留）。</li>
<li>真结局按原项目设计与测试（<code>GameplayTests.cs:359</code>）会清除 <code>ngplus.unlocked</code> 与存档（“打破循环”）；好/坏结局保留通关标记与第 9 日有效存档。详见 <code>00_验收摘要/验收报告.md</code>。</li>
<li>结局面板第二栏（累计收入/商铺收入/外销收入/建设支出/缺粮）仍读取旧 <code>GameManager</code> 计数器，R3 正式模式下显示 0；第一栏建筑/居民/道路/农田/金币为真实城镇数据。属非阻塞显示兼容缺口。</li>
<li>未录到连续全流程视频；本包提供正式流程关键节点实拍截图与日志。完整运行数据与失败日志见各 JSON/日志。</li>
</ul></div>
</main></body></html>'''
    index_path = os.path.join(CLOUD_ROOT_PKG, '中文索引.html')
    open(index_path, 'w', encoding='utf-8').write(index)
    # verify relative links exist
    missing = []
    for root, _, files in os.walk(CLOUD_ROOT_PKG):
        for f in files:
            if f.endswith('.html'):
                p = os.path.join(root, f)
                text = open(p, encoding='utf-8').read()
                import re
                for m in re.findall(r'(?:href|src)="([^"]+)"', text):
                    if m.startswith(('http', '#', 'data:')):
                        continue
                    if not os.path.exists(os.path.join(root, m.replace('/', os.sep))):
                        missing.append((f, m))
    print(json.dumps({'package': CLOUD_ROOT_PKG, 'images': len(images), 'missing_links': missing}, ensure_ascii=False))


if __name__ == '__main__':
    main()
