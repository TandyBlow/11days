# R11.5 正式目录 8 个占位菱形调查

对象：正式目录（`R114Catalog.All()` 96 项普通 + 48 项 NG+ = 144 项；独立资源 158 个）中 `status=missing_art` 的 8 个基础建筑。它们运行时仍使用 `Assets/Prefabs/EconomyR3/Placeholder/R3Placeholder_<id>.prefab`（64×32 程序化菱形贴图，PPU 226.27，根缩放 4～8，配置 scale=1）。本轮不删除、不改造、不用程序化占位替代正式美术。

## 结论汇总

| 资源 ID | 中文名 | 分类 | 逻辑占地 | 解锁日 | 造价 | 普通目录 | NG+ | 历史存档 | 第十日 | 正式美术 | 被替代 | 去向 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `apartment` | 岛屿公寓 | 住宅 residence | 6×6 | 7 | 1449 | 有（占位） | **有 `apartment_True`（占位）** | r8/r9/r10 均有 | 有（住宅，Protect 塔位候选） | 无 | 否（R59 公寓皮肤继承其经济类型，不替换基础条目） | **高优先级美术待办**；`needs_design_decision` 否，`missing_art` |
| `orchard` | 果园 | 生产 production | 6×6 | 2 | 248 | 有（占位） | 无 | r8/r9/r10 均有（r10 13 处） | 有（生产，果树林 buff） | 无 | 否 | **高优先级美术待办** |
| `fishery` | 渔场 | 生产 production | 6×4 | 3 | 400 | 有（占位） | 无 | r8/r9/r10 均有 | 有（生产，水域邻接判定） | 无 | 否 | **高优先级美术待办** |
| `ranch` | 牧场 | 生产 production | 8×6 | 5 | 690 | 有（占位） | 无 | r8/r9/r10 均有 | 有（生产） | 无 | 否 | **高优先级美术待办** |
| `well` | 水井 | 公共 public | 2×2 | 2 | 180 | 有（占位） | 无 | r8/r9/r10 均有（r10 7 处） | 有（Protect，半径 buff） | 无（`r61_stone_well` 是独立 R61 装饰，不替换 well 条目） | 否 | **高优先级美术待办** |
| `clinic` | 诊所 | 公共 public | 6×6 | 3 | 483 | 有（占位） | 无 | r8/r9/r10 均有 | 有（Protect，生活折扣） | 无 | 否 | **高优先级美术待办** |
| `market` | 集市 | 公共 public | 8×8 | 4 | 759 | 有（占位） | 无 | r8/r9/r10 均有 | 有（Support，需求/容量 buff） | 无 | 否 | **高优先级美术待办** |
| `clock_tower` | 钟楼 | 公共 public | 4×4 | 6 | 1242 | 有（占位） | 无 | r8/r9/r10 均有 | 有（Slow，半径 buff） | 无（`r60_clock_shop` 钟表店是 `pottery_shop` 的皮肤，不是钟楼） | 否 | **高优先级美术待办** |

8 项均为**可正常解锁、进入建造菜单、玩家可建造、历史存档与第十日战斗都在用**的正式条目，且无正式美术；全部列为**高优先级美术待办**（已在 `R115_art_todo.csv`，并在重绘输入包 `90_缺失美术_无原画/` 提供目标网格模板与规格）。没有可恢复接通的正式资源，也没有废弃项，因此本轮不删除任何条目。

## 逐项核查

### 1. 能否正常解锁 / 是否显示建造菜单 / 玩家能否建造
- 数据定义在 `Assets/Data/EconomyR3/<id>.asset`（由 `Assets/Resources/EconomyR3/BuildingDatabaseR3.asset` 的 `allBuildings` 引用，32 个基础条目之一）：`unlockDay` 2～7（见上表），`cost` 124～1449，`width/height` 与逻辑占地一致（6×6、6×6、6×4、8×6、2×2、6×6、8×8、4×4）。
- `R114Catalog.All()` 把它们枚举进正式目录（普通 96 项中 8 项；`apartment` 因 `true_eligible=true` 另生成 `apartment_True` 进 NG+ 48 项）；`R114Catalog.DataFor` 返回占位 prefab，`Apply` 时通过 `R114VisualFit` 做居中变换并保留合法 `BoxCollider`（0.27×0.135）。
- 解锁/建造入口沿用 `UnlockManager`（按 `unlockDay`）与 `EconomyR3Runtime` 的建造判定（资金/道路邻接/地形）。`r2_rec_config.json` 中 8 项均存在且 `true_eligible` 仅 `apartment` 为 true。
- 证据：
  - 历史存档 `_r114/historical_saves/{r8,r9,r10}/savegame.json` 与 `_r114/seeds/highdensity/savegame.json` 中 8 个 id 全部出现（r10 计数：apartment 3、orchard 13、fishery 5、ranch 1、well 7、clinic 2、market 2、clock_tower 2），证明可保存、可加载、可建成。
  - `R5ScenarioRunner.StageTown`（`Assets/Scripts/MobileUIR5/R5ScenarioRunner.cs` 667/689 行）把 `apartment`、`clinic` 列为必须建造条目并实际生成。
  - 全目录检查入口 `r114_catalog` 对 9 行 missing_art（8 普通 + `apartment_True`）均出图（`R114Catalog` 144 项无缺项）。
