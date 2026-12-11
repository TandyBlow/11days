# 风格化实现参考与代码来源

日期：2026-12-11  
范围：`watercolor`、`toon`、`ink` 三种全屏后处理

## 结论

三种效果都是本轮自行编写的 URP 全屏后处理 shader，没有直接复制任何现有项目、仓库或教程的代码。参考的是公开算法、论文和教程；与成熟实现相比，当前版本是简化版，且只作用于最终画面，没有进入材质、光照或阴影层。

## watercolor

- 参考：Kuwahara 滤波器（Kuwahara et al., 1976）；GPU Kuwahara 的常见写法（Shadertoy、Unity 后处理教程中的四象限均值/方差版本）；fBm 噪声（Perlin）；split toning。
- 自写：`P0Stylize.shader` 中的 5×5 四象限 Kuwahara（四个 3×3 窗口，中心偏移 ±2 texel）、程序化纸纹、亮度/深度 Sobel。
- 与参考实现的差异：只做 5×5 简化版，没有各向异性扩散、颜料混合、纸张纹理资产或边缘保留的多尺度处理；在 tonemap 之后执行，不改变材质本身的水彩表现。

## toon

- 参考：cel shading / toon shading 的通用概念（光照 ramp、明暗交界线）；Unity Toon Shader（UTS）文档；Genshin Impact、Guilty Gear Xrd 的公开 shading 分享。
- 自写：屏幕空间颜色量化（5 级）+ 亮度/深度 Sobel 描边 + 饱和度提升。
- 与参考实现的差异：这不是材质级 toon 光照。没有 ramp 贴图、基于法线的明暗交界、rim light、头发/布料高光或描边宽度控制；只是对最终图像做量化，因此无法复现 UTS/Genshin 的材质表现。

## ink

- 参考：Sobel 边缘检测（Sobel & Feldman, 1968）；URP 深度/法线描边的公开教程（如 Alexander Ameye、Robin Seibold 的 URP outline 文章）；ink post-process 的常见做法。
- 自写：基于 `_CameraDepthTexture` 的深度 Sobel + 亮度 Sobel，混入墨色并叠加 45% 量化。
- 与参考实现的差异：没有法线缓冲、线宽控制、时间稳定性、排线/笔触或物体空间描边；`endCameraRendering` 时深度纹理是否可用会影响深度边，当前主要依赖亮度边。

## 代码来源

- `P0Stylize.shader`、`P0Stylize.cs` 为本轮自行编写。
- 其中 `GetFullScreenTriangleVertexPosition`、`GetFullScreenTriangleTexCoord`、`SampleSceneDepth` 来自 Unity URP 包自带的 shader library，按 URP 许可使用；不是从第三方仓库复制。
- Boat Attack 场景与资产仍为 Unity Companion License，未再分发原始资产；截图/视频仅作评审材料。

## 下一步

按评审意见，下一轮优先复现已有的成熟风格化渲染作品（例如 Unity Toon Shader、公开的水彩/墨线渲染实现），先核对许可与可运行性，再在同一场景中对比；不再自行增加屏幕空间滤镜或组合。
