# R45-A0b — Cyanilux 自定义光照 on URP 14 vs URP Lit

日期：2026-12-09。Unity 2022.3.27f1c1 + URP 14.0.11。实验工程 `_simshots/r45_urp3d`，镜像 `ArtSource/R45Project/`。

## 来源与许可
- 仓库：https://github.com/Cyanilux/URP_ShaderGraphCustomLighting
- 分支：`2021.2`，commit `004e67a78554ca972bf1f5896afaf556fb21732d`（2025-07-09）。
- 许可：MIT，Copyright (c) 2020 Cyanilux。原始文件与许可全文保存在 `Assets/R45/Shaders/CyaniluxCustomLighting.hlsl` 与 `CyaniluxCustomLighting.LICENSE.txt`。
- 版本事实：仓库只有 `2020.1` / `2021.2` / `6000.0` / `6000.1` 四个分支，**没有 URP 14 分支**；`2021.2` 分支 README 标注 URP v12+（Unity 2021.2+），代码里已带 2022.2+ 的 Forward+ 分支。

## 移植方式（A/T/O）
- 原 include 是 Shader Graph 用的 `*_float` 函数集合，并且引用了 Shader Graph 的 `Editor/ShaderGraph/Includes/ShaderPass.hlsl`；直接塞进手写 pass 会依赖编辑器内部头。
- 因此本轮**手写 URP 14 pass**，按原 include 的调用路径复用同一组 URP API：`GetMainLight`、`MainLightShadow`、`SampleSH`、`MixFog`（对应原文件的 `MainLight_float`、`MainLightShadows_float`、`AmbientSampleSH_float`、`MixFog_float`）。原文件保留未改，供对照。
- 光照模型是我们的示例，不是 Cyanilux 的美术参数：`band = smoothstep(0.15, 0.45, ndl)`，`direct = lightColor * lerp(0.25, 1, band) * shadowAtten`，环境项 `SampleSH(n) * 1`，边缘光 `pow(1 - NdotV, 3) * band * 0.35`。
- 对照材质：`Universal Render Pipeline/Lit`，同一 albedo（0.62, 0.58, 0.52），smoothness 0.1，metallic 0。

## 场景与参数
- 同一批网格：B2 岛 + R40 四栋建筑（与 A0a 相同位置）。
- 太阳：directional，intensity 1.0，rotation (20, 0, 0)，软阴影。
- 环境：constant ambient probe (0.14, 0.16, 0.21)，两个材质看到同一个 `SampleSH`。
- 相机：正交，1280×720，岛视图 size 12.5，平房按 Renderer bounds 取景（size 0.923）。

## 结果
- 岛视图中心：URP Lit (120,112,102)，自定义 (180,166,147)；全图平均通道差 19.81/255。
- 平房视图中心：URP Lit (158,146,130)，自定义 (182,167,148)；全图平均通道差 58.02/255。
- 自定义光照的 ndl 中心 241（ndl≈0.89），band 中心 255（完全受光）；阴影中心 255；环境项 (36,41,54) 与探针一致。
- 视觉差异：URP Lit 保留连续明暗与墙面梯度；自定义版本把可见面压成接近二值的受光/背光，岛面几乎整片平色（band 视图只剩轮廓黑线），整体更亮更平。说明该架构在 URP 14 上可用，但示例阈值下会丢失 B2 岛浮雕的明暗层次；需要按真实美术重设 band/环境比例，不能直接采用。

## 限制
- 只移植了主方向光；未移植 additional lights、Forward+、light layers、cookies、shadowmask、baked GI。
- 未做曝光匹配（自定义比 URP Lit 亮 15%–50%），对比的是“同一灯光下的观感差异”，不是等亮度 A/B。
- 未用 ramp 贴图；band 参数是示例值。
- B2 岛仍是 2.5D 浮雕（A0a 已记录），不能代表真实地形的光照响应。

## 文件
- `a0b_lit_island_dbg0.png` / `a0b_custom_island_dbg0.png`
- `a0b_lit_bungalow_dbg0.png` / `a0b_custom_bungalow_dbg0.png`
- `a0b_custom_bungalow_dbg1..4.png`：band / shadow / ambient / ndl。
- 复现：`Unity.exe -batchmode -projectPath <repo>/_simshots/r45_urp3d -executeMethod R45A0bCapture.Run -logFile <log> -quit`，输出目录写死为 `ArtSource/R45Evidence/A0b`。

## 后续变更
- R45-B 在 `R45CyaniluxLit.shader` 上增加 `_BaseMap`、`_Cutoff`、`_AlphaClip`，用于建筑/植被贴图；默认白贴图且 `_AlphaClip=0` 时，A0b 的纯色结果不变。
