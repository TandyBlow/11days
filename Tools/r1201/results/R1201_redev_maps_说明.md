# 再开发前后地图对照说明（16 组）

所有地图由 `Tools/r1201/r1201lib/redev2.py:render_maps` 用既有 `r120lib.metrics.render_category_map` 绘制：before=决策时点布局，after=执行某种再开发变体后的布局（方案 C：1 次免费+5%）。
“人工压力”状态由脚本放入免费装饰填充到指定覆盖率档位，仅用于压力测试，不代表真实存档。

| # | 状态 | 变体 | 类别 | 覆盖率档位 | 立即成本 | Day9 净值Δ | 结果状态 | 说明 |
|---:|---|---|---|---:|---:|---:|---|---|
| 1 | nat_balanced_1101_d6 | P1 | negative: expansion hurt | 25-45% | 442.0 | -6006.42 | ok | 扩建后资金链/时机变差导致 Day9 净值下降 |
| 2 | nat_balanced_1101_d6 | P11 | search upper bound positive | 25-45% | 117.0 | 1395.19 | ok | 3 轮贪心搜索上限为正收益 |
| 3 | nat_balanced_1101_d6 | P0 | keep status quo | 25-45% | 0.0 | 0.0 | ok | P0 保持现状（对照） |
| 4 | nat_balanced_1101_d6 | P8 | no_opportunity | 25-45% | 0.0 | — | no_opportunity | 当期无合法/有利操作机会 |
| 5 | nat_commercial_1101_d6 | P4 | local road positive | 25-45% | 20.0 | 2585.93 | ok | 局部补路带来正收益 |
| 6 | nat_commercial_1101_d6 | P1 | expansion positive | 25-45% | 607.0 | 771.17 | ok | 扩建为正但幅度小 |
| 7 | nat_mixed_city_1101_d6 | P11 | search upper bound positive | <25% | 15.0 | 1222.51 | ok | 3 轮贪心搜索上限为正收益 |
| 8 | nat_mixed_city_1101_d6 | P7 | negative: high-tier replace | <25% | 55.8 | -2141.4 | ok | 高阶替换释放土地为负收益 |
| 9 | nat_mixed_city_1101_d6 | P8 | public facility reorg positive | <25% | 0.0 | 378.99 | ok | 围绕公共设施重组为正 |
| 10 | nat_mixed_city_1101_d6 | P4 | local road positive | <25% | 5.0 | 1022.83 | ok | 局部补路带来正收益 |
| 11 | nat_district_1102_d8 | P1 | small positive | 45-65% | 691.0 | 209.78 | ok | 小幅正收益 |
| 12 | art_balanced_1101_d6_45-65 | P2 | negative: move one | 45-65% | 0.0 | -1609.43 | ok | 搬迁一栋为负收益 |
| 13 | art_balanced_1101_d6_gt80 | P1 | small positive saturated | >80% | 179.0 | 203.48 | ok | 饱和压力下小幅正收益 |
| 14 | art_mixed_city_1102_d8_45-65 | P6 | upgrade same category positive | 45-65% | 141.6 | 184.1 | ok | 同类别升级为正 |
| 15 | art_mixed_city_1102_d8_gt80 | P6 | upgrade saturated small positive | >80% | 141.6 | 63.51 | ok | 饱和升级小幅正收益 |
| 16 | art_mixed_city_1102_d8_25-45 | P7 | negative: high-tier replace low coverage | 25-45% | 145.8 | -562.66 | ok | 低覆盖档高阶替换为负收益 |

图例与坐标：图由既有 category map 渲染，颜色对应建筑类别（住宅/商业/生产/公共/装饰/道路）；数值列同 `R1201_redevelopment.csv`（scheme=C）。
