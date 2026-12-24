# R11.5 测试与回归

- 工程：`D:/others/TapTapGameJam/11days_U6_R11`；Unity 6000.3.31f1；分支 `experiment/r11-player-experience`；基线 `f4ed91d0`。
- 日志：`05_测试回归/r115_editmode_full.txt`、`r115_buildspec_only.txt`、`r115_playmode_full.txt`、`scenarios_summary.json`；完整原始日志亦留本地 `Logs/cli/`。

## EditMode（全量）
- 结果：**518 通过 / 0 失败 / 2 跳过（共 520）**（`Logs/cli/r115_editmode_run.txt`）。
- 失败：无；跳过：['EconomyR3EditTests.FixtureReplay_RealAll32_MatchesPython', 'EconomyR3EditTests.FixtureReplay_RealP1_MatchesPython']（既有 EconomyR3 fixture 回放，R11.4 同为 2 跳过）。

### BuildSpecTests（恢复并完善，8 项全通过）
- `BuildSpecTests.AdjacentBuildings_RenderedGroundOverlapZero`：Passed
- `BuildSpecTests.Day10_DamagedAndCollapseFrames_ShareMainBuildingTransform`：Passed
- `BuildSpecTests.EveryFormalCatalogState_RuntimeTransformMeetsGroundRule`：Passed
- `BuildSpecTests.MoveAndRotate_KeepRenderedGroundConsistent`：Passed
- `BuildSpecTests.OldWidthOnlyRule_RejectsKnownCounterexamples`：Passed
- `BuildSpecTests.OrientationAndSwap_CoordinateTransformsConsistent`：Passed
- `BuildSpecTests.PreviewAndPlaced_FullVisualTransformMatch`：Passed
- `BuildSpecTests.R114Config_SevenWronglyFitItems_RejectedByR115Rule`：Passed

### 定向回归（EditMode，全部通过）
- `R11_2TutorialLayoutEditTests.` 5 项：`DockPlan_FourResolutions_SitsTopRight_AvoidsTopBarMenuAndTabs` Passed、`DockText_FourResolutions_LegibleAndInsideSignCard` Passed、`EconomyConfig_TutorialBuildingNames_Exist` Passed、`HelpRoadPage_MatchesSingleTapDragConfirmCancelFlow` Passed、`TutorialCopy_MatchesR11_1Controls_AndR3Names` Passed
- `R11_3PlazaNetworkTests.` 4 项：`MultiEntrance_SameNetwork_ReasonableCrossPlazaDistance` Passed、`PlazaBan_AllTypesAndRotations_DenyWithUnifiedReason` Passed、`RealEconomy_RentAndSales_StopOnDisconnect_RecoverOnReconnect` Passed、`RoadConnection_AllDirections_2x2_AndWrongContacts` Passed
- `FountainZoneTests.` 8 项：`Engine_FountainOccupiesWholePlazaAndBlocksAllBuildingTypes` Passed、`Engine_OldSaveWithPlazaOccupantsKeepsThemAcrossLoads` Passed、`Engine_PlaceMoveRejectPlazaAndKeepFunds` Passed、`Grid_FountainRegistrationMasksFullPlaza` Passed、`HitsPlaza_ChecksEveryFootprintCell` Passed、`IsFountain_RecognizesLegacyAndFormalNames` Passed、`RotatedFootprint_CrossesPlaza` Passed、`ZoneTable_MatchesVisibleEllipseAndIsUnique` Passed

## PlayMode（全量）
- 结果：**379 通过 / 12 失败 / 0 跳过（共 391）**；用时 422.58s。
- 与 R11.4 基线 12 失败集合比对：当前 12 项失败；**新增失败 0 项** []；基线中不再失败 0 项 []。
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
  - `Zenject.Tests.TestSceneContextEvents.TestScene`：Zenject.ZenjectException : Assert hit! Cannot load scene 'TestSceneContextEvents' for test 'TestSceneContextEvents'.  The scenes used by SceneTestFixture derive

### 定向回归（PlayMode，包含在全量中）
- `R11_1RoadAndTabsPlayTests.` 5 项：全部 Passed
- `R11_2TutorialLayoutPlayTests.` 4 项：全部 Passed
- `R11_3PlazaPlayTests.` 2 项：全部 Passed

