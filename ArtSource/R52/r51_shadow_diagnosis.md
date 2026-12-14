# R51 建筑阴影与"平房下方深色菱形"诊断（commit c80b8c4，只读审计）

审计产物：`_simshots/r52/audit/`（`r51_buildings.json`、`sprite_metrics.json`、`shadow_exposure.json`、`shadow_screen_verification.json`、`shadow_overlay/`、`sprites/`）。本文件所有结论均由源码 + 实际截图裁切/逐像素采样得到，未改动任何受控文件。

## 1. 现象（截图实证）

- `_simshots/town/accept/layouts/single_Resident_01.png`（平房，grid (22,60)，相机 ortho=1.41，中心 (0.52,0.91)，255.3 px/world）：房屋 4×4 底座菱形的下顶点（锚点）投影在屏幕 (640.6, 586.5)。房屋底座前沿以下、从屏幕 y≈596 到 y≈635 出现一块深棕橄榄色菱形（屏幕宽约 180 px、高约 69 px，实测填充色 ≈ RGB(90,73,52)，亮度 ≈ 75；周围草地 ≈ RGB(145,144,76)，亮度 ≈ 133，Δ亮度 ≈ −58）。沿 x=641 的竖直剖面：y=590 亮度 152（花盆/底座边）→ y=596 亮度 51 → y=600..632 亮度 66–80 → y=636 亮度 129（草地）。暗块下边界 y≈635 与下文 EntranceApron 下顶点预测值 y=632.7 吻合（`shadow_screen_verification.json`）。
- `single_Resident_02/03/04/05/06`、`single_Commercial_01/02/03/04/05/06`：同一位置均有同款深色菱形（见 `shadow_overlay/single_*_raw.jpg` 与 `_ov.jpg` 叠加，红框=EntranceApron，实测与暗块重合）。
- `coastal_residential.png`、`high_density_mixed.png`：每栋住宅/商铺前角下方均露出该菱形（`shadow_overlay/coastal_residential_ov.jpg`、`high_density_mixed_ov.jpg` 中红框与暗块一一对应）。
- `sheet_singles.jpg` / `single_FarmLand_01.png`：农田**没有**这种硬边深色菱形，只在种植箱前沿外有窄软影（无 EntranceApron）；装饰（树/喷泉/瞭望塔/海洋之心）与道路无此问题。

## 2. 根因（精确到渲染器、偏移与缩放）

R51 的 18 个 `Town_*.prefab` 根节点 `localScale=(0.2,0.2,1)`、无旋转，由 `BuildManager.PlaceBuildingInternal` 以 `grid.GetWorldPosition(x,y)`（足迹菱形**下顶点**）为世界位置实例化；`Sprite_*_01.png` 画布 1200×1200、PPU 100、pivot (0.5, 0.041667)=像素 (600,1150) 即锚点，实际 500 px/world；4×4 足迹菱形宽 565.7 px=5.657 prefab-local 单位=1.1314 world。

`BuildingInstance.Initialize` → `GroundShadow.Attach(this, type, width, height)`：跳过 Road 与 Decoration（GroundShadow.cs L44–46），**其余 12 栋住宅+商铺与 FarmLand_01 全部挂载**。`footprintWidth=(w+h)*0.7071=5.65685` local（= 4×4 足迹宽，正确）。`RefreshShape()` 在根节点本地空间生成 4 个子 SpriteRenderer（均 `sortingLayer=Building`，order 均小于任何建筑/道路的 IsometricSorter order，因此在**所有建筑精灵之下**绘制；子对象先画、根 SpriteRenderer 后画，故凡未被精灵不透明像素盖住的阴影部分都会露出）：

