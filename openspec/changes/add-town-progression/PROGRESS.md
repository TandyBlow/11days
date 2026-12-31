# 恢复记录
基线 experiment/r123-player-feedback @ 7f45fe7a22389b092250ef91ac3f25098bc326a2。当前为规格准备，游戏实现与实机验收均未开始。从 1.1 开始。
每次追加日期、开发提交、完成项、命令和结果、运行中进程、证据绝对路径、阻塞和下一步。上下文压缩后先检查现有进程，避免重复构建。

## 2026-12-31 — 1.1 / 1.2 基线、核查与美术接入

- 规格分支 `origin/spec/r124-town-progression` 已 fetch：规格提交 `e5c6223a5957504c54a3b50ea9ec2af5771417ca`；旧规格 `c2edb78b` 是其祖先；`7f45fe7a` 是规格祖先（`git merge-base --is-ancestor` 验证通过）。
- 开发分支 `experiment/r124-town-progression` 从 `c2edb78b` 创建后 `--ff-only` 到 `e5c6223a`；工作树原有修改 `.vscode/settings.json` 与未跟踪 `.bat`/`_r1237*` 目录原样保留。
- 磁盘：D 盘可用 193 GiB；G 盘（Google Drive）可用 3.3 GiB。未在 C 盘新建工程或产物。
- 真实存档哈希（`%USERPROFILE%\AppData\LocalLow\玉振翼工作室\第十一日\`）：`savegame.json` = `fdcdf1f68ed9c617259d1fd09d5fb58f4c596ab25d4fc82ed09898bd649eef02`，`savegame.json.bak` = `4ec4b6cacd7dff19e25bb9405a693c7ee0c07390aa27528c2734e73bb2f864d2`。全程使用 `-savedir` 隔离，不触碰真实存档。
- 运行进程：无 Unity Editor 实例（`unity status` 返回 `STATUS_NO_INSTANCES`）；系统有 `UnityCrashHandler64.exe` 与 `locus-unity-mcp.exe`，未启动/关闭任何进程。
- OpenSpec：本机 `openspec --version` = `2.1.1`（规格由 2.5.0 验证，命令兼容）；`openspec validate add-town-progression --strict` = valid；`openspec status --change add-town-progression` = 4/4 artifacts；`openspec instructions apply --change add-town-progression --json` = 11 tasks, 0 complete。
- 基线测试：`powershell -ExecutionPolicy Bypass -File Tools\UnityCLI\u6.ps1 -Action test-editmode -Out Logs\cli\r124_baseline_editmode.xml` → 602/602 passed（19.5s）。日志：`Logs/cli/r124_baseline_editmode.xml`。
- 美术（1.2）：Google Drive `03_美术原画/R12.4_Drop_Icons/` 三张 256×256 RGBA 的 SHA-256 与 `art.md` 完全一致（`fe82be7b…` / `dc703818…` / `02073b90…`）。`Tools/r124/import_art.py` 校验并复制到 `Assets/Resources/R124/Drops/`，生成中心锚点 Sprite `.meta`（GUID `cee8536e…` / `23733f97…` / `86588e64…`）。32/48/64/256 预览：`docs/r124/art/drop_preview_32_48_64_256.png`；资产表：`docs/r124/art/asset_audit.json`。既有复用：`MobileUIR5/Sprites/coins.png`、`goods.png`、`people.png`，状态图标 `R1213/Status/{work,road_off,stock_empty,revenue_up}.png`、`R123/Status/{sow,harvest}.png` 保持不动。
- 解锁配置初稿：`Tools/r124/gen_progression.py` → `Assets/Resources/EconomyR3/r124_progression.json`（63 个可建目录 ID + 礼物喷泉；基础循环 road+farm+stall+harbor_hut 成本 226 ≤ 初始资金 800），对照表 `docs/r124/unlocks.csv`。
- 下一步：1.3 写暴露旧行为的测试与导出；随后 2.1 #18 引擎改造。
