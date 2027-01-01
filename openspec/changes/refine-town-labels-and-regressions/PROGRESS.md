# 进度
启动状态为规格已准备，尚未运行 Unity。先做 1.1。每阶段、长测前及阻塞时同步日期、分支、提交、任务、命令、结果、进程、证据路径与下一步。压缩恢复后先查运行进程和工作树，不重复启动长测。

## 2027-01-01 — 启动、基线核对、规格入库

- 分支：`experiment/r1241b-ui-regression` 从基线 `53f2bfc3e75f8048a92b476a5bdcde89f51a6449` 创建（`git checkout -b`）；`git fetch origin` 后 `origin/experiment/r1241-feedback` 与基线一致；仓库既有未提交 `.vscode/settings.json` 与未跟踪 `.bat`/`_r12*` 等原样保留。
- 磁盘：D 盘可用 184.17 GiB；G 盘可用 3.14 GiB。所有新增缓存/临时文件放 D 盘。
- 真实存档（`%USERPROFILE%\AppData\LocalLow\玉振翼工作室\第十一日\`）：`savegame.json` SHA-256 `fdcdf1f68ed9c617259d1fd09d5fb58f4c596ab25d4fc82ed09898bd649eef02`，`savegame.json.bak` `4ec4b6cacd7dff19e25bb9405a693c7ee0c07390aa27528c2734e73bb2f864d2`（与 R12.4.1 记录一致，未触碰；后续全部 `-savedir` 隔离）。
- 进程：无 Unity Editor/游戏进程；仅有 `locus-unity-mcp.exe`（MCP 连接失败，未使用）。
- 交付包：`R1241B.zip`（11,309 字节）解压至 `D:\others\TapTapGameJam\_incoming_r1241b`，`sha256sum -c SHA256SUMS.txt` 9/9 OK。
- 规格：`openspec/changes/refine-town-labels-and-regressions/` 完整复制入库（含 `.openspec.yaml`、specs/town-feedback/spec.md），未覆盖既有 `refine-town-interactions`、`add-town-progression`；AGENTS.md 追加 R12.4.1-B 恢复约定。
- 旧报告核对：`refine-town-interactions/tasks.md` 实际为 14 条已勾选（1.1 + 2.1–2.11 + 3.1–3.2），旧记录“13/13”系笔误，新报告注明，不改历史。
- 修前证据（本地）：`_r1241verify/final/{seams,tutpause,playmode.xml}` 及 `docs/r1241/pkg/data/*`。
- 下一步：1.1 建 34 条失败对照表（27 接缝 + 2 教程 + 5 PlayMode）。

## 2027-01-01 — 1.1 失败对照表与 5 条 PlayMode 复核

- 1.1 完成：`docs/r1241b/data/failure_map.csv`（34 条原始失败 + 1 条附加观察 X01）。27 接缝 = 22 条放置准备失败（Lv2+ 任务门控建筑在 `PrepareDay(9)` 新引擎下未解锁）+ 5 条连锁；2 教程 = `R1237bTutorialPause` 缺 CollectDrop 真实领取分支及连锁；5 PlayMode 逐名归因。
- PlayMode 基线复核：15:10 全量 390/396（原 5 条 + 附加 X01 `R5MobileUiPlayTests.Catalog_OpensByBuildButton_SwipesTabsAndCloses` 缺少建造按钮，单独过滤重跑 Passed，待全量复测）。
- 5 条 PlayMode 已修（提交 `02b097d4`，仅改测试，不改正式规则）：
  - `R11_1` 1：`CountRoadBuildings` 在 Editor 默认 legacy 模式恒 0 → legacy 改按网格统计；`LoadR5` 锁定 `Day1Composition` 1.2s 延迟镜头重设 + 镜头静止等待。聚焦重跑 Passed（`_r1241verify/r11_1_final.txt`）。
  - `R11_1` 2：过期反向断言改为即时缩放等值 + 非 1 倍区别于基准。Passed（`r11_1_zoom2.txt`）。
  - `R11_2` 1：孤立路终点提示改「点 ✓ 铺路」+ Toast 未接入 + 教程回步骤 0 举牌（Step0IsolatedBoard1/2）。Passed（`r11_2_iso2.txt`）。
  - `R11_2` 2：步骤 4 文案改用现行 `Step4BuildHouse` 并保留否定/包含断言。Passed（`r11_2_text.txt`）。
  - `R11_3`：广场内起点断言拒绝原因、合法起点断言 RoadStartHint 的正反对照。Passed（`r11_3_road.txt`）。
- 命令：`bash _r1241verify/run_filter.sh <filter> <out>`（recompile 校验 + `unity command test run --mode playmode --filter` + 轮询 + JSON 解析）；编辑器之前遗留进程已关闭重建。
- 下一步：2.1 两行标注 → 2.2 设置 → 2.3 接缝 → 2.4 教程；全量 PlayMode 与交付留 3.1。

## 2027-01-01 — 2.1 两行标注完成

- 改动：`R5Detail.cs` 拆为标注/详情双模式（默认两行白字深描边无底板、按字体实测宽度缩字或省略、完整文本保留、屏幕边缘与状态图标避让）；`R5MobileUI.cs` 普通点选 `OpenLabelFor`、长按/空闲农田/状态图标 `OpenDetailFor`；`R1236DirectInteract.cs` 动作后同时显示两行标注；`R5ScenarioRunner.R1241Town.cs` 重写 `RunR1241Labels`；`R5MobileUiEditTests.cs` 加 3 条格式/宽度测试。
- 状态优先级：道路未连通 > 施工中 stage/stages > 地标 > 手动状态（住宅 可收取/距离收益、商铺 可收取/营业中 剩余 x/y/需补货（原因）、农田 可种植/距离成熟/可收获（仓库已满））> 自动状态。
- 修复两个自身缺陷：标注首次显示时 TMP 在未激活节点上量字导致尺寸 56×12（Layout 内先激活再量字）；场景样式断言把 TMP `outlineColor`(Color32 0–255) 按 0–1 比较。
- 验证：EditMode 过滤 `R5MobileUiEditTests` 9/9 Passed（`_r1241verify/edit_ui.txt`）；真实 Windows 构建 `Builds/Windows_Unity6/第十一日.exe`（Game.dll 16:24:30，3,625,472 bytes）跑 `r1241_labels` 34/34 通过（`_r1241verify/b_labels/r1241_labels/`：`result_r1241_labels.json`、`label_cases.csv` 14 行、16 张 PNG；`real_unchanged=true`）。CSV 全行 `lines=2`、`clamp_ok=True`、`hit_blocked=False`、`icon_overlap=False`；含 `胡萝卜` 实时倒计时 00:15→00:14、`可收取 11.76 金币`、`营业中 剩余 7.72/8` 与 0.004→`0.01/8`、`施工中 1/2`、`道路未连通`；长按详情含余货/售价/增益；点空地关闭无残留。
- 构建说明：`unity build` 的 `BuildUnity6ReleaseBatch` 仍输出到 `Builds/Windows_Unity6/`（覆盖旧构建为当前有效版本），`Builds/Windows_R1241B/` 仅 provenance；原日志 `_r1241verify/logs/build_1625.log`。
- 待人工目测：标注字号在 720p 下偏小、文字叠在喷泉/建筑前；其余数值与交互项已自动验证。
- 下一步：2.2 设置界面（水体气泡密度、按钮热区与间距、任务条显隐恢复）。

## 2027-01-01 — 2.2 设置界面完成

- 改动：`R1237WaterFill.shader` 气泡网格放大 √2、气泡半径与上升速度按 1/√2 同比缩放（三层中心密度 438.2→219.1 个/10 万 px²，半径 2.0–8.7px 与水面颜色/边缘/透明度不变）；`OverlayPanels.cs` 继续游戏 440×66（原 360×54）、回到主菜单 380×58（原 320×44），热区=按钮矩形，按钮间距 10、回菜单与日结提示间距 16（原 0）；`R5QuestPanel.cs` 在设置/帮助/退出确认期间隐藏（`ui.TutorialHiddenBySettings`，含 `R5TimeControl.SettingsOpen`），不改 `expanded`/`currentQuestId`/body 激活态，关闭后原样恢复；`R5MobileUI.cs` 属性改 public。未降水体 Alpha/颜色/尺寸常量。
- 验证（真实 Windows 构建，`-savedir` 隔离，`real_unchanged=true`）：
  - `r1241_settings` 77/77（`_r1241verify/b_settings/r1241_settings/`）：新增检查 6 项通过——任务条展开前后、设置打开隐藏并保持展开、按钮尺寸 440×66/380×58 与间距 10/16、退出确认隐藏、取消后仍隐藏、关闭后展开恢复、折叠状态二次开合保持；原有四通道 0/20/50/90/100、快速反向、左移分股、4 路静音、退出取消、1280×720/1920×1080/720×1280 布局、水槽时间/常量全过。
  - `r1241_speed` 16/16（`_r1241verify/b_speed/r1241_speed/`）：0/1/2× 设置隐藏教程与目标标记且冻结模拟、1× 退出确认期间教程与任务条保持隐藏、取消仍在设置、关闭恢复倍率与教程步骤 0、任务条隐藏于 0/1/2× 且 1× 关闭后状态恢复；其他来源 Holds（Modal/Day/Freeze）不被解除。
  - `r1237_settings` 33/33（`_r1241verify/b_settings/r1237_settings/`）；`r1237b_settings_set` 12/12、`r1237b_settings_check` 6/6（`_r1241verify/b_settings/`，重启持久化）。
- 目测对照（本地）：`_r1241verify/final/settings/r1241_settings/settings_panel_1280.png`（修前）vs `_r1241verify/b_settings/r1241_settings/settings_panel_1280.png`（修后）；水槽 100% 裁剪对照 `_r1241verify/b_settings/water_compare_tmp.png`：气泡约减半、水体亮度/颜色不变、按钮明显增大且与提示分开、设置后无左侧任务条。主观密度/手感待人工复核。
- 构建：`Builds/Windows_Unity6/第十一日.exe` 于 16:31/16:40 两次更新（Game.dll 16:40:25，3,631,616 bytes）；日志 `_r1241verify/logs/build_2_1700.log`、`build_3_1640.log`。
- 下一步：2.3 接缝 27 条（先读 `R5ScenarioRunner.R123Seams.cs` 与失败对照表）。

## 2027-01-01 — 2.3 接缝 27 条完成

- 根因复核：27 条 = 22 条放置准备失败（`PrepareDay(9)` 新引擎 xp=0、无任务、无 `legacy_unlocked`；lamp Lv2+open_shop、grocery/fish_shop/flower_shop Lv4+market、cafe/courtyard_house Lv5+prosperity 被 `Unlocked=false` 拒绝）+ 5 条依赖缺失建筑的连锁检查失败；无正式规则缺陷，未改规则。
- 改动（仅 `R5ScenarioRunner.R123Seams.cs`）：在 `PrepareDay(9)` + 资金后按正式兼容规则 `e.MigrateLegacyProgression()`（授权 `d.day<=9` 建筑）并断言 6 个门控建筑解锁；放置失败时记录 bid/坐标/朝向/占地/解锁/占格/资金/canPlace/LockReason 到 `place_failures`，依赖检查走 `SKIP(未执行)` 且整体仍 FAIL；矩阵每行加 `executed/skipped_reason`；新增 4 条非法输入拒绝用例（占格、广场内、资金不足、全新 day1 引擎锁定 cafe）并与合法场景分开输出到 `seams_placements.csv`（79 合法放置 + 4 拒绝，含坐标/朝向/占地/解锁/资金/占格/邻路/可达/精灵）。
- 验证：`r123_seams` 24/24 通过（`_r1241verify/b_seams/r123_seams/`，`real_unchanged=true`）：79/79 放置成功；road graph rootDiff=0/gridRoadDiff=0；51 道路刷新覆盖 51；精灵/掩码 0 失败；store 朝向变体 0 失败；footprint 0 失败；sizes 1x1/2x2/4x4/6x6/8x8 齐全；sidewalk 11 条/44 边/0 失败；gap aprons=19 adj/gap1 均 True；端帽 31/31；21 对修前/修后截图（42 张）落盘 `seams/`。拒绝用例：占格 15,53、广场 26,46、资金 0（成本 69）、day1 cafe 锁定原因含 Lv5/繁荣，均未新增建筑。
- 证据：`seams_matrix.json`（rows=21，`place_fail=0`、`skipped_checks=0`）、`seams_summary.json`、`seams_placements.csv`；目测抽样 `sidewalk_matrix.png` / `shop_orientations.png` 建筑与铺装正常，全部 21 组修后/修前对照留本地供评审。`docs/r1241b/data/failure_map.csv` S01–S27 已改已验证。
- 构建：`Builds/Windows_Unity6/第十一日.exe` 16:49:56 更新（Game.dll 3,638,272 bytes）；日志 `_r1241verify/logs/build_4_1700.log`、`build_5_1655.log`。
- 下一步：2.4 教程两项（读 `RunR1237bTutorialPause`）。

## 2027-01-01 — 2.4 教程两项与退出流程完成

- 改动：`R5ScenarioRunner.R1237BVis.cs` 的 `RunR1237bTutorialPause` step4 循环新增 `CollectDrop` 分支，走真实 UI 点击掉落节点/定位 chip（`R124ClaimAllDrops`），等待入账并记录 `r124_events` 与 `collect_drop_claim` 行；测试循环上限 150s→360s（不改正式计时）。重跑暴露 2.1 回归：两行标注打开时 `R5Detail.IsOpen=true`，`R5ActionBar.Tick` 以 `!detail.IsOpen` 隐藏右下建造圆钮，`action.build` 无 bounds；改为 `!ui.detail.IsDetailOpen`（标注不挡建造，仅详情卡隐藏）。
- 验证：同一构建 `Builds/Windows_Unity6/第十一日.exe`（Game.dll 17:09，3,639,808 bytes；日志 `_r1241verify/logs/build_8_1800.log`）运行 `r1237b_tutorial_pause`（1600×900，`_r1241verify/b_tut2/`，`real_unchanged=true`）113/0 通过、耗时 280.5s：
  - T01 正常领取/教程结束：多次 `CollectDrop` 真实点击 `r124-drop -> Drop0`，事件含 `credit:xp=5`、`level_up`、`credit:funds=5.88`、`credit:funds=88`；最终 `manual-phase=Done`、`tutorial-finish roads=3 money=0`、`TutorialActive=false`。
  - T02 退出后 0×：`after-tut-build -> BuildButton` 打开目录并关闭，`idx=0`、`card=False`、教程叠层消失，回 1× 恢复；设置隐藏/恢复教程与任务条在 step0/step1/step2/PlaceHouse/BuildHouse/BuildShop/Restock/CollectHouse/CollectShop 探针与 2.2 的 `r1241_speed` 16/16 覆盖。
  - 阶段与 UI 事件：`tutorial_pause_matrix.csv`（38 行：prologue/tail、各 step 探针、place/build/restock/collect 0× 操作、collect_drop_claim、after_tutorial_exit）、`tutorial_pause_notes.json`、`player.log`。
- 证据更新：`docs/r1241b/data/failure_map.csv` T01/T02 已验证；`Tools/r1241/final_run.py` 增加 `--out`，`tutpause` 超时 420→720。
- 下一步：2.5 复核五项 PlayMode 与 `r1236_click` 双击覆盖，验证替代断言与反例。

## 2027-01-01 — 2.5 五项 PlayMode 与双击覆盖复核完成

- 五项逐名复核（提交 `02b097d4`，仅测试、不改正式规则，无删测/跳过）：
  - `R11_1.Road_StraightDrag_StartLock_Confirm_Charge_Exit`（原失败：一次铺路 3 格实为 0）：legacy 模式 `R5Data.Engine==null`，旧 `CountRoadBuildings` 恒 0；现按网格统计，新增反例断言 `Assert.IsNull(R5Data.Engine)` 标明旧统计必为 0；聚焦重跑 Passed（`_r1241verify/r11_1_final2.txt`，8.99s）。
  - `R11_1.Road_Zoom_DragPan_KeepsCenterPreview_AndRotateIgnored`：旧断言 `abs(ExternalOrthoSize-sz)>0` 与即时缩放矛盾；改为 `AreEqual(sz, ExternalOrthoSize, 0.001)` + 非 1 倍时 `>0.01` 区别于 base；反例：no-op 缩放两条都失败；Passed（`r11_1_zoom2.txt`，2.91s）。
  - `R11_2.Tutorial_IsolatedRoad_DoesNotAdvance_AndPromptsConnect`：现行终点合法未接入提示「点 ✓ 铺路」，铺完 Toast「还没有连到喷泉广场」并回步骤 0 举牌 `Step0IsolatedBoard1/2`；正向断言 + 负向 `AreNotEqual("已接入喷泉路网")`、`AreNotEqual(Step0RetryBoard1)`；Passed（`r11_2_iso2.txt`，13.95s）。
  - `R11_2.Tutorial_Texts_FollowRealR11_1Flow_FromMenuToPostRoad`：现行 `Step4BuildHouse`；断言等于 Step4BuildHouse、含「海滨渔屋」、不等于旧 Step4NeedHouse、不含「港口小屋」；Passed（`r11_2_text.txt`，14.05s）。
  - `R11_3.RoadMode_TwoPhase_StraightDrag_EndCancelExits_StartCancelExits`：起点先移到广场内断言 `FountainZone.DenyReason`、非 RoadStartHint、不可建/不可确认，再移到合法格断言 RoadStartHint、非 DenyReason、可建可确认（正反双场景）；Passed（`r11_3_road.txt`，4.26s）。
- `r1236_click` 双击覆盖复核：原 A 段「double tap advances one stage per tap」只覆盖施工连点（0→1→2，现行规则每下推进一段），未覆盖结算确认双击的一次扣款/一次放置；在 `R5ScenarioRunner.R1236Click.cs` A0b 新增同一确认点连点两次检查（`count 2→3`、`fundsΔ=-83`、`cost=83`，两次点击均命中 `Confirm` handler），反例：若双击扣两次款或放两座则 countΔ=2/fundsΔ=-166 失败，若未落地则 countΔ=0 失败。
- 验证：重建 `Builds/Windows_Unity6/第十一日.exe`（Game.dll 17:26，3,641,344 bytes；日志 `_r1241verify/logs/build_10_1800.log`）运行 `r1236_click`（1600×900，`_r1241verify/b_click/`，`real_unchanged=true`）46/0 通过（420.1s），`building_click_matrix.csv` 新增 `place_double_confirm` 行；`player.log` 记录 `r1236-dbl-confirm-1/2 -> Confirm handler=Confirm`。
- 下一步：3.1 交付构建全量 EditMode/PlayMode、42 场景+新增、媒体与试玩档；3.2 评审包上传与校验。