| 子渲染器 | 本地中心 (x,y) | 本地尺寸 (宽×高) | order | 颜色/alpha | 4×4 时相对锚点的覆盖（本地单位 / 精灵像素） | 问题 |
|---|---|---|---|---|---|---|
| **EntranceApron**（住宅/商铺） | (0, **−0.04W**) | 0.62W × 0.24W（半高 0.12W） | −1003 | (0.42,0.33,0.22), **α=0.85**，菱形贴图+斑驳纹理 | y ∈ [−0.16W, +0.08W] → 精灵像素 y 1104.7..**1240.5**（锚点 1150 以下 90.5 px）；x 424.6..775.4（宽 350.7 px） | **主因**：一个 α0.85 的深棕菱形，中心在锚点下方 0.04W，大半（70–77%）落在足迹下顶点之外、且 R51 精灵无烘焙地面影子，必然以硬边深色菱形露出 |
| **GroundShadow**（软投影椭圆） | (0.04W, **0.15W**) | 1.05W × 0.46W | −1000 | (0.30,0.27,0.21), α=0.26 | 中心比足迹中心 (0, 0.25W) **低 0.10W**（0.566 local=0.113 world），右偏 0.04W；底部到本地 y=−0.08W（精灵像素 y=1195.3，锚点下 45.3 px） | 与足迹/接触环错位 0.10W；底部探出足迹 0.08W（single_Resident_01 中屏幕下方 23.1 px、右 11.6 px），把暗块向右下方加重 |
| **ContactShadow**（深色环） | (0, 0.25W) | W × 0.5W，贴图 d=\|dx\|+\|dy\| 在 0.78..1.22 之间为暗带 | −999（最上层阴影） | (0.10,0.09,0.07), α=0.50 | 向外超出足迹 0.22×半宽：底部到精灵像素 y=1181.1（锚点下 31.1 px=0.055W），左右各探出 0.11W | 硬边 2:1 菱形暗环；探出足迹前沿约 16 px（single 屏幕），且盖在软投影与 apron 之上 |
| GroundPatch（地表过渡菱形） | (0, 0.25W) | W × 0.5W | −1002 | 住宅 (0.45,0.36,0.24) α0.42；商业 (0.52,0.50,0.45) α0.40 | 与 4×4 足迹完全重合（y 精灵像素 867.2..1150） | 本身对齐；仅当精灵底座未铺满足迹时露出（Resident_02 露 33.6%，Resident_04 露 14.1%，其余 0–3.8%） |

其它相关运行时件（非本次暗菱形主因，但同区域叠加）：

- `DoorstepPaths`：住宅/商铺在锚点处向下铺 0.24×0.45 world 石径残段（order −1001，位于 apron/patch 之上、GroundShadow/ContactShadow 之下，会被暗影盖住）；R51 单栋验收截图采样 x=641,y=640..700 为草地，路径未显示（刷新定时/流程原因）。
- `RoadShoulder`：2×2 路砖下铺 4×4 土床（order −1004），中心在本地 y=0.707（=2×2 路砖中心），几何正确。颜色 (0.45,0.36,0.24) α0.42 与 GroundPatch 同色系。

**为什么集中打中 R51 精灵**：R51 精灵全部是透明底 Cycles 抠图（无地面、无投影烘焙；`art/manifest.json` 注 "groundPlane: none in sprite render"；R51 脚本也无 shadow catcher）。多数 4×4 精灵底座/石台对齐足迹（d≤0.98 不透明覆盖 Resident_01/03、Commercial_02/06 =100%，其余商铺 97.7–99.9%），所以 GroundPatch 被盖住；但 **EntranceApron 位于足迹之外**（锚点以下），任何精灵都盖不住。Resident_01 的 4×4 菱形底台完全对齐足迹（ring 0.95–1.0 覆盖 100%，视觉底座菱形=565.7 px 期望值），所以其下方那块的形状完全由 EntranceApron 决定，并被 GroundShadow 椭圆（右下偏）与 ContactShadow 外沿加重。

## 3. 受影响建筑清单（全部 18 项）

| 资产 | 是否有运行时阴影 | EntranceApron 暴露%（自身面积 / 锚点以下） | GroundShadow 椭圆暴露% | Contact 环暴露% | GroundPatch 暴露% | 截图观感 |
|---|---|---|---|---|---|---|
| Resident_01 平房 | 4 件 | 81.7 / 73.7 | 40.5 | 39.4 | 0.0 | 明显深色菱形 |
| Resident_02 高脚屋 | 4 件 | 94.0 / 77.3 | 65.4 | 65.4 | 33.6 | 深色菱形 + 腿间露出 GroundPatch |
| Resident_03 石头房 | 4 件 | 77.3 / 71.8 | 37.7 | 35.6 | 0.0 | 明显深色菱形 |
| Resident_04 塔楼 | 4 件 | 97.5 / 77.3 | 53.1 | 61.7 | 14.1 | 底座窄（bbox 仅 0.88×足迹），菱形几乎完全外露 |
| Resident_05 合院 | 4 件 | 92.4 / 77.3 | 46.4 | 56.8 | 3.8 | 明显深色菱形 |
| Resident_06 大豪斯 | 4 件 | 90.4 / 77.3 | 36.5 | 39.5 | 1.0 | 深色菱形（台阶下） |
| Commercial_01 路边摊 | 4 件 | 92.3 / 77.3 | 46.3 | 58.6 | 3.7 | 明显深色菱形 |
| Commercial_02 小店 | 4 件 | 84.5 / 74.3 | 42.2 | 44.7 | 0.0 | 明显深色菱形 |
| Commercial_03 中店 | 4 件 | 87.3 / 77.3 | 41.4 | 42.0 | 0.9 | 深色菱形 |
| Commercial_04 鱼店 | 4 件 | 92.2 / 77.3 | 40.5 | 39.8 | 2.5 | 深色菱形 |
| Commercial_05 陶罐店 | 4 件 | 89.4 / 77.3 | 40.3 | 40.0 | 0.5 | 深色菱形 |
| Commercial_06 大店 | 4 件 | 74.0 / 70.3 | 29.2 | 14.9 | 0.0 | 深色菱形 |
| FarmLand_01 农田 | 3 件（无 apron） | — | 47.0 | 56.5 | 4.7 | 仅前沿窄软影，无硬菱形 |
| Decoration_01 树 | 无（跳过） | — | — | — | — | 无 |
| Decoration_02 喷泉 | 无（跳过） | — | — | — | — | 无（精灵自带 8×8 铺装） |
| Decoration_03 海洋之心 | 无（跳过） | — | — | — | — | 无（精灵自带 8×8 铺装） |
| Decoration_04 瞭望塔 | 无（跳过） | — | — | — | — | 无（order 仍受 externalOffset=10 影响） |
| Road_01 路 | 无（跳过；有 RoadShoulder） | — | — | — | — | 4×4 土床，几何居中 |

