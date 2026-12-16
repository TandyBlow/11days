# R3 经营数据接口契约（EconomyUIContract）

代码入口：`Assets/Scripts/EconomyR3/EconomyR3Api.cs`（静态门面，命名空间 `EconomyR3`）。所有数值来自 `EconomyR3Runtime.Instance.engine`（`ER3Engine`），不读取旧 `EconomyMath` 计时器。没有运行时引擎（非 SampleScene / 旧模式 / 自由建造）时 `Available=false`，各查询返回空字典或空列表。

## 1. 可用性与事件

| 成员 | 说明 |
| --- | --- |
| `EconomyR3Api.Available` | 当前场景有活动 R3 引擎 |
| `Engine` / `Config` | 当前 `ER3Engine` / `ER3Config`（不可用时 null） |
| `StateChanged` | 资金/库存/建筑/日切/读档/终局等状态变化后触发；面板与 HUD 订阅 |
| `Ticked` | 每次 `AdvanceRealtime` 完成若干 tick 后触发（每帧最多一次） |
| `DaySettled(int day)` | 某天结算落盘（`engine.daily` 追加行）后触发，参数为刚结算的天数 |
| `SelectionChanged(int uid)` | 面板选中建筑（uid）或关闭明细（-1）时触发 |
| `RaiseSelection(uid)` | 外部 UI 请求面板联动选择 |
| `DayElapsedSeconds(engine)` | 当日已过秒数（tick 精度） |

事件订阅者异常会被 `RaiseStateChanged` 捕获并 `LogException`，不会中断其他订阅者。

## 2. `EconomyR3Api.Snapshot()` — 状态栏/经营 UI 快照

返回 `Dictionary<string, object>`；不可用时仅 `{"available": false}`。可用字段：

- 时间：`available`(bool), `day`, `days`(9), `day_seconds`(120), `day_elapsed`, `day_time_remaining`, `local_time`, `is_night`(bool), `tick`, `playthrough`(1/2), `is_new_game_plus`(bool)
- 资金/库存/人口：`funds`, `stock`, `cap`, `pop`, `buildings`
- 流量（每分钟）：`prod_per_min`, `consume_per_min`, `sales_per_min`, `demand_per_min`, `income_per_min`（住宅）, `shop_income_per_min`（商铺）, `today_gross_res`, `today_gross_shop`, `today_income_per_min`, `today_spend`
- 状态：`softlock`(bool), `warnings`(`List<object>`：`kind` ∈ `food_shortage/stockout/no_road/road_unconnected/overflow`，含 `uid`,`bid`,`text`), `unlocked`(`List<string>` 已解锁非赠送 id)
- `per_building_income`：当前活跃建筑列表，每项 `uid`,`bid`,`is_true`,`cat`,`day_income`,`accessible`；住宅含 `income_per_min`,`shortage_active`；商铺含 `sales_per_min`,`price`,`income_per_min`,`stocked_out`

## 3. `EconomyR3Api.BuildableList()` — 建造菜单

返回 31 项（排除赠送 `fountain`），每项字段：

`id`, `name`, `cat`(residence/commerce/production/public/scenery/road), `w`/`h`（R2 逻辑占地，格），`cost`（正常价），`cost_true`（仅 NG+ 且 `true_eligible` 时非 null，=`floor(cost*1.15+0.5)`），`unlock_day`, `ng_only`, `unlocked`, `lock_reason`（未解锁原因；已解锁为 null）, `affordable`, `true_affordable`, `true_eligible`, `effect_text`（R3 效果文案）。

锁定规则：`gift → "赠送，不可建造"`；`ng_only && !ng → "二周目解锁"`；`ng_only && ng → "二周目第 N 日解锁"`；其余 `"第 N 日解锁"`。`LockReason(def, ng)` 可单独查询。

## 4. `EconomyR3Api.BuildingDetail(uid)` — 选中建筑收支明细（含来源建筑 ID）

在 `ER3Engine.ExplainBuilding(uid)` 基础上补充 UI 字段，返回 `Dictionary<string, object>` 或 null：

