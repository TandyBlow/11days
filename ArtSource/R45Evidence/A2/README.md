# R45-A2 — Kuwahara on URP 14 (TxN/Acerola)

日期：2026-12-09。Unity 2022.3.27f1c1 + URP 14.0.11。实验工程 `_simshots/r45_urp3d`，镜像 `ArtSource/R45Project/`。

## 来源与许可
- 仓库：https://github.com/TxN/UnityURP_Kuwahara
- commit：`ebc98c6c890fdfc077fbd74071469bc393ebde8f`（2024-06-26）。
- 许可：MIT，Copyright (c) 2024 Anton；shader 署名 Acerola（https://github.com/GarrettGunnell/Post-Processing/）。原始 LICENSE/README 保存在 `Assets/R45/Scripts/Kuwahara/`。
- 原 package.json：`unity 2021.3`，依赖 `com.unity.render-pipelines.universal: 12.x.x`；项目为 URP 14.0.11。

## URP 14 适配（与原始实现的差异）
1. 直接拷贝 Runtime 脚本与 Resources 下的 3 个 shader，不通过 package.json 安装；C# 与 shader 在 URP 14 下可编译。
2. **参数来源改为 Renderer Feature 序列化字段**。原始 pass 从 `VolumeManager.instance.stack` 读取 `KuwaharaEffectPPComponent`；在 batch/编辑模式下实测拿到的是默认栈值（`active=True enabled=False k=1`），导致滤镜不生效。现在参数直接挂在 `KuwaharaEffectRenderFeature` 上，`AddRenderPasses` 每帧传给 pass。原 VolumeComponent 类保留，仅作来源对照。
3. 修复原 pass 的 Anisotropic 临时 RT bug：`_eigenvectors1/2` 被指向同一个 ID；已改为各自独立的 `GetTemporaryRT`。本轮只跑 Basic，未验证 Anisotropic 画面。
4. Renderer Feature 由 `R45A2Capture.Setup` 写入 `R45Renderer.asset`（含 `m_RendererFeatureMap`）；因为管线在启动时创建 renderer，Setup 与 Capture 分两次 Unity 进程执行。

## 场景与参数
- 同一测试场景：B2 岛 + R40 四栋建筑，URP Lit（smoothness 0.1）+ `A0aBase` 占位贴图。
- 太阳 directional 1.0，rotation (20,0,0)；常数环境探针 (0.14,0.16,0.21)；正交 1280×720。
- Basic Kuwahara，kernel 3 / 5 / 8，passes 1；另跑 kernel 5、passes 2。

## 结果
- 岛视图 before vs k5 全图平均通道差 0.36/255；平房 0.72/255。数值小是因为 Kuwahara 只改中频区域，平坦区保持不变。
- 文件大小（同一无损 PNG 编码，仅作变化指示）：岛 before 195,690；k3 242,281；k5 238,419；k8 212,577。平房 before 215,915；k5 235,209；k5×2 180,427。
- 视觉：k8 把岛面的 Perlin 斑块压成大片平色，建筑轮廓与屋顶边缘保留；平房 k5 已明显抹平屋面噪声，2-pass 更软。滤镜工作正常，但单 pass 的“油画笔触”感有限，接近中频平滑；要得到明显笔触需要更大 kernel 或多 pass 叠加，代价是细节丢失。
- 与 A1 判断一致：TxN 代码在 URP 14 可复用，但依赖声明和参数集成需要改；MIT 允许修改。

## 限制
- 只测 Basic；Generalized / Anisotropic 未出图（代码路径已移植）。
- 未测时序稳定性（运动下的闪烁）、性能开销、不同分辨率。
- 参数驱动方式已偏离原始 Volume 集成；这是批量截图环境的适配，不代表原插件在编辑器交互下的行为。
- `Assets/R45/Settings/A2Kuwahara.asset`（VolumeProfile）是第一次 volume 方案的产物，最终管线不使用。

## 文件
- `a2_before_island.png`、`a2_k3_island.png`、`a2_k5_island.png`、`a2_k8_island.png`
- `a2_before_bungalow.png`、`a2_k5_bungalow.png`、`a2_k5_p2_bungalow.png`
- 复现：`-executeMethod R45A2Capture.Setup`，退出后再 `-executeMethod R45A2Capture.Run`；输出目录 `ArtSource/R45Evidence/A2`。