注：暴露% = 精灵 alpha≤8 的像素占该形状面积比例（`shadow_exposure.json`，按 `shadow_exposure.py` 的本地坐标掩膜计算；4×4 apron 面积 23,806 精灵 px²，椭圆 12.14 local²，接触环 7.04 local²，patch 8.0 local²）。Resident_01 的 GroundPatch 暴露 0% 说明其 PNG 的底台确实铺满整个 4×4 足迹菱形。

## 4. 对 R52 的具体修复建议

**首选（与新水彩精灵生产流程一致）**：R52 新精灵在统一正交相机下**把柔和接地影/接触影烘焙进资产**（软椭圆 α≤0.22–0.28、只比底座宽 2–6%、无硬边菱形；或独立"shadow"层由 `BuildingData` 配置），运行时对 R52 精灵**不挂 GroundShadow**。落地方式：给 `BuildingData` 加枚举 `shadowMode = Baked | Runtime | None`（或直接按 prefab 标记/新资产目录判断），`GroundShadow.Attach` 在 `Baked/None` 时直接 return；把目前写死的"住宅/商业=四件套、农田=三件套"改成数据驱动。建筑主体、附属装饰、接地阴影、实际占地按阶段四分开管理（同一 4×4 锚点、同一 2:1 轴）。

**若 R52 仍要保留一套运行时程序阴影（例如给旧精灵兜底或做日夜变化）**，最小几何修正（都在 `GroundShadow.cs`）：

1. `EntranceApron`：删除，或不越出足迹——中心放到 (0, **+0.12W**)、尺寸 0.62W × 0.24W（y ∈ [0, +0.24W]，只在足迹内、门前），α 从 0.85 降到 ≤0.35；`Place(apronRenderer, width*0.62f, width*0.24f, 0f, width*0.12f)`。
2. `GroundShadow` 椭圆：中心从 0.15W 改回 **0.25W**（与足迹同心，或最多 0.21W），尺寸改 0.92W × 0.42W（底部=0.25W−0.21W=+0.04W>0，右缘 0.04W+0.46W=0.50W，不再探出足迹下/右顶点）：`Place(groundRenderer, width*0.92f, width*0.42f, 0f, width*0.25f)`。
3. `ContactShadow`：贴图只保留足迹**内侧**（`band = Mathf.Max(0f, 1f - d)`，d∈0.78..1 衰减到 1，不再用 `|d-1|` 形成外环），`Place` 尺寸保持 W×0.5W、中心 0.25W；α 0.50→≤0.28，避免菱形暗环外露。
4. `GroundPatch`：对底台已铺满足迹的精灵（R51 多数）本就被完全遮挡，可直接不生成；若保留，α≤0.25 且不要用高对比硬菱形。
5. 排序：`GroundShadow` 子件（目前 −1003..−999）低于所有建筑（IsometricSorter ≥ −710），路径 −1001 夹在中间；R52 若烘焙阴影，把阴影并入精灵或固定在地面层（低于道路/建筑地基），并把 `DoorstepPaths` 调成高于阴影或并入道路系统。

**验收探针**：修复后重跑 `single_Resident_01`（ortho 1.41，相机同 shotlist），在足迹下顶点以下、精灵 alpha=0 区域不应再出现亮度 <100 的成块暗像素；`audit/verify_shadow_screen.py` 已实现该屏幕空间预测/采样，可直接复用。
