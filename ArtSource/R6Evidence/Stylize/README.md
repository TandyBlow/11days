# R6 风格化渲染初探（Boat Attack）

日期：2026-12-11  
场景：Boat Attack `demo_Island`（P0 实验副本，已修复赛道道具发黑）  
目的：在同一场景、同一机位下观察不同成熟后处理技术的视觉变化，不替换原版材质/Shader。

## 变体

| 变体 | 技术 | 参数 |
|---|---|---|
| `watercolor` | Kuwahara 5×5（四象限 3×3）+ 纸纹 + 边缘压暗 + 暖调分离 | outline 0.65，paper 0.15，sat 1.10 |
| `toon` | 颜色量化（5 级）+ 边缘描边 + 饱和度提升 | outline 0.80，posterize 5，sat 1.15 |
| `ink` | 亮度/深度 Sobel 描边，混入墨色 + 45% 量化 + 纸纹 | outline 1.00，posterize 6，paper 0.12 |
| `grade` | 暖高光/冷阴影分离 + 饱和度 + 轻描边 | outline 0.25，sat 1.20，warmth 0.4 |

## 实现

- `_simshots/p0_urp_scenes/Assets/P0/Stylize/P0Stylize.shader`：全屏后处理，单 Pass。
- `_simshots/p0_urp_scenes/Assets/P0/Runtime/P0Stylize.cs`：在 `RenderPipelineManager.endCameraRendering` 对采集相机做 blit；只处理 `P0Capture*`、`P0Iso*`、`P0Video*` 与主相机。
- 不修改场景材质、原版 Shader 或 Renderer Feature；`P0_STYLE_MODE` 未设置时完全关闭。
- 采集复用 `P0Capture.CaptureAll`：`P0_STYLE_MODE=1..4`，`P0_OUT` 指向输出目录。

## 画面

- `fishermansbay_style_sheet.png`：原版 / 迁移版 / watercolor / toon / ink，同一 FishermansBay 机位。
- `main_camera_style_sheet.png`：Main Camera 机位同序。
- `gameview_iso_pier_style_sheet.png`：2:1 等距机位同序。
- 视频：`run_style_toon.mp4`（10 秒，1280×720 @10fps，FishermansBay 机位）。
- 参考与来源：`references.md`；参数与采集条件：`style_params.json`。

## 观察

- `toon` 与 `ink` 的变化最明显：水面与天空变成大色块，边缘出现深色描边；`watercolor` 更柔和，水面呈色块融合，纸纹在天空可见。
- 深度描边依赖 `_CameraDepthTexture` 在 `endCameraRendering` 的可用性；若深度未绑定，轮廓主要来自亮度边缘，细节会少一些。
- 这三种都是屏幕空间后处理，没有进入材质、光照、阴影或物体空间笔触。用户已明确：暂不混合 toon 与 watercolor，也不继续自行增加后处理滤镜；先做视觉评审，再选择成熟实现复现。

## 复现

```
$env:P0_STYLE_MODE="2"
$env:P0_OUT="...\style_toon"
Unity.exe -batchmode -projectPath _simshots\p0_urp_scenes -executeMethod P0Capture.CaptureAll
```

视频：`P0Video.Run` + `-p0video -p0video-persp`，同样设置 `P0_STYLE_MODE`。
