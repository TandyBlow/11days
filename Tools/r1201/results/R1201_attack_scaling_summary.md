# R12.0.1 Phase 6：第十日攻击规模重做（摘要）

战斗统一使用现有 C# 无渲染战斗（Core 副本 + 轻量挂钩，未改正式工程代码）；规则参数：base=6 攻击者，T1=6+0.35·pop，T2=6+3.2·√pop，T3=6+9·ln(1+pop)，T4=6+0.35·峰值人口，T5=6+0.35·累计有效人口均值，T6=6+0.20·峰值+0.15·Day9人口，T7=固定60 名按住宅分布，T8=6+0.35·pop·(1−0.5·prot)，prot=0.5·服务率+0.5·防御覆盖率。

| 规则 | 场次 | 胜率 | 失败 | 无效 | 卡死 | 自动胜利 | 喷泉剩余HP | 存活建筑 | 攻击者均值 | 兜底率 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| T0 | 84 | 42.9% | 56.0% | 0.0% | 1.2% | 0.0% | 15.1 | 33.2 | 618.0 | 0.10 |
| T0_raw | 60 | 30.0% | 58.3% | 5.0% | 6.7% | 0.0% | 22.1 | 25.6 | 773.3 | 0.00 |
| T1 | 84 | 59.5% | 39.3% | 0.0% | 1.2% | 0.0% | 17.0 | 37.2 | 222.0 | 0.10 |
| T2 | 84 | 71.4% | 25.0% | 0.0% | 3.6% | 0.0% | 18.1 | 47.3 | 75.3 | 0.10 |
| T3 | 84 | 86.9% | 9.5% | 0.0% | 3.6% | 0.0% | 20.6 | 53.9 | 55.0 | 0.10 |
| T4 | 84 | 46.4% | 52.4% | 0.0% | 1.2% | 0.0% | 14.0 | 27.3 | 331.2 | 0.10 |
| T5 | 84 | 50.0% | 46.4% | 0.0% | 3.6% | 0.0% | 15.4 | 31.9 | 155.2 | 0.10 |
| T6 | 84 | 46.4% | 52.4% | 0.0% | 1.2% | 0.0% | 14.0 | 27.3 | 331.2 | 0.10 |
| T7 | 84 | 86.9% | 9.5% | 0.0% | 3.6% | 0.0% | 20.3 | 53.6 | 60.0 | 0.10 |
| T8 | 84 | 67.9% | 30.9% | 0.0% | 1.2% | 0.0% | 17.4 | 38.7 | 184.8 | 0.10 |

## 自然状态（8 个 B1 九日存档，每规则 3 种子）

