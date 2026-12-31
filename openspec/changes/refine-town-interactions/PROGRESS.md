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
- 下一步：1.1 基线核对（测试/修前画面/运行方式）→ 逐项 2.1–2.11。
