# 交付与验收（R12.4.2）

- 运行 EditMode、PlayMode 全量（干净启动 + 复用编辑器两轮），核对基线 624/624、396/396 的用例名单与增删；复用编辑器首跑发现的 MissingReference 与 X01 如实记录。
- 同一 Windows 交付构建、独立 `-savedir`，复跑原 42 条场景与新增回归；不削弱既有断言。改正式代码后重建，则全部重跑。
- 交付构建记录 `Game.dll` 大小、时间、SHA-256 与构建日志；真实存档在运行前后只读哈希核对（`savegame.json` `fdcdf1f6…`、`.bak` `4ec4b6ca…`）。
- 输入方式逐项记录：隔离桌面内 UI 注入（`ClickPx`、`R5Touch.InjectDown/Up`、`R124ClaimAllDrops` 等）；桌面被占用，未做真实 OS 鼠标手点，如实写明。
- 美术与交互问题以实机画面与连续帧验收；自动化断言不作为视觉验收的替代。保留连续录像/抽帧与逐帧状态表。
- 提供从头与继续试玩入口（绝对路径，独立隔离档 `Builds\Windows_Unity6\R1242试玩存档\`）。
- 上传 `G:\我的云端硬盘\11days-review\02_开发任务\R12.4.2_Feishu_Fixes\review\`，不覆盖 `GOAL.txt` / `R1242.zip`。遵循仓库 AGENTS.md 容量预算（UI/交互建议 15 MB，上限 40 MB）。
- 必需文件：`README.md`、`feedback.csv`、`assets.md`、`tests.csv`、`build.json`、`video/01_intro.mp4`、`video/02_town.mp4`、`video/03_ui.mp4`、`screens/before_after.png`、`SHA256SUMS.txt`。
- `feedback.csv` 逐项列 23 项全部子条款：原意、基线实测、修复提交、复测证据与视频时间码、遗留、决策；区分已修复 / 原本符合 / 未复现 / 待目测 / 待决策 / 待美术 / 受阻。
- 上传前递归统计大小与文件数，检查路径、视频可播放，上传后回读核对 SHA-256。
- 构建、缓存、原始帧与完整测试记录留在 D 盘：`_r1242verify/`、`Builds/Windows_R1241B_keep/`（旧构建保留）、`Builds/Windows_Unity6/`（新构建）。
