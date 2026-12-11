# R6 P0 源码镜像

本地工程：`_simshots/p0_urp_scenes`（Unity 2022.3.27f1c1 + URP 14.0.11，不进 git）。
本目录只保存自写脚本、包清单与重建说明；Boat Attack 原始资产、water package、Addressables 数据留在本地。

## 内容

- `Assets/P0/Editor/`：P0 工程初始化、管线绑定、截图、完整性校验、视频、Addressables/Player 构建入口。
- `Assets/P0/Editor/P0ReimportShaders.cs`：强制重导入比赛相关 ShaderGraph 的诊断入口。
- `Assets/P0/Runtime/P0PerfProbe.cs`：`-p0perf` 性能采样。
- `Assets/P0/Runtime/P0VideoProbe.cs`：`-p0video` 运行视频采样（PNG 序列）。
- `Assets/P0/Editor/P0Validate.cs`：缺脚本/材质、Shader 错误、Addressables 校验。
- `OriginalCapture/`：原版 Boat Attack 工程的采集与运行时探测脚本（拷贝到原版工程 `Assets/` 下）。
- `Packages/manifest.json`、`ProjectSettings/ProjectVersion.txt`：固定版本。
- `Tools/p0_make_compare.py`：原版/迁移版对照图与 MAE。

## 重建步骤

1. 复制 `_simshots/p1_urp14` 为 `_simshots/p0_urp_scenes`（排除 Library/Temp/Logs/UserSettings）。
2. 把本目录 `Assets/P0` 复制进工程。
3. 用本目录 `Packages/manifest.json` 覆盖工程 manifest。
4. 下载 Boat Attack master @ `6acf5f7`，将其 `Assets` 内容复制到 `Assets/ThirdParty/BoatAttack/`；把 `Packages/com.verasl.water-system` 复制到工程 `Packages/`。
5. 将导入后的 `AddressableAssetsData` 移到 `Assets/AddressableAssetsData/`。
5.5 把原版 `ProjectSettings/QualitySettings.asset` 复制进工程（当前档位 Medium，各级绑定 `PipelineAsset_Low/Medium/High`）。
6. Unity 2022.3.27f1c1 依次执行：
   - `P0Setup.SetupAll`
   - `P0BoatAttackSetup.Setup`
   - `P0BuildAddressables.Run`
7. 截图：设置环境变量 `P0_OUT` 后执行 `P0Capture.CaptureAll`。
8. 校验：`P0Validate.Run`（写 `validate.json`）。
9. 性能：`P0BuildPlayer.Run` 后运行 `Builds/P0/BoatAttack.exe -p0perf`；Editor Play Mode 数据不可用。
10. 视频：`P0Video.Run` 后以 `-p0video` 运行（等距 dolly）；`-p0video-persp` 为 FishermansBay 机位。

## 说明

- 原版采集使用 Unity 2020.3.49f1c1（本机已安装；工程声明的 2020.3.23f1 安装失败）。
- 迁移未替换复杂 Shader；原 URP 管线资产与 Renderer Feature 保留。
- 具体问题与修改见 `ArtSource/R6Evidence/P0/BoatAttack/issues.md`、`changes.md`。
