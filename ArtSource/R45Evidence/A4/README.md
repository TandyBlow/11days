# R45-A4 — MNPR 源码机制整理（只读）

日期：2026-12-09。来源：https://github.com/semontesdeoca/MNPR （MIT）。本地克隆：`_simshots/r45_mnpr`（工作流拉取，不进 git）。未安装 Maya、未编译插件、未运行。

## 事实
- MNPR 是 Maya Viewport 2.0 的实时 NPR 框架（Maya 2016.5+；开源版 1.0 面向 Maya 2017/2018）；商业维护版是 MNPRX。不是 Unity 插件。
- 代码结构：对象空间 uber shader（`shaders/mnpr_uber.sfx`，293 KB）写 stylization maps；屏幕空间 quad shader（`shaders/quad*.fx` / `.ogsfx`）按 technique 链式执行；风格目录 `wc/`（水彩）、`ch/`（炭笔）、`op/`（油画）。
- 四类效果各占 R/G/B 三通道（README 原表）：
  - pigment：variation / application / density
  - substrate：distortion / U-inclination / V-inclination
  - edge：intensity / width / transition
  - abstraction：detail / shape / blending
- 着色器 HLSL 与 GLSL 双份；quad 公共函数在 `include/quadCommon.*`；MRT 输出含 color、substrate、depth。

## 读到的具体机制
1. `quadEdgeDetection10.fx`
   - Sobel：对 RGB + 线性深度做 3×3 卷积，水平/垂直核后 `length`，深度通道乘 5 放大。
   - DoG：σ=1 高斯核（0.077847 / 0.123317 / 0.195346），`saturate(middle - blur)`，深度乘 3，边缘强度 >0.05 直接二值化为 1。
   - 输出单通道边缘强度，供后续 width/transition pass。
2. `quadPigmentApplication10.fx`
   - 纸面高度在 substrate 纹理 B 通道；控制图 G 通道是 dry↔wet；`dryDiff = height + application`。
   - `dryDiff < 0` 时按 `abs(dryDiff) * gDryBrushThreshold` 混回纸色；否则 `accumulation = 1 + density * application * (1 - height)`，`colorOut = pow(abs(color), accumulation)`。
   - 亮度调制（亮部更多累积）、纸色保护（mask<0.01 或颜色接近纸色时不处理）。
   - 油画分支复用同一模型，输出额外 alpha 用于后续合成。
3. 语义表与我们的 A0a 遮罩可直接对应：edgeMask→edge intensity，cavity→edge width/transition，AO→substrate/edge，moss 权重→pigment application/density，triplanar noise→pigment variation。

## 可迁移 / 不可迁移
- 可迁移：MRT 语义表；RGBD 边缘（Sobel/DoG）；`pow` 累积的颜料密度；纸面高度场调制；屏幕空间链式 pass 的顺序（边检测→宽度/过渡→颜料→纸面→合成）。
- 不可迁移：Maya MShaderManager、`technique11` / `.ogsfx`、MRT 尺寸约束、Viewport 2.0 API。Unity 侧要用 URP Renderer Feature + Blit 重写。

## 对 R45 的影响
- MNPR 不能装，也不作为 R45 运行时方案；它的价值是“对象空间控制图 → 屏幕空间风格 pass”的分层，与 A0a 的材质层互补。
- 如果要复现水彩：用 A0a 的 edge/cavity/AO 作为控制图，URP 全屏 pass 做 DoG 边缘 + `pow` 颜料密度 + 纸纹；主要成本在纸纹/控制图，不在 Maya。
- 本阶段不实现；等 B9 人工评审决定风格后再排。

## 文件
- 已读：`README.md`、`shaders/quadEdgeDetection10.fx`、`shaders/quadPigmentApplication10.fx`；另确认 `shaders/wc/`、`shaders/ch/`、`shaders/op/`、`shaders/include/` 结构与 `mnpr_uber.sfx` 存在。
- 本地克隆不提交；需要时可按 README 的 commit 重新拉取。
