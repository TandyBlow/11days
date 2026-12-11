# 赛道道具发黑：根因与修复记录

日期：2026-12-11  
场景：Boat Attack demo_Island（实验副本）  
对象：`Props_Floating/Arrows/Arrow (10-12)/Props_ArrowSign`、`Props_Floating/Buoys/Buoy (46/47)`

## 结论

发黑的是 ArrowSign 与浮标，不是 checkpoint 圆环。两类物体均使用：

- Shader：`Universal Render Pipeline/Lit`
- 材质：`Matr_Props`
- Keywords：`_METALLICSPECGLOSSMAP _NORMALMAP _OCCLUSIONMAP`
- 属性：`_BaseColor 0.915`、`_Smoothness 1.0`、`_EnvironmentReflections 1`、`_BumpScale 1`
- 纹理：Albedo 2048 DXT5 sRGB、Normal 4096 BC7、MS 2048 DXT5；两版逐项一致
- Pass：ShadowCaster / DepthOnly / DepthNormals / Universal Forward；两版一致

根因不是 Shader、材质、纹理或法线，而是 **Unity 2022 对 2020 烘焙灯探针的插值失效**。

## 证据

- 两版 `LightmapSettings.lightProbes` 均为 357 个；位置与 SH 数据导出的 JSON 逐字节一致（SHA256 `222279B5…`）。
- 四面体数据（1943 个）的 indices/neighbors/isValid 校验和一致（`4178517656579279692`）。
- 同一位置的 `LightProbes.GetInterpolatedProbe`：
  - Arrow (11) 中心：2020 返回 `up 87/130/244`；2022 返回 `0/0/0`。
  - probe 300：2020 返回 `136/178/292`；2022 返回 `0/0/0`。
- 太阳为 Mixed、`(35,240,0)`、强度 4.0；Arrow 可见面法线 `(-0.88,0.48,-0.02)`，NdotL `-0.35`，属背光面，依赖探针补光。
- 迁移版中关闭太阳、关闭阴影、关闭 receiveShadows 均不改变黑色像素；将目标物体 `LightProbeUsage` 设为 `Off` 后恢复为 `178/130/87`（原版 `159/99/79`）。

## 修复

`ArtSource/R6Project/Assets/P0/Editor/P0ProbeFix.cs`：

- 将 `Props_Floating/Arrows` 与 `Props_Floating/Buoys` 下 134 个 Renderer 的 `lightProbeUsage` 设为 `Off`，改用场景环境探针。
- 保存到实验场景 `_simshots/p0_urp_scenes/Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity`。
- 未修改任何 Shader、材质或纹理；`CheckpointShader` 与 checkpoint 圆环保持原样。
- 修复后局部颜色：Arrow `178/130/87`、`166/127/77`；Buoy `152/89/74`、`155/89/72`。原版为 `159/99/79`、`152/95/69`、`148/68/62`、`136/67/66`。

## 局限

- 这是兼容性 workaround：环境探针是全局平均，缺少原版烘焙探针的方向遮蔽，修复后略亮、饱和度略低。
- 完整修复应在 Unity 2022 中重新烘焙灯探针；本轮按评审意见不再投入时间。
- Frame Debugger 在 batchmode 下 events=0；GUI 尝试未取得事件。根因由探针数据与插值结果对比确定，绘制 Pass 对比未完成。

## 复现

1. 用 `P0ProbeInterp.Run` 在两版工程分别打开对应场景，输出 `interp.txt`。
2. 用 `P0ProbeExportM.Run` / `P0ProbeExport.Run` 导出 `probes_*.json` 并比对哈希。
3. 在实验工程运行 `P0ProbeFix.Run` 应用修复，再运行 `P0RampRun.Run -p0ramp2` 采样验证。
