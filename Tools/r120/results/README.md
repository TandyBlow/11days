# R12.0 经营机制模拟实验交付包

本包为 11days 前九日经营玩法 R12.0 的离线模拟实验交付。所有新规则均为独立开关；全部关闭时等价于 R11.7.1 经营规则。未修改正式运行时代码、正式经济数据、资源、Prefab、UI、存档、战斗参数和正式关卡；未构建 Android、未制作新美术、未启动 R12.1 接入。

## 一键阅读顺序

1. `R120_实验结论.md`：结论摘要与 30 个编号问题的直接回答。
2. `R120_R12.1设计建议.md`：M1–M5 逐项评价、三套完整方案（A 轻量 / B 组合+道路+差异化 / C 长期规划+改造）对比与推荐参数。
3. `R120_推荐配置.json`：推荐方案 B 精简版的完整参数与不推荐项。
4. `R120_机制对比.csv` / `R120_策略对比.csv` / `R120_建筑价值.csv` 等根目录 CSV：全量汇总表。
5. 分目录原始证据：`01_正式基线与一致性验证` 到 `10_R12.1正式设计建议`。

## 目录结构

- `00_实验结论与推荐方案/`：结论图表（消融、策略、M2 范围、M4 费用、决策非支配）。
- `01_正式基线与一致性验证/`：Python/C# 12 例 + 真实地图 5 例对照、R11.6.2-B 十策略回放差异、固定计划在新规则下回放、Release Player 战斗对照。
- `02_建筑组合/`：16 组组合定义、M1 触发/叠加敏感性、案例布局与反例、堆叠对照。
- `03_道路服务距离/`：M2 范围与模式敏感、13 种道路结构经济对照、稠密城镇重算计时。
- `04_建筑差异化/`：M3 方案 A–E、九种重点建筑四模式配对、数据覆盖-only 对照。
- `05_街区改造/`：M4 搬迁费 A–H、四类改造策略、Day2–Day8 改造价值实验与前后地图。
- `06_机制组合与消融/`：2^4=16 组消融、验证集/留出集结果、三套方案对比、方案 B/C 与组合对照。
- `07_建造决策案例/`：16 个决策案例的候选操作、帕累托非支配结果与当时地图。
- `08_不同策略九日布局/`：baseline balanced 的 Day1/3/5/7/9 过程图与 16 种策略第九日地图。
- `09_第十日战斗关联/`：34 个合法第九日快照 × 5 种子的战斗汇总、有效道路距离、Release Player 对照。
- `10_R12.1正式设计建议/`：设计建议正文、推荐配置 JSON、三套方案评估表。

## 复现命令（在 Unity 工程根目录）

```bash
# 单元测试（18 项：关闭开关还原基线、确定性、资金/需求守恒、组合叠加反例、道路距离反例、移动退款反例、快照转换等）
python -m unittest discover -s Tools/r120/tests -p "test_*.py"

# 快速冒烟（30 秒级；输出 _r120/quick）
PYTHONPATH=Tools/r120 python Tools/r120/run_experiments.py --quick --workers 4

# 完整实验矩阵（结果写入 _r120/full；支持断点续跑）
PYTHONPATH=Tools/r120 python Tools/r120/run_experiments.py --workers 8 --out _r120/full

# 额外实验：M3 数据覆盖-only、方案 B/C、优化器追加、M2 道路结构、验证/留出集
PYTHONPATH=Tools/r120 python Tools/r120/run_extras.py --out _r120/full --workers 8 --only m3_overrides,designs,search_extra,m2_roads,validation_holdout

# 指标类实验：覆盖率目标、每日地图、16 决策案例、改造价值、战斗快照与 C# 无渲染对照、M2 重算计时
PYTHONPATH=Tools/r120 python Tools/r120/run_metrics.py --out _r120/full --workers 8

# 组合案例布局与反例
PYTHONPATH=Tools/r120 python Tools/r120/combo_cases.py

# 汇总报告、派生表、图表与文档
PYTHONPATH=Tools/r120 python Tools/r120/report.py
PYTHONPATH=Tools/r120 python Tools/r120/make_reports.py
PYTHONPATH=Tools/r120 python Tools/r120/make_docs.py

# 打包（本地 _r120/deliver 暂存；不加 --no-drive 时复制到云盘 02_开发任务）
PYTHONPATH=Tools/r120 python Tools/r120/build_package.py
```