| 状态 | 规则 | 场次 | 攻击者 | 胜率 | 喷泉HP | 存活建筑 | 主结果 |
|---|---|---:|---:|---:|---:|---:|---|
| nat_agriculture_1101 | T0 | 3 | 204 | 33.3% | 0.6 | 5.0 | bad/fountain_destroyed |
| nat_agriculture_1101 | T0_raw | 3 | 204 | 33.3% | 0.6 | 5.0 | bad/fountain_destroyed |
| nat_agriculture_1101 | T1 | 3 | 77 | 66.7% | 7.0 | 5.0 | normal/dawn |
| nat_agriculture_1101 | T2 | 3 | 52 | 66.7% | 7.9 | 13.7 | normal/dawn |
| nat_agriculture_1101 | T3 | 3 | 54 | 66.7% | 6.3 | 12.3 | normal/dawn |
| nat_agriculture_1101 | T4 | 3 | 77 | 66.7% | 7.0 | 5.0 | normal/dawn |
| nat_agriculture_1101 | T5 | 3 | 60 | 66.7% | 8.4 | 6.0 | normal/dawn |
| nat_agriculture_1101 | T6 | 3 | 77 | 66.7% | 7.0 | 5.0 | normal/dawn |
| nat_agriculture_1101 | T7 | 3 | 60 | 66.7% | 8.4 | 6.0 | normal/dawn |
| nat_agriculture_1101 | T8 | 3 | 60 | 66.7% | 8.4 | 6.0 | normal/dawn |
| nat_balanced_1101 | T0 | 3 | 1118 | 33.3% | 2.0 | 11.7 | bad/fountain_destroyed |
| nat_balanced_1101 | T0_raw | 3 | 1118 | 33.3% | 2.0 | 11.7 | bad/fountain_destroyed |
| nat_balanced_1101 | T1 | 3 | 397 | 33.3% | 1.3 | 13.3 | bad/fountain_destroyed |
| nat_balanced_1101 | T2 | 3 | 113 | 66.7% | 2.7 | 39.3 | normal/dawn |
| nat_balanced_1101 | T3 | 3 | 69 | 100.0% | 13.9 | 57.0 | normal/dawn |
| nat_balanced_1101 | T4 | 3 | 397 | 33.3% | 1.3 | 13.3 | bad/fountain_destroyed |
| nat_balanced_1101 | T5 | 3 | 183 | 33.3% | 2.1 | 19.0 | bad/fountain_destroyed |
| nat_balanced_1101 | T6 | 3 | 397 | 33.3% | 1.3 | 13.3 | bad/fountain_destroyed |
| nat_balanced_1101 | T7 | 3 | 60 | 100.0% | 18.0 | 59.7 | normal/dawn |
| nat_balanced_1101 | T8 | 3 | 327 | 66.7% | 2.1 | 15.7 | normal/dawn |
| nat_balanced_1102 | T0 | 3 | 1067 | 33.3% | 1.4 | 15.0 | bad/fountain_destroyed |
| nat_balanced_1102 | T0_raw | 3 | 1067 | 33.3% | 1.4 | 15.0 | bad/fountain_destroyed |
| nat_balanced_1102 | T1 | 3 | 379 | 66.7% | 3.4 | 11.0 | normal/dawn |
| nat_balanced_1102 | T2 | 3 | 111 | 100.0% | 9.0 | 38.3 | normal/dawn |
| nat_balanced_1102 | T3 | 3 | 69 | 100.0% | 5.8 | 52.7 | normal/dawn |
| nat_balanced_1102 | T4 | 3 | 379 | 66.7% | 3.4 | 11.0 | normal/dawn |
| nat_balanced_1102 | T5 | 3 | 188 | 100.0% | 6.9 | 23.0 | normal/dawn |
| nat_balanced_1102 | T6 | 3 | 379 | 66.7% | 3.4 | 11.0 | normal/dawn |
| nat_balanced_1102 | T7 | 3 | 60 | 100.0% | 10.5 | 60.0 | normal/dawn |
| nat_balanced_1102 | T8 | 3 | 310 | 100.0% | 5.9 | 19.7 | normal/dawn |
| nat_beautify_1101 | T0 | 3 | 666 | 33.3% | 5.4 | 14.0 | bad/fountain_destroyed |
| nat_beautify_1101 | T0_raw | 3 | 666 | 33.3% | 5.4 | 14.0 | bad/fountain_destroyed |
| nat_beautify_1101 | T1 | 3 | 239 | 100.0% | 8.9 | 27.7 | normal/dawn |
| nat_beautify_1101 | T2 | 3 | 89 | 100.0% | 13.1 | 50.7 | normal/dawn |
| nat_beautify_1101 | T3 | 3 | 65 | 100.0% | 12.8 | 68.3 | normal/dawn |
| nat_beautify_1101 | T4 | 3 | 239 | 100.0% | 8.9 | 27.7 | normal/dawn |
| nat_beautify_1101 | T5 | 3 | 113 | 100.0% | 9.2 | 44.3 | normal/dawn |
| nat_beautify_1101 | T6 | 3 | 239 | 100.0% | 8.9 | 27.7 | normal/dawn |
| nat_beautify_1101 | T7 | 3 | 60 | 100.0% | 12.8 | 70.7 | normal/dawn |
| nat_beautify_1101 | T8 | 3 | 193 | 100.0% | 9.2 | 31.3 | normal/dawn |
| nat_combo_1101 | T0 | 3 | 831 | 33.3% | 1.3 | 14.7 | bad/fountain_destroyed |
| nat_combo_1101 | T0_raw | 3 | 831 | 33.3% | 1.3 | 14.7 | bad/fountain_destroyed |
| nat_combo_1101 | T1 | 3 | 297 | 66.7% | 3.8 | 14.3 | normal/dawn |
| nat_combo_1101 | T2 | 3 | 98 | 66.7% | 7.1 | 22.3 | normal/dawn |
| nat_combo_1101 | T3 | 3 | 67 | 66.7% | 6.4 | 33.7 | normal/dawn |
| nat_combo_1101 | T4 | 3 | 297 | 66.7% | 3.8 | 14.3 | normal/dawn |
| nat_combo_1101 | T5 | 3 | 114 | 66.7% | 6.6 | 19.0 | normal/dawn |
| nat_combo_1101 | T6 | 3 | 297 | 66.7% | 3.8 | 14.3 | normal/dawn |
| nat_combo_1101 | T7 | 3 | 60 | 66.7% | 8.6 | 31.0 | normal/dawn |
| nat_combo_1101 | T8 | 3 | 236 | 66.7% | 6.3 | 15.7 | normal/dawn |
| nat_commercial_1101 | T0 | 3 | 648 | 33.3% | 1.4 | 25.7 | bad/fountain_destroyed |
| nat_commercial_1101 | T0_raw | 3 | 648 | 33.3% | 1.4 | 25.7 | bad/fountain_destroyed |
| nat_commercial_1101 | T1 | 3 | 233 | 66.7% | 3.4 | 31.0 | normal/dawn |
| nat_commercial_1101 | T2 | 3 | 87 | 66.7% | 4.4 | 40.0 | normal/dawn |
| nat_commercial_1101 | T3 | 3 | 64 | 66.7% | 4.0 | 62.7 | normal/dawn |
| nat_commercial_1101 | T4 | 3 | 233 | 66.7% | 3.4 | 31.0 | normal/dawn |
| nat_commercial_1101 | T5 | 3 | 137 | 66.7% | 3.8 | 37.3 | normal/dawn |
| nat_commercial_1101 | T6 | 3 | 233 | 66.7% | 3.4 | 31.0 | normal/dawn |
| nat_commercial_1101 | T7 | 3 | 60 | 100.0% | 4.5 | 67.0 | normal/dawn |
| nat_commercial_1101 | T8 | 3 | 183 | 66.7% | 4.5 | 33.0 | normal/dawn |
| nat_district_1102 | T0 | 3 | 907 | 33.3% | 3.7 | 12.7 | bad/fountain_destroyed |
| nat_district_1102 | T0_raw | 3 | 907 | 33.3% | 3.7 | 12.7 | bad/fountain_destroyed |
| nat_district_1102 | T1 | 3 | 323 | 100.0% | 4.3 | 17.0 | normal/dawn |
| nat_district_1102 | T2 | 3 | 102 | 100.0% | 4.8 | 31.3 | normal/dawn |
| nat_district_1102 | T3 | 3 | 67 | 100.0% | 8.8 | 44.3 | normal/dawn |
| nat_district_1102 | T4 | 3 | 323 | 100.0% | 4.3 | 17.0 | normal/dawn |
| nat_district_1102 | T5 | 3 | 165 | 66.7% | 3.6 | 19.7 | normal/dawn |
| nat_district_1102 | T6 | 3 | 323 | 100.0% | 4.3 | 17.0 | normal/dawn |
| nat_district_1102 | T7 | 3 | 60 | 100.0% | 16.2 | 46.7 | normal/dawn |
| nat_district_1102 | T8 | 3 | 262 | 100.0% | 6.2 | 17.3 | normal/dawn |
| nat_residence_1101 | T0 | 3 | 1216 | 33.3% | 1.1 | 11.0 | bad/fountain_destroyed |
| nat_residence_1101 | T0_raw | 3 | 1216 | 33.3% | 1.1 | 11.0 | bad/fountain_destroyed |
| nat_residence_1101 | T1 | 3 | 432 | 66.7% | 2.7 | 8.0 | normal/dawn |
| nat_residence_1101 | T2 | 3 | 118 | 66.7% | 4.3 | 28.0 | normal/dawn |
| nat_residence_1101 | T3 | 3 | 70 | 100.0% | 7.0 | 47.7 | normal/dawn |
| nat_residence_1101 | T4 | 3 | 432 | 66.7% | 2.7 | 8.0 | normal/dawn |
| nat_residence_1101 | T5 | 3 | 197 | 33.3% | 4.0 | 18.3 | bad/fountain_destroyed |
| nat_residence_1101 | T6 | 3 | 432 | 66.7% | 2.7 | 8.0 | normal/dawn |
| nat_residence_1101 | T7 | 3 | 60 | 100.0% | 7.6 | 51.3 | normal/dawn |
| nat_residence_1101 | T8 | 3 | 362 | 100.0% | 2.6 | 9.3 | normal/dawn |

