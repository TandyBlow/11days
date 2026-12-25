# R11.6 正式美术接入、建筑占地修复与全量回归验收

- 工程：`D:/others/TapTapGameJam/11days_U6_R11`；Unity 6000.3.31f1；分支 `experiment/r11-player-experience`；基线 `38bf6b46`；生成时间 2026-12-25 17:31。
- 完整原始日志、截图、录像、构建与存档副本保存在本地 `_r116/`、`Logs/cli/`、`_r115/`、`_r114/`、`Builds/`；云盘仅放评审包。

## 一、EditMode（全量）

- 结果：**519 通过 / 0 失败 / 2 跳过（共 521）**（`editmode_full.xml`）。
- 失败：无；跳过：['EconomyR3EditTests.FixtureReplay_RealAll32_MatchesPython', 'EconomyR3EditTests.FixtureReplay_RealP1_MatchesPython']（既有 EconomyR3 fixture 回放，基线同为 2 跳过）。
- 基线（R11.5 / R11.4 记录 520 / 518 / 0 / 2）：本次 521 / 519 / 0 / 2；新增 `BuildSpecTests` 1 项（9 项，R11.5 为 8 项）。

| 测试类 | 通过 | 其他 |
|---|---:|---:|
| `BuildSpecTests` | 9 | 0 |
| `EconomyEditTests` | 6 | 0 |
| `EconomyEditTests.EconomyMath_MatchesHandValuesAtPop10And30(10,20` | 1 | 0 |
| `EconomyEditTests.EconomyMath_MatchesHandValuesAtPop10And30(30,42` | 1 | 0 |
| `EconomyR3EditTests` | 9 | 2 |
| `FlashbackR6EditTests` | 22 | 0 |
| `FountainZoneTests` | 8 | 0 |
| `KiraMoodTests` | 8 | 0 |
| `QualityTests` | 8 | 0 |
| `R11_2TutorialLayoutEditTests` | 5 | 0 |
| `R11_3PlazaNetworkTests` | 4 | 0 |
| `R5MobileUiEditTests` | 4 | 0 |
| `R7Day10EditTests` | 12 | 0 |
| `SaveIsolationEditTests` | 4 | 0 |
| `Zenject.Tests.*` | 418 | 0 |

### BuildSpecTests（9 项，全部通过）
- `AdjacentBuildings_RenderedGroundOverlapZero`：Passed
- `Day10_DamagedAndCollapseFrames_ShareMainBuildingTransform`：Passed
- `EveryFormalCatalogState_RuntimeTransformMeetsGroundRule`：Passed
- `MoveAndRotate_KeepRenderedGroundConsistent`：Passed
- `NewArtReferences_UiAndPrefabs_Complete`：Passed
- `OldWidthOnlyRule_RejectsKnownCounterexamples`：Passed
- `OrientationAndSwap_CoordinateTransformsConsistent`：Passed
- `PreviewAndPlaced_FullVisualTransformMatch`：Passed
- `RuntimeConfig_EnforcesUpscaleIdentityAndRealRules`：Passed

## 二、PlayMode（全量）

- 结果：**379 通过 / 12 失败 / 0 跳过（共 391）**，用时 421.44s（`playmode_full_summary.txt`）。
- 与基线（391 / 379 / 12，R11.5 记录）逐项比对：当前失败 12 项；新增失败 0 项 []；基线中不再出现 0 项 []。
  - `R7Day10PlayTests.ArtLibrariesLoadInPlayMode`：  But was:  52
  - `EconomyTests.BatchChips_RemovedFromHud`：  But was:  <UnityEngine.UI.Button harvestAllChip>
  - `FinaleTests.Ending_BackdropIsIslandCapture_WithKiraBesideBody`：  But was:  null
  - `FinaleTests.Ending_FallsBackToSolidColor_WhenCameraUnavailable`：  But was:  null
  - `FinaleTests.Ending_ShowsDayOneMemoryBehindCurrentIsland`：  But was:  False
  - `GameplayTests.HighPopulation_UnpreparedTown_ReachesBadEnding`：  But was:  null
  - `GameplayTests.NewGamePlus_HeartPath_ReachesTrueEnding`：  But was:  null
  - `GroundLayerTests.DoorstepPath_ConnectsConnectedHouseToRoad`：  But was:  null
  - `GroundLayerTests.GroundLayers_ApronFollowsDemolishAndBuild`：  But was:  null
  - `GroundLayerTests.GroundLayers_ResidenceHasEntranceApron`：  But was:  null
  - `LightingTests.StreetLanterns_PlacedAlongRoads`：  But was:  null
  - `Zenject.Tests.TestSceneContextEvents.TestScene`：Zenject.ZenjectException : Assert hit! Cannot load scene 'TestSceneContextEvents' for test 'TestSceneContextEvents'.  The scenes used by Sce

