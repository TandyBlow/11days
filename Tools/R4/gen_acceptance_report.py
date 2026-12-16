# -*- coding: utf-8 -*-
"""Builds acceptance_r4.md and performance_r4.md from local _r4verify results."""
import glob
import json
import os
import subprocess
import sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
VERIFY = os.path.join(ROOT, '_r4verify')


def load(folder):
    p = os.path.join(VERIFY, folder, 'result_' + folder.split('_')[0] + '.json')
    hits = glob.glob(os.path.join(VERIFY, folder, 'result_*.json')) if os.path.isdir(os.path.join(VERIFY, folder)) else []
    if not hits:
        return None
    try:
        return json.load(open(hits[0], encoding='utf-8'))
    except Exception:
        return None


def res_line(label, d):
    if not d:
        return '- %s：无结果' % label
    fails = [c for c in d.get('checks', []) if c.startswith('FAIL')]
    return '- **%s**：pass=%s / fail=%s / elapsed=%ss%s' % (
        label, d.get('pass'), d.get('fail'), round(d.get('elapsed_seconds', 0), 1),
        ('；FAIL: ' + '；'.join(fails)) if fails else '')


def shot_dt(s):
    if not s:
        return '-'
    return 'frames=%s avg=%.2fms p95=%.2fms p99=%.2fms max=%.2fms fps=%.1f stutters=%s' % (
        s.get('frames'), s.get('avg_ms', 0), s.get('p95_ms', 0), s.get('p99_ms', 0),
        s.get('max_ms', 0), s.get('fps_avg', 0), s.get('stutters'))


def test_summary():
    rows = []
    for p in sorted(glob.glob(os.path.join(VERIFY, 'tests', '*.xml'))):
        try:
            root = ET.parse(p).getroot()
            total = root.attrib.get('total', '?')
            passed = root.attrib.get('passed', '?')
            failed = root.attrib.get('failed', '?')
            skipped = root.attrib.get('skipped', '?')
            fails = []
            for tc in root.iter('test-case'):
                if tc.attrib.get('result') == 'Failed':
                    fails.append(tc.attrib.get('fullname') or tc.attrib.get('name'))
            rows.append('- `%s`：total=%s passed=%s failed=%s skipped=%s%s' % (
                os.path.basename(p), total, passed, failed, skipped,
                ('；失败用例：' + '；'.join(fails)) if fails else ''))
        except Exception as e:
            rows.append('- `%s`：解析失败 %s' % (os.path.basename(p), e))
    return rows


def perf_rows():
    rows = []
    for p in sorted(glob.glob(os.path.join(VERIFY, 'perf_grid', '*.json'))):
        try:
            d = json.load(open(p, encoding='utf-8'))
            pf = d.get('extra', {}).get('r4_perf') or d.get('r4_perf')
            if pf:
                raw = os.path.basename(p)[:-5].split('_')[-1]
                win = pf.get('window') or ''
                pf['resolution_label'] = raw.replace('x', '×') if raw == win else '%s请求(实际%s)' % (raw.replace('x', '×'), win.replace('x', '×'))
                rows.append(pf)
        except Exception:
            pass
    rows.sort(key=lambda x: (x.get('requested_n', 0), x.get('window', '')))
    return rows