## 环境与数据来源

- Git：分支 `experiment/r12-economy-lab`，基线 `3ce1d91d239803ee81b5a5ab69abc44ff75118ed`，代码提交 `490dba7437560beca800e1c3566f171662681f0d`；交付包 `R12.0_经营机制模拟实验_20261226_2004`。
- Unity 6000.3.31f1；Python 3.12.3 + numpy 1.26.4；dotnet 10.0.401；Windows 11；i7-13700H / 15.64 GiB RAM。
- 正式数据动态读取：`Assets/Resources/EconomyR3/r2_rec_config.json`、`Assets/Resources/R61/r61_decoration_economy.json`、`Assets/Resources/EconomyR3/real_map_r55.json`（100×130，LAND 5073，广场 344，合法可建 4729，地形哈希 `0ea767c63fd0`）、`Assets/Resources/Day10R7/day10_r7_config.json`。
- 正式 C# 引擎：`Assets/Scripts/EconomyR3/ER3Engine.cs`；战斗：`Assets/Scripts/Day10R7/Core/DestroySimulation*.cs`，通过 `Tools/r120/cs/BattleProgram.cs` 调用的无渲染 C# 程序与正式 Release Player 各核对一次。
- 数据/引擎 SHA256 见 `Tools/r120/config/env_record.json`。

## 有效样本、失败与淘汰口径

- 记录到的完整九日模拟共 14938 次：参数化独立对照 4327 次（全部独立种子/配置组合；含 16×3 种子消融 768、M1 960、M2 448、M3 160、M3 配对 432、M4 320、M5 128、技能 160、频率 60、逐日 96、固定计划 60、R11.6.2-B 基线 10、改造方案 16、M3 覆盖 32、M2 道路结构 117、验证/留出 480），以及自动优化器候选评估 10611 次。
- 优化器评估是每次候选序列的完整九日模拟，未做轨迹去重；若按完全相同轨迹严格去重，独立样本数会低于 14938。核心参数化对照全部独立且可复现。
- 失败样本：核心矩阵 0 个 error；淘汰样本：无（没有剔除任何结果）；固定历史计划在 M3-E/full 配置下因旧建筑组合/预算不匹配出现大量被拒操作（如 beautify_c 104 次失败），这部分作为“旧计划不适应新规则”的证据保留，不参与机制优劣判断，另用自适应策略与重新搜索结果评估。
- 战斗：34 个快照 × 5 种子 = 170 次无渲染 C# 战斗；`r120_zero_residence` 5 次 `invalid`（零住宅）、`r120_road_break_critical` 5 次 `stalled`（关键断路的无路可达状态）；其余 160 次为有效 normal/bad 结果。Release Player 选取 `r120_road_ring` 与 `r120_strategy_balanced`（种子 20261217）对照，输出原始胜负、时长、建筑摧毁、居民数、受击次数，全部一致。

## 已知限制

- 策略搜索采用 day-gated 序列局部搜索/束搜索，搜索空间与评估预算有限，不能宣称全局最优；自动化优化器最好结果约 13528（baseline）/12665（full）资金，明显低于人工命名策略（balanced 约 36757），说明本实验的“重新搜索”只用于验证相对方向，不代表最优规划。
- M1 沿海组合（seafood_street、fishing_market）在 c_dist=24 内仍难以同时满足渔场与鱼店/餐厅的道路距离；案例 JSON 保留布局与反例，但需要更大服务距离或专门海岸道路设计才能触发。
- 改造实验中 `replace_low_high` 在当前同位置替换逻辑下 14 个状态均未成功（0 次替换），已如实记录，不用于“低阶换高阶”结论。
- 战斗 Release Player 报告不写出喷泉 HP 与首次受击时间，故 Release Player 对照只比对原始胜负/结局/时长/摧毁数/居民/受击次数；HP 与首击来自 C# 无渲染程序。
- 决策案例为离线采样操作（约 1 次操作的短视对比 + 共用 same-followup 预算的长期对比），不是玩家真实决策日志。
- 未进行真实玩家测试；所有乐趣/理解/操作手感结论都只是风险区间。
