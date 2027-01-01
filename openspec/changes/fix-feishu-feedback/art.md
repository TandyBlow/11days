# 资源与绘制单（F01）

## 1. 复用资源清单（路径 + 来源 + 授权）

飞书 F01 要求「复用已有水彩资源，开工前列资源路径与授权来源，缺图时先给绘制单」。本轮不新增任何外部下载素材；全部沿用项目既有资产与任务输入包：

| 资源组 | Unity 路径 | 来源 / 授权 |
|---|---|---|
| 岛屿水彩与海面 | `Assets/Resources/IslandR52/island_r52_{plate,backdrop,mask}.png`、`Assets/Resources/Shaders/{R52IslandSea,OceanR22}.shader` | 项目既有正式原画与水彩着色器（Git 历史，R52 侧交付；项目内部美术资产） |
| 序章 CG / 眨眼 / 嘴型 | `Assets/Prologue/Resources/Prologue/cg01*.png`、`Assets/Prologue/Resources/Prologue/UI/*` | 项目既有正式原画（Git 历史；序章交付） |
| 主菜单 Waterline | `Assets/Waterline/Resources/Waterline/*`（背景、气泡、字体除外） | 项目既有 Waterline 素材（Git 历史） |
| 设置/拆除/烟尘 8 张 PNG | `Assets/Resources/R1241/UI/{settings_panel,settings_track,settings_knob,settings_primary,settings_secondary,ui_demolish,dust_cover,dust_base}.png` | 任务输入包 `G:\我的云端硬盘\11days-review\02_开发任务\R12.4.1_Feedback\R1241.zip` → `art/`；解包 `D:\others\TapTapGameJam\_r1241_pkg\R1241`，`SHA256SUMS.txt` 18/18；审计 `docs/r1241/art/asset_audit.json`；保留原 PNG，不覆盖原画 |
| R5 HUD / 图标 / 水彩 UI | `Assets/Resources/MobileUIR5/Sprites/*`（date、clock、coins、build、kira 等） | 项目既有（Git 历史，R5/R12 各轮生成或手绘资产） |
| 字体 | `Assets/MaoKenZhuYuanTi-MaokenZhuyuanTi-2.ttf`、`Assets/Waterline/Resources/Waterline/Fonts/NotoSerifCJKsc-Light.otf` | 项目既有；开源自带字体文件（随仓库分发） |
| 施工阶段图 | `Assets/Resources/R123/Construction/<bid>/0{1,2,3}.png`、`.../<bid>/v*_o*/0{1,2,3}.png`、`generic_s1..5.png`、`Assets/Resources/R123/construction_config.json` | 项目既有 R12.3 阶段图（Git 历史；水彩风格统一生成） |
| 建筑正式水彩 | `Assets/Resources/EconomyR3/watercolor_building_map.json` 映射的 prefab/sprite（R54/R56/R59/R60/R61 等） | 项目既有正式美术（Git 历史，各轮原画/生成） |
| 状态图标 | `Assets/Resources/R123/Status/*` | 项目既有（R12.3 生成） |
| 水体着色器 | `Assets/Resources/Shaders/R1237WaterFill.shader`、`R123Paving.shader`、`R1241CloudShadow.shader` | 项目内手写程序着色器（非外部美术） |
| 信用 / 授权记录 | `CREDITS.md`、`docs/r1241/02_素材与恢复.md` | 项目既有 |

## 2. 缺图与待美术（不交付占位图）

### 2.1 正式目录 8 个占位条目（基线遗留，F01「不用占位图交付」）

基线交付构建仍使用 `Assets/Prefabs/EconomyR3/Placeholder/R3Placeholder_<id>.prefab`（64×32 程序化菱形，PPU 226.27）渲染以下 8 个正式目录 id。本轮不删除、不改经济/占地、不新增占位图；作为遗留问题登记，已有重绘输入包（本地保留 `docs/cleanup-r1236/preserved/a_docs/D__others__TapTapGameJam__11days_U6_R11___r115/cloud/R11.5_建筑真实占地校准_20261225_0250/07_美术重绘输入包/90_缺失美术_无原画/<id>/`，含 `target_grid.png`、`spec.json`、`brief.md`；云盘同名 `R11.5_建筑真实占地校准_20261225_0250`）。绘制单要素：

