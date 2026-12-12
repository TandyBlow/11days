# R47：水彩第二轮与未处理美术改善

2026-12-12。R46 评审后的两条独立实验线：WaterColorFilter 参数与处理范围；未处理场景的材质/光影/配景。两者不混合。

## 水彩第二轮（不改算法）

| 参数 | R46 默认 | R47 |
| --- | --- | --- |
| toon warm / cool | (0.653,0.607,0.471) / (0,0.306,0.682) | (1.00,0.97,0.92) / (0.86,0.88,0.92) |
| toon power | 1.5 | 1.0 |
| edge size / power | 3 / 5 | 1 / 1.6 |
| wobb power | 5 | 2 |
| paper Turbulence | 0.5 / 1 | 0.5 / 0.30 |
| paper Shiroishi | 1.5 / 2 | 1.5 / 0.40 |

- `IslandStageWcSoft`：单相机，全场景弱化。
- `IslandStageWcTerrain`：地形与浅海在 8 层，由带 Toon 的前景相机渲染；建筑由第二个相机以原始材质渲染，直接叠加。
- `IslandStageWcBuildings`：在上一模式基础上，建筑层渲染到透明缓冲，只走纸纹 pass（0.30）后按预乘 alpha 合成。
- 实现代码：`StageComposite`、`CameraSync`、`PaperWash`、`Resources/Composite.shader`；WaterColorFilter 原代码未改。

## 浅海多边形排查

同一环视机位隐藏 `Tide` 后，水下基座的大三角形直接可见；结论：色块来自低面数水下基座在纸纹/色调 pass 下的明度差，经半透明浅水透出，并非 Tide 深度算法。对照图 `compare/water_diagnosis.png`。未在本轮修改；`ShallowsArt` 把最低不透明度提到 0.80 作为对照。

## 未处理美术改善

`IslandStageArt`（不含任何水彩后期）：

- `GouacheArt`：低频草地斑块（`_Broad`）与岩层明暗（`_Rock`）。
- `ShallowsArt`：浅水灰绿、深水压暗、泡沫降白、最低不透明度 0.80。
- 37 块接触阴影贴片（Radial, 排序 −1000）。
- 太阳 0.77→0.88、色彩更暖；环境色微调。
- 植被分布未改（需 Blender 重导出）。

## 验证

- 主工程 7 个场景（R46 三 + R47 四）全部 GUID 引用可解析，缺失 0。
- 每个场景在隔离工程（同一资源 GUID）完成构建、校验与截图；未触碰打开的编辑器。
- 构建/截图命令：`WatercolorStage.BuildSoft|BuildTerrain|BuildBuildings`、`ArtStage.Build`；采集 `PreviewBatch.RunWcSoft|RunWcTerrain|RunWcBuildings|RunWcDry|RunArt`。

## 交付位置

- 本地：`ArtReview_R47/`（images 25、compare 6、reference 2）。
- 云盘：`11days-review/round47/`。
- 页面：`index.html`（媒体在本地 `media/`，已 gitignore）。
