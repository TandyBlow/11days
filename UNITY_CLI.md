# Unity 6 + 官方 Unity CLI 使用说明（第十一日）

本工程的 Unity 6 迁移工程位于 `D:\others\TapTapGameJam\11days_unity6`（分支 `experiment/unity6-cli`）。
原 Unity 2022 工程 `D:\others\TapTapGameJam\11days_2` 保持不变，不要用 Unity 6 打开它。

## 环境（实测）

- 编辑器：`6000.3.31f1`（revision `52445af23368`，版本号 `6000.3.31.5391450`），安装于 `D:\software\unity\6000.3.31f1\Editor\Unity.exe`；仅安装了 Windows Standalone 模块（无 Android 模块）。
- 官方 CLI：`1.4.0`，`%LOCALAPPDATA%\Unity\bin\unity.exe`（`unity --version` 输出 `1.4.0`）。
- Pipeline 包：`com.unity.pipeline@1.2.0`（本地 HTTP `127.0.0.1:7800`，端口记录在 `Library/Pipeline/.unity-pipeline-port`）。
- 许可证：`unity license` 列出 `Unity Personal / ULF`（沿用本机 `C:\ProgramData\Unity\Unity_lic.ulf`）；`unity auth status` 未登录账号，本地编辑/构建/测试不需要账号登录。
- PowerShell 封装：`Tools/UnityCLI/u6.ps1`（UTF-8 带 BOM，Windows PowerShell 5.1 可直接解析）。

```powershell
# 在 11days_unity6 根目录执行
powershell -ExecutionPolicy Bypass -File Tools\UnityCLI\u6.ps1 -Action status
```

可用 `-Action`（全部在本机实测通过）：

| Action | 实际做的事 | 实测耗时 |
| --- | --- | ---: |
| `version` | `unity --version` + `unity editors -i --format json` + `unity license` | < 2 s |
| `open` | `unity open <proj> --batchmode --until-ready` | 53–58 s（热启动） |
| `status` | `unity status --project-path <proj> --format json` + `editor status` | ~1 s |
| `compile` | `unity recompile --project-path <proj> --format json`（失败时 PowerShell 退出码 6） | 0.9 s（无变更）/ 14.5 s（含错误）/ 25–36 s（重编译并域重载） |
| `eval -Code/-File` | `unity command ... script eval -- --code/--file` | 0.5–1.2 s；域重载后首次 4.7 s |
| `capture` | 打开 `MainMenu_Waterline` → `set_auto_tick` → Play Mode → `capture game_view --source screen` → 停止 | 20.7 s |
| `test-editmode` | `unity test <proj> --mode EditMode --output Logs\cli\tests_editmode.xml` | 60 s（501 项，测试执行 4.0 s） |
| `test-playmode` | `open --batchmode` + `set_auto_tick` + Pipeline `test run --mode playmode --async-tests true` + 轮询 + `test status --detail full` | ~7.7 min（380 项，测试 383.6 s） |
| `build` | `unity build <proj> --target StandaloneWindows64 --execute-method R7BuildTool.BuildUnity6ReleaseBatch` | 增量 59 s；改动后的完整构建 184 s |
| `recover` | `status` → `close --force` → `open --batchmode --until-ready` → `editor status` | 58 s |
| `close` | `unity close <proj> --format json`（优雅关闭） | ~5 s |

`test-playmode` / `test-editmode` 检测到失败用例数 > 0 时脚本退出码为 8，并保留完整结果文件。

## 选择目标工程（多工程 / 多编辑器）

```powershell
$unity = "$env:LOCALAPPDATA\Unity\bin\unity.exe"
$proj  = 'D:\others\TapTapGameJam\11days_unity6'
& $unity editors -i --format json                 # 列出 2022.3.27f1 / 6000.3.31f1 等已装编辑器
& $unity status --project-path $proj --format json
& $unity command --project-path $proj editor status
```

- `unity command` 默认按当前目录找工程；在 `11days_2` 里执行会报 `EDITOR_NOT_RUNNING`。始终带 `--project-path $proj`，或设置 `$env:UNITY_PROJECT_PATH = $proj`。
- `unity status` 每个实例返回 `port`、`pid`、`projectPath`、`version`、`state`、`batchmode`；多实例时 `unity command` 支持 `--port <port>`、`--pid <pid>`、`--instance <name>` 选择目标。
- 编辑器用 `--batchmode` 打开时无窗口、不抢焦点，Pipeline 正常工作。

