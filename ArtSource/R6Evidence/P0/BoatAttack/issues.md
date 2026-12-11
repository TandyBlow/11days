# Boat Attack 迁移兼容性问题（P0）

记录日期：2026-12-11
原版：Boat Attack master @ 6acf5f7（2020.3.23f1 / URP 10.7.0）
迁移：Unity 2022.3.27f1c1 / URP 14.0.11

## 已处理

1. **编辑器版本差异**
   - 原版工程声明 2020.3.23f1；本机只有 2020.3.49f1c1。Unity Hub headless 安装 2020.3.23f1 未成功（Hub 报 service worker 数据库错误，编辑器未落盘），改用已安装的 2020.3.49f1c1 打开原版。原版基线因此带 2020.3.23→2020.3.49 的补丁差异。
   - 影响评估：同 2020.3 LTS 线，URP 仍为 10.7.0；视觉对照未发现系统性偏移。

2. **URP 10.7 → 14.0.11**
   - 原工程 `PipelineAsset_High`、`BoatDemoRenderer`、`PlanarReflectionRenderer` 原样导入，Renderer Feature 保留：`GlobalVolumeFeature`、`RenderObjects (3D Skybox Transparent)`、`WaterSystemFeature`；`SSAO` 保持原工程的未启用状态。
   - 编译警告：`RenderTargetHandle`、`ScriptableRenderPass.ConfigureTarget`、`UniversalRenderPipeline.RenderSingleCamera` 已废弃；当前无功能失败，水体、平面反射、天空盒、云层均正常输出。
   - 未用 URP Lit 替换任何复杂 Shader。

3. **Input System 1.1.1 → 1.4.4**
   - `.inputactions` 的 wrapper 生成路径原为工程根 `Assets/Scripts/GameSystem/InputControls.cs`，导入时生成了第二份 `InputControls`，与 Boat Attack 自带的 wrapper 冲突（CS0102/CS0111）。
   - 处理：把 `.inputactions.meta` 的 `wrapperCodePath` 指回 `Assets/ThirdParty/BoatAttack/Scripts/GameSystem/InputControls.cs`，删除根目录生成副本；由 1.4.4 重新生成唯一 wrapper。

4. **UnityGFXTests**
   - `com.unity.testframework.graphics` 未随 2022.3 提供；该目录只含图形测试/基准用例，移出 `Assets`（`_removed/UnityGFXTests`），不影响场景渲染。

5. **Addressables**
   - 工程拷贝时 `AddressableAssetsData` 位于第三方面包目录，Addressables 找不到默认设置。移到 `Assets/AddressableAssetsData`，并把 `DefaultObject.asset` 注册进 `EditorBuildSettings`（key `com.unity.addressableassets`）。
   - 重新构建 Addressables 内容到 `Library/com.unity.addressables/aa/Windows/`；Play Mode 下 checkpoint/boat 可加载。

6. **包版本**
   - 迁移工程固定：URP 14.0.11、Cinemachine 2.9.1、Input System 1.4.4、Addressables 1.19.19、Burst 1.8.13（解析值）、Mathematics 1.2.6（解析值）、Timeline 1.7.6、TextMeshPro 3.0.6、gameplay-ingredients 2020.2.10、NaughtyAttributes 2.0.8。
   - 未安装 Unity 6、未新增付费插件。

7. **工程内务**
   - P1 样例、UnityGFXTests、Input wrapper 生成目录移出 `Assets`；无自定义启动脚本残留（P1Capture 的 `RuntimeInitializeOnLoadMethod` 随 P1 移出）。
   - 迁移工程为独立副本 `_simshots/p0_urp_scenes`；正式游戏工程未改动。

8. **质量档位不匹配（已修正）**
   - 迁移工程沿用了 P1 基础工程的质量设置（当前 Ultra），且 `P0BoatAttackSetup` 把所有档位强制绑定到 `PipelineAsset_High`；原版工程当前档位是 Medium，各级绑定 `PipelineAsset_Low/Medium/High`。此前截图/视频/性能因此不是同条件采集。
   - 修正：把原版 `ProjectSettings/QualitySettings.asset` 复制进迁移工程（当前档位 Medium），`P0BoatAttackSetup` 不再覆盖各级管线。截图、视频、Player 性能按 Medium 重采。
   - 两档差异：MSAA 2x/4x、阴影距离 200/250、级联 2/4、主光阴影图 2048/4096、LUT 16/32。

