# Economy R3 集成边界（IntegrationBoundary）

## 分支与基线

- 工作树：`D:\others\TapTapGameJam\11days_economy_r3`
- 分支：`experiment/economy-r3`（仅本地，不推送、不合回原工作树）
- 基线：`7ed2674`（`feat(economy-r3): port r2_rec economy engine to C# with python parity fixtures`）
- 正式移植基准：`G:\我的云端硬盘\11days-review\EconomySim_20261215\R2_20261215_2315\` 中的 `r2_rec`；引擎、配置、Python 固定用例均由该版本导出/复算。
- 原工作树 `D:\others\TapTapGameJam\11days_2` 未被本分支修改、切换、stash、reset、clean 或提交。

## 新增隔离目录（不触碰旧系统内部）

| 目录 | 内容 |
| --- | --- |
| `Assets/Scripts/EconomyR3/` | `ER3Engine` / `ER3EngineBuffs` / `ER3Data` / `ER3Map` / `ER3RealMap` / `ER3State` / `ER3Json` / `ER3FixedTime`、`EconomyR3Mode`、`EconomyR3Runtime`、`EconomyR3Api`、`EconomyR3Panel`、`EconomyR3Text`、`EconomyR3PlaceholderMarker`、`EconomyR3Verifier(.Scenarios)`（仅命令行 `-r3scenario` 启用） |
| `Assets/Data/EconomyR3/` | 32 个 `BuildingData` 资产（按逻辑占地生成，`prefab` 指向已有美术或临时占位） |
| `Assets/Prefabs/EconomyR3/` | 14 个临时占位 prefab（`R3Placeholder_<id>.prefab`，带 `EconomyR3PlaceholderMarker`）及 6 张占位图 |
| `Assets/Resources/EconomyR3/` | `r2_rec_config.json`、`real_map_r55.json`、`BuildingDatabaseR3.asset` |
| `Assets/Editor/EconomyR3/` | `EconomyR3Tools`（生成数据/占位/真实地图）、`EconomyR3BuildTool`（正式/调试构建与启动脚本） |
| `Assets/Tests/EconomyR3/` | EditMode 9 条、PlayMode 5 条独立测试程序集（`Tests.EconomyR3.EditMode` / `Tests.EconomyR3.PlayMode`） |
| `Tools/EconomyR3/` | 配置导出、固定用例生成、真实地图采样、玩家场景批跑 `run_verify.py`、一致性对比 `compare_realmap.py`、`fixtures/realmap/` |
| `docs/EconomyR3/` | 本地方案/记录（被 `.gitignore` 忽略） |

未修改原建筑 Sprite、Prefab、模型、贴图、渲染参数、场景美术、道路资源；临时占位仅存在于 `Assets/Prefabs/EconomyR3/Placeholder/`，通过 `EconomyR3PlaceholderMarker` 明确区分。

## 共享文件钩子（单独提交，可逐文件评审）

所有共享文件改动都以 `EconomyR3Mode.Enabled` 为门；在 Editor 下默认关闭（除非 `EditorForceOn=true` 或命令行 `-r3`），保证旧 PlayMode 测试和自由建造实验不变。独立发行版默认开启，可用 `-r3off` / `-legacyEconomy` 关闭。

| 文件 | 位置（当前行号） | 改动 | 合并注意 |
| --- | --- | --- | --- |
| `Assets/Scripts/BuildManager.cs` | 133 | 数据库加载改 `EconomyR3Mode.LoadDatabaseOrDefault()` | 若上游改数据库路径，保留 `LoadDatabaseOrDefault` |
| | 219 | R3 禁用 Undo/Redo 快捷键 | 可保留条件 |
| | 300, 336, 1819–1830 | 预览可达/拒绝原因改走 `EconomyR3Runtime.CanPlaceBuilding/DenyReason`（`DenyReasonForSelected`） | 仅 R3 分支生效 |
| | 311 | `CanBuildSelectedAt` R3 走引擎 | |
| | 471–475 | `TryPlaceRoadAt` 区域判定与道路拖拽 | |
| | 624 | 拆除确认：R3 赠送建筑（喷泉）禁止拆 | |
| | 689–696, 736–741 | 拖动移动预览/落地改走 `CanMoveTo/EngineMove/DenyReason` | |
| | 900, 915 | `Undo()` / `Redo()` 在 R3 返回 false | |
| | 1096–1099 | `HandleTapToPlace` R3 可达判定 | |
| | 1150–1176 | `PlaceBuildingInternal` R3 引擎放置 `EnginePlace`，失败回退并提示 `DenyReason`；余额由引擎校验（跳过 HUD 滞后现金检查） | 保留 `!r3` 现金检查条件，否则高速下会误拒 |
| | 1183–1201 | R3 放置后 `BindPlaced` 替代旧施工状态机；不让旧系统扣钱 | |
| | 1216–1226 | R3 不做旧连接/补货提示 | |
| | 1520 | `TryUpgrade` 在 R3 返回 false | |
| | 1584–1616 | `Demolish` R3 分支：`EngineDemolish`、退款、移除、Kira/心情/存档 | |
| | 1685–1695 | 拆除二次确认 R3 分支 | |
| `Assets/Scripts/GameManager.cs` | 45 | `DayTimeRemaining` 只读属性（存档/API 用） | |
| | 214 | R3 新开局只放喷泉，不加载 `InitialLayout` | |
| | 337–342 | 读档后 `ConsumeRestoredDayTimer` 恢复当日剩余秒 | |
| | 450–451 | `SaveGameState` 写入 `FillSaveData` | |
| | 465–473 | `LoadGameState` 先 `PreLoad`，失败（旧/坏档）走 `StartNewGame` | 旧档备份在 `PreLoad` 内完成，原文件不覆盖 |
| | 506–509 | R3 读档用 `RestoreWorld` 重建建筑列表 | |
| | 606–611 | `RecalculatePopulation` R3 取引擎人口 | |
| `Assets/Scripts/UnlockManager.cs` | 38–39 | R3 强制使用 `EconomyR3Mode.Database` | |
| | 115–117 | R3 真建筑造价改用 `floor(cost*1.15+0.5)` | 旧分支仍 ×1.25 |
| `Assets/Scripts/SaveData.cs` | 32–33 | 新增 `economyR3State` 字符串字段（v4 兼容） | 老存档反序列化为空串 |
| `Assets/Scripts/BuildingInstance.cs` | 60–95 | `Er3Init/Er3SetConstructing/Er3SetConnected` 与 `Er3Owned/Er3Uid` | 旧实例 `er3Owned=false` 行为不变 |
| | 168–174, 217, 393–398, 640 | `er3Owned` 时跳过旧经济状态机/点击转 `OnBuildingClicked` | |
| `Assets/Scripts/BuildMenuUI.cs` | 48 | 数据库加载改 `LoadDatabaseOrDefault()` | |
| `Assets/Scripts/BuildingListItemUI.cs` | 78, 209, 216–222 | R3 列表效果文本走 `EconomyR3Text.ListEffect` | |
| `Assets/Scripts/BuildingTooltip.cs` | 54–58 | R3 隐藏旧 Tooltip | |
| `Assets/Scripts/FinaleManager.cs` | 117–118 | 终局开始通知 `EconomyR3Runtime.OnFinaleStart()` 生成第十日快照 | |
| | 205 | R3 下 `heart_of_sea` 走特殊替换入口 | |
| `Assets/Scripts/HudDirector.cs` | 399–405, 449–458, 515–543 | R3 供给条/目标卡/警告提示改读 `EconomyR3Api.Snapshot` | |
| `Assets/Scripts/HudSkin19.cs` | 578–583 | R3 隐藏旧收获/补货/外销按钮 | |
| `Assets/Scripts/TownHud.cs` | 464–465 | R3 禁用 Undo/Redo 按钮 | |
| `Assets/Scripts/SaveIsolationBootstrap.cs` | 43 | `-r3*` 参数命中测试隔离，绝不触碰正式存档 | |

`Assets/Prologue/Scripts/PrologueHandoff.cs:699-720`：R3 教学完成后按引擎 `day_stats` 收入与已建住宅/商铺更新目标文案，并保留 60s 超时兜底；旧流程不变。

未改动：`PrologueDirector`、`PrologueHandoff` 的流程/闪回/演出主体、`GameManager.DayTransitionCoroutine`、`FlashbackManager`、`FinaleManager.StartFinale` 主流程、旧经济 UI 布局、所有场景文件（除构建工具生成的启动脚本不在场景内）。旧经济代码未删除，由模式开关旁路。

## 存档兼容与旧经济回退

- `savegame.json`（`SaveData` v4）新增 `economyR3State`（JSON：`r3_version=1`、`config_version`、`map_hash`、`engine` ExportState、`day_timer`、`day_duration`、`saved_at_utc`）。
- `economyR3State` 为空（旧经营存档）或校验失败（版本/地图哈希/引擎状态异常）时：
  1. 原 `savegame.json` **移动**为 `savegame.legacy_v4_<utc>.json` 或 `savegame.r3_corrupt_<utc>.json`，绝不覆盖；
  2. 面板显示提示（`EconomyR3Runtime.notice` → `lastNotice`）；
  3. 以 R3 新开局继续，不把旧经济数据硬迁入。
- **旧经济系统仍保留在代码中**，仅通过 `EconomyR3Mode.Enabled=false`（`-r3off`、`-legacyEconomy`、编辑器默认）旁路。合并后若需彻底关闭旧经济，删除 `EconomyR3Mode` 判断并移除旧分支前，先确认旧存档迁移策略；当前交付不删除旧代码，回退只需关闭开关。

## 合并顺序建议（仅说明，未执行合并）

1. 先合入新增目录（`Assets/Scripts/EconomyR3`、`Assets/Data/EconomyR3`、`Assets/Prefabs/EconomyR3`、`Assets/Resources/EconomyR3`、`Assets/Editor/EconomyR3`、`Assets/Tests/EconomyR3`、`Tools/EconomyR3`）。
2. 再合共享文件钩子（建议按 `SaveData.cs` → `GameManager.cs` → `BuildManager.cs` → `UnlockManager.cs` → 其余 UI/演出钩子顺序）。
3. 预期冲突集中在 `BuildManager.cs`（放置/移动/拆除/预览）与 `GameManager.cs`（读档/存档/换日）；冲突解决原则：保留上游改动，把 `EconomyR3Mode.Enabled` 分支包在上游逻辑外层，不要删除引擎分支。
4. 合并后重跑：EditMode `EconomyR3EditTests`、PlayMode `EconomyR3PlayTests`、玩家 `run_verify.py` 全量场景 + `compare_realmap.py`。
5. 禁止自动合回原工作树；`experiment/economy-r3` 仅本地。
