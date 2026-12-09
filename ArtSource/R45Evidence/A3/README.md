# R45-A3 — 风格化水面（第一轮）

日期：2026-12-09。Unity 2022.3.27f1c1 + URP 14.0.11。实验工程 `_simshots/r45_urp3d`，镜像 `ArtSource/R45Project/`。

## 目标与场景
目标：验证“浅水/深水色 + 岸边泡沫 + 带状高光”的水面写法能否支撑概念图的海面。测试场景复用 B2 岛与四栋建筑，另加：
- 水面：600×600 Plane，y=-6，Transparent（ZWrite Off），自定义 shader `R45/Water`。
- 海床：600×600 Plane，y=-9，URP Lit 沙色；再放一个扁球体 shoal（20×1.8×14）抬高中心，制造浅滩。
- 相机：正交 1280×720，主视图 (0,0,-50) size 12.5，rotation X=3°；近景 (0,-3.4,-50) size 4。
- 太阳 (20,0,0)、常数环境探针，与 A0b/A2 一致。

## Shader 做法（O）
- 顶点：三组正弦叠加位移 y，有限差分求世界法线。
- 水深：**解析近似**，不是深度纹理。`shore = saturate(length((xz-center)/radius))`，`depth = (WaterY - SeabedY) * shore`；浅滩中心 depth→0，外围 depth→3。
- 颜色：`lerp(shallowColor, deepColor, saturate(depth/DepthRange))`，再按 `1 - smoothstep(0.35*FoamDistance, FoamDistance, depth)` 混入噪声泡沫。
- 高光：Blinn-Phong 后接 `smoothstep(0.35,0.5)` 做成带状；菲涅尔混入冷色。
- 调试：1 水深、2 深浅因子、3 泡沫、4 法线、5 高光、6 shore。

## 结果
- 主视图：岛体下方出现一条亮蓝水面带，水线处有连续白沫线，向下过渡到深蓝；高光呈横向亮带。
- 近景：白沫线、浅水青绿到深水的渐变、带状高光都可见；shader 的六种调试视图都能正常输出（dbg2 在浅滩外为 0.75，dbg6 在浅滩外为 1，符合公式）。
- 问题：测试场景的水面/岛体相交处出现一条横向深色带，水面下的岛体仍然清晰可见；这是水面 Plane 与垂直岛体浮雕相交、且 alpha=0.9 导致的测试场景伪影，不是 shader 目标效果。主视图构图也因此不适合直接作为美术验收图。
- 深度纹理路径已尝试但放弃：`SampleSceneDepth` + `LinearEyeDepth` 在该 batch 相机/RT 组合下得到的深度与水面自身深度几乎相同（dbg 原始深度 0.82–0.95，水深≈0），无法用于浅水判断。原因未定（屏幕 UV、正交相机深度或深度纹理拷贝时机）；A3 改用解析浅滩深度，结果可控。

## 作者完整工程
工作流已下载 Alexander Ameye 的 `stylized-water.unitypackage`（420 KB，Shader Graph + 6 个子图 + Gerstner/光照 HLSL，URP-HighFidelity 配置，无 demo 场景）。它是 Shader Graph 资产，跨 URP 版本导入未验证；本轮 A3 用手写 shader 重建，没有导入该包。包留在本地 `_simshots/r45_mnpr/ameye_water/`，未进 git。

## 限制
- 解析水深只适用于本测试场景的圆形浅滩；没有读取真实海床/深度纹理。
- 没有反射/折射/焦散；没有 Gerstner 波，只有正弦位移。
- 水面为全屏覆盖的测试平面，与 B2 岛（2.5D 浮雕）的相交关系不正确；R45-B 建真实海岸几何后再复测。
- 没有做昼夜/风速参数组，没有性能数据。

## 文件
- `a3_water_main.png`、`a3_water_close.png`、`a3_water_phase.png`
- `a3_water_dbg1..6.png`：水深/深浅/泡沫/法线/高光/shore。
- 复现：`-executeMethod R45A3Capture.Run`；输出目录 `ArtSource/R45Evidence/A3`。
