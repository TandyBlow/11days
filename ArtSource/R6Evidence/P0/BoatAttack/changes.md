# Boat Attack 迁移修改记录（P0）

## 工程

- 基线：`_simshots/p1_urp14` 复制为 `_simshots/p0_urp_scenes`（排除 Library/Temp/Logs/UserSettings）。
- Unity 2022.3.27f1c1；URP 14.0.11；色彩空间 Linear。
- `Assets/P0/Editor/P0Setup.cs`：创建 3D Universal Renderer、`P0BaseURP.asset`、空场景 `P0_Base.unity`。

## 第三方导入

- Boat Attack master @ 6acf5f7 的整个 `Assets` 内容复制到 `Assets/ThirdParty/BoatAttack/`（保留 GUID 与 .meta）。
- 本地 water package `Packages/com.verasl.water-system` 复制到 P0 工程 `Packages/`。
- 原 `AddressableAssetsData` 移到 `Assets/AddressableAssetsData/`，并在 `EditorBuildSettings` 注册 `DefaultObject.asset`。

## 代码/配置修改

1. `Assets/ThirdParty/BoatAttack/Data/InputControls.inputactions.meta`
   - `wrapperCodePath: Assets/ThirdParty/BoatAttack/Scripts/GameSystem/InputControls.cs`
   - 原因：Input System 1.4.4 在工程根生成重复 wrapper；指回原文件，由包重新生成唯一 wrapper。
2. `Packages/manifest.json`
   - 固定依赖：URP 14.0.11、Cinemachine 2.9.1、Input System 1.4.4、Addressables 1.19.19、Timeline 1.7.6、TextMeshPro 3.0.6、gameplay-ingredients 2020.2.10，保留 OpenUPM scoped registry。
3. `Assets/P0/Editor/P0BoatAttackSetup.cs`
   - `GraphicsSettings.defaultRenderPipeline = PipelineAsset_High`（与原版默认一致）；不再覆盖各级管线；`PlayerSettings.colorSpace = Linear`。
4. `Assets/P0/Editor/P0Capture.cs`
   - 打开 `Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity`，按原版机位与新增 2:1 等距游戏机位渲染到 1920×1080 RT，写 `shots.json`（含质量档位、生效管线、光照）。
5. `Assets/P0/Editor/P0BuildAddressables.cs`
   - 注册 Addressables 默认设置并构建 Player Content。
6. `Assets/P0/Runtime/P0PerfProbe.cs`、`Assets/P0/Editor/P0Perf.cs`
   - `-p0perf` 启动 Editor Play Mode 采样；记录 FPS、CPU/GPU 帧耗时、图形内存、硬件。GPU 不可用时写 `null`。
7. `Assets/P0/Editor/P0BuildPlayer.cs`
   - Windows 64 Player 构建入口。
8. `Assets/P0/Editor/P0Validate.cs`
   - 打开场景检查缺脚本、缺材质/Shader、Shader 编译错误、Renderer Feature 状态与 Addressables 目录，写 `validate.json`。
9. `Assets/P0/Editor/P0Video.cs`、`Assets/P0/Runtime/P0VideoProbe.cs`
   - `-p0video` Play Mode 每 0.1s 渲染一帧 PNG（1280×720）；默认 2:1 等距 dolly，`-p0video-persp` 用 FishermansBay 机位。
10. `Assets/P0/Runtime/P0PerfProbe.cs`
   - `mode` 按编译目标输出 `editor play mode` / `standalone player`；Player 已重建并重跑。
   - Player 按原版 `QualitySettings.m_PerPlatformDefaultQuality`（Standalone=2）以 High 启动；编辑器截图/校验为 Medium。
11. `ProjectSettings/QualitySettings.asset`
   - 用原版的 Low/Medium/High 三档替换 P1 基础工程的档位，当前档位 Medium；各级分别绑定 `PipelineAsset_Low/Medium/High`。截图/视频/Player 性能均在 Medium 下重采。

## 移出（未删除，保存在 `_simshots/p0_urp_scenes/_removed/`）

- `Assets/P1`（P1 2D 样例）
- `Assets/ThirdParty/BoatAttack/Scripts/UnityGFXTests`（图形测试，缺包）
- `Assets/Scripts`（Input System 自动生成副本）
- `Assets/ThirdParty/BoatAttack/AddressableAssetsData` 孤儿空目录与 .meta

## 原版基线

- 原版工程拷贝：`_simshots/boat_attack_work`（由 `boat_attack_origin` 复制，排除 .git）。
- 打开编辑器：Unity 2020.3.49f1c1（本机已安装；2020.3.23f1 未安装成功）。
- 原版 Player 构建：`Assets/P0Capture/Editor/P0PerfBuild.cs`（先 BuildPlayerContent，再 BuildPlayer），产物 `Builds/P0/Original.exe`；`-p0perf` 探针 10s 预热 + 60s 采样，1920×1080 / vsync 0 / High，4.30 ms / 232 FPS（p95 5.74）。
- 采集脚本：`Assets/P0Capture/Editor/P0OriginalCapture.cs`（不属于原版资产，仅采集用）。
- 运行时探测：`Assets/P0Capture/Runtime/P0OriginalProbe.cs` + `Editor/P0OriginalProbeRun.cs`，`-p0origprobe` 进 Play Mode，5s 后连拍 3 帧，并写 `diag.json`（太阳、档位、船体材质/颜色/贴图）。
- 日志显示 Play Mode 中找不到 `DayNightController`，`FreezeDay` 为空操作；采集光照即场景序列化太阳 `(35,240,0)`。
- 两版 `diag.json` 的船体材质（`BoatAttack/RaceBoats`、`_Color1/_Color2`、AlbedoAO/Normal/MSLL）与涂装颜色逐项一致。
- 赛道道具发黑已定位为 Unity 2022 灯探针插值失效：Arrows/Buoys 的 134 个 Renderer 在实验场景内改为 `LightProbeUsage.Off`，使用环境探针；Shader/材质/纹理未改。详见 `fix/root_cause.md`。
- 干净 Library 重建完成：删除 `Library` 后重导，Addressables 构建成功，`P0Validate` pass=true，13 机位重采成功。
- 画面：`_simshots/boat_attack_captures/original/`；迁移版：`.../migrated/`。

## 视觉对照

- 13 个同机位，质量档位对齐 Medium 后重采，MAE 1.9–15.3/255；contact sheet 与 metrics 见 `compare/`。
- 未替换任何复杂 Shader；水体/植被/天空/云正常。