## Release Player 场景验证（`_r115/runs/`，1600×900，隔离存档）
| 场景 | 目录 | pass/fail | 用时(s) | 真实存档未变 | 失败项 |
|---|---|---|---|---|---|
| r114_catalog | `catalog` | 4/0 | 98.7 | True |  |
| r114_layouts | `layout_A` | 3/0 | 9.9 | True |  |
| r114_layouts | `layout_B` | 3/0 | 8.6 | True |  |
| r114_layouts | `layout_C` | 3/0 | 8.8 | True |  |
| r114_layouts | `layout_D` | 3/0 | 8.7 | True |  |
| r114_layouts | `layout_E` | 3/0 | 9.3 | True |  |
| r114_layouts | `layout_F` | 3/0 | 9.2 | True |  |
| r114_layouts | `layout_G` | 2/0 | 8.6 | True |  |
| r114_layouts | `layout_H` | 3/0 | 8.9 | True |  |
| r114_layouts | `layout_I` | 3/0 | 9.2 | True |  |
| r114_flow | `flow` | 18/0 | 14.3 | True |  |
| r114_reload | `reload` | 10/0 | 12.8 | True |  |
| r114_town | `town_r8` | 4/0 | 13.3 | True |  |
| r114_town | `town_r9` | 4/0 | 13.8 | True |  |
| r114_town | `town_r10` | 4/0 | 13.5 | True |  |
| r7_r8 | `day10_collapse_show` | 35/0 | 33.7 | True |  |
| r7_battle | `day10_battle_full9` | 12/0 | 82.5 | True |  |
| r7_r8 | `day10_collapse_rerun1` | 35/0 | 33.4 | True |  |
| r7_r8 | `day10_collapse_rerun2` | 35/0 | 33.3 | True |  |

## 第十日倒塌展示 `loaded=4 expect=1` 调查结论
- 现状：R11.4 构建前后两次运行均为 **34 通过 / 1 失败**（`r8 show clockSE only final frame resident | loaded=4 expect=1`）；R11.5 构建 **连续 3 次运行（show + rerun1 + rerun2）均 35 通过 / 0 失败**，断言未放宽。
- 对比（`r8_show.json`）：R11.4 `loaded_after_ruin` = 4/2/3/4，evictions = 32/67/99/131；R11.5 3 次均为 1/2/3/4，evictions = 35/67/99/131；两者 `totalLoads=135`、最终 `loadedTextures=4`（4 个序列各仅末帧 1 个）、`users=0`。
- 原因（代码路径 + 报告数据）：`RunR8` 在禁用 `R7BattleController` 前先等待 2.2 s，期间实时战斗可能命中部分商店并触发 `OnBuildingHit`/`OnBuildingStage`，把对应 Art03 序列置 `seqWanted=true` 并 `RequestWindow(seq,0,6)` 预取 0–6 帧，`UpdateSeqPins` 在 `seqWanted` 期间保持该序列 pinned；`R8ShowMode` 断言假设开始时全部序列 0 驻留、每完成一个目标只多 1 帧（`== doneCount`）。R11.4 两次运行中，第一个目标 clockSE 完成时其它目标序列的启动预取帧仍驻留（多 3 帧 → 4），随后各目标完成时其自身的 `ReleaseUser → EvictNonFinal` 清掉自己的预取帧（4/2/3/4 → 最终 4）；R11.5 三次运行中启动窗口未留下这些预取帧，第一个目标完成即只剩末帧（1/2/3/4，首目标 evictions 多 3）。启动 2.2 s 的实时命中/预取顺序受帧时序影响，因此该失败是**启动时序相关的间歇性驻留计数问题**，非确定性功能故障。
- 与视觉资源缓存无关：Art03 帧纹理由 `R7CollapseSequenceLibrary.DecodePng` 独立解码上传（每帧新 `Texture2D`），`R114VisualFit.FitSprite` 只在纹理上传后改 Sprite 的 pivot/PPU，不增删 `seq.textures` 条目；R11.4/R11.5 的 totalLoads 与最终驻留完全一致（135 / 4）。
- 未修改断言与预取逻辑；彻底消除间歇失败需在 show 模式禁用控制器后清空启动预取（或断言只统计已完成序列的末帧），属后续独立修复项。

## 未测项与风险
- 桌面锁屏：未做真实鼠标点击验收；`建筑占地检查R11.5.bat` 的 G/B/O/R/V/F 切换通过窗口消息驱动采集（非真实鼠标）；历史城镇/布局/流程/目录由自动场景驱动。
- Android 未构建（本轮任务只要求 Windows Release）。
- 19 项 `needs_redraw` 与 8 项 `missing_art` 未重绘，等待外部美术；8 项占位仍为程序化菱形。
- PlayMode 既有 12 项失败为 R11.4 前基线遗留，未在 R11.5 处理。
