# R45-B — 真实 3D 局部高原与海岸带

日期：2026-12-09。Unity 2022.3.27f1c1 + URP 14.0.11。实验工程 `_simshots/r45_urp3d`。B9 人工美术评审前不进入 C/D/E。

2026-12-09 更新：B9 评审与 C/D/E 暂停；本场景保留为渲染技术测试场景。新增 R45-R（概念图约束的岛屿地貌重建与可复用资产），见 `docs/tasks/r45r-plan.md`。

## 场景构成
- 地形：程序化径向高度场，36×36 单位，220×220 网格（约 9.7 万三角形），三套子网格材质（草/岩/沙）。
  - 高原顶 y≈2.6，海岸半径 7.2±1.7（角度噪声），前侧 ±60° 为沙滩坡，其余为陡崖；外侧 6 单位过渡到海床 y=−1.8。
  - 高度函数：低频起伏 + 高频细节 + 崖面噪声；三角形按坡度/高度/沙滩扇区分类。
- 建筑：主工程 `Assets/Resources/R40Npr/merged/` 的 4 个合并 prefab（bungalow / hut / shop / tower）+ 各自的 `*_paint.png`。用 `Tools/copy_r45_buildings.ps1` 复制到实验工程。
  - 高度归一化到 0.70 / 0.80 / 0.78 / 1.10 单位；底面按地形高度对齐。
  - **不要直接用 `Content/Buildings/*.fbx` 的零件层级**：每个零件带 270° X 轴旋转，直接实例化会散开；合并 prefab 的 mesh 才是组装好的形状。
- 植被：A5 的 Quaternius 树（5 棵，1.30–1.60 高）、Bush_Large（0.55）、Rock_1（0.55）。
- 水面：`R45/IslandWater`，环形解析水深（离岸越远越深），岸边泡沫、波纹法线、带状高光、菲涅尔；平面 300×300，y=0。
- 相机：正交，Euler(30, 45, 0)，全景点 target (0, 2.0, 0.5) size 6.2；近景 target (0.7, 2.95, 1.5) size 2.1。
- 光照：
  - Day：太阳 0.8、色 (1, 0.96, 0.88)、Euler(48, 22)；环境色 (0.38, 0.42, 0.48)。
  - Dusk：0.7、色 (1, 0.58, 0.38)、Euler(14, −62)；环境色 (0.28, 0.24, 0.28)。
  - Night：0.25、色 (0.42, 0.52, 0.85)、Euler(40, 25)；环境色 (0.10, 0.12, 0.17)。
- 对照光照：`R45/CyaniluxLit`（A0b 移植）本轮扩展了 `_BaseMap`、`_Cutoff` 和 alpha clip；默认白色贴图时 A0b 行为不变。band 0.20/0.45，shadow floor 0.35。

## 证据
- `b_<day|dusk|night>_<lit|custom>_<full|close>.png`：12 张，同一场景/相机，只换光照与材质。
- `b_debug_ground.png`：地形子网格材质调试（草=绿，岩=红，沙=蓝），用于确认分类。
- 法线三选一（近景同机位，day lit）：
  - `b_norm_mesh.png`：仅网格法线。
  - `b_norm_baked.png`：从细节高度函数烘焙的切线空间法线（1024²，覆盖 [-8,8]²）。
  - `b_norm_detail.png`：可平铺细节法线（512²），tiling 1，`_BumpScale` 1.2。
  - 采样均值差：mesh↔baked 11.03/255，mesh↔detail 25.81/255（同一 16px 网格采样）。
- 地表细节三路（近景同机位）：
  - `b_surf_existing.png`：直接使用 `island_color.png` 作为地面底色。均值 17,22,9 —— 该图是全岛剪影 atlas，岛外为透明/黑，铺到地面后大面积变黑；**不能直接当可平铺地表贴图**。
  - `b_surf_local.png`：本地烘焙 1024² 地表反照率（按高度/坡度/沙滩分类着色 + 噪声）。均值 164,159,115；该近景落在偏岩/沙的坡面上。
  - `b_surf_layered.png`：A0a 分层材质（`A0a.mat`），在地形网格上现烘焙 UV2 (edge,cavity)/UV3 (ao) 顶点遮罩。均值 171,170,100；与 A0a 的苔藓/边缘语义一致。
  - 均值差：existing↔local 119.08，existing↔layered 143.0，local↔layered 43.9。
