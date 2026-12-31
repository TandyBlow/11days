# 恢复记录
当前为需求和美术交付，尚未改动游戏或运行 Unity。开始 1.1，先核对工作树。每次写日期、开发提交、任务、命令与结果、运行进程、证据位置、阻塞和下一步。未验收不勾选。

## 2027-01-01 — 启动、基线与规格/素材入库

- 分支：`experiment/r1241-feedback` 从 `experiment/r124-town-progression` @ `5e3109ba60ce9a4fc01fec9c31aab0f15f5cac7d` 创建（`git checkout -b`，未动工作树既有未提交改动 `.vscode/settings.json` 与未跟踪 `.bat`/`_r1237*` 等）。`origin/experiment/r124-town-progression` 已 fetch，与基线一致。
- 磁盘：D 盘可用 188 GiB；G 盘（云盘）可用 3.2 GiB。未在 C 盘新建工程/缓存。
- 真实存档（`%USERPROFILE%\AppData\LocalLow\玉振翼工作室\第十一日\`）：`savegame.json` SHA-256 `fdcdf1f68ed9c617259d1fd09d5fb58f4c596ab25d4fc82ed09898bd649eef02`，`savegame.json.bak` `4ec4b6cacd7dff19e25bb9405a693c7ee0c07390aa27528c2734e73bb2f864d2`（与 R12.4 记录一致，未触碰；后续一律 `-savedir` 隔离）。
- 运行进程：无 Unity Editor 实例；存在 `UnityCrashHandler64.exe`、`locus-unity-mcp.exe`（未启动/关闭）。
- 交付包：`R1241.zip` 解压至 `D:\others\TapTapGameJam\_r1241_pkg\R1241`，`sha256sum -c SHA256SUMS.txt` 18/18 OK。
- OpenSpec：`refine-town-interactions` 全量放入 `openspec/changes/refine-town-interactions/`（含 `.openspec.yaml`），未覆盖其他进度。
- 美术接入：`Tools/r1241/import_art.py` 校验 SHA256 后导入 `Assets/Resources/R1241/UI/` 8 张 PNG + .meta（中心锚点、等比；面板/水槽/主次按钮 9-slice 边框）；审计表 `docs/r1241/art/asset_audit.json`。GUID：panel `90eaaa018da55773eca65d2dd89f1310`、track `67f977317bbe2d6b1eb317139e91cbed`、knob `d77d79a90cb099aef02a0f5aadb387be`、primary `11ac641709ac5a1309466664edb92ee5`、secondary `8dff0cadeb7f85a7548f8aecaf398cda`、demolish `c7338e47c26031ab57a68782a1d37da5`、dust_cover `7ef19ae3296d5f2c00b2f42ee0b28d94`、dust_base `01fe639505160db4039ae199b43b8c88`。
- 修前证据：`_r1241verify/before/`（r1237_settings 25/0、r1237b_tutorial_pause 46/2、r123_seams 14/27、r1237_residence 38/0、r1236_click 45/1 及修前截图）。
- 下一步：1.1 基线核对（测试/修前画面/运行方式）→ 逐项 2.1–2.11。

## 2027-01-01 — 阶段一提交（#2 #3 #4 #23 核心）与阶段二实现（#5 #6 #7 #8 #11 #21 #22）

- 阶段一提交 `9b1be6ee`：菜单扭曲淡黑转场（`WaterlineMenuTransition`，旧 `WaterlineEnter` 源码保留，`-wlLegacyDive` 可走旧下潜）、常驻遮罩/就绪状态（`R1241SceneReadiness`）、眨眼阶段机与独立排程（`PrologueDirector`/`KiraExpression`）、云影改世界空间（`CloudShadows` + `R1241CloudShadow.shader`）、接触阴影统一右下（`R54SoftShadow`）。
- 阶段二工作树：广场衔接片重写（`R123PlazaConnectors`/`R123Paving.shader`，外缘 0.94 椭圆、相邻边共用斜接点）；摆放晚帧同步（`R5PlacementUi.LateTick`/`R5PlacementLate`，隐藏拖动/说明/未接路网文字，跨日确认拦截）；施工首帧工地 + 3 秒烟尘（`R123ConstructionVisual`/`R1236ConstructionSmoke`，0.6s 换图、1.9s 起消散、3.0s 结束，按 `R5TimeControl.Scale`，连点每下一段、无阶段 Toast）；零倍速保留教程、设置/帮助隐藏（`PrologueBridge`/`R5MobileUI`/`R5TimeControl`）；设置正式美术 + 动态水槽（`R1237WaterSlider`/`R1237WaterFill.shader`/`OverlayPanels`，水体改 UV 归一化修复三行无水与方框）；移除移动入口（M 键删除、`OnMoveButton`/`BeginMoveFromDetail` 空实现、旧内部兼容接口保留），拆除锤接右上角倍速左侧；建筑标注改世界锚定上方文字（`R5Detail` 重写，作物条可点，增益/状态保留）。
- 已编译通过（`unity recompile` 0 error），EditMode 621/621（`_r1241verify/editmode_stage2.xml`，改动后新增场景/水体精灵需再跑）。
- 首轮构建 `build_20270101_011553.log` 试跑：r1241_transition new 12/0、r1236_blink 通过、r1237_settings 25/0、r1237b_settings_set 12/0、r1237_time 24/0；发现并修复：Skip 场景 `ui` 未初始化空引用、TopButtonLocal 旧坐标点在拆除键上、阴影场景未 PrepareDay(9)、设置水体着色器未按 UV 取点。修复后重编并运行全量验收。
- 阻塞/边界：AI 生成的旧 4 倍速/旧 HUD 脚本不在本轮范围；`r123_seams` 旧衔接片断言与基线失败待逐项对比。

## 2027-01-01 — 阶段二提交、单构建矩阵回归

- 阶段二提交 `3c31d397`（广场衔接/摆放晚帧同步/3 秒施工烟尘/零倍速教程/设置美术水体/拆除锤/上方文字 + 场景脚本）。EditMode 621/621（`_r1241verify/final/editmode.xml`，02:2x 构建）。
- 02:27 构建预跑：t_new 12/0、t_cont 12/0、skip cold/mid/natural 8/0、plaza 20/0、labels 23/0、placement 57/0、construction 61/0、speed 13/0、r1241_settings 70/0、demolish 45/0、blink idle 6/0、rapid 5/0、normal 5/0；r1237_settings 33/0、set_check 6/0；tutpause 56/2、seams 14/27（失败名与 R12.4 基线一致）；shadows 8/2（场景未放建筑，检查取不到 R54SoftShadow）；set_set 10/2（旧静音偏好残留导致按钮缓存错位，测试夹具未同步）。
- 修复仅测试场景：`R5ScenarioRunner.R1241.cs` 阴影场景先放道路+住宅+圆冠树再采样接触阴影；`R5ScenarioRunner.R1237BVis.cs` set_set 清静音后同步按钮 `SetMuted(false)`。不改产品断言。
- 交付构建：`Logs/cli/build_20270101_025255.log`（`result=Succeeded size=5150758905 errors=0`，GUID `c2effb0f…` 的 `第十一日_Data/Managed/Game.dll` SHA-256 `c2effb0feab77fdf480bd21f3468ea394c03f79e11d6608363ea1eb0e8f6e97f`，02:53:32）。启动器 `python Tools/r1241/gen_r1241_bats.py` 已生成 `00_从头试玩_R1241.bat`、`01_继续试玩_R1241.bat`、`点击试玩第十一日_R1241.bat`（隔离 `R1241试玩存档\试玩主存档`）。
- 02:52 构建（Game.dll `c2effb0f…`）矩阵预跑发现真实视觉缺陷：云影世界图层只覆盖 `island_draw_1` 边界 1.25 倍，镜头平移至地图西侧建筑（`shadow_center.png`）时图层直角边界横穿草地。修复 `CloudShadows.cs`：图层尺寸与 `_Tiling` 同乘 6，纹理密度、云速不变，边界移出可玩陆地；同时把阴影场景的暂停采样点移到云影测速前（放置建筑后游戏会恢复 2×，导致 simTΔ=8 误报）并补 `big_tree` 装饰放置回退（树仍 `BPlaceAdj` 失败，接触阴影贴图由住宅验证）。
- 交付构建（最终）：`Logs/cli/build_20270101_030821.log`（`result=Succeeded size=5150758905 errors=0`），`第十一日_Data/Managed/Game.dll` SHA-256 `b1a4c495197d8597bdcd659af672c92b9cb373c9ed69180a074a96718f9aa7b7`（03:08:56）。单场景复验 `r1241_shadows` 10/0，`shadow_center.png` 直边消失。
- 正在该交付构建上顺序跑全矩阵（`_r1241verify/final/final_results.csv`：core/new/blink/reg/click/special/routes）。真实存档与 02:18 记录一致（`fdcdf1f6…`、`4ec4b6ca…`），D 盘 186.34 GiB、G 盘 3.16 GiB 可用。
- 下一步：矩阵结果收集与基线对比 → PlayMode 全量 → 逐帧/截图视觉复核 → 媒体与验收包 → 云盘上传回读 → tasks/PROGRESS 勾选、提交推送、远端核对。

## 2027-01-01 — 交付构建全量矩阵、测试与视觉复核

- 交付构建 `build_20270101_030821.log`（Game.dll `b1a4c495…`）全矩阵 42 行（`_r1241verify/final/final_results.csv`，04:42 完成）：
  - 专项：`r1241_transition` new 12/0、continue 12/0；`r1241_skip` cold/mid/natural 各 8/0；`r1241_shadows` 10/0；`r1241_plaza` 20/0；`r1241_labels` 23/0；`r1241_placement` 57/0；`r1241_construction` 61/0；`r1241_speed` 13/0；`r1241_settings` 70/0；`r1241_demolish` 45/0；`r1236_blink` idle 6/0、rapid 5/0、normal 5/0。
  - 核心回归：`r1237_settings` 33/0、`r1237b_settings_set` 12/0、`r1237b_settings_check` 6/0；`r1237b_tutorial_pause` 56/2（2 条失败与 R12.4 基线同名同因）；`r123_seams` 14/27（失败名集合与本轮 `before/r123_seams` 逐一相同）。
  - 回归：教程 38/0、时间 24/0、住宅 38/0、琪拉 8/0、海水 3/0、v5 续玩 16/0、图标 29/0、新图标 11/0、`r1237_save1` 8/0 + `r1237_save2` 10/0、写盘故障 75/0、v4 迁移 8/0、`r1236_click` 45/0（基线 46/0，旧 2 条双击断言合并为 1 条）；`r124_save` 6/0、`r124_gate` 36/0、`r124_ui` 37/0、`r124_media` 34/0。
  - 路线：residence_first 32/0 344.9s（38/1 指令，末 153.2/104.9/16）、planting_first 32/0 340.5s（36/0，665.1/156.9/6）、delayed_claim 32/0 338.0s（30/0，821.0/100.9/16）、full9_balanced 32/0 854.6s（138/0，2450.4/90.5/16）——与 R12.4 基线数值一致，未改经营节奏。
- 测试：EditMode `621/621`（`_r1241verify/final/editmode.xml`）；PlayMode `391/396`（`_r1241verify/final/playmode.xml`，390.2s），5 条失败与基线同名同因（R11.1–R11.3 旧断言），无新增失败。
- 视觉复核（交付构建输出）：转场继续 f19 扭曲/f34 揭示 Day2/f44 完成、新游戏结束对白；skip 遮罩覆盖帧；眨眼面部裁切 5 帧 f186 睁→f190 半闭→f192 全闭→f194 半睁→f196 睁（`blink_rec_idle` 351 帧 29.99fps，首个尖峰 190–195）；施工 dust（含宽楼 wide_swap）；摆放旋转/跨日拦截提示；设置 1920/窄屏四水槽；拆除确认弹窗；标注在建筑上方；阴影居中/平移/缩放/云影开关（直边消失、接触阴影右下）。
- 交付包：`docs/r1241/pkg` 已生成（README、01_逐项验收、02_素材与恢复、data/tests|frames|save_hashes|media_times、images 8 张 256 色优化 PNG、video 01_entry 17.2s / 02_town 56.0s、SHA256SUMS），约 9.3 MB；待上传 `G:\我的云端硬盘\11days-review\02_开发任务\R12.4.1_Feedback\review\` 并回读。

## 2027-01-01 — 交付回读、推送与收尾

- 提交 `921922a4`（`fix(r1241): cloud layer coverage and acceptance fixtures`）已推送 `origin/experiment/r1241-feedback`；`git ls-remote` 核对该分支 `921922a4554a313feafd823e5a080a74a345ab2c`。本文件与 `tasks.md` 记录提交为其后一个仅文档提交；未合并 main、未归档、未改经营节奏、未进入 R12.4.2。
- 云盘交付：`G:\我的云端硬盘\11days-review\02_开发任务\R12.4.1_Feedback\review`，18 文件 9,272,887 字节（内容 16 文件 9,254,319 + `README.md` 17,106 + `SHA256SUMS.txt` 1,462）。回读校验：本地与云端 `verify_package.py` 均 ok 17/17、bad 0、extra 0；两段 MP4 `ffprobe` H.264 1280×720 30fps，01_entry 17.2s / 1,520,823 字节，02_town 56.03s / 3,942,907 字节。输入包 `R1241.zip` 3,605,126 与 `GOAL.txt` 1,493 未改动；任务目录合计 20 文件 12,879,506 字节；未退役任何历史内容；净新增 9,272,887 字节。
- 存储实测：上传后 G 盘可用 3,391,086,592 字节（3.158 GiB，与上传前 3.16 GiB 相同到 0.01 GiB；未声称释放云端配额）；D 盘可用 184.39 GiB（清理旧预跑目录、`media_stage`、临时拼图共 947.7 MB 后）。保留本地 `_r1241verify/final` 786.7 MB、`_r1241verify` 合计 898.9 MB、`Builds/Windows_Unity6` 4.80 GiB / 3533 文件、`Logs/cli`、`docs/r1241`。
- 真实存档复核：`savegame.json` `fdcdf1f6…`、`savegame.json.bak` `4ec4b6ca…` 不变（与 02:18 基线一致）。
- 验收状态：11 项全部实现并在交付构建上实测；`tasks.md` 13/13 已勾选。未通过项仅基线遗留（`r1237b_tutorial_pause` 2 条旧断言、`r123_seams` 27 条旧断言、PlayMode 5 条旧 R11 断言，均与 R12.4 基线同名同因）；主观效果（转场节奏、眨眼连贯、广场砖角、烟尘造型、水体动态、标注字号、云影浓度/速度）留待人工确认。遗留手工项：`C:/UnityLibs/r123/r1236verify`（约 100 MB，先前会话遗留，本轮删除命令被拒，未处理）。
