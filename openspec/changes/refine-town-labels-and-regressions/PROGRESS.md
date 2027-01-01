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

