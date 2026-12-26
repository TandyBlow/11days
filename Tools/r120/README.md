# R12.0 前九日经营玩法模拟实验（Tools/r120）

离线研究工程：在不修改正式运行时代码 / 正式数据 / 资产 / 存档 / 战斗参数的前提下，
用独立开关模拟 M1 建筑组合、M2 道路服务距离、M3 建筑差异化、M4 街区改造、M5 地形成长，
并与正式 C# 经营引擎、正式 Day10 战斗模拟做一致性对照。

## 环境
- Windows 11，Python 3.12.3（numpy 1.26.4 / matplotlib 3.10.7），dotnet 10.0.401。
- Unity 工程只读引用：`Assets/Resources/EconomyR3/*`、`Assets/Resources/R61/*`、
  `Assets/Scripts/EconomyR3/*`、`Assets/Scripts/Day10R7/Core/*`（仅编译复制到 C# 校验器/战斗无渲染运行器）。
- 所有新代码在 `Tools/r120/`；所有原始数据在本地 `_r120/`（不进 git）。

## 目录
- `r120lib/baseline.py`：正式数据/地图加载、R11.6.2-B 计划回放、12 个基线一致性用例、C# ER3 引擎校验调用。
- `r120lib/features.py`：`R120Sim`（继承参考 `econlab.Sim`，M1–M5 独立开关；全关 = R11.7.1 规则）。
- `r120lib/combos.py`：16 组建筑组合（真实建筑 ID）、触发 A/B/C/D、堆叠 repeat/building_once/diminish/share_capacity/independent_cap。
- `r120lib/policies.py`：16 个命名策略 + 5 个决策水平 + 路网骨架（`config/road_skeleton.json`，来自 R11.6.2-B 十计划路网并集 BFS）。
- `r120lib/m3.py`：建筑差异化方案 A–E + 9 个重点建筑 × A/B/C/D 配对实验。
- `r120lib/redevelop.py`：原子批量规划（移动/交换/旋转判定/临时仓储/预览/撤销）、搬迁费方案 A–H、漏洞检查。
- `r120lib/metrics.py`：覆盖率/分区/连通空地/死角落、决策点 Pareto、改造价值、时间尺度和类别地图。
- `r120lib/search.py`：beam search 与 local search（模拟退火）两个自动优化器。
- `r120lib/battle.py`：Day9→Day10 快照转换（含 plaza.cells 344）、合法脚本布局、C# 无渲染战斗运行器调用。
- `r120lib/experiments.py` / `run_experiments.py`：并行矩阵实验 + JSONL 检查点断点续跑。
- `r120lib/extras.py` / `run_metrics.py`：baseline 对照、覆盖率目标、日快照地图、决策案例、改造价值、战斗关联。
- `cs/EconCheck.csproj`：正式 ER3 引擎 C# 一致性校验器（12 个 R12 用例 + 5 个 realmap 固化用例）。
- `cs/Battle.csproj`：正式 Day10 `DestroySimulation` 无渲染 CLI（5 seeds × 快照）。
- `tests/test_r120.py`：单元/不变量测试（现金/商品/需求守恒、组合堆叠反例、道路距离反例、搬迁费/退款反例、确定性、快照转换、全关一致）。
- `config/r120_config.json`：所有开关/参数默认值。

## 复现命令
```bash
# 1) 编译 C# 校验器与战斗运行器
cd Tools/r120/cs
dotnet build EconCheck.csproj -c Release
dotnet build Battle.csproj -c Release

# 2) 单元测试
python -m unittest discover -s Tools/r120/tests -p "test_*.py"

# 3) 快速冒烟（少量任务）
python Tools/r120/run_all.py --quick

# 4) 完整实验（断点续跑；输出到 _r120/full，报告/CSV 到 Tools/r120/results 与 _r120/deliver）
python Tools/r120/run_all.py --full --workers 4
```

