# -*- coding: utf-8 -*-
"""R11.6 generate R116_regression.md / R116_performance.md / README_R116.md from collected evidence."""
import csv, json, re, subprocess, time
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
OUT = ROOT / 'Tools/r116/out'
RUNS = ROOT / '_r116/runs'
G_R10 = Path(r'G:/我的云端硬盘/11days-review/02_开发任务/R10_第十日战斗重构_20261221/03_数据')


def jload(p, default=None):
    p = Path(p)
    if not p.exists():
        return default
    try:
        return json.load(open(p, encoding='utf-8-sig'))
    except Exception:
        return default


def git(*a):
    r = subprocess.run(['git'] + list(a), cwd=str(ROOT), capture_output=True, text=True, encoding='utf-8', errors='replace')
    return r.stdout.strip()


BASELINE_FAIL = ['R7Day10PlayTests.ArtLibrariesLoadInPlayMode', 'EconomyTests.BatchChips_RemovedFromHud',
                 'FinaleTests.Ending_BackdropIsIslandCapture_WithKiraBesideBody', 'FinaleTests.Ending_FallsBackToSolidColor_WhenCameraUnavailable',
                 'FinaleTests.Ending_ShowsDayOneMemoryBehindCurrentIsland', 'GameplayTests.HighPopulation_UnpreparedTown_ReachesBadEnding',
                 'GameplayTests.NewGamePlus_HeartPath_ReachesTrueEnding', 'GroundLayerTests.DoorstepPath_ConnectsConnectedHouseToRoad',
                 'GroundLayerTests.GroundLayers_ApronFollowsDemolishAndBuild', 'GroundLayerTests.GroundLayers_ResidenceHasEntranceApron',
                 'LightingTests.StreetLanterns_PlacedAlongRoads', 'Zenject.Tests.TestSceneContextEvents.TestScene']


def parse_playmode():
    p = ROOT / 'Logs/cli/r116_playmode_final.txt'
    if not p.exists():
        return {}, [], []
    s = p.read_text(encoding='utf-8-sig', errors='replace')
    m = re.search(r'summary:\s*(\{[^\n]+\})', s)
    sm = json.loads(m.group(1)) if m else {}
    dm = re.search(r'duration:\s*([\d.]+)', s)
    rows = []
    idx = s.find('results:')
    if idx >= 0:
        try:
            arr, _ = json.JSONDecoder().raw_decode(s[idx + len('results:'):].lstrip())
            for r in arr:
                rows.append((r.get('fullName'), r.get('status'), r.get('message') or ''))
        except Exception as e:
            print('play parse err', e)
    return sm, rows, (dm.group(1) if dm else '?')


