# R45-R — 概念图约束的岛屿地貌重建与可复用资产

状态：进行中（2026-12-09 用户批准计划与约 4GB 下载；R3 默认搁置）。
计划与硬规则：`docs/tasks/r45r-plan.md`；本目录为版本化研究记录。

## 目标

依据概念原图重建岛屿地貌（整体形状、地势、岩壁结构、海岸线、可建设区），制作同美术特征的可复用岩石、植被、地表资产。建筑、农田、道路是玩家内容，不还原概念图中的数量与布局。

## 地貌理解（待 R0 依原图确认）

岩壁主要在左侧与后侧；右侧不预设围合岩壁；岛屿平均高度向相机方向下降；保留局部平缓可建设区与自然起伏。

## 目录

- `00_source/`：概念原图与 source.json
- `01_analysis/`：区域遮罩、特征点、叠加核对图
- `02_camera/`：相机参数候选、俯视布局、纵向/横向剖面
- `03_depth/`：MoGe-2 与 Depth Anything V2 输出及对照
- `04_whitebox/`：白模 .blend 与四视图
- `05_assets/`：可复用资产候选
- `06_materials/`：材质研究
- `07_unity/`：Unity 场景配置与截图入口
- `vendor/`：第三方代码（git 忽略）

## 环境

- Unity 2022.3.27f1c1：`D:\software\unity\2022.3.27f1c1\Editor\Unity.exe`
- Blender 5.3.0：`D:\software\Steam\steamapps\common\Blender\blender.exe`
- Python：`ArtSource/R45R/env`（uv）；HF 缓存 `ArtSource/R45R/hf_cache`

## 评审点

R0 地貌解析 → R1 相机与空间 → R2 深度对照 → R4 白模 → R5 资产 → R6 材质 → R7 Unity → R8 验收。每阶段人工评审后继续。

## 进度

- R0 v2 小样（仅岛体外轮廓 + 沙滩）已交付：`ArtSource/R45Evidence/R0/v2/`，待人工评审；未进入 R1。
- v1 全图目测版保留在 `ArtSource/R45Evidence/R0/` 作对照。
