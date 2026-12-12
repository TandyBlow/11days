# R46：Strata 实验场景的三组实时渲染对照

2026-12-12。把 Strata 岛屿作为主美术实验场景，加入正式游戏现有资产，分别应用 WaterColorFilter 与 CIPR，保留未处理对照。本轮只交付画面与证据，不作风格取舍。

## 场景

- `Assets/StrataShowcase/IslandStage.unity`：Strata 地形 + 正式游戏资产 98 项。
  - 初始布局 48 项来自 `Footprints.csv`（正式游戏第一天的真实内容，含道路环、喷泉、农田、三棵树、四栋民居）。
  - 扩建 50 项在 `VillageSet.csv` 中手工排布（商店 6 种、民居 5 种、农田 3 块、树 6 棵、海洋之心、瞭望塔），全部落在可建设格上，不写回地形。
  - 摆放规则：世界锚点（左下角）、`Euler(30,0,0)`、0.93 缩放、`sortingOrder = -round(dot(up, anchor)*100)`，与正式游戏一致；拆除碰撞体、交互气泡与非渲染组件。
- `IslandStageWatercolor.unity`：复制自前者，相机添加 `Toon`（WaterColorFilter）。
- `IslandStageInk.unity`：复制自前者，岛屿 46 个渲染器换成 CIPR 派生材质。
- 机位：Concept（正交 18.234）、Town（正交 3.4，新增，框住整座村庄）、Orbit（透视 FOV44）。

## 验证

- 31 个 MeshCollider，216,159 三角面。
- 5065 个可建设格全部命中 `Terrace`，高度 0.743589–0.7618559，坏采样 0。
- 三组使用同一场景内容、同一相机状态（日志行 `SNAP <key> ...`）。

## 复现

```powershell
# 构建场景（在隔离工程或主工程内均可）
Unity.exe -batchmode -projectPath <project> -executeMethod ElevenDays.Strata.StageLayout.Build -quit
Unity.exe -batchmode -projectPath <project> -executeMethod ElevenDays.Strata.WatercolorStage.Build -quit
Unity.exe -batchmode -projectPath <project> -executeMethod ElevenDays.Strata.InkStage.Build -quit

# 静帧与视频
Unity.exe -batchmode -projectPath <project> -executeMethod PreviewBatch.RunStage
Unity.exe -batchmode -projectPath <project> -executeMethod PreviewBatch.RunWatercolor
Unity.exe -batchmode -projectPath <project> -executeMethod PreviewBatch.RunInk
Unity.exe -batchmode -projectPath <project> -executeMethod PreviewBatch.RunMovie -strataMovie stage|wc|ink
```

## 来源与许可

- WaterColorFilter：`jp.nobnak.water_color_filter` 1.0.0，MIT。仅替换 Unity.Mathematics 类型；参数为仓库 ModelTest 默认值。贴图仅本地实验用。
- CIPR：`3D_ChineseInkPaintingStyleRendering`（sacshadow），MIT。
  - 派生 `CIPR_01_Island.shader` 的改动：顶点色乘色、`LinearToGammaSpace`、混合因子 `saturate`、颜色通道 `Cull Off`、轮廓宽度 0.45/0.25、PSD 贴图转 PNG 显式绑定。
  - 只作用于岛屿网格；海水、天空、精灵保持未处理。

## 结果

- 静帧 15 张、三联对照 5 张、环视视频 3 段 + 三联 1 段，位于本地 `ArtReview_R46/`，并同步至 Drive `11days-review/round46/`。
- `media/` 为本地证据（已 gitignore）；页面 `index.html` 指向该目录。
