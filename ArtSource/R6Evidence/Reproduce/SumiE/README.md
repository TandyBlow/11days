# Sumi-e in 3D 复现实验

日期：2026-12-12  
分支：`experiment/r6-p0-rendering`（本地，未推送）  
来源：<https://github.com/bentoBAUX/Sumi-e-in-3D>（MIT，Bennett Poh）

## 环境

- 原工程：Unity 2022.3.60f1，URP 14.0.12，`_simshots/sumi_e_3d/original`（未改动）。
- 隔离副本：`_simshots/sumi_e_3d/work`，仅把 `ProjectVersion.txt` 改为 2022.3.27f1c1；manifest/lock 未改，两个 demo 场景均正常编译渲染。
- 采集：URP 相机 + RenderTexture 1920×1080，Play Mode 下 `cam.Render()` 读回；视频 100 帧 1280×720、`Time.captureFramerate = 10`，ffmpeg 编码。

## 作者工程的实际内容

- 仅两个 demo 场景：`Second Approach`、`First Approach`。场景里是 Suzanne、Sphere、Cube、Plane 等基础几何体，没有岛屿、房屋或游戏关卡。
- README 的 Feature 图、房子预览与 GIF 来自作者的游戏 *Forgotten Colors*；仓库不包含该游戏的模型、贴图与场景。因此 demo 展示的是 shader 本身，不能当作完整游戏画风。

## 运行结果

- `Second Approach`：不受光的两段渐变。t 取所选坐标空间的 y，按 band 区间做线性/缓动过渡，颜色为 `lerp(_LightTint, _DarkTint * baseTex, fac)`。demo 中表现为下白上黑。
- 随工程发布的材质 `Second Approach.mat` 打开了 `SHOWCENTRELINE`，画面中间有一条红色调试线；作者 Feature 图没有这条线。
- `First Approach`：Blinn-Phong 受光 + Voronoi 噪声 + 色阶，demo 呈蓝色调。
- 运行视频：方向光每 10°/s 旋转，受光的 First Approach 表面高光与阴影随之移动；Second Approach 不受光，画面不随灯光变化。

## 实现差异记录

- `Second Approach.shader` 只做坐标选择、两段 ramp、明暗 tint 与 baseTex 相乘；没有光照、阴影、描边、纸纹采样、笔触或屏幕空间处理。`multi_compile_fog` 声明了但 fragment 未使用。
- 作者的开发日志与游戏画面中的笔触、纸纹与描边，仓库内没有对应实现；无法从仓库确认它们由资产还是额外 pass 产生。
- 材质参数：`_TextureSpace 3`（Object）、`_BandCentre -0.09`、`_BandThickness 0.708`、`_InterpolationType 2`（Ease）、`_LightTint` 白、`_DarkTint` 黑、`_Alpha 1`。

## 控制变量实验

1. 原场景原材质 → `captures/second_approach_*.png`、`first_approach_*.png`。
2. 同场景全部替换 URP Lit → `*_lit.png`。几何、机位、灯光、后处理不变。
3. 原 shader 应用于 Boat Attack（FishermansBay 机位）→ `cross/`：
   - `boat_attack_baseline` 原始画面；
   - `sumi_selected_object` 仅替换相机 60m 内体积 >1.5 的不透明网格；
   - `sumi_all_object` 替换全部 1400+ 不透明网格（对象空间）；
   - `sumi_all_world` 同上，世界空间。
4. 结果：全场景替换后物体变成大面积黑白剪影。两段渐变按每个物体的局部 y 分布，而 Boat Attack 的模型尺度、UV 与 pivot 和 demo 的 2 单位几何体不同；原参数只在 demo 尺度下成立。该 shader 不是可直接全局套用的后处理，需要逐资产调 band 或重做 UV/材质。

## 正式工程管线

- `11days_2/ProjectSettings/GraphicsSettings.asset`：`m_CustomRenderPipeline: {fileID: 0}`。
- `QualitySettings.asset`：`m_CurrentQuality: 5`，各级 `customRenderPipeline: {fileID: 0}`。
- `Packages/manifest.json`：无 `com.unity.render-pipelines.*`。
- 结论：正式游戏为 Built-in；本实验的 URP 14 shader 不能直接用于正式工程。

## 目录

- `index.html`：中文视觉评审页。
- `media/`：截图、拼图、视频、采集 JSON（本地与云盘评审用，不进 git）。
- `README.md`：本文件。

作者素材与复现截图仅用于内部评审，不再分发；原作者版权与 MIT 许可见上游仓库。