- `R11_1*` 5 项：5 通过，0 失败
- `R11_2*` 4 项：4 通过，0 失败
- `R11_3*` 2 项：2 通过，0 失败
- `R7Day10PlayTests*` 4 项：3 通过，1 失败
- `R5MobileUiPlayTests*` 3 项：3 通过，0 失败

## 三、Release Player 场景验证（`_r116/runs/`，1600×900，隔离存档，真实存档哈希校验）

| 场景 | 名称 | 构建 | pass/fail | 用时(s) | 真实存档未变 | 失败项 |
|---|---|---|---:|---:|---|---|
| r114_catalog | `catalog` | new | 4/0 | 86.0 | True |  |
| r114_layouts | `layout_A` | new | 3/0 | 9.4 | True |  |
| r114_layouts | `layout_B` | new | 3/0 | 9.1 | True |  |
| r114_layouts | `layout_C` | new | 3/0 | 9.2 | True |  |
| r114_layouts | `layout_D` | new | 3/0 | 9.2 | True |  |
| r114_layouts | `layout_E` | new | 3/0 | 9.8 | True |  |
| r114_layouts | `layout_F` | new | 3/0 | 8.9 | True |  |
| r114_layouts | `layout_G` | new | 3/0 | 9.1 | True |  |
| r114_layouts | `layout_H` | new | 3/0 | 9.1 | True |  |
| r114_layouts | `layout_I` | new | 3/0 | 9.8 | True |  |
| r114_layouts | `layout_J` | new | 3/0 | 8.8 | True |  |
| r114_layouts | `layout_K` | new | 3/0 | 8.9 | True |  |
| r114_layouts | `layout_L` | new | 3/0 | 8.7 | True |  |
| r114_flow | `flow` | new | 18/0 | 14.3 | True |  |
| r114_reload | `reload` | new | 10/0 | 13.7 | True |  |
| r114_town | `town_r8_before` | r115 | 4/0 | 14.3 | True |  |
| r114_town | `town_r8_after` | new | 4/0 | 13.9 | True |  |
| r114_town | `town_r9_before` | r115 | 4/0 | 14.3 | True |  |
| r114_town | `town_r9_after` | new | 4/0 | 14.3 | True |  |
| r114_town | `town_r10_before` | r115 | 4/0 | 14.1 | True |  |
| r114_town | `town_r10_after` | new | 4/0 | 14.4 | True |  |
| r116_build | `build_showcase` | new | 3/0 | 8.7 | True |  |
| r116_build | `build_dense` | new | 3/0 | 9.7 | True |  |
| r114_town | `town_showcase` | new | 4/0 | 13.0 | True |  |
| r114_town | `town_dense` | new | 4/0 | 13.0 | True |  |
| r114_flow | `flow_1920x1080` | new | 18/0 | 14.7 | True |  |
| r114_flow | `flow_1600x720` | new | 18/0 | 14.0 | True |  |
| r114_flow | `flow_1200x900` | new | 18/0 | 13.9 | True |  |
| r7_battle | `day10_battle_full9` | new | 12/0 | 82.4 | True |  |
| r116_perf | `r116_perf` | new | 4/0 | 9.2 | True |  |
| r7_r8 | `day10_collapse_show` | new | 34/1 | 32.0 | True | FAIL r8 show clockSE only final frame resident | loaded=4 expect=1 |
| r7_town | `battle_balanced` | new | 6/0 | 200.9 | True |  |
| r7_town | `battle_balanced_before` | r115 | 6/0 | 201.0 | True |  |
| r7_town | `battle_commercial` | new | 6/0 | 200.8 | True |  |
| r7_town | `battle_commercial_before` | r115 | 6/0 | 232.5 | True |  |
| r7_town | `battle_garden` | new | 6/0 | 200.8 | True |  |
| r7_town | `battle_garden_before` | r115 | 6/0 | 200.7 | True |  |
| r7_town | `battle_defense` | new | 6/0 | 200.9 | True |  |
| r7_town | `battle_defense_before` | r115 | 6/0 | 200.8 | True |  |
| r7_town | `battle_a` | new | 6/0 | 196.9 | True |  |
| r7_town | `battle_a_before` | r115 | 6/0 | 196.9 | True |  |
| r7_town | `battle_b` | new | 6/0 | 197.9 | True |  |
| r7_town | `battle_b_before` | r115 | 6/0 | 197.5 | True |  |
| r7_town | `battle_c` | new | 6/0 | 200.6 | True |  |
| r7_town | `battle_c_before` | r115 | 6/0 | 200.6 | True |  |

