# R12.0.1 街区发展、建设取舍与第十日攻防模拟实验

本目录是 R12.0.1 后续模拟实验的全部代码入口。所有实验只在离线模拟器与隔离的 C# 无渲染战斗副本中运行，**没有修改正式经营规则、建筑配置、Unity 场景/Prefab/存档结构或正式平衡**。

- 工作分支：`experiment/r12-economy-lab`（基于 R12.0 基线 `25131d6d2358e61c4dd02897cddbc29fbf3cfe89`）
- 代码入口：`Tools/r1201/run_phase*.py`
- 结果库：`Tools/r1201/results/`
- 本地完整原始记录（不入 Git）：`_r1201/`（`rows.jsonl`、快照、战斗输出、日志、地图布局）

## 环境

- Python 3（Anaconda，`PYTHONIOENCODING=utf-8`），依赖 Pillow/numpy（R12.0 既有环境）。
- .NET SDK 10（仅第六/七/九阶段 C# 无渲染战斗副本使用）。
- 运行前在仓库根目录执行；`Tools/r120/` 与 `Tools/r1201/` 需在 `sys.path`（入口脚本已处理）。

## 复现命令

```bash
# 第 0 阶段：R12.0 复核与 B0/B1/B1_r120_orig 基线
python Tools/r1201/run_phase0.py

# 第 1 阶段：动态街区需求（1120 局） + 分区稳定性
python Tools/r1201/run_phase1.py --workers 14

# 第 2 阶段：组合规则 C0–C7、候选扩展、距离/叠加/奖励扫描、刷取检查（596 局）
python Tools/r1201/run_phase2.py --workers 14

# 第 3 阶段：再开发价值（39 状态 × P0–P11；16 对前后地图）
python Tools/r1201/run_phase3.py --workers 12

# 第 4 阶段：建筑分化、替代、边际价值、农业 A0–A6
python Tools/r1201/run_phase4.py --workers 12

# 第 5 阶段：记忆 K0–K8、保留规则、刷取检查（108 局）
python Tools/r1201/run_phase5.py --workers 10

# 第 6 阶段：第十日攻击规模 T0–T8（先构建 C# 副本）
python Tools/r1201/cs/prepare_cs.py
python Tools/r1201/run_phase6.py --workers 12

# 第 7 阶段：记忆对攻防影响 F0–F10（复用第 6 阶段 C# 副本）
python Tools/r1201/run_phase7.py --workers 12

# 第 8 阶段：对抗策略 41 个 + 自动多目标搜索（默认 12,000 候选 + 验证/留出）
python Tools/r1201/run_phase8.py --workers 18 --search-n 12000

# 第 9 阶段：联合实验 B0–B10（经济 6,600 局 + 联合战斗 3,360 场）
python Tools/r1201/run_phase9.py --workers 18

# 第 10 阶段：操作节奏模型与隔离性能计时
python Tools/r1201/run_phase10.py --workers 12

# 测试
python -m pytest Tools/r120/tests -q
python -m pytest Tools/r1201/tests -q
```

`--smoke`（第 1/2/3/5 阶段）只跑单状态冒烟，不写交付 CSV。

## 种子与划分

- 经济 train 种子：第 1/2 阶段主要用 `1101/1102/1103/2201`；第 8 阶段 train `1101–1103`、valid `2201–2203`、holdout `3301–3303`；第 9 阶段 train `1101–1112`、valid `2201–2212`、holdout `3301–3306`。
- 战斗种子：`20261217–20261256`（40 个独立种子），第 6 阶段扫描用前 3 个，第 7 阶段前 3 个，第 9 阶段联合战斗每个布局 40 个。
- 固定配置与随机种子来源：`Tools/r1201/r1201lib/common.py`、`Tools/r1201/r1201lib/adversarial.py`（`random.Random(20261226)` 生成搜索候选）。

## 方案定义（第 9 阶段 B0–B10）

| 方案 | 定义 | 经济 | 战斗 |
|---|---|---|---|
| B0 | 正式规则 R11.7.1 | 正式 | T0_raw（现行人口） |
| B1 | R12.0 推荐配置修正版（4 项数据覆盖 + C 触发 + 移动方案 C） | 同 B0+4 覆盖 | T0（人口 + 兜底） |
| B2 | B1 + 动态街区需求 D2/B/cap2/持续2天/mixed 奖励 + 求解器 2 动作/日 | ✓ | — |
| B3 | B1 + 新组合（C2 配对扩展 + 8 新组合入池） | ✓ | — |
| B4 | B1 + 建筑分化代理（公寓/诊所/市场/钟楼/水井角色加成增强，别墅/吊脚楼海岸加成下调，陶艺店增强） | ✓ | — |
| B5 | B1 + 记忆记录 K8 | 经济同 B1 | — |
| B6 | B1 + 新攻击规模 T1 | 经济同 B1 | T1 |
| B7 | B1 + 记忆 + T1 + F10 混合记忆效果 | 经济同 B1（记录记忆） | T1+F10 |
| B8 | 全部：B1+需求+C2 新组合+分化+记忆+T1+F10 | ✓ | T1+F10 |
| B9 | 精简：B1+C6 街区组合+T1+F5 耐久记忆 | ✓ | T1+F5 |
| B10 | 纯运营状态：B1+分化+T8 运营保护，无需求/记忆 | ✓ | T8 |