## 打开 / 关闭 / 崩溃恢复

```powershell
& $unity open $proj --batchmode --until-ready --timeout 600 --format json
& $unity close $proj --format json          # 优雅关闭
& $unity close $proj --force --format json  # 强制关闭（卡死/崩溃残留）
```

模拟崩溃（强杀编辑器进程）后的实测恢复流程（`-Action recover` 已封装，58 s）：

1. `unity status --project-path $proj --format json`：无实例时返回 `STATUS_NO_INSTANCES`。
2. `unity close $proj --force --format json`（无实例时忽略错误）。
3. `unity open $proj --batchmode --until-ready --timeout 600 --format json`。
4. `unity command --project-path $proj editor status` 确认 `status: ready`、`playMode: stopped`。

编译器错误导致编辑器进入 Safe Mode 时 Pipeline 不会加载（`unity command` 报 `STATUS_PIPELINE_LOAD_PENDING`），此时改用传统批处理：

```powershell
& $unity run $proj --log-file Logs\cli\compile_check.log -- -accept-apiupdate
# 或直接看日志里的 error CS 行；unity run 自动追加 -batchmode -quit
```

## 编译状态与 Console

```powershell
# 刷新资源 + 重编译，返回结构化诊断（含脚本错误/警告）
& $unity recompile --project-path $proj --format json
# 已处于编译失败状态时，再次 recompile 返回 400：
#   "Scripts still have compile errors; nothing was recompiled. Read them with the console get command."
& $unity command --project-path $proj console status
& $unity command --project-path $proj console get -- --level error --tail 20
```

`console get` 返回 `entries: [{seq,timestampUtc,level,message,...}]`，编译错误格式示例：
`Assets\Scripts\YourFile.cs(5,16): error CS0029: Cannot implicitly convert type 'int' to 'string'`。

`editor status` 关键字段：`status`（ready）、`playMode`、`compiling`、`frameCount`、`playerLoopTicking`、`autoTick`、`domainReloadInProgress`。

## 场景 / GameObject / 组件查询

```powershell
& $unity command --project-path $proj scene list_open
& $unity command --project-path $proj scene open -- --path Assets/Scenes/MainMenu_Waterline.unity
& $unity command --project-path $proj scene get_hierarchy -- --depth 2
& $unity command --project-path $proj gameobject find -- --name "Main Camera"
& $unity command --project-path $proj component get_properties -- --target 41190 --type Camera
& $unity command --project-path $proj component get_fields -- --target 41190 --component Camera
```

`--target` 用 `instanceId`（`scene get_hierarchy` 输出）或 GlobalObjectId。

## 执行 C# 与已有 Editor 方法

```powershell
# 推荐写入临时 .cs 文件，避免 PowerShell 引号转义问题
Set-Content -Encoding UTF8 Logs\cli\probe.cs 'return UnityEngine.Application.unityVersion;'
& $unity command --project-path $proj script eval -- --file Logs\cli\probe.cs
# 或无引号的短表达式
& $unity command --project-path $proj script eval -- --code 'return 1+1;'
# 调用已有 Editor 菜单
& $unity command --project-path $proj editor invoke_menu -- --path "Tools/十一日/打开水线主菜单场景"
```

## Play Mode、截图与测试

`-Action capture` 已封装下列顺序（实测 20.7 s，输出 `Logs/u6_gameview.png`，1280×720，画面真实）：

```powershell
& $unity command --project-path $proj editor set_auto_tick -- --enabled true --interval-ms 16
& $unity command --project-path $proj editor.playmode start
& $unity status --until-ready --project-path $proj --format json
& $unity command --project-path $proj capture game_view -- --source screen --width 1280 --height 720 --output-path Logs/u6_gameview.png
& $unity command --project-path $proj editor.playmode stop
& $unity command --project-path $proj editor set_auto_tick -- --enabled false
```