### 布局 A–L（`r114_layouts`，新美术引用）

| 布局 | 放置/目标 | 失败 | origin |
|---|---:|---|---|
| A | 7/19 | [] | [14, 30] |
| B | 10/23 | [] | [12, 30] |
| C | 12/26 | [] | [11, 26] |
| D | 10/23 | [] | [12, 30] |
| E | 18/38 | [] | [13, 30] |
| F | 11/35 | [] | [12, 23] |
| G | 16/28 | [] | [12, 28] |
| H | 13/27 | [] | [12, 28] |
| I | 38/50 | [] | [12, 29] |
| J | 10/24 | [] | [12, 28] |
| K | 12/26 | [] | [12, 28] |
| L | 39/91 | [] | [7, 18] |

- `r116_build -r116mode showcase`：放置 77/77，失败 []，建筑数 78，存档 `D:\others\TapTapGameJam\11days_U6_R11\_r116\saves\seed_showcase\savegame.json`。
- `r116_build -r116mode dense`：放置 91/91，失败 []，建筑数 92，存档 `D:\others\TapTapGameJam\11days_U6_R11\_r116\saves\seed_dense\savegame.json`。
- `town_dense`：{"buildings": 92, "missingVisuals": 0, "roads": 52}
- `town_showcase`：{"buildings": 78, "missingVisuals": 0, "roads": 33}

## 四、第十日战斗（R10 七镇，参数/经济/胜负条件未改）