- **真实鼠标验收状态**：本轮桌面锁屏，未能做真实鼠标点击建造；解锁日/菜单/建造依据为代码路径 + 历史存档 + 自动场景，属于"可解锁、可建造"的强证据，但不等同真实鼠标验收。

### 2. 教程 / 任务 / 事件引用
- 教程：未发现教程脚本以字符串 id 引用这 8 项（`R5ScenarioRunner` 的引导需求列表仅含 `apartment`/`clinic` 作为场景布置与目录检查）。
- 任务 / 事件：未发现以字符串 id 直接引用的任务/事件脚本。
- 经济与战斗规则按 id 引用（属于玩法逻辑，不能删）：
  - `Assets/Scripts/EconomyR3/ER3EngineBuffs.cs`：`orchard`（果树林加成）、`well`/`clinic`/`market`/`clock_tower`（公共建筑 buff）、`fishery`（水域判定）。
  - `Assets/Scripts/EconomyR3/ER3Engine.cs`、`EconomyR3Runtime.cs`、`EconomyR3Text.cs`、`EconomyR3VerifierR4.cs`、`EconomyR3VerifierScenarios.cs`：渔场邻接、公共建筑半径文本、塔位角色（Protect/Support/Slow）与验收场景。
  - `Assets/Scripts/WatercolorBuildingMap.cs` `ApplyCompatDefense`：给 `well/clinic/bench` → Protect，`market/flowerbed/lamp` → Support，`clock_tower` → Slow 补第十日兼容角色。
  - `Assets/Scripts/Day10R7/Core/Model.cs` 320/331/350/351/400 行：住宅集合含 `apartment`；公共/生产塔位分组含 `well/clinic/market/clock_tower`；`well` 参与 shelter 判定。
  - `Assets/Resources/Day10R7/snapshots/`：`formal_natural_management.json`、`test_ngplus_heart_management.json`（orchard/well/clinic/market）、`formal_decoration_beautify.json`（well）、`debug_R9Dense.json`（orchard/fishery/ranch/well/clinic/market/clock_tower）、`debug_CollapseStreet.json` 等含 `apartment`。
  - `Assets/Scripts/R6SkinCatalog.cs` 31-32 行：`r59_corner_apartment`、`r59_sea_breeze_apartment` 以 `apartment` 为 baseId（皮肤继承经济类型与塔位，不替换基础美术）。

### 3. 历史存档 / NG+ / 第十日
- 历史存档：R8/R9/R10 三个历史城镇存档和高密度种子全部含 8 项；本轮真实城镇复验（R8/R9/R10 副本）会按占位 prefab 正常渲染加载。
- NG+：`apartment_True` 是正式目录 NG+ 48 项之一，同样使用占位菱形；其余 7 项 `true_eligible=false`，不在 NG+ 目录。
- 第十日：8 项均进入 Day10 模型与战斗快照（见上）；当前无专属 Art01 受损/倒塌素材，战斗时按基础建筑逻辑表现。

### 4. 是否已有正式美术但接入错误 / 是否被新建筑替代 / 是否废弃
- R54/R55/R56/R59/R60/R61 正式美术与 `Assets/Resources/EconomyR3/watercolor_building_map.json`（15 条）均不包含这 8 个 id；R114Catalog 也判定为 `missing_art`（无任何候选 prefab/sprite 被错误接入）。
- 替代关系：仅 `apartment` 有 R59 皮肤（转角公寓、海风公寓）可外观替换；它们作为独立皮肤条目存在，不替换 `apartment` 基础条目。其余 7 项无替代建筑。
- 废弃性：非废弃。`BuildingDatabaseR3.asset` 32 项中另 24 项已在不同轮次把 prefab 接到正式美术（`TownArt/*` 或 `R54/R56` 等）；这 8 项是当时未完成重绘的遗留占位，仍承担正式编号、经济与战斗功能。

### 5. 去向
- 状态统一记 `missing_art`（不判通过、不删除）。
- 已在 `R115_art_todo.csv` 列为高优先级，并在 `R11.5_美术重绘输入包/90_缺失美术_无原画/<id>/` 提供 `target_grid.png`、`spec.json`、`brief.md`（逻辑占地、四角像素、锚点、投影参数、验收线），供外部重绘或重设计后替换 `R3Placeholder_<id>.prefab`。
- 逻辑占地与规则本轮不改；如后续评审希望调整 8 项逻辑占地（例如 `market` 8×8、`clock_tower` 4×4），需单独立项并评估经济/布局/存档影响，本轮未实施。