- 通用：`uid`,`bid`,`name`,`cat`,`x`,`y`,`w`,`h`,`state`(0 施工/1 完成),`is_true`,`is_gift`,`paid`,`area`,`accessible`,`day_income`,`income_total`；施工中返回 `note:"施工中"`,`finish_at`
- `source_names`：`List<object>`，每项 `{key, uid, bid, name, value, pos}` —— 把效果来源解析为具体建筑（uid 即来源建筑 ID）
- `cat_name`,`effect_text`,`defense_integration`,`legacy_type`（旧枚举兼容值）,`remaining_construct`,`is_placeholder`（是否临时占位 prefab）,`crops`（4 种作物 `id/name/cycle/yield`）
- 住宅：`pop`,`income_per_min`,`base_income_per_min`,`mult`,`breakdown`,`terms`（9 项：`key`=`base/coast/villa_scenery/courtyard/diversity/flower/tree/heart/clock`，非 base 项含 `pct`,`per_min`,`source_uids`），`pop_breakdown`,`pop_breakdown_named`,`life_per_min`,`demand_per_min`,`coast`,`scenery`,`shortage_active`
- 商铺：`price`,`base_price`,`sales_per_min`,`dist`,`night_mult`,`coast`,`scenery`,`accessible`,`refund`,`breakdown`,`terms`（8 项，含 `source_uids`）、`sales_terms`（含 `source_uids`）、`customer_residences`,`customer_population`,`actual_sales_per_min`,`potential_sales_per_min`（通过 `e.routes` 统计实际客源住宅）
- 其他类别：见 `ER3EngineBuffs.ExplainBuilding` 中的 `effects`/`breakdown` 字段

`terms[*].source_uids` 为 `List<int>`（来源建筑 uid，可能为空数组）；JSON 序列化后为整数数组。面板 `UidList` 同时兼容 `List<int>` 与 JSON `List<object>`。

## 5. 面板（`EconomyR3Panel`）

- 构建于 `EconomyR3Runtime.Start`，`IsBuilt`、`SummaryText`、`DetailText`、`DetailUid` 可读。
- 右上摘要 0.25s 刷新：天数/时间、现金、货物/上限、人口、收入/分、今日实收；详情 0.2s 刷新；点击世界建筑经 `EconomyR3Runtime.OnBuildingClicked` 打开明细并 `RaiseSelection(uid)`；关闭按钮 `CloseDetail()`。
- 农田明细带 4 个作物按钮，点击内部调用 `e.SetCrop` + `SyncAllVisuals` + `RaiseStateChanged`（不经过 `EconomyR3Runtime.SetCrop` 的 SyncAllVisuals/HUD 路径，但效果等价；外部自动化可调用 `SetCrop`）。
- 每日结算通过 `HudDirector.Toast` 弹出摘要；`lastNotice`/`notice` 用于旧存档/坏档提示，由面板通知条显示后清空。
- 调试面板 `R3Debug` 仅在 `UNITY_EDITOR || DEVELOPMENT_BUILD` 编译；开发版可用 `F7` 或启动参数 `-r3debug` 开关；正式发行版（Release / 非 Development）编译期移除，`ui_check` 校验 `debug_panel_matches_build`。

## 6. 第十日交接：`BuildDay10Snapshot()` / `Day10Snapshot()`

`FinaleManager.StartFinale` 首行触发 `EconomyR3Runtime.OnFinaleStart()`，生成并缓存 `day10Snapshot`，同时若命令行带 `-r3out` 则写 `day10_snapshot.json`：

```
schema = "economy-r3-day10-snapshot-1"
day = 10, t = 1080 (9*120), funds, stock, cap, pop, funds_int, goods_int
buildings[] = { uid, bid, name, is_true, x, y, w, h, state, paid, accessible, pop,
                income_per_min, price, sales_per_min, yield, cycle, crop, scenery,
                effects[], defense: { legacy_role, legacy_no_tower, integration,
                defense_range, tower_dur, tower_dmg, tower_interval, tower_range, tower_text } }
roads[] = { uid, x, y, accessible }
fountain = { uid, x, y, w, h } | null
heart = { built_day } | null
daily = 9 天结算行 (ExportState.daily)
playthrough (1/2), is_new_game_plus
story = { suggestion_count, misleading_count, day, has_completion_flag }
defense = engine.DefenseSummary()
summary = engine.FinalizeGame()
existing_combat_entry = { finale_manager(bool), tower_role_enum,
                          pending_r3_skills[], legacy_roles { money, goods, population, isNewGamePlus } }
```

`defense.integration` 取值来自 `EconomyR3Text.DefenseIntegration(def)`：标明旧防御角色/是否炮塔/待接入技能（`pending_*` 项列入 `pending_r3_skills`），供第十日塔防替换/接入使用。快照只读；不修改 `FinaleManager` 旧波次/怪物逻辑。

## 7. 未来功能接入建议

- 闪回/剧情：监听 `DaySettled(day)` 读取 `engine.daily[day-1]`（完整结算行：收入/支出/人口/库存/软锁/按类型汇总），或订阅 `StateChanged` 读 `Snapshot()`；不要直接读旧 `GameManager.money/goods`（R3 下它们由 `SyncHud` 从引擎同步，用于旧 UI 兼容）。
- 经营 UI：全部走 `Snapshot` / `BuildableList` / `BuildingDetail`；需要逐建筑实时收入来源时用 `BuildingDetail.terms[].source_uids` + `source_names`。
- 塔防：`Day10Snapshot.buildings[].defense` 与 `summary.defense` 提供角色/射程/伤害/间隔/待接入标记；实际塔防仍由 `FinaleManager` 驱动，R3 当前不接管战斗数值。
