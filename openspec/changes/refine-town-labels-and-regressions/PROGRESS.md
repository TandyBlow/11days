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