| 城镇 | 构建 | 结果/结局 | 原因 | 时长(s) | 喷泉HP | 喷泉攻击峰值 | 可攻击目标 | 被毁 | 倒塌(Art03序列/旧序列) | 攻击命中 | 缺失视觉 | 性能 avg/p95/max ms |
|---|---|---|---|---:|---:|---:|---:|---:|---|---:|---|---|
| balanced | R11.5（修复前） | victory / good | dawn | 105 | 23.6 | 6 | 61 | 49 | 49（15/34） | 1085 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.41/6.97/347.19 |
| balanced | R11.6 | victory / good | dawn | 105 | 23.6 | 6 | 61 | 49 | 49（15/34） | 1085 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.35/6.96/590.21 |
| commercial | R11.5（修复前） | victory / good | dawn | 105 | 25 | 6 | 69 | 51 | 51（9/42） | 1152 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.59/13.89/319.4 |
| commercial | R11.6 | victory / good | dawn | 105 | 25 | 6 | 69 | 51 | 51（9/42） | 1152 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.31/9.19/361.09 |
| garden | R11.5（修复前） | victory / good | dawn | 105 | 26.4 | 6 | 55 | 40 | 40（9/31） | 972 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.12/6.95/298.57 |
| garden | R11.6 | victory / good | dawn | 105 | 26.4 | 6 | 55 | 40 | 40（9/31） | 972 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.13/8.15/305.53 |
| defense | R11.5（修复前） | victory / good | dawn | 105 | 12.75 | 6 | 61 | 47 | 47（14/33） | 1108 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.11/6.95/291.64 |
| defense | R11.6 | victory / good | dawn | 105 | 12.75 | 6 | 61 | 47 | 47（14/33） | 1108 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.11/6.95/326.36 |
| a | R11.5（修复前） | defeat / bad | fountain_destroyed | 101.267 | 0 | 6 | 56 | 50 | 50（5/45） | 1073 | 5 ['fish_shop:bind:SE', 'stilt_house:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.1/6.95/291.63 |
| a | R11.6 | defeat / bad | fountain_destroyed | 101.267 | 0 | 6 | 56 | 50 | 50（5/45） | 1073 | 5 ['fish_shop:bind:SE', 'stilt_house:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.09/6.95/291.64 |
| b | R11.5（修复前） | defeat / bad | fountain_destroyed | 102.35 | 0 | 6 | 51 | 44 | 44（3/41） | 1042 | 5 ['stilt_house:bind:SE', 'fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.03/6.95/291.63 |
| b | R11.6 | defeat / bad | fountain_destroyed | 102.35 | 0 | 6 | 51 | 44 | 44（3/41） | 1042 | 5 ['stilt_house:bind:SE', 'fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.04/6.95/284.68 |
| c | R11.5（修复前） | victory / good | dawn | 105 | 22.2 | 5 | 51 | 41 | 41（11/30） | 928 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.08/6.95/277.74 |
| c | R11.6 | victory / good | dawn | 105 | 22.2 | 5 | 51 | 41 | 41（11/30） | 928 | 4 ['fish_shop:bind:SE', 'flower_shop:bind:SE', 'row_house:bind:SE', 'r53_courtyard_house:ruin:SE'] | 7.1/6.95/277.75 |

- R10 历史结果（`R10_第十日战斗重构_20261221/03_数据/六镇真实运行.csv`）：balanced 49/61、victory/good 105s、HP 23.6；commercial 51/69、105s、25；garden 40/55、105s、26.4；defense 47/61、105s、12.75；a 50/56、defeat/bad 101.267s；b 44/51、defeat/bad 102.35s；c 41/51、victory/good 105s、22.2。R11.5 与 R11.6 复跑七镇结果与历史逐项一致（同一批 Day-9 存档副本，战斗/经济/胜负参数未改）。
- 说明：R11.5 与 R11.6 的「缺失视觉」均为 Art01 损伤/废墟贴图对 4–5 个新美术建筑的未绑定键（`fish_shop:bind:SE`、`flower_shop:bind:SE`、`row_house:bind:SE`、`stilt_house:bind:SE`、`r53_courtyard_house:ruin:SE`），这是 R11.6 第十日兼容返修项的实机体现（R10 历史用旧 ID 绑定时为 0）；未影响胜负、时长、喷泉 HP 或倒塌数量。倒塌数量 = 被毁建筑数 = Art03 三维倒塌序列完成数 + 旧序列完成数（逐镇核对相等）。
- `day10_battle_full9`（正式第九日快照）：victory / good，时长 105 s，喷泉HP 14.85，被毁 3/7；art01 runtimeMissingCount=1（['fish_shop:bind:SE']）；perf avg/p95/max=7.27/6.96/1937.28 ms（ws 1288.3 MB，draw avg/max 178.7/208）。
### 倒塌缓存驻留复查（R11.5 的 `loaded=4 expect=1`）

| 构建 | 运行 | pass/fail | 首目标 t0(s) | loaded_after_ruin | 结束时 loaded | totalLoads | evictions | 失败检查 |
|---|---|---:|---:|---|---:|---:|---:|---|
| R11.6 | R11.6 第1次 | 34/1 | 3.146 | [4, 2, 3, 4] | 4 | 134 | 130 | FAIL r8 show clockSE only final frame resident | loaded=4 expect=1 |
| R11.6 | R11.6 第2次 | 34/1 | 3.179 | [4, 2, 3, 4] | 4 | 134 | 130 | FAIL r8 show clockSE only final frame resident | loaded=4 expect=1 |
| R11.6 | R11.6 第3次 | 34/1 | 3.162 | [4, 2, 3, 4] | 4 | 134 | 130 | FAIL r8 show clockSE only final frame resident | loaded=4 expect=1 |
| R11.5 | R11.5 构建复跑（同日） | 34/1 | 4.412 | [4, 2, 3, 4] | 4 | 135 | 131 | FAIL r8 show clockSE only final frame resident | loaded=4 expect=1 |

- 结论：R11.5 构建（`Builds/Windows_Unity6_R115`）与 R11.6 构建在本日均复现首目标检查 `loaded=4 expect=1`；根因是 `R7BattleWorld` 启动时为全部倒塌建筑预取第 0 帧（`collapseSeq.RequestFrame(seq, 0)`），其余 3 个未开始目标的预取帧在 8 秒空闲回收（`ExpireIdle`）前仍驻留，而首目标完成时刻（t0+2.9s ≈ 6.0–7.3s）早于 8s；随后目标 2/3/4 检查通过（2/3/4）。最终驻留 4 = 4 个已完成废墟终帧（totalLoads 135 − evictions 131 = 4），无缓存泄漏或持续增长。R11.5 历史 3 次 35/0 通过是冷启动较慢、首目标完成超过 8s 后预取帧已回收的时序结果。本轮未修改断言。

## 五、真实输入与流程证据分级

- **真实鼠标/键盘：本轮未执行。** 执行时 Windows 输入桌面为 `Screen-saver`（锁屏/屏保），`Tools/r116/real_inspect.py` 与真实鼠标建造/移动录制无法获得输入（`post_r111.wake()` 连续 3 次未恢复 `Default` 桌面，按规则不绕过登录）。因此 `07_真实操作录像/` 无真实输入录像；检查器（`建筑占地检查R11.6.bat`，`-r115inspect`）仅做了构建内接口级检查（`Tools/r115` 的 inspect 截图与 R11.6 的 inspector 场景脚本）与启动验证。
- **窗口内接口调用（非真实鼠标）**：`r114_catalog`、`r114_layouts`、`r114_flow`、`r114_reload`、`r114_town`、`r116_build`、`r116_perf` 均由 Release Player 内场景脚本调用游戏公开接口/引擎完成（`RequestEnterBuildMode`、`ExternalSetPreviewAt`、`ExternalConfirmPlacement`、`EnterMoveMode`、`ExternalBeginCarry/UpdateCarry/CommitCarry`、`OpenDetailFor`、`SaveGameState`、存档重载等），未经过 OS 鼠标输入。`r114_flow` 覆盖：预览→旋转→落成→施工→选中详情→朝向切换→移动（拿起/移动/提交）→缩放→保存→重载，4 种分辨率各 18/18 通过。
- **游戏事件模拟**：`r7_town` battle 模式（从第九日存档继续→自然日结→午夜异变→第十日战斗→结算→返回主菜单）；`r7_battle`（正式快照 `formal_natural_full9`）。
- **直接状态注入**：历史存档副本通过 `-savedir` 复制载入（`town_r8/r9/r10`、R10 七镇存档副本），未修改任何原始存档；`build_*` 种子由游戏自身 `SaveGameState()` 生成；`r116_perf` 中 `R6SetFunds` 为测试加资金（场景脚本，不写回真实存档）。
- 全程未修改真实玩家存档（所有运行 `real_unchanged=true`；真实存档 sha256 见 `09_测试与性能报告/真实存档哈希.txt`）。

## 五之二、Windows 试玩入口启动验证（`_r116/launchers/verify.json`）

| 启动器 | 进程启动 | 7s 后存活 | 优雅关闭 | 命令行参数 | 独立存档目录/必需文件 |
|---|---|---|---|---|---|
| `启动R11.6正式游戏.bat` | True | True | True | `"` | True / True |
| `试玩R11.6全新存档.bat` | True | True | True | `"  -savedir "D:\others\TapTapGameJam\11days_U6_R11\Builds\Windows_Unity6\R11.6试玩存档\R11.6试玩_全新存档"` | True / True |
| `试玩R11.6保留进度.bat` | True | True | True | `"  -savedir "D:\others\TapTapGameJam\11days_U6_R11\Builds\Windows_Unity6\R11.6试玩存档\R11.6试玩_保留进度"` | True / True |
| `试玩R11.6通关后.bat` | True | True | True | `"  -savedir "D:\others\TapTapGameJam\11days_U6_R11\Builds\Windows_Unity6\R11.6试玩存档\R11.6试玩_通关后"` | True / True |
| `试玩R11.6高密度城镇.bat` | True | True | True | `"  -savedir "D:\others\TapTapGameJam\11days_U6_R11\Builds\Windows_Unity6\R11.6试玩存档\R11.6试玩_高密度城镇"` | True / True |
| `试玩R11.6新建筑展示.bat` | True | True | True | `"  -savedir "D:\others\TapTapGameJam\11days_U6_R11\Builds\Windows_Unity6\R11.6试玩存档\R11.6试玩_新建筑展示"` | True / True |
| `建筑占地检查R11.6.bat` | True | True | True | `"  -r115inspect -savedir "D:\others\TapTapGameJam\11days_U6_R11\Builds\Windows_Unity6\R11.6试玩存档\R11.6试玩_建筑占地检查` | True / True |

- 真实存档（13 个 savegame*/freebuild 文件）哈希前后一致：True（`savegame.json` sha256 `fe73c01abaadb89b88df985e856944779aaa3995b9cfeb05b6686c64578b354c`）；官方入口启动仅改写 Unity 默认日志 ['Player-prev.log', 'Player.log']（启动器未带 `-logFile`）。

## 六、未通过/待返修/未测项

- 27 项新资源：22 项「已量化通过」；5 项（`clinic`、`r59_flower_vine_cabin`、`r60_clock_shop`、`r60_instrument_shop`、`r60_wine_bar`）为「需要设计决定（待调查：纯铺装空白底板）」，未判通过。
- 朝向：53 条中 23 条被遮挡/无可测墙脚边为「无法可靠测量」，未判通过；8 条空白底板为「需要设计决定」。
- 第十日：19 项可攻击新建筑全部为「第十日仍需处理」（损伤/废墟/倒塌素材与开场遮罩仍为旧原画或未绑定），8 项非可攻击设施「无需损伤表现」；详见 `R116_day10_compatibility.csv` 与 `10_美术返修输入/`。
- 真实鼠标/键盘操作录像（`07_真实操作录像/` 的检查器键盘录制与真实鼠标建造/移动录制）未完成：执行时 Windows 桌面锁屏（输入桌面 `Screen-saver`）。建造/移动流程以 `r114_flow` 接口驱动场景 + 4 种分辨率截图与 18/18 检查替代，未冒充真实输入。
- 倒塌展示场景 34/35：首目标「only final frame resident」检查为启动预取与 8s 空闲回收的时序竞态（R11.5 构建同日复跑同样失败，数值完全一致），最终驻留 4 = 4 个终帧、无泄漏；未改断言。
- 既有 PlayMode 基线 12 项失败仍存在（非本轮引入），未处理。
- Android：本轮只构建 Windows Release，未构建 APK，未验证真机性能/显示；已检查新贴图导入设置（Uncompressed、2048、mipmap 1、readable 1；Android 无独立覆盖）。