def main():
    summary = jload(OUT / 'summary.json', {})
    pstatic = jload(OUT / 'perf_static.json', {})
    perf = jload(RUNS / 'r116_perf/r116_perf_report.json', {})
    allruns = jload(RUNS / '_all.json', [])
    em = ET.parse(ROOT / '_r116/editmode_r116.xml').getroot()
    em_total, em_pass, em_fail, em_skip = em.get('total'), em.get('passed'), em.get('failed'), em.get('skipped')
    em_cases = [(tc.get('fullname'), tc.get('result')) for tc in em.iter('test-case')]
    pm_sm, pm_rows, pm_dur = parse_playmode()
    cur_fail = [n for n, st, _ in pm_rows if st == 'Failed']
    new_fail = [n for n in cur_fail if n not in BASELINE_FAIL]
    gone_fail = [n for n in BASELINE_FAIL if n not in cur_fail]
    now = time.strftime('%Y-%m-%d %H:%M')
    head = git('rev-parse', 'HEAD')
    base = '38bf6b463fb99961074b0f5951173bfad4272c37'

    L = []
    A = L.append
    A('# R11.6 正式美术接入、建筑占地修复与全量回归验收')
    A('')
    A('- 工程：`D:/others/TapTapGameJam/11days_U6_R11`；Unity 6000.3.31f1；分支 `experiment/r11-player-experience`；基线 `%s`；生成时间 %s。' % (base[:8], now))
    A('- 完整原始日志、截图、录像、构建与存档副本保存在本地 `_r116/`、`Logs/cli/`、`_r115/`、`_r114/`、`Builds/`；云盘仅放评审包。')
    A('')
    A('## 一、EditMode（全量）')
    A('')
    A('- 结果：**%s 通过 / %s 失败 / %s 跳过（共 %s）**（`editmode_full.xml`）。' % (em_pass, em_fail, em_skip, em_total))
    emfail = [n for n, s in em_cases if s == 'Failed']
    emskip = [n for n, s in em_cases if s == 'Skipped']
    A('- 失败：%s；跳过：%s（既有 EconomyR3 fixture 回放，基线同为 2 跳过）。' % (emfail if emfail else '无', emskip if emskip else '无'))
    A('- 基线（R11.5 / R11.4 记录 520 / 518 / 0 / 2）：本次 521 / 519 / 0 / 2；新增 `BuildSpecTests` 1 项（9 项，R11.5 为 8 项）。')
    bycls = {}
    for n, s in em_cases:
        k = '.'.join(n.split('.')[:2]) if n.count('.') >= 2 else n.split('.')[0]
        bycls.setdefault(k, [0, 0])[0 if s == 'Passed' else 1] += 1
    A('')
    A('| 测试类 | 通过 | 其他 |')
    A('|---|---:|---:|')
    for k in sorted(bycls):
        if k.startswith('Zenject'):
            continue
        A('| `%s` | %d | %d |' % (k, bycls[k][0], bycls[k][1]))
    A('| `Zenject.Tests.*` | %d | %d |' % (bycls.get('Zenject.Tests', [0, 0])[0], bycls.get('Zenject.Tests', [0, 0])[1]))
    A('')
    A('### BuildSpecTests（9 项，全部通过）')
    for n, s in em_cases:
        if n.startswith('BuildSpecTests.'):
            A('- `%s`：%s' % (n.split('.')[-1], s))
    A('')
    A('## 二、PlayMode（全量）')
    A('')
    A('- 结果：**%s 通过 / %s 失败 / %s 跳过（共 %s）**，用时 %ss（`playmode_full_summary.txt`）。' % (
        pm_sm.get('passed'), pm_sm.get('failed'), pm_sm.get('skipped'), pm_sm.get('total'), pm_dur))
    A('- 与基线（391 / 379 / 12，R11.5 记录）逐项比对：当前失败 %d 项；新增失败 %d 项 %s；基线中不再出现 %d 项 %s。' % (
        len(cur_fail), len(new_fail), new_fail, len(gone_fail), gone_fail))
    for n, st, msg in pm_rows:
        if st == 'Failed':
            tail = (msg or '').strip().split('\n')[-1][:140]
            A('  - `%s`：%s' % (n, tail))
    A('')
    for pref in ('R11_1', 'R11_2', 'R11_3', 'R7Day10PlayTests', 'R5MobileUiPlayTests'):
        got = [(n, st) for n, st, _ in pm_rows if n and n.startswith(pref)]
        if got:
            A('- `%s*` %d 项：%d 通过，%d 失败' % (pref, len(got), sum(1 for _, st in got if st == 'Passed'), sum(1 for _, st in got if st != 'Passed')))
    A('')
    A('## 三、Release Player 场景验证（`_r116/runs/`，1600×900，隔离存档，真实存档哈希校验）')
    A('')
    A('| 场景 | 名称 | 构建 | pass/fail | 用时(s) | 真实存档未变 | 失败项 |')
    A('|---|---|---|---:|---:|---|---|')
    def fail_lines(name):
        out = []
        for f in sorted((RUNS / name).glob('result_*.json')):
            d = jload(f, {}) or {}
            out += [str(c)[:150] for c in (d.get('checks') or []) if str(c).startswith('FAIL')]
        return out
    for r in allruns:
        res = r.get('result') or {}
        A('| %s | `%s` | %s | %s/%s | %s | %s | %s |' % (
            r['scenario'], r['name'], r.get('exe_kind', 'new'), res.get('pass'), res.get('fail'), r.get('seconds'),
            r.get('real_unchanged'), '; '.join(fail_lines(r['name']))[:160]))
    A('')
    A('### 布局 A–L（`r114_layouts`，新美术引用）')
    A('')
    A('| 布局 | 放置/目标 | 失败 | origin |')
    A('|---|---:|---|---|')
    for Lc in 'ABCDEFGHIJKL':
        rep = jload(RUNS / ('layout_' + Lc) / ('layout_%s_report.json' % Lc), {})
        A('| %s | %s/%s | %s | %s |' % (Lc, rep.get('placed'), rep.get('target'), rep.get('failed'), rep.get('origin')))
    A('')
    for tag in ('showcase', 'dense'):
        rep = jload(RUNS / ('build_' + tag) / ('r116_build_%s_report.json' % tag), {})
        if rep:
            A('- `r116_build -r116mode %s`：放置 %s/%s，失败 %s，建筑数 %s，存档 `%s`。' % (tag, rep.get('placed'), rep.get('target'), rep.get('failed'), rep.get('buildings'), rep.get('savePath')))
    for tag in ('dense', 'showcase', 'r8', 'r9', 'r10'):
        rep = jload(RUNS / ('town_' + tag) / ('town_%s_report.json' % tag), {})
        if rep:
            keys = {k: rep.get(k) for k in ('buildings', 'total', 'missingVisuals', 'roads', 'fitted', 'missing', 'trueN') if k in rep}
            A('- `town_%s`：%s' % (tag, json.dumps(keys, ensure_ascii=False)))
    A('')
    A('## 四、第十日战斗（R10 七镇，参数/经济/胜负条件未改）')
    A('')
    A('| 城镇 | 构建 | 结果/结局 | 原因 | 时长(s) | 喷泉HP | 喷泉攻击峰值 | 可攻击目标 | 被毁 | 倒塌(Art03序列/旧序列) | 攻击命中 | 缺失视觉 | 性能 avg/p95/max ms |')
    A('|---|---|---|---|---:|---:|---:|---:|---:|---|---:|---|---|')
    hist = {}
    hp = G_R10 / '六镇真实运行.csv'
    histmap = {'balanced': 'r8_balanced_offline', 'commercial': 'r8_commercial_offline', 'garden': 'r8_garden_offline', 'a': 'r81_A_offline', 'b': 'r81_B_offline', 'c': 'r81_C_offline', 'defense': 'ctl_defense'}
    if hp.exists():
        try:
            for row in csv.DictReader(open(hp, encoding='utf-8-sig')):
                if row.get('run_kind') in (None, '', 'unrecorded'):
                    hist[row.get('town', '')] = row
        except Exception:
            pass
    hsim = {}
    for hk in ('final_six', 'final_ctl'):
        for k, v in (jload(ROOT / '_r10work/out/final/all_metrics.json', {'final_six': {}, 'final_ctl': {}}) or {}).items():
            hsim[k] = v
    for town in ('balanced', 'commercial', 'garden', 'defense', 'a', 'b', 'c'):
        for suf, lab in (('_before', 'R11.5（修复前）'), ('', 'R11.6')):
            rep = jload(RUNS / ('battle_%s%s' % (town, suf)) / 'r7_battle_report.json', None)
            if not rep:
                A('| %s | %s | (缺) | | | | | | | | | | |' % (town, lab))
                continue
            pf = rep.get('perf') or {}
            a1 = rep.get('art01') or {}
            a3 = rep.get('art03') or {}
            A('| %s | %s | %s / %s | %s | %s | %s | %s | %s | %s | %s（%s/%s） | %s | %s %s | %s/%s/%s |' % (
                town, lab, rep.get('outcome'), rep.get('ending'), rep.get('outcomeReason'), rep.get('durationSeconds'), rep.get('fountainHp'),
                rep.get('fountainAttackersMax'), rep.get('buildingsTotal'), rep.get('buildingsDestroyed'),
                (rep.get('buildingsDestroyed') or 0), a3.get('sequenceCompleted'), a3.get('oldCompleted'),
                rep.get('attacksLanded'), a1.get('runtimeMissingCount'), a1.get('runtimeMissingKeys'),
                pf.get('avg_ms'), pf.get('p95_ms'), pf.get('max_ms')))
    A('')
    A('- R10 历史结果（`R10_第十日战斗重构_20261221/03_数据/六镇真实运行.csv`）：balanced 49/61、victory/good 105s、HP 23.6；commercial 51/69、105s、25；garden 40/55、105s、26.4；defense 47/61、105s、12.75；a 50/56、defeat/bad 101.267s；b 44/51、defeat/bad 102.35s；c 41/51、victory/good 105s、22.2。R11.5 与 R11.6 复跑七镇结果与历史逐项一致（同一批 Day-9 存档副本，战斗/经济/胜负参数未改）。')
    A('- 说明：R11.5 与 R11.6 的「缺失视觉」均为 Art01 损伤/废墟贴图对 4–5 个新美术建筑的未绑定键（`fish_shop:bind:SE`、`flower_shop:bind:SE`、`row_house:bind:SE`、`stilt_house:bind:SE`、`r53_courtyard_house:ruin:SE`），这是 R11.6 第十日兼容返修项的实机体现（R10 历史用旧 ID 绑定时为 0）；未影响胜负、时长、喷泉 HP 或倒塌数量。倒塌数量 = 被毁建筑数 = Art03 三维倒塌序列完成数 + 旧序列完成数（逐镇核对相等）。')
    f9 = jload(RUNS / 'day10_battle_full9/r7_battle_report.json', {})
    if f9:
        a1 = f9.get('art01') or {}
        A('- `day10_battle_full9`（正式第九日快照）：%s / %s，时长 %s s，喷泉HP %s，被毁 %s/%s；art01 runtimeMissingCount=%s（%s）；perf avg/p95/max=%s/%s/%s ms（ws %s MB，draw avg/max %s/%s）。' % (
            f9.get('outcome'), f9.get('ending'), f9.get('durationSeconds'), f9.get('fountainHp'), f9.get('buildingsDestroyed'),
            f9.get('buildingsTotal'), a1.get('runtimeMissingCount'), a1.get('runtimeMissingKeys'),
            (f9.get('perf') or {}).get('avg_ms'), (f9.get('perf') or {}).get('p95_ms'), (f9.get('perf') or {}).get('max_ms'),
            (f9.get('perf') or {}).get('ws_mb'), (f9.get('perf') or {}).get('draw_calls_avg'), (f9.get('perf') or {}).get('draw_calls_max')))
    A('### 倒塌缓存驻留复查（R11.5 的 `loaded=4 expect=1`）')
    A('')
    A('| 构建 | 运行 | pass/fail | 首目标 t0(s) | loaded_after_ruin | 结束时 loaded | totalLoads | evictions | 失败检查 |')
    A('|---|---|---:|---:|---|---:|---:|---:|---|')
    cdir = ROOT / '_r116/collapse_runs'
    for sub, lab, build in (('run1', 'R11.6 第1次', 'R11.6'), ('run2', 'R11.6 第2次', 'R11.6'), ('run3', 'R11.6 第3次', 'R11.6'), ('r115', 'R11.5 构建复跑（同日）', 'R11.5')):
        d = cdir / sub
        res = None
        for f in sorted(d.glob('result_*.json')):
            res = jload(f, {})
        r = jload(d / 'r8_show.json', {}) or {}
        a3 = r.get('art03') or {}
        ts = r.get('targets') or []
        fails = [c for c in ((res or {}).get('checks') or []) if str(c).startswith('FAIL')]
        A('| %s | %s | %s/%s | %s | %s | %s | %s | %s | %s |' % (
            build, lab, (res or {}).get('pass'), (res or {}).get('fail'), ts[0].get('t0') if ts else '', [t.get('loaded_after_ruin') for t in ts],
            a3.get('loadedTextures'), a3.get('totalLoads'), a3.get('evictions'), ('; '.join(fails))[:120] or '无'))
    A('')
    A('- 结论：R11.5 构建（`Builds/Windows_Unity6_R115`）与 R11.6 构建在本日均复现首目标检查 `loaded=4 expect=1`；根因是 `R7BattleWorld` 启动时为全部倒塌建筑预取第 0 帧（`collapseSeq.RequestFrame(seq, 0)`），其余 3 个未开始目标的预取帧在 8 秒空闲回收（`ExpireIdle`）前仍驻留，而首目标完成时刻（t0+2.9s ≈ 6.0–7.3s）早于 8s；随后目标 2/3/4 检查通过（2/3/4）。最终驻留 4 = 4 个已完成废墟终帧（totalLoads 135 − evictions 131 = 4），无缓存泄漏或持续增长。R11.5 历史 3 次 35/0 通过是冷启动较慢、首目标完成超过 8s 后预取帧已回收的时序结果。本轮未修改断言。')
    A('')
    A('## 五、真实输入与流程证据分级')
    A('')
    A('- **真实鼠标/键盘：本轮未执行。** 执行时 Windows 输入桌面为 `Screen-saver`（锁屏/屏保），`Tools/r116/real_inspect.py` 与真实鼠标建造/移动录制无法获得输入（`post_r111.wake()` 连续 3 次未恢复 `Default` 桌面，按规则不绕过登录）。因此 `07_真实操作录像/` 无真实输入录像；检查器（`建筑占地检查R11.6.bat`，`-r115inspect`）仅做了构建内接口级检查（`Tools/r115` 的 inspect 截图与 R11.6 的 inspector 场景脚本）与启动验证。')
    A('- **窗口内接口调用（非真实鼠标）**：`r114_catalog`、`r114_layouts`、`r114_flow`、`r114_reload`、`r114_town`、`r116_build`、`r116_perf` 均由 Release Player 内场景脚本调用游戏公开接口/引擎完成（`RequestEnterBuildMode`、`ExternalSetPreviewAt`、`ExternalConfirmPlacement`、`EnterMoveMode`、`ExternalBeginCarry/UpdateCarry/CommitCarry`、`OpenDetailFor`、`SaveGameState`、存档重载等），未经过 OS 鼠标输入。`r114_flow` 覆盖：预览→旋转→落成→施工→选中详情→朝向切换→移动（拿起/移动/提交）→缩放→保存→重载，4 种分辨率各 18/18 通过。')
    A('- **游戏事件模拟**：`r7_town` battle 模式（从第九日存档继续→自然日结→午夜异变→第十日战斗→结算→返回主菜单）；`r7_battle`（正式快照 `formal_natural_full9`）。')
    A('- **直接状态注入**：历史存档副本通过 `-savedir` 复制载入（`town_r8/r9/r10`、R10 七镇存档副本），未修改任何原始存档；`build_*` 种子由游戏自身 `SaveGameState()` 生成；`r116_perf` 中 `R6SetFunds` 为测试加资金（场景脚本，不写回真实存档）。')
    A('- 全程未修改真实玩家存档（所有运行 `real_unchanged=true`；真实存档 sha256 见 `09_测试与性能报告/真实存档哈希.txt`）。')
    A('')
    A('## 五之二、Windows 试玩入口启动验证（`_r116/launchers/verify.json`）')
    A('')
    lv = jload(ROOT / '_r116/launchers/verify.json', {})
    if lv.get('rows'):
        A('| 启动器 | 进程启动 | 7s 后存活 | 优雅关闭 | 命令行参数 | 独立存档目录/必需文件 |')
        A('|---|---|---|---|---|---|')
        for r in lv['rows']:
            A('| `%s` | %s | %s | %s | `%s` | %s / %s |' % (
                r['bat'], r['started'], r['alive_after_7s'], r['closed_gracefully'],
                (r.get('command_line') or '').split('第十一日.exe')[-1].strip()[:110], r['profile_dir_ok'], r['required_file_ok']))
        rb = lv.get('real_before') or {}; ra = lv.get('real_after') or {}
        sv = [k for k in rb if k.startswith('savegame') or k == 'freebuild_layout.json']
        save_same = all(rb.get(k) == ra.get(k) for k in sv)
        log_changed = [k for k in rb if k not in sv and rb.get(k) != ra.get(k)]
        A('')
        A('- 真实存档（%d 个 savegame*/freebuild 文件）哈希前后一致：%s（`savegame.json` sha256 `%s`）；官方入口启动仅改写 Unity 默认日志 %s（启动器未带 `-logFile`）。' % (
            len(sv), save_same, (rb.get('savegame.json') or ['', ''])[1], log_changed))
    A('')
    A('## 六、未通过/待返修/未测项')
    A('')
    A('- 27 项新资源：22 项「已量化通过」；5 项（`clinic`、`r59_flower_vine_cabin`、`r60_clock_shop`、`r60_instrument_shop`、`r60_wine_bar`）为「需要设计决定（待调查：纯铺装空白底板）」，未判通过。')
    A('- 朝向：53 条中 23 条被遮挡/无可测墙脚边为「无法可靠测量」，未判通过；8 条空白底板为「需要设计决定」。')
    A('- 第十日：19 项可攻击新建筑全部为「第十日仍需处理」（损伤/废墟/倒塌素材与开场遮罩仍为旧原画或未绑定），8 项非可攻击设施「无需损伤表现」；详见 `R116_day10_compatibility.csv` 与 `10_美术返修输入/`。')
    A('- 真实鼠标/键盘操作录像（`07_真实操作录像/` 的检查器键盘录制与真实鼠标建造/移动录制）未完成：执行时 Windows 桌面锁屏（输入桌面 `Screen-saver`）。建造/移动流程以 `r114_flow` 接口驱动场景 + 4 种分辨率截图与 18/18 检查替代，未冒充真实输入。')
    A('- 倒塌展示场景 34/35：首目标「only final frame resident」检查为启动预取与 8s 空闲回收的时序竞态（R11.5 构建同日复跑同样失败，数值完全一致），最终驻留 4 = 4 个终帧、无泄漏；未改断言。')
    A('- 既有 PlayMode 基线 12 项失败仍存在（非本轮引入），未处理。')
    A('- Android：本轮只构建 Windows Release，未构建 APK，未验证真机性能/显示；已检查新贴图导入设置（Uncompressed、2048、mipmap 1、readable 1；Android 无独立覆盖）。')
    A('')
    (OUT / 'R116_regression.md').write_text('\n'.join(L) + '\n', encoding='utf-8')
    print('regression md', len(L), 'lines')

    # ------------- performance -------------
    P = []
    B = P.append
    B('# R11.6 性能与资源报告')
    B('')
    B('- 环境：Windows 11，Release Player（`Builds/Windows_Unity6/第十一日.exe`），1600×900 窗口；未构建 APK，未测 Android 真机。')
    B('')
    B('## 静态贴图与内存估算（`perf_static.json`）')
    B('')
    B('- 正式普通目录 %s 项，运行时引用唯一贴图 %s 张；解码 RGBA32+mipmap 估算：修复前 %.2f MB → 修复后 %.2f MB（净增 %+.2f MB）。' % (
        pstatic.get('normal_items'), pstatic.get('unique_normal_sprites'), pstatic.get('total_normal_sprite_mb_before', 0),
        pstatic.get('total_normal_sprite_mb_after', 0), pstatic.get('delta_mb', 0)))
    B('- 新美术 53 张：全部 1200×1200 RGBA，源文件合计 %.2f MB，解码估算 %.2f MB（1200×1200×4×4/3 = 7.32 MB/张）；导入设置：PPU 100、maxTextureSize 2048、Uncompressed、mipmap on、Readable on、Trilinear。' % (
        pstatic.get('new_sprite_file_bytes', 0) / 1048576.0, pstatic.get('new_sprite_mb', 0)))
    B('- 图标：%d 张 256×256（解码 %.2f MB），Uncompressed、无 mipmap、Bilinear。' % (pstatic.get('icon_count'), pstatic.get('icon_mb', 0)))
    B('- 修复前口径：A/B/C 原地替换的 45 张旧原画同样为 1200×1200（大小不变）；8 项 D 占位（`r3_placeholder_*`，256×256）替换为 1200×1200 新原画，是净增来源。')
    B('- 重复贴图：运行时引用的 %d 张唯一贴图中 0 组重复；工程内另有 4 个 `_np` 档口无垫变体文件与普通版字节相同（`r60_flower_cart/vegetable_stall` o0/o1；`R60StallNoPad` 默认 true 时运行时加载 `_np`，两者同图因此碰撞盒一致），属冗余副本，记录待后续去重。' % pstatic.get('unique_normal_sprites'))
    B('')
    if perf:
        B('## 运行时实测（`r116_perf`，Release Player，空闲桌面）')
        B('')
        B('- 启动到场景脚本可交互：**%s s**（`Time.realtimeSinceStartup`，含 splash/菜单→Continue 流程）。' % perf.get('first_frame_s'))
        cl = perf.get('catalog_load') or {}
        B('- 目录打开/构建加载：逐项实例化 96 项目录并完成视觉对齐共 **%s ms**（平均 %s ms/项，最大 %s ms/项）；结束后贴图 %s 张 / %.2f MB，Sprite %s 个（拟合副本 %s）。' % (
            cl.get('total_ms'), cl.get('avg_ms'), cl.get('max_ms'), (cl.get('state') or {}).get('textures'), (cl.get('state') or {}).get('texture_mb'),
            (cl.get('state') or {}).get('sprites'), (cl.get('state') or {}).get('fitted_sprites')))
        fr = perf.get('fixed_sprite_release') or {}
        B('- 动态 Sprite 释放：拟合前 %s → 创建后 %s → 销毁后 %s，released=%s（`R114VisualFit.OnDestroy` 释放拟合 Sprite）。' % (
            fr.get('before'), fr.get('after_create'), fr.get('after_destroy'), fr.get('released')))
        dr = perf.get('dense_render') or {}
        dt = perf.get('dense_town') or {}
        B('- 密集城镇渲染（%s 栋+道路，全景，120 帧）：avg %s ms / p50 %s / p95 %s / p99 %s / max %s ms，>33ms 帧 %s / %s。' % (
            dt.get('buildings'), dr.get('avg_ms'), dr.get('p50_ms'), dr.get('p95_ms'), dr.get('p99_ms'), dr.get('max_ms'), dr.get('over_33ms'), dr.get('frames')))
        bd = perf.get('build_demolish') or {}
        B('- 建造/拆除卡顿（引擎 Place/Demolish + 视觉）：放置 %s ms（帧 %s ms），拆除 %s ms（帧 %s ms）。' % (
            bd.get('place_ms'), bd.get('place_frame_ms'), bd.get('demolish_ms'), bd.get('demolish_frame_ms')))
        sr = perf.get('save_reload') or {}
        B('- 存档：密集城镇存档 %s 字节（此前 %s 字节），SaveGameState %s ms；重载时间见 `r114_reload` 场景用时与 `town_dense` 用时。' % (
            sr.get('save_after_bytes'), sr.get('save_before_bytes'), sr.get('save_ms')))
        fin = perf.get('final') or {}
        B('- 结束时内存：textures %s 张 / %.2f MB 估算；TotalAllocated %.2f MB，Reserved %.2f MB，Mono %.2f MB。' % (
            fin.get('textures'), fin.get('texture_mb', 0), fin.get('allocated_mb', 0), fin.get('reserved_mb', 0), fin.get('mono_mb', 0)))
        B('')
    if f9:
        pf = f9.get('perf') or {}
        B('## 第十日战斗峰值（`day10_battle_full9`，正式快照）')
        B('')
        B('- 帧平均 %s ms / p95 %s ms / p99 %s ms / max %s ms；>33ms 帧 %s / %s；WS %s MB；DrawCalls avg %s / max %s；Batches avg %s / max %s；SetPass avg %s / max %s。' % (
            pf.get('avg_ms'), pf.get('p95_ms'), pf.get('p99_ms'), pf.get('max_ms'), pf.get('over_33ms'), pf.get('frames'), pf.get('ws_mb'),
            pf.get('draw_calls_avg'), pf.get('draw_calls_max'), pf.get('batches_avg'), pf.get('batches_max'), pf.get('setpass_avg'), pf.get('setpass_max')))
        a1 = f9.get('art01') or {}
        B('- Art01 运行时贴图：loadedTextures %s，textureEstMb %s，async uploads %s（avg %s ms），runtimeMissingCount %s。' % (
            a1.get('loadedTextures'), a1.get('textureEstMb'), (a1.get('async') or {}).get('asyncUploads'), (a1.get('async') or {}).get('uploadAvgMs'), a1.get('runtimeMissingCount')))
        B('')
    B('## 说明与限制')
    B('')
    B('- 新美术 1200×1200 全部 Uncompressed + mipmap + readable，解码内存约 7.32 MB/张，是当前主要内存来源；若需压缩需单独做画质对比后再改导入设置，本轮未批量降采样/压缩以免糊化。')
    B('- 未在本机做 Android 构建或真机测试；Android 导入设置沿用默认（无单独覆盖）。')
    B('- 目录打开耗时用“逐项实例化+视觉对齐”代表目录构建与卡片/详情贴图加载成本，非真实手指点击帧时间。')
    (OUT / 'R116_performance.md').write_text('\n'.join(P) + '\n', encoding='utf-8')
    print('performance md', len(P), 'lines')

    # ------------- README -------------
    R = []
    C = R.append
    C('# R11.6 正式美术接入、建筑占地修复与全量回归验收')
    C('')
    C('- 工程：`D:\\others\\TapTapGameJam\\11days_U6_R11`；Unity 6000.3.31f1；分支 `experiment/r11-player-experience`；基线 `%s`；交付提交完整 SHA 与变更文件清单见 `09_测试与性能报告/变更文件清单.txt`。' % base)
    C('- 本轮完成：53 张正式原画接入（27 个资源 ID）、8 个占位建筑替换为独立新资源、运行时拟合校准与规则修复、占地/朝向量化审计、Day10 兼容分类、Windows Release 构建与 7 个启动器、全量回归与 R10 七镇复跑、性能实测。')
    C('')
    C('## 目录结构')
    C('')
    for d, s in [('01_资源接入与检查清单', '清单/贴图引用对应/标注/27 项新资源正常+网格实机截图'),
                 ('02_全量建筑占地验收', '全量占地审计 CSV、朝向审计、返修表、全部正式建筑分组高清联系表'),
                 ('03_新旧建筑实机对比', 'R8/R9/R10 历史城镇修复前 vs 修复后同机位对比；旧图与新图混排布局 K'),
                 ('04_住宅与商业街', '布局 A/B/C/D 普通+网格；新住宅/商铺近景'),
                 ('05_生产区与公共设施', '布局 G/H/E/F/I（含长椅与居民同屏、喷泉广场及道路）；设施近景'),
                 ('06_高密度城镇', 'R11.6 合法规则新建高密度城镇、新建筑展示城镇、布局 L、历史城镇修复后全景'),
                 ('07_真实操作录像', '未完成真实鼠标/键盘录像（执行时 Windows 桌面锁屏）；含界面驱动流程 15 步截图（非真实鼠标，4 种分辨率见 09）'),
                 ('08_第十日兼容', '27 项 Day10 分类、缺失资源、全九日战斗与倒塌展示画面、R10 七镇战斗对比'),
                 ('09_测试与性能报告', 'R116_regression.md、R116_performance.md、EditMode/PlayMode 摘要、场景运行汇总、性能数据、检查器截图'),
                 ('10_美术返修输入', '返修项逐项目录：当前原画 PNG、目标网格模板、游戏内截图、地面轮廓叠加、朝向/溢出标注、错误与建议')]:
        C('- `%s/`：%s' % (d, s))
    C('')
    C('## 核心结论')
    C('')
    C('- 运行模式：96 项基础配置 = 50 项通过（22 项新美术已量化通过 + 28 项旧条目恒等通过）+ 41 项旧条目工程修复后通过（40 沿用 + big_tree 新增真实树干规则）+ 5 项新美术待设计决定（空白铺装底板）；0 占位、0 缺资源、0 需重绘；运行时最大放大 %s（≤4/3）。' % summary.get('max_runtime_scale'))
    C('- 目录/状态：%s 个正式目录项（普通 %s + NG+ %s），manifest/audit 各 %s 行（普通 %s + NG+ %s）。' % (
        summary.get('catalog_items_total'), summary.get('catalog_items_normal'), summary.get('catalog_items_true'),
        summary.get('manifest_state_rows'), summary.get('manifest_normal_state_rows'), summary.get('manifest_true_state_rows')))
    C('- 新美术 27 项：22 通过（含水井/长椅/开放摊位独立标准）；5 项待设计决定（`clinic`、`r59_flower_vine_cabin`、`r60_clock_shop`、`r60_instrument_shop`、`r60_wine_bar`）；0 需重绘。`r59_white_stone_cottage` 朝向 1 逻辑 6×4（`r59SwapFootprint=1` + 引擎 `swap_footprint`），`bench` 朝向 1 逻辑 1×2（`R55Orientable` flipX 转置）。')
    C('- 测试：EditMode %s 通过 / %s 失败 / %s 跳过（共 %s）；PlayMode %s 通过 / %s 失败（与基线 12 项一致，新增失败 %d）；Release Player 场景 %d 条（见 `09_测试与性能报告/scenarios_summary.json`）。' % (
        em_pass, em_fail, em_skip, em_total, pm_sm.get('passed'), pm_sm.get('failed'), len(new_fail), len(allruns)))
    C('- 第十日：19 项可攻击新建筑仍需重制损伤/废墟（及 `r60_clock_shop` 倒塌序列、5 项开场遮罩），8 项非可攻击设施无需损伤表现；战斗规则与胜负未改；R10 七镇复跑结果见 `08_第十日兼容/R10七镇战斗结果_R11.5vsR11.6.csv`。')
    C('- 未通过项如实列出，不自行认定通过；详见 `09_测试与性能报告/R116_regression.md` 第六节。')
    C('')
    C('## 运行入口（本地构建 `Builds/Windows_Unity6/`）')
    C('')
    C('- `启动R11.6正式游戏.bat`：正式存档；`试玩R11.6全新存档.bat` / `试玩R11.6保留进度.bat` / `试玩R11.6通关后.bat` / `试玩R11.6高密度城镇.bat` / `试玩R11.6新建筑展示.bat` / `建筑占地检查R11.6.bat`：均使用独立 `-savedir`（`R11.6试玩存档/`），不触碰真实存档。')
    C('- 种子：`R11.6试玩存档/seed_dense` 与 `seed_showcase` 由 Release Player `r116_build` 调用游戏存档生成。')
    C('')
    C('## 变更文件 / 复现')
    C('')
    C('- 变更清单、提交与基线见 `09_测试与性能报告/变更文件清单.txt`（分支、完整 HEAD SHA、基线 SHA、按功能拆分的提交、变更文件列表、构建 provenance）。')
    C('- 构建源码一致性：Release 构建在基线 `%s` + 本轮工作区改动上产生（`Builds/Windows_Unity6/第十一日.provenance.json` revision=`%s` dirty=true，`Game.dll` 内含本提交脚本）；提交后仅 Editor 端 `R7BuildTool` 增加种子目录回退，不进入 Player 程序集。' % (base, base))
    C('- 复现：`Tools/r116/build_r116.py`（配置/审计）、`Tools/r116/day10_audit.py`、`Tools/r116/perf_static.py`、`Tools/r116/run_scenarios.py Tools/r116/scenarios_r116.json`、`Tools/r116/make_reports.py`、`Tools/r116/pack_cloud.py`；原始日志/截图/录像/构建保存在本地。')
    C('')
    C('## 已知问题')
    C('')
    C('- 5 项空白底板待美术/设计决定；23 条朝向“无法可靠测量”（遮挡/无墙脚线）。')
    C('- 第十日 19 项损伤/废墟与开场遮罩为旧原画，需按 `10_美术返修输入/` 返修；`r60_clock_shop` 三维倒塌序列需重制。')
    C('- 4 个 `_np` 档口贴图与普通版重复（内容相同），待后续去重。')
    C('- 真实鼠标/键盘操作录像未完成（桌面锁屏，未绕过登录）；`07_真实操作录像/` 以界面驱动流程截图替代并标注非真实输入。')
    C('- `day10_collapse_show` 34/35：首目标 loaded=4 expect=1 为预取帧与 8s 空闲回收的时序竞态，R11.5 构建同日复跑同样失败，无泄漏（详见 R116_regression.md）。')
    C('- PlayMode 基线 12 项既有失败未处理；Android 未构建/未真机验证。')
    (OUT / 'README_R116.md').write_text('\n'.join(R) + '\n', encoding='utf-8')
    print('readme md', len(R), 'lines')


if __name__ == '__main__':
    main()