- `--source screen` 包含 Overlay UI。注意：在编辑器批处理 Play Mode 中抓到的主菜单水线与标题正常，但动态生成的 Waterline 衬线按钮文字呈青色实心块（编辑器离屏截图的限制）；**正式 Windows 构建的同一画面文字正常**（见 `11days_2/docs/unity6-migration/verify/r5_entry/full9_00_menu.png`）。视觉验收以玩家构建截图为准。
- `--source camera` 渲染单个相机 RT，不含 Overlay UI。
- 若 `editor status` 显示 `frameCount: 1`、`playerLoopTicking: false`，再次执行 `editor set_auto_tick -- --enabled true`。

EditMode（`-Action test-editmode`，官方 `unity test`，60 s，501 项）：500 通过 / 1 失败（`BuildSpecTests.EveryBuildingWithPrefab_FollowsTheBuildSpec`，与 2022 基线相同）。

PlayMode：`unity test --mode PlayMode` 在本机会卡在进入 Play Mode 的域重载后（批处理无焦点停在 frame 1）。使用 Pipeline 路线（`-Action test-playmode` 已封装，实测 380 项 / 369 通过 / 11 失败，11 项与之前 Unity 6 运行完全一致，且都是 2022 基线 12 项失败中的同名项）：

```powershell
& $unity command --project-path $proj editor set_auto_tick -- --enabled true --interval-ms 16
& $unity command --project-path $proj test run -- --mode playmode --async-tests true --timeout 1200   # 返回测试 id
# 轮询期间若 editor status 显示 playMode: playing 且 playerLoopTicking: false / frameCount: 1，
# 再执行一次 editor set_auto_tick；然后 test status 查询进度
& $unity command --project-path $proj test status -- --id <id>
& $unity command --project-path $proj test status -- --id <id> --detail full
```

## 构建

```powershell
# Unity 6 Windows Release，输出独立目录 Builds/Windows_Unity6（不覆盖 Builds/Windows_R7）
powershell -ExecutionPolicy Bypass -File Tools\UnityCLI\u6.ps1 -Action build
# 等价命令：
& $unity build $proj --target StandaloneWindows64 --execute-method R7BuildTool.BuildUnity6ReleaseBatch `
  --output "$proj\Builds\Windows_Unity6\第十一日.exe" --log-file "$proj\Logs\cli\build_xxx.log" --format json
```

- 实测：改动后完整构建 184 s；重复增量构建 59 s；两次构建 2655 个产物文件中 2654 个 SHA-256 完全一致（唯一差异是 `第十一日.provenance.json`）。
- 构建日志摘要：`[R7Build] windows debug=False result=Succeeded size=4328796013 errors=0`。

## 玩家自动化（-r5scenario）

- Unity 6 玩家在 Windows 上会忽略 `SW_SHOWNOACTIVATE` 抢前台；加 `-batchmode` 虽无窗口但截图全黑。
- 使用 `D:\others\TapTapGameJam\11days_2\docs\unity6-migration\run_fix_scenario_u6.py`：ctypes `CreateProcessW` + 独立 Win32 桌面（`CreateDesktopW` + `STARTUPINFO.lpDesktop`，`SW_SHOWNOACTIVATE`，不带 `-batchmode`），窗口不进入用户桌面、`focus_restores=0`、渲染正常、校验真实存档哈希不变。
- 传统 `Tools/r6fix/run_fix_scenario.py`（`Popen` + `SW_SHOWNOACTIVATE`）在 Unity 6 玩家上会抢前台，仅保留作对照，不要用于 Unity 6 玩家。

```powershell
python -I D:\others\TapTapGameJam\11days_2\docs\unity6-migration\run_fix_scenario_u6.py r7_r73 `
  --exe D:\others\TapTapGameJam\11days_unity6\Builds\Windows_Unity6\第十一日.exe `
  --out <out> --save <isolated_save> --width 1600 --height 900 --timeout 300 -- -r72shots 1 -r72hold 15 -r72ignorefocus
```

## 仍需传统批处理 / 非 Pipeline 的操作

- PlayMode 测试（见上，需 Pipeline 异步 `test run` + `set_auto_tick`）。
- 玩家可执行文件的 `-r5scenario` 回归（由独立 exe 运行，不经 Pipeline）。
- Safe Mode（编译错误导致 Pipeline 不可用）时用 `unity run` 或直接看 Editor 日志。
- `unity test --mode EditMode` 内部使用 `unity test` 自带批次模式（不依赖已打开的 Pipeline 编辑器）。
- Android 构建：本机 Unity 6 未安装 Android 模块，未执行；见迁移验收报告。