- `params.json`：地形、相机、光照参数。

## 评审补充（R45 review）
- 地表三方案全景：`b_surf_existing_full.png`、`b_surf_local_full.png`、`b_surf_layered_full.png`。
- 岩壁法线三方案：`b_norm_rock_mesh.png`、`b_norm_rock_baked.png`、`b_norm_rock_detail.png`。
- 沙滩宽度对照：`b_beach_wide_full.png`（BeachMaxW 3.8）、`b_beach_narrow_full.png`（2.2）。
- 视频：`zoom.mp4`（60 帧）、`daycycle.mp4`（72 帧），1280×720 / 24 fps；帧序列在 `_simshots/r45_urp3d/ReviewFrames/`，不进 git。
- 复现：`-executeMethod R45BScene.Review`（额外输出上述图与帧）。

## 关键发现
- B2 岛是 2.5D 浮雕，不能直接当真实地形；本轮用程序化高度场替代，四栋建筑与树都落在真实 3D 地面上。
- 建筑绘制贴图按 R40 相机投影烘焙；当前相机 Euler(30,45) 下四栋都能读出原画的门窗/屋顶/条纹棚，说明视角匹配。贴图仍然是视角相关的。
- **批量截图的一个坑**：`Camera.Render()` 后立刻 `ReadPixels` 在本环境会读到上一张画面（尺寸/材质/时间全部错位）。在 `Save` 前 `GL.Flush()` 后恢复正常；早期失败图已全部覆盖。复现时不要删掉 flush。
- 自定义光照整体比 URP Lit 亮（day full 均值 145,164,135 vs 118,136,117），层次更平；建筑绘制贴图在自定义 pass 下更接近原画，但地面失去 URP Lit 的明暗层次。
- 夜景 URP Lit 均值 39,62,74，自定义 49,72,84；两者都还能读出岛形，但没有窗光/月光补光。

## 限制
- 地形颜色/噪声是程序化的，不是手绘；没有纸纹/水彩层，属于 B 阶段块面。
- 水面是解析环形水深，不读取真实海床/深度纹理；没有反射/折射/焦散。
- 建筑玻璃用平色高光材质，没有移植 R41 的 `R40NprGlass`；窗户没有夜间发光。
- 没有性能数据；没有保存场景，每次由 `R45BScene` 重建。
- 沙滩扇区偏大，岛的整体轮廓比概念图更“沙蛋糕”；这是下一轮参数调整项。

## 复现
```bat
:: 先从主工程复制合并建筑与网格（主工程只读，不改动）
powershell -File Tools\copy_r45_buildings.ps1
:: 时间/光照对照
Unity.exe -batchmode -quit -projectPath _simshots\r45_urp3d -executeMethod R45BScene.Run -logFile _simshots\r45_urp3d\Logs\b_run.log
:: 法线与地表三路
Unity.exe -batchmode -quit -projectPath _simshots\r45_urp3d -executeMethod R45BScene.Variants -logFile _simshots\r45_urp3d\Logs\b_var.log
```
输出：`ArtSource/R45Evidence/B/`。`b_debug_ground` 在 `Run` 末尾追加。

## 文件
- 场景/捕获：`Assets/R45/Editor/R45BScene.cs`
- 水面：`Assets/R45/Shaders/R45IslandWater.shader`
- 自定义光照：`Assets/R45/Shaders/R45CyaniluxLit.shader`（扩展 base map/alpha clip）
- 建筑合并资源：`Assets/R45/Content/Buildings/Merged/`（本地，未进 git）
- 辅助脚本：`Tools/copy_r45_buildings.ps1`