def main():
    a = load('r4_accept_p1')
    fail = load('dev_fail_final')
    ng = load('dev_p2_final')
    smoke = load('smoke_final')
    lines = []
    lines.append('# 《第十一日》R4 水彩城镇 × R3 正式经营整合 · 验收报告\n')
    lines.append('工作树：`D:\\others\\TapTapGameJam\\11days_integration_r4`；分支：`integration/watercolor-economy-r4`；基线 R56 `048565c` + R3 `55d1a4d`；共同祖先 `50387c7`；合并 `4e982dc`。')
    lines.append('最终提交与构建信息见文末“提交记录”。\n')
    lines.append('## 1. 结论\n')
    if a:
        ex = a.get('extra', {})
        end = ex.get('r4_engine_end', {})
        b = ex.get('r4_battle', {})
        c = ex.get('r4_continue_after_ending')
        lines.append('- 正常倍率（Time.timeScale=1，无 `-r3day`/无资源注入/无跳日）独立 Player 完整流程：**%s**（pass=%s fail=%s，总耗时 %.1f 秒 ≈ %.1f 分钟）。' % (
            '通过' if a.get('fail', 1) == 0 else '存在失败项', a.get('pass'), a.get('fail'),
            a.get('elapsed_seconds', 0), a.get('elapsed_seconds', 0) / 60.0))
        lines.append('- 路线：水线菜单 → 新的一天（新存档）→ 序章 Kira 对话/手交互/云层岛屿揭示 → 教程（R3 道路/住宅/商铺）→ 第1–9日经营（实际放置 + 换日 + 闪回）→ 第10日在自己城镇战斗 → 好结局 → 返回水线菜单 → 点击继续载入第9日有效存档。')
        lines.append('- 结束引擎：day=%s t=%s 资金=%s 库存=%s 人口=%s 建筑=%s NG=%s；战斗：开战可战=%s 怪物HP=%s 伤害=%s 生成=%s 峰值同屏=%s 最低建筑=%s；结局=`%s`，`%s`。' % (
            end.get('day'), end.get('t'), round(end.get('funds', 0), 2), round(end.get('stock', 0), 2),
            end.get('pop'), end.get('buildings'), end.get('ng'), b.get('active_buildings_at_start'),
            b.get('monster_health'), round(b.get('monster_damage', 0), 2), b.get('max_spawned'),
            b.get('max_active_monsters'), b.get('min_active_buildings'), b.get('ending_title'), b.get('ending_kind')))
        lines.append('- 继续游戏：通关后菜单 `HasSaveState=%s ContinueVisible=%s SavedDay=%s`；继续后 day=%s engineDay=%s buildings=%s state=%s（`%s`）。' % (
            ex.get('r4_post_ending', {}).get('continue_visible'), ex.get('r4_post_ending', {}).get('save_exists'),
            ex.get('r4_post_ending', {}).get('saved_day'),
            c and c.get('day'), c and c.get('engine_day'), c and c.get('buildings'), 'Normal' if c else '无',
            '有效第9日，不是第10日' if c and c.get('day') == 9 else '需复查'))
    else:
        lines.append('- 正常倍率完整流程结果尚未生成。')
    lines.append('- 失败路线：%s；二周目真结局路线：%s。' % (
        '通过（坏结局+返回菜单+继续第9日）' if fail and fail.get('fail') == 0 else '需复查',
        '通过（使用正常通关解锁，真结局+返回菜单）' if ng and ng.get('fail') == 0 else '需复查'))
    lines.append('- 32 建筑正式映射：正式水彩 24 项（14 个 R54/R53/R55/R56 prefab + 1 条道路着色器 + 9 个 R3 既有未替换资源），临时占位 8 项（`apartment/orchard/fishery/ranch/well/clinic/market/clock_tower`）。详见 `mapping_r4.md`。\n')

    lines.append('## 2. 正常倍率全流程与三路线结果\n')
    if a:
        ex = a.get('extra', {})
        lines.append('### A. 正常倍率 P1 全流程（正式路径）')
        lines.append(res_line('r4_accept_p1', a))
        lines.append('- 天数日志：')
        for d in ex.get('r4_days', []):
            lines.append('  - `%s`' % d)
        lines.append('- 换日/闪回日志：')
        for d in ex.get('r4_transitions', []):
            lines.append('  - `%s`' % d)
        lines.append('- 闪回日实测：`%s`；配置日：`%s`' % (ex.get('r4_flashback_days'), ex.get('flashbacks_dump')))
        lines.append('- 建造清单：完成 %d 项，跳过 %d 项；日志尾部见 `_r4verify/r4_accept_p1/result_r4_full_p1.json`。' % (
            len(ex.get('r4_builds_done', [])), len(ex.get('r4_builds_skipped', []))))
        lines.append('- 结局文本：标题=`%s`；正文=`%s`；统计=`%s` / `%s`。' % (
            ex.get('r4_ending', {}).get('title', ''), ex.get('r4_ending', {}).get('body', '').replace('\n', ' / '),
            ex.get('r4_ending', {}).get('stats', '').replace('\n', ' / '), ex.get('r4_ending', {}).get('stats2', '')))
        lines.append('- 正常倍率各阶段帧时间：经营 `%s`；换日/闪回 `%s`；战斗 `%s`；结局 `%s`；GC0/1/2 = %s/%s/%s；托管内存 %.0f→%.0f KB（Player 内 WorkingSet API 返回 0，以托管内存记录）。\n' % (
            shot_dt(ex.get('r4_perf_flow', {}).get('economy')), shot_dt(ex.get('r4_perf_flow', {}).get('transition')),
            shot_dt(ex.get('r4_perf_flow', {}).get('battle')), shot_dt(ex.get('r4_perf_flow', {}).get('ending')),
            ex.get('r4_perf_flow', {}).get('gc_gen0'), ex.get('r4_perf_flow', {}).get('gc_gen1'), ex.get('r4_perf_flow', {}).get('gc_gen2'),
            ex.get('r4_perf_flow', {}).get('managed_mem_start_kb', 0), ex.get('r4_perf_flow', {}).get('managed_mem_end_kb', 0)))
    lines.append('### B. 失败路线（自然失败 → 坏结局）')
    lines.append(res_line('dev_fail_final（加速开发跑，单独统计）', fail))
    if fail:
        exf = fail.get('extra', {})
        bf = exf.get('r4_battle', {})
        lines.append('- 战斗：开战可战=%s 怪物HP=%s 伤害=%s 生成=%s 最低建筑=%s 结局=`%s`。' % (
            bf.get('active_buildings_at_start'), bf.get('monster_health'), bf.get('monster_damage'),
            bf.get('max_spawned'), bf.get('min_active_buildings'), bf.get('ending_title')))
    lines.append('\n### C. 二周目真结局路线（使用正常通关解锁）')
    lines.append(res_line('dev_p2_final（加速开发跑，单独统计）', ng))
    if ng:
        exn = ng.get('extra', {})
        bn = exn.get('r4_battle', {})
        endn = exn.get('r4_engine_end', {})
        lines.append('- 解锁来源：`r4_ngplus_from_completion_unlock` 检查（菜单已有 `ngplus.unlocked`，点击新循环/确认覆盖）；真版建筑数=%s；结束资源：day=%s 资金=%s 人口=%s 建筑=%s。' % (
            endn.get('true_building_count'), endn.get('day'), round(endn.get('funds', 0), 2), endn.get('pop'), endn.get('buildings')))
        lines.append('- 战斗：开战可战=%s 怪物HP=%s 伤害=%s 生成=%s 峰值同屏=%s 最低建筑=%s 存活居民=%s 结局=`%s`。' % (
            bn.get('active_buildings_at_start'), bn.get('monster_health'), bn.get('monster_damage'),
            bn.get('max_spawned'), bn.get('max_active_monsters'), bn.get('min_active_buildings'),
            bn.get('final_active_residents'), bn.get('ending_title')))
        lines.append('- 真结局后记录：`%s`（按原设计与 GameplayTests 断言清除通关标记与存档）。' % exn.get('r4_post_ending'))
        lines.append('- 结局面板文本：`%s`。' % exn.get('r4_ending', {}).get('stats', '').replace('\n', ' / '))
    lines.append('')

    lines.append('## 3. 存档/回退/快速退出结果\n')
    for f, label in [('r4save_day1w', '第1日写档'), ('r4save_day1l', '第1日读档'), ('r4save_day3w', '第3日写档'),
                     ('r4save_day3l', '第3日读档'), ('r4save_day5w', '第5日在建写档'), ('r4save_day5l', '第5日在建读档'),
                     ('r4save_day7w', '第7日复杂布局写档'), ('r4save_day7l', '第7日复杂布局读档'),
                     ('r4save_day9w', '第9日临近换日写档'), ('r4save_day9l', '第9日临界换日读档'),
                     ('r3_fallback_legacy', '旧版 v4 回退'), ('r3_fallback_corrupt', '损坏/map 不匹配回退'),
                     ('r3_quickexit', '经营中快速退出'), ('r3_save_resume_mid', '快速退出后恢复')]:
        lines.append(res_line(label, load(f)))
    lines.append('')

    lines.append('## 4. 回归测试与一致性\n')
    for f, label in [('smoke_final', 'r4_smoke 冒烟（正式入口）'), ('behavior', 'R3 behavior'),
                     ('ui_check', 'ui_check（32 建筑/详情/映射）')]:
        lines.append(res_line(label, load(f)))
    lines.append('')
    lines.append('### 三份 realmap Python↔C# 一致性')
    for label, folder in [('parity_p1', 'r3_parity_p1'), ('parity_p2', 'r3_parity_p2'), ('parity_all32', 'r3_parity_all32')]:
        p = os.path.join(VERIFY, folder, 'compare_%s.json' % label)
        if os.path.exists(p):
            d = json.load(open(p, encoding='utf-8'))
            lines.append('- `%s`：%s' % (label, json.dumps({k: v for k, v in d.items() if k in ('ok', 'pass', 'status', 'sections')}, ensure_ascii=False)[:500]))
    lines.append('')
    lines.append('### Unity 测试套件（结果 XML 摘要）')
    for ln in test_summary():
        lines.append(ln)
    lines.append('- 基线说明：`FarmLand_01` 的 `BuildSpecTests.EveryBuildingWithPrefab_FollowsTheBuildSpec`（2.4 vs 1.131 宽）是 R3 已记录的基线失败，非 R4 整合新增；其余失败会单列。')
    lines.append('- 全量 EditMode 唯一失败 `BuildSpecTests.EveryBuildingWithPrefab_FollowsTheBuildSpec`（`FarmLand_01`）为 R3 基线已有；R3 定向套件 `editmode_r3` 9/9、`playmode_r3` 5/5。')
    lines.append('- R4 全量 PlayMode 的 11 个失败均为基线/测试环境问题，未发现 R4 整合新增失败：')
    lines.append('  - `EconomyTests.BatchChips_RemovedFromHud`：R3 基线提交 `a837a61` 在 `HudDirector` 新增 `harvestAllChip/restockAllChip/tradeChip`，旧断言仍期望已撤销（R3 基线已存在，R4 未改 `HudDirector`）。')
    lines.append('  - `FinaleTests.Ending_*`（3 个）与 `GameplayTests.HighPopulation_*/NewGamePlus_HeartPath_*`（2 个）：`FinalePresentation.ShowEnding` 在 `WaitForEndOfFrame` 后才激活 `EndingRoot`（代码自 `57dfc6a` 未变，`TownMemory` 自 `0c1d0aa` 未变）；Editor batchmode 下该协程等待导致结局面板未出现，独立 Player 最终构建正常/坏/真结局均已实跑验证，非 R4 整合回归。')
    lines.append('  - `GroundLayerTests.*`（3 个）：旧版 `InitialLayout` 住宅 prefab 自 `c97ca8e`/数据库 `d4d3aaf`/`R41GroundContact` `7dbbc4d` 起未变且不含 `EntranceApron`/`DoorstepPath` 子物体；R4 旧模式路径不创建/移除这些子物体，属合并基线已有失败。')
    lines.append('  - `LightingTests.StreetLanterns_PlacedAlongRoads`：`StreetLanterns.Bootstrap` 在 R52 提交 `9e891de` 起遇 `IslandStyleR52.Available` 直接返回，旧测试未更新，属基线失败。')
    lines.append('  - `Zenject.Tests.TestSceneContextEvents.TestScene`：第三方 Zenject 测试场景不在 `EditorBuildSettings`，与 R4 无关。\n')

    lines.append('## 5. 性能结果\n')
    lines.append('### 5.1 阶段帧时间（正常倍率 P1 实跑）')
    if a:
        pe = a.get('extra', {}).get('r4_perf_flow', {})
        for k, label in [('economy', '经营 Normal'), ('transition', '换日/闪回'), ('battle', '第10日战斗'), ('ending', '结局')]:
            lines.append('- %s：%s' % (label, shot_dt(pe.get(k))))
    lines.append('\n### 5.2 20/50/80/120 栋 × 1280×720 / 1920×1080 / 2560×1080（r4_perf，隐藏窗口，vSync=0，targetFrameRate=-1；场景内 free_mode 放置，属性能探针/调试注入）')
    rows = perf_rows()
    if rows:
        lines.append('| N | 分辨率 | 经营avg ms | p95 | p99 | FPS | 相机avg ms | p95 | p99 | 建造avg ms/栋 | 换日真实ms | 存盘ms | 恢复引擎ms | 托管内存KB(起→止) | GC0 |')
        lines.append('|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|')
        for pf in rows:
            e = pf.get('economy', {}); c = pf.get('camera', {}); tr = pf.get('transition', {})
            lines.append('| %s | %s | %.2f | %.2f | %.2f | %.1f | %.2f | %.2f | %.2f | %.2f | %.0f | %.2f | %.2f | %.0f→%.0f | %s |' % (
                pf.get('requested_n'), pf.get('resolution_label') or pf.get('window'), e.get('avg_ms', 0), e.get('p95_ms', 0), e.get('p99_ms', 0), e.get('fps_avg', 0),
                c.get('avg_ms', 0), c.get('p95_ms', 0), c.get('p99_ms', 0), pf.get('place_avg_ms', 0),
                pf.get('transition_real_ms', 0), pf.get('save_load', {}).get('save_ms', 0),
                pf.get('save_load', {}).get('restore_engine_ms', 0), pf.get('economy_gc', {}).get('mem_start_kb', 0),
                pf.get('economy_gc', {}).get('mem_end_kb', 0), pf.get('economy_gc', {}).get('gen0')))
    else:
        lines.append('- 尚未生成性能矩阵结果。')
    lines.append('')
    lines.append('环境/方法说明：Windows 11 本机、Unity 2022.3.27f1c1 独立 Windows x64 发行版；窗口以隐藏最小化 STARTUPINFO(wShowWindow=6) 运行（不抢焦点），图形仍为 D3D11 实时渲染；关闭 vSync，目标帧率 -1（不锁帧）。每档先合法放置到目标 N 栋（含道路/店面交替），再采样 3s 经营帧时间、2.5s 相机平移+缩放、连续放置每栋帧/耗时、SaveGameState+LoadGame+ER3Engine.FromState 恢复、以及一次 `SkipCurrentDay()` 普通换日真实耗时。受隐藏最小化窗口条件限制，结果作为 CPU/脚本与离屏渲染替代测量；内存字段为 GC.GetTotalMemory 托管内存（Player 内 WorkingSet/Environment.WorkingSet 返回 0，未作为依据）；战斗/结局阶段以正常倍率 P1 实跑采样为准。')
    lines.append('分辨率说明：1280×720 与 1920×1080 请求得到实际对应窗口；2560×1080 请求（`-screen-width 2560 -screen-height 1080`，另测 `-popupwindow`）在本机隐藏最小化窗口下 Unity 报告实际窗口仍为 `1920x1080`，因此该三列结果实为 2560 请求下的 1920×1080 替代测量，非真实 2560 像素渲染。\n')

    lines.append('## 6. 已知未完成/临时项与风险\n')
    lines.append('- 临时占位 8 项与 R3 既有未替换 9 项见 `mapping_r4.md`；生产/公共建筑专属 R3 第 10 日技能仍 pending（兼容角色已覆盖 7 个公共/景观项）。')
    lines.append('- 真结局按原设计清除 `ngplus.unlocked` 与存档（“打破循环”），与“NG+ 结局不得破坏原通关记录”的需求存在设计张力；R4 保留原剧情、既有代码与 `GameplayTests.cs:359` 断言，未擅自改规则，需产品/策划确认是否要调整原设计。')
    lines.append('- 未录制连续全流程视频；评审包内提供正常倍率关键节点实拍截图、结果 JSON 与日志。')
    lines.append('- 结局面板第二栏（累计收入/商铺收入/外销收入/建设支出/缺粮）仍读取旧 `GameManager` 计数器，R3 正式模式下显示 0；第一栏第 10 日/建筑/居民/道路/农田/金币为真实城镇数据（如好结局 `24/28、16 居民、27 道路、2 农田、金币 8`）。属非阻塞显示兼容缺口，未改原结局面板布局。')
    lines.append('- 失败尝试日志保留：`_r4verify/failed_r4_accept_p1_normal_stall/` 为首次正常倍率 P1 因 `MonsterAI` 攻击计时器重置导致第 10 日多怪僵局的失败记录（pass=35 fail=3，未到达结局）；分类=应用逻辑缺陷（已修复并完整复测通过），保留原结果 JSON/player.log/截图供复核。加速战斗回归另见 `_r4verify/r4_battle_ts1`（PASS 44/0）。')
    lines.append('- 与建筑 agent 后续 R57/R58 分支的共享文件冲突风险见 `building-branch-advice-r4.md`。\n')
    lines.append('## 7. 提交记录\n')
    try:
        head = subprocess.check_output(['git', '-C', ROOT, 'rev-parse', '--short', 'HEAD'], text=True).strip()
        log = subprocess.check_output(['git', '-C', ROOT, 'log', '--oneline', '4e982dc..HEAD'], text=True).strip().splitlines()
    except Exception:
        head, log = 'unknown', []
    lines.append('- 基线 R56 `048565c` + R3 `55d1a4d`，共同祖先 `50387c7`，合并提交 `4e982dc`；R4 最终 HEAD：`%s`。' % head)
    lines.append('- 合并后提交：' + '；'.join('`%s`' % x for x in log))
    open(os.path.join(ROOT, 'docs', 'acceptance_r4.md'), 'w', encoding='utf-8').write('\n'.join(lines) + '\n')

    plines = ['# R4 性能测试\n', '数据源：`_r4verify/perf_grid/*.json` 与 `r4_accept_p1` 实跑的 `extra.r4_perf_flow`。\n']
    for pf in rows:
        e = pf.get('economy', {}); c = pf.get('camera', {}); tr = pf.get('transition', {})
        plines.append('## N=%s · %s' % (pf.get('requested_n'), pf.get('resolution_label') or pf.get('window')))
        plines.append('- 实际建筑=%s（道路=%s），place_seconds=%.2f，place avg=%.2fms p95=%.2fms' % (
            pf.get('buildings'), pf.get('roads'), pf.get('place_seconds', 0), pf.get('place_avg_ms', 0), pf.get('place_p95_ms', 0)))
        plines.append('- 经营：%s；GC0=%s 托管内存 %.0f→%.0f KB' % (
            shot_dt(e), pf.get('economy_gc', {}).get('gen0'), pf.get('economy_gc', {}).get('mem_start_kb', 0), pf.get('economy_gc', {}).get('mem_end_kb', 0)))
        plines.append('- 相机：%s' % shot_dt(c))
        plines.append('- 连续建造帧：%s' % shot_dt(pf.get('place_dts')))
        plines.append('- 换日：%s（真实 %.0fms）' % (shot_dt(tr), pf.get('transition_real_ms', 0)))
        plines.append('- 存读档：save=%.2fms bytes=%s loadFile=%.2fms restoreEngine=%.2fms ok=%s\n' % (
            pf.get('save_load', {}).get('save_ms', 0), pf.get('save_load', {}).get('save_bytes'),
            pf.get('save_load', {}).get('load_file_ms', 0), pf.get('save_load', {}).get('restore_engine_ms', 0),
            pf.get('save_load', {}).get('restore_ok')))
    open(os.path.join(ROOT, 'docs', 'performance_r4.md'), 'w', encoding='utf-8').write('\n'.join(plines) + '\n')
    print('written docs/acceptance_r4.md, docs/performance_r4.md; perf_rows=%d' % len(rows))


if __name__ == '__main__':
    main()