完整定义见 `Tools/r1201/r1201lib/joint.py`，推荐配置输出 `Tools/r1201/results/R1201_推荐配置.json`。

## 第六/七阶段 C# 战斗副本

`Tools/r1201/cs/prepare_cs.py` 将 `Assets/Scripts/Day10R7/Core/*.cs` 复制到本地 `_r1201/cs_build/Core/`，仅插入 3 处实验挂钩（建筑受伤倍率、喷泉受伤倍率/预算、每帧记忆光环），并添加 `ExpHooks.cs` / `Runner.cs` 构建为 `BattleR1201.dll`。**正式 `Assets/Scripts/Day10R7/` 未被改动**。

攻击规模规则：`base=6`，T1=`6+0.35·pop`，T2=`6+3.2·√pop`，T3=`6+9·ln(1+pop)`，T4=`6+0.35·峰值人口`，T5=`6+0.35·累计人口均值`，T6=`6+0.20·峰值+0.15·Day9人口`，T7=固定 60 按住宅容量分配，T8=`6+0.35·pop·(1−0.5·prot)`，`prot=0.5·服务率+0.5·防御覆盖率`。无可达住宅/零人口时投放备用住宅（phantom residence）承载固定 base 攻击者；零道路时额外铺一段兜底道路；`T0_raw` 为不兜底对照。

## 输出文件（`Tools/r1201/results/`）

- 基线：`R1201_基线复核.md`、`R1201_phase0_baseline.csv`、`R1201_r120_audit.json`
- 第 1 阶段：`R1201_district_needs.csv`、`_agg.csv`、`_summary.md`、`R1201_district_stability*.csv`
- 第 2 阶段：`R1201_combinations.csv`、`_catalog.csv`、`_discovery.csv`、`_farming.csv`、`_summary.md`
- 第 3 阶段：`R1201_redevelopment.csv`、`_state_value.csv`、`R1201_redev_maps.csv` + `R1201_redev_maps/`（16 对前后地图）
- 第 4 阶段：`R1201_building_roles.csv`、`_marginal.csv`、`_substitution.csv`、`_orientations.csv`、`R1201_agri_variants.csv`、`_summary.md`
- 第 5 阶段：`R1201_memories.csv`、`_memory_retention.csv`、`_memory_exploits.csv`、`_summary.md`
- 第 6 阶段：`R1201_attack_scaling.csv`（自然）、`_pop.csv`（人口档位）、`_demolition.csv`（拆改极端态）、`_rules.csv`、`_summary.md`
- 第 7 阶段：`R1201_memory_battle.csv`、`_strength.csv`、`_stacking.csv`、`_localglobal.csv`、`_summary.md`
- 第 8 阶段：`R1201_adversarial.csv`、`_objectives.csv`、`_search.csv`、`_summary.md`
- 第 9 阶段：`R1201_joint.csv`、`_joint_by_strategy.csv`、`_joint_paired.csv`、`_joint_battles.csv`、`_joint_battles_agg.csv`、`_joint_summary.md`、`R1201_推荐配置.json`
- 第 10 阶段：`R1201_mobile_ops.csv`、`_ops_agg.csv`、`R1201_perf_bench.csv`、`R1201_mobile_perf_summary.md`
- 总结：`R1201_实验结论.md`（40 问）

## 已知局限

- 所有“模拟”均为离线口径，不等于真实玩家或真机结果；经济模拟未接入第十日战斗后的资产损失回写（第 9 阶段经济与战斗分开统计）。
- 战斗胜负对喷泉是否在黎明前被击破是阈值事件，小幅减伤/减员可造成较大的胜率跳变。
- 第 10 阶段操作节奏假设 1 模拟秒 = 1 实际秒、一日 = 120 秒，是显式假设而非从真实设备测得。
- 第 10 阶段性能是桌面 Python 隔离计时，不能当作手机数据，也没有做任何倍率换算；未构建 Android。
- 本实验未接入新美术、未修改正式游戏。