## 人口档位扫描（平衡存档 Day9 布局，人工改人口，2 种子）

| pop | T0 | T1 | T2 | T3 | T4 | T5 | T6 | T7 | T8 |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 100%/85h | 100%/85h | 100%/85h | 100%/85h | 100%/85h | 100%/85h | 100%/85h | 100%/64h | 100%/85h |
| 6 | 100%/45h | 100%/45h | 100%/43h | 100%/37h | 100%/16h | 100%/27h | 100%/16h | 100%/40h | 100%/45h |
| 12 | 100%/34h | 100%/33h | 100%/36h | 100%/28h | 100%/28h | 100%/30h | 100%/28h | 100%/30h | 100%/30h |
| 30 | 100%/18h | 100%/22h | 100%/18h | 100%/17h | 100%/12h | 100%/17h | 100%/12h | 100%/19h | 100%/23h |
| 60 | 100%/17h | 100%/17h | 100%/14h | 100%/17h | 100%/13h | 100%/17h | 100%/13h | 100%/17h | 100%/16h |
| 100 | 50%/1h | 100%/17h | 100%/17h | 100%/18h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 100%/17h |
| 200 | 0%/0h | 100%/12h | 100%/17h | 100%/17h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 100%/15h |
| 400 | 0%/0h | 50%/1h | 100%/13h | 100%/15h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 50%/1h |
| 600 | 0%/0h | 0%/0h | 50%/4h | 100%/12h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 0%/0h |
| 800 | 0%/0h | 50%/0h | 50%/1h | 100%/14h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 0%/0h |
| 1000 | 50%/2h | 50%/0h | 50%/1h | 100%/13h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 50%/0h |
| 1200 | 0%/0h | 0%/0h | 50%/1h | 100%/13h | 0%/0h | 0%/0h | 0%/0h | 100%/15h | 50%/0h |