9. **船体“黑影”排查（已定位，见第 10 条）**
   - 两版 Play Mode 探针已用同机位、同光照、同质量档位逐项核对；材质参数一致，渲染结果不同源于灯探针插值失效，详见第 10 条。

10. **赛道道具发黑（已定位并修复，兼容性 workaround）**
    - 发黑对象是 `Props_Floating/Arrows` 的 ArrowSign 与 `Buoys` 浮标，不是 checkpoint 圆环；二者均为 URP Lit + `Matr_Props`，Shader/Keywords/材质/纹理/法线与原版一致。
    - 根因：Unity 2022 对 2020 烘焙灯探针的插值失效。两版 357 个 probe 的位置与 SH 数据逐字节一致，四面体校验和一致；同一位置 `LightProbes.GetInterpolatedProbe` 在 2022 返回 0，在 2020 返回正常 SH。背光面因此失去补光而发黑。
    - 修复：实验场景内将 Arrows/Buoys 下 134 个 Renderer 的 `LightProbeUsage` 设为 `Off`，改用环境探针；未改 Shader/材质/纹理。修复后颜色接近原版。
    - 证据与局限：`BoatAttack/fix/root_cause.md`；`BoatAttack/fix/fishermansbay_props_3way.png`、`bay_props_3way.png`。

## 未闭合

1. **原版性能**：已补测。原版 Player（2020.3.49）与迁移版 Player（2022.3.27）同为 1920×1080、vsync 0、High（原版 per-platform 默认档），原版 4.30 ms / 232 FPS（p95 5.74），迁移版 4.57 ms / 219 FPS（p95 6.18）。CPU/GPU 帧耗时不可用。
2. **Editor Play Mode 性能数据不可用**：batchmode 下 Game View 不重绘、分辨率 640×480、draw calls=0，已弃用。
3. **视觉差异**：BlimpCamera（15.3）、DroneCam（10.5）、Shot4（10.1）、Cutscene_TopDown（9.9）存在曝光与色温差异；其余机位 ≤7.2/255。未做风格化处理，差异来自 URP 版本与光照/后处理实现。留待人工视觉评审判定是否可接受。
4. **运行时赛道道具明暗差异**：已定位并修复，见“已处理”第 10 条；原怀疑的 `CheckpointShader` 不是原因，checkpoint 圆环两版均正常。
5. **光照冻结无效**：demo 场景无 `DayNightController`，`FreezeDay` 为空操作；两版都使用场景序列化太阳 `(35,240,0)`。采集条件以“截图条件”一节为准。
6. **性能探针标签**：旧 Player 构建把 `mode` 写成 `editor play mode`；探针已修复并重建 Player 重跑，最终数据以 `perf_player.json` 为准。
7. **Library 重建**：已完成。删除 `Library` 后重新导入，Addressables 构建成功，`P0Validate` pass=true（缺脚本 0、null Shader 0、Shader 错误 0），13 机位重采成功。

## 截图条件

- 1920×1080，相机 RenderTexture 捕获。
- 质量档位：Medium，生效管线 `PipelineAsset_Medium`（原版与迁移版一致）。
- 光照：demo 场景没有 `DayNightController`（Play Mode 探测为空，冻结调用是空操作）；截图/视频使用场景序列化光照：太阳 `(35, 240, 0)`、强度 4.0、HDR 雾色，原版与迁移版完全一致。采集脚本已改为记录 `lighting` 字段，不再写 `dayTime`。
- 游戏视角：正交，旋转 `(26.565°, 45°, 0)`，对应 11days 的 45° 网格旋转 + Y×0.5 的 2:1 等距；场景几何未做缩放。
- 机位与参数见 `shots_original.json` / `shots_migrated.json`。