## 开关语义（全关 = R11.7.1）
- `flags.m1=true`：建筑组合奖励（触发默认 C：沿已连通道路 ≤12 格）；参数见 `config/r120_config.json`。
- `flags.m2`：`A` 现状（各店 dist，最近优先）；`B` 全店固定范围（无衰减）；`C` 距离衰减（半衰 10 格）；
  `D` 衰减 + 商铺服务人次上限；`E` 衰减 + 容量 + 公共设施沿路覆盖加成。公共服务（诊所/市场/水井/钟楼/瞭望塔/路灯/长椅）在 B–E 下改按道路距离。
- `flags.m3=true`：方案 A–E（需求倍率 / 人流门槛 / 公寓设施配套惩罚 / 少量数据覆盖）。
- `flags.m4=true`：搬迁费方案 A 现状（免费+商铺 5s 停业）| B 全免费无停业 | C 每日 1 次免费 | D 每日 3 次免费 | E/F/G 5%/10%/20% | H 首次免费之后 10%。
- `flags.m5=true`：地形加成（喷泉/路口/岩石/海岸）+ 成长（按日/组合/销量，搬迁是否清零）。
- `revenue_boost`：等收入对照（对住宅收入与商铺单价统一乘 1+r），用于把“机制效应”与“纯数值提升”分开。
- `m2="A"`, `m1/m3/m4/m5=false`, `revenue_boost=0` 时 `R120Sim` 所有方法直接调用未修改的参考 `Sim`；测试 `test_all_off_identity` 逐项对齐。

## 重要限制与发现
- 正式 `SnapshotValidator` 要求所有非道路建筑占地必须为 LAND，但正式 ER3 允许 `fishery` 建在 LAND+SHALLOW/SEA 混合格上；
  因此从实时 ER3 引擎直接导出的含渔场第九日快照会被正式校验器拒绝（`building_not_on_land:fishery`）。
  本实验的战斗快照对策略运行使用移除 `fishery` 的等价建筑表以得到合法快照，并在报告中单列该问题。
- 正式参考 `Sim.move` 对建筑搬迁不收费（只对商铺施加 5s 停业），因此“M4 现状 A”= 免费 + 商铺停业；
  这会导致免费反复微搬（见 `exploit_checks`）。
- 参考引擎 `scenery_curve` 等参数来自正式 `r2_rec_config.json`；`R120Sim` 不改变任何正式文件。
- 本轮补丁（R12.0 完成后）：
  - `policies._fallback_place`：当首选建筑（如晚期 6×6 公寓）无合法空地时，按策略偏好顺序回退到可负担且可放置的建筑，修复后期槽位耗尽导致资金滞留、覆盖率卡在 ~65% 的问题。
  - `experiments.run_job` 支持 `data_scheme`（M3 数据覆盖-only）、`params` 透传到策略（`cadence` 等）、`road_layout` 与 `fixed_plan` 道路操作计数；`ablation` 的 M3-on 使用 E 方案参数/数据。
  - `battle.py`：记录 `release_player_compare` 所需的各快照道路指标（`effective_road_distance`）、修复等预算脚本组合（约 1552 vs 1573 花费）、按解锁日排序脚本计划；`BattleProgram.cs` 写入 `firstHitSeconds`/`firstFountainHitSeconds`。
  - `metrics.py`：类别地图色板对齐 1..11 类别码；决策案例默认 16 个；`extras.day_map_series` 捕获 Day9 末状态。
  - 新脚本：`run_extras.py`（M3 覆盖-only、方案 B/C、追加搜索、M2 道路结构、验证/留出集）、`make_reports.py`（派生 CSV/图表）、`make_docs.py`（30 问结论/设计建议/推荐配置/云盘包 staging）、`combo_cases.py`（16 组组合案例与反例布局）。
  - 新配置：`config/env_record.json`（环境、数据/引擎 SHA256）。
- 当前全量结果：14,938 次有效完整九日模拟（参数化独立对照 4,327 + 优化器候选评估 10,611）；18 项单元测试全部通过；战斗 170 次 C# 无渲染 + 2 次 Release Player 对照一致。
- 仍存在的已知限制：搜索优化器最好 ~13.5k 资金，低于 balanced 命名策略；`replace_low_high` 同位置替换 14 状态 0 成功；海港组合（seafood_street/fishing_market）在 c_dist=24 仍难触发；M5 地形分类使用喷泉/路口/岩石/海岸代理，并未模拟正式地形美术。