| id | 名称 | 分类 | 占地 | 参考像素尺寸（至少） | 透明边 | 锚点 | 状态帧 | 验收示例 |
|---|---|---|---|---|---|---|---|---|
| `apartment` | 岛屿公寓 | 住宅 | 6×6 | 768×768（@128 px/cell 等距） | 四周 ≥12 px，底部留 8 px 接地 | 占地左下角（与 `BuildingInstance` 一致），底边与占地菱形底边贴合 | 施工 01–03（或对应阶段数）、建成、受损/倒塌（第十日） | 网格叠加图：占地 6×6 菱形内轮廓不出格，接地阴影在右下 |
| `orchard` | 果园 | 生产 | 6×6 | 768×768 | 同上 | 同上 | 施工 01–03、建成（挂果）、收获后 | 同上；树冠不遮相邻格超过 1/4 |
| `fishery` | 渔场 | 生产 | 6×4 | 512×768 | 同上 | 同上 | 施工 01–03、建成、水域邻接 | 同上；水面侧透明边可见，不压道路贴图 |
| `ranch` | 牧场 | 生产 | 8×6 | 768×1024 | 同上 | 同上 | 施工 01–03、建成 | 同上 |
| `well` | 水井 | 公共 | 2×2 | 256×256 | 同上 | 同上 | 施工 01–03、建成 | 同上；井口中心对准 2×2 中心 |
| `clinic` | 诊所 | 公共 | 6×6 | 768×768 | 同上 | 同上 | 施工 01–03、建成 | 同 apartment |
| `market` | 集市 | 公共 | 8×8 | 1024×1024 | 同上 | 同上 | 施工 01–03、建成 | 同上 |
| `clock_tower` | 钟楼 | 公共 | 4×4 | 512×768 | 同上 | 同上 | 施工 01–03、建成 | 同上；钟楼顶部不越出安全区 |

统一验收示例：同机位 2:1 等距网格叠加图（footprint 菱形 + pivot 点）与正常画面各 1 张，1280×720 与 1920×1080 各一档；透明度底 PNG；风格对照 `资产管理` 既有水彩建筑（暖纸色、手绘描边、水渍晕染）。

### 2.2 大楼施工第 4 / 第 5 阶段图（F07「大楼阶段更多，每段点击推进一次」）

现状：`Assets/Scripts/EconomyR3/ER3Data.cs` 与 `Assets/Resources/EconomyR3/r2_rec_config.json` 的 `manual.stage_area_rules` 为 `[[16,2],[24,3],[36,4],[1000000,5]]`（4/5 段建筑：6×6 garden_cabin/apartment/bakery/cafe 变体、8×4 row_house、8×6 coastal_restaurant、8×8 courtyard_house/villa），但 `Assets/Resources/R123/construction_config.json` 每个建筑/变体仅 3 张阶段图（`01/02/03`）。`R123ConstructionVisual.Set` 用 `Clamp(stage, 0, len-1)`，第 4/5 段复用 `03` 图。按「不调整经营节奏、不用占位图」原则，本轮保留 4/5 段逻辑，**补绘制单**：

- 用途：`R123/Construction/<bid>/04.png`（4 段建筑末段）与 `05.png`（5 段建筑第 4、5 段），供 `R123ConstructionVisual` 换图。
- 尺寸/风格：与同目录 `01–03.png` 同画布、同 PPU、同水彩描边（例：harbor_hut 627×627；cafe v0 887×442；row_house/garden_cabin 以各自 `03.png` 画布为准）。
- 透明边：与同目录 `01–03.png` 一致（四周透明，底部接地）。
- 锚点：沿用同目录 `03.png` 的 `anchor`（`construction_config.json` 中 `anchor:[x,y]`），不改变 `scale`。
- 状态帧：04＝主体完工仅剩收尾；05＝接近建成（最后一层修饰），进度单调递增，不得与 03/04 雷同。
- 验收示例：4 段建筑逐段截图（01→02→03→04）+ 5 段建筑（01→02→03→04→05）+ 同机位 03 vs 04 vs 05 对照；每次切图须被 0.6s 烟尘满遮挡（整栋覆盖）后显示新图。
- 涉及文件（缺图清单）：`row_house/04.png`、`garden_cabin/04.png`、`bakery/04.png`、`apartment/04.png`、`cafe/v0..v2_o0..o1/04.png`（6 个变体）、`coastal_restaurant/04,05.png`、`courtyard_house/04,05.png`、`villa/04,05.png`，并在 `construction_config.json` 各 entry 追加 sprite 与 `stages` 计数。若建筑实际面积落在其他档（以运行时 `b.build_stages` 为准），按同规则补对应张数。

### 2.3 其他待核美术项

- F19「下划线对齐或移除」：飞书附图不可读，无法确认指晨间播报还是左上 `date.png` 内波浪装饰；`docs/r1242` 记录待核，暂不改图（晨间播报已无下划线；左上日期牌仅修复与资源条重叠，见 README/PROGRESS）。
- F11「按钮热区与贴图吻合」：飞书附图不可读；本轮给出热区与 PNG alpha bbox 实测表，主按钮已吻合；静音/开关/滑块热区略大于贴图为既有触控设计，待评审决定是否收窄。