## 第九日拆改/极端状态（T0_raw 为不兜底对照，T0–T8 含备用住宅+道路兜底）

| 状态 | 规则 | 场次 | 攻击者 | 兜底率 | 胜率 | 无效 | 卡死 | 喷泉HP | 主结果 |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| sp_cut_fountain_access | T0 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T0_raw | 3 | 1118 | 0% | 0.0% | 0.0% | 100.0% | 200.0 | stalled/residents_stranded |
| sp_cut_fountain_access | T1 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T2 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T3 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T4 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T5 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T6 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T7 | 3 | 60 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_cut_fountain_access | T8 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 163.6 | normal/dawn |
| sp_disable_services | T0 | 3 | 1118 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_disable_services | T0_raw | 3 | 1118 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_disable_services | T1 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_disable_services | T2 | 3 | 113 | 0% | 66.7% | 0.0% | 0.0% | 4.0 | normal/dawn |
| sp_disable_services | T3 | 3 | 69 | 0% | 100.0% | 0.0% | 0.0% | 13.9 | normal/dawn |
| sp_disable_services | T4 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_disable_services | T5 | 3 | 183 | 0% | 33.3% | 0.0% | 0.0% | 1.7 | bad/fountain_destroyed |
| sp_disable_services | T6 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_disable_services | T7 | 3 | 60 | 0% | 100.0% | 0.0% | 0.0% | 17.1 | normal/dawn |
| sp_disable_services | T8 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_relocate_residences | T0 | 3 | 1118 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_relocate_residences | T0_raw | 3 | 1118 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_relocate_residences | T1 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_relocate_residences | T2 | 3 | 113 | 0% | 33.3% | 0.0% | 0.0% | 1.2 | bad/fountain_destroyed |
| sp_relocate_residences | T3 | 3 | 69 | 0% | 100.0% | 0.0% | 0.0% | 6.6 | normal/dawn |
| sp_relocate_residences | T4 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_relocate_residences | T5 | 3 | 183 | 0% | 33.3% | 0.0% | 0.0% | 2.1 | bad/fountain_destroyed |
| sp_relocate_residences | T6 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_relocate_residences | T7 | 3 | 60 | 0% | 66.7% | 0.0% | 0.0% | 7.2 | normal/dawn |
| sp_relocate_residences | T8 | 3 | 327 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_remove_commerce | T0 | 3 | 1118 | 0% | 33.3% | 0.0% | 0.0% | 0.1 | bad/fountain_destroyed |
| sp_remove_commerce | T0_raw | 3 | 1118 | 0% | 33.3% | 0.0% | 0.0% | 0.1 | bad/fountain_destroyed |
| sp_remove_commerce | T1 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 2.7 | bad/fountain_destroyed |
| sp_remove_commerce | T2 | 3 | 113 | 0% | 33.3% | 0.0% | 0.0% | 3.1 | bad/fountain_destroyed |
| sp_remove_commerce | T3 | 3 | 69 | 0% | 100.0% | 0.0% | 0.0% | 9.8 | normal/dawn |
| sp_remove_commerce | T4 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 2.7 | bad/fountain_destroyed |
| sp_remove_commerce | T5 | 3 | 183 | 0% | 33.3% | 0.0% | 0.0% | 3.0 | bad/fountain_destroyed |
| sp_remove_commerce | T6 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 2.7 | bad/fountain_destroyed |
| sp_remove_commerce | T7 | 3 | 60 | 0% | 100.0% | 0.0% | 0.0% | 12.8 | normal/dawn |
| sp_remove_commerce | T8 | 3 | 327 | 0% | 33.3% | 0.0% | 0.0% | 2.9 | bad/fountain_destroyed |
| sp_remove_defense | T0 | 3 | 1118 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_defense | T0_raw | 3 | 1118 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_defense | T1 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_remove_defense | T2 | 3 | 113 | 0% | 66.7% | 0.0% | 0.0% | 2.7 | normal/dawn |
| sp_remove_defense | T3 | 3 | 69 | 0% | 100.0% | 0.0% | 0.0% | 13.9 | normal/dawn |
| sp_remove_defense | T4 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_remove_defense | T5 | 3 | 183 | 0% | 33.3% | 0.0% | 0.0% | 2.1 | bad/fountain_destroyed |
| sp_remove_defense | T6 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_remove_defense | T7 | 3 | 60 | 0% | 100.0% | 0.0% | 0.0% | 18.0 | normal/dawn |
| sp_remove_defense | T8 | 3 | 327 | 0% | 66.7% | 0.0% | 0.0% | 2.1 | normal/dawn |
| sp_remove_res_10 | T0 | 3 | 969 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_10 | T0_raw | 3 | 969 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_10 | T1 | 3 | 345 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_remove_res_10 | T2 | 3 | 106 | 0% | 66.7% | 0.0% | 0.0% | 2.7 | normal/dawn |
| sp_remove_res_10 | T3 | 3 | 68 | 0% | 100.0% | 0.0% | 0.0% | 6.8 | normal/dawn |
| sp_remove_res_10 | T4 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.7 | bad/fountain_destroyed |
| sp_remove_res_10 | T5 | 3 | 183 | 0% | 33.3% | 0.0% | 0.0% | 2.1 | bad/fountain_destroyed |
| sp_remove_res_10 | T6 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 1.7 | bad/fountain_destroyed |
| sp_remove_res_10 | T7 | 3 | 60 | 0% | 100.0% | 0.0% | 0.0% | 13.9 | normal/dawn |
| sp_remove_res_10 | T8 | 3 | 284 | 0% | 66.7% | 0.0% | 0.0% | 2.1 | normal/dawn |
| sp_remove_res_100 | T0 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T0_raw | 3 | 0 | 0% | 0.0% | 100.0% | 0.0% | 200.0 | invalid/no_residents |
| sp_remove_res_100 | T1 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T2 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T3 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T4 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T5 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T6 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_100 | T7 | 3 | 60 | 100% | 100.0% | 0.0% | 0.0% | 48.8 | normal/dawn |
| sp_remove_res_100 | T8 | 3 | 6 | 100% | 100.0% | 0.0% | 0.0% | 82.0 | normal/dawn |
| sp_remove_res_25 | T0 | 3 | 642 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_25 | T0_raw | 3 | 642 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_25 | T1 | 3 | 231 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_remove_res_25 | T2 | 3 | 87 | 0% | 66.7% | 0.0% | 0.0% | 2.7 | normal/dawn |
| sp_remove_res_25 | T3 | 3 | 64 | 0% | 66.7% | 0.0% | 0.0% | 2.7 | normal/dawn |
| sp_remove_res_25 | T4 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 0.3 | bad/fountain_destroyed |
| sp_remove_res_25 | T5 | 3 | 183 | 0% | 66.7% | 0.0% | 0.0% | 2.1 | normal/dawn |
| sp_remove_res_25 | T6 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 0.3 | bad/fountain_destroyed |
| sp_remove_res_25 | T7 | 3 | 60 | 0% | 66.7% | 0.0% | 0.0% | 2.7 | normal/dawn |
| sp_remove_res_25 | T8 | 3 | 190 | 0% | 66.7% | 0.0% | 0.0% | 2.1 | normal/dawn |
| sp_remove_res_50 | T0 | 3 | 334 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_50 | T0_raw | 3 | 334 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_50 | T1 | 3 | 123 | 0% | 33.3% | 0.0% | 0.0% | 1.3 | bad/fountain_destroyed |
| sp_remove_res_50 | T2 | 3 | 64 | 0% | 33.3% | 0.0% | 0.0% | 2.1 | bad/fountain_destroyed |
| sp_remove_res_50 | T3 | 3 | 58 | 0% | 33.3% | 0.0% | 0.0% | 2.1 | bad/fountain_destroyed |
| sp_remove_res_50 | T4 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_50 | T5 | 3 | 183 | 0% | 66.7% | 0.0% | 0.0% | 2.0 | normal/dawn |
| sp_remove_res_50 | T6 | 3 | 397 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_50 | T7 | 3 | 60 | 0% | 33.3% | 0.0% | 0.0% | 2.1 | bad/fountain_destroyed |
| sp_remove_res_50 | T8 | 3 | 102 | 0% | 66.7% | 0.0% | 0.0% | 2.2 | normal/dawn |
| sp_remove_res_75 | T0 | 3 | 114 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_75 | T0_raw | 3 | 114 | 0% | 33.3% | 0.0% | 0.0% | 2.0 | bad/fountain_destroyed |
| sp_remove_res_75 | T1 | 3 | 46 | 0% | 33.3% | 0.0% | 0.0% | 0.2 | bad/fountain_destroyed |
| sp_remove_res_75 | T2 | 3 | 40 | 0% | 33.3% | 0.0% | 0.0% | 1.6 | bad/fountain_destroyed |
| sp_remove_res_75 | T3 | 3 | 49 | 0% | 33.3% | 0.0% | 0.0% | 0.2 | bad/fountain_destroyed |
| sp_remove_res_75 | T4 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_remove_res_75 | T5 | 3 | 183 | 0% | 33.3% | 0.0% | 0.0% | 1.4 | bad/fountain_destroyed |
| sp_remove_res_75 | T6 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_remove_res_75 | T7 | 3 | 60 | 0% | 33.3% | 0.0% | 0.0% | 1.7 | bad/fountain_destroyed |
| sp_remove_res_75 | T8 | 3 | 39 | 0% | 33.3% | 0.0% | 0.0% | 1.6 | bad/fountain_destroyed |
| sp_remove_res_90 | T0 | 3 | 42 | 0% | 100.0% | 0.0% | 0.0% | 12.5 | normal/dawn |
| sp_remove_res_90 | T0_raw | 3 | 42 | 0% | 100.0% | 0.0% | 0.0% | 12.5 | normal/dawn |
| sp_remove_res_90 | T1 | 3 | 21 | 0% | 100.0% | 0.0% | 0.0% | 29.1 | normal/dawn |
| sp_remove_res_90 | T2 | 3 | 27 | 0% | 100.0% | 0.0% | 0.0% | 13.6 | normal/dawn |
| sp_remove_res_90 | T3 | 3 | 40 | 0% | 100.0% | 0.0% | 0.0% | 13.1 | normal/dawn |
| sp_remove_res_90 | T4 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_remove_res_90 | T5 | 3 | 183 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_remove_res_90 | T6 | 3 | 397 | 0% | 0.0% | 0.0% | 0.0% | 0.0 | bad/fountain_destroyed |
| sp_remove_res_90 | T7 | 3 | 60 | 0% | 100.0% | 0.0% | 0.0% | 4.8 | normal/dawn |
| sp_remove_res_90 | T8 | 3 | 18 | 0% | 100.0% | 0.0% | 0.0% | 26.5 | normal/dawn |
| sp_remove_roads_quadrant | T0 | 3 | 1118 | 0% | 0.0% | 0.0% | 33.3% | 0.2 | bad/fountain_destroyed |
| sp_remove_roads_quadrant | T0_raw | 3 | 1118 | 0% | 0.0% | 0.0% | 33.3% | 0.2 | bad/fountain_destroyed |
| sp_remove_roads_quadrant | T1 | 3 | 397 | 0% | 0.0% | 0.0% | 33.3% | 0.2 | bad/fountain_destroyed |
| sp_remove_roads_quadrant | T2 | 3 | 113 | 0% | 0.0% | 0.0% | 100.0% | 7.5 | stalled/residents_stranded |
| sp_remove_roads_quadrant | T3 | 3 | 69 | 0% | 0.0% | 0.0% | 100.0% | 5.5 | stalled/residents_stranded |
| sp_remove_roads_quadrant | T4 | 3 | 397 | 0% | 0.0% | 0.0% | 33.3% | 0.2 | bad/fountain_destroyed |
| sp_remove_roads_quadrant | T5 | 3 | 183 | 0% | 0.0% | 0.0% | 100.0% | 7.3 | stalled/residents_stranded |
| sp_remove_roads_quadrant | T6 | 3 | 397 | 0% | 0.0% | 0.0% | 33.3% | 0.2 | bad/fountain_destroyed |
| sp_remove_roads_quadrant | T7 | 3 | 60 | 0% | 0.0% | 0.0% | 100.0% | 5.9 | stalled/residents_stranded |
| sp_remove_roads_quadrant | T8 | 3 | 327 | 0% | 0.0% | 0.0% | 33.3% | 1.3 | bad/fountain_destroyed |
