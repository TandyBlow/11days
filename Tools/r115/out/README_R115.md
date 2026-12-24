# R11.5 建筑真实占地校准与修复 · 评审包

- 工程：`D:\others\TapTapGameJam\11days_U6_R11`（Unity 6000.3.31f1）
- Git 分支：`experiment/r11-player-experience`；本轮提交 `{{SHA}}`；基线 `f4ed91d0`（已推送 GitHub）
- 评审入口：本 README + 各目录内 `数据说明.md` / `R115_regression.md` / `R115_placeholder_audit.md` / `07_美术重绘输入包/索引.md`（全中文 Markdown；无额外 HTML）
- 本轮未进入 R12，未新建 worktree，未启动其他 Agent，未改逻辑占地/经济/存档结构。

## 一句话结论

建立了以**真实地面接地轮廓**（非整图宽度）为准的占地验收方法，重新标注 158 个独立资源、验证 144 个正式目录状态/258 条记录；工程侧修复 40 项、原始配置已通过 29 项；19 项原画比例/分辨率与逻辑占地冲突判 `needs_redraw`（含 R11.4 全部 7 项错判与优先 15 项），8 项正式目录仅有占位菱形判 `missing_art`；未做任何非等比拉伸/切主体/改投影，等待外部美术重绘与验收。

## 量化结果（与 `01_量化验收数据/summary.json` 一致）

| 项目 | 数量 |
|---|---:|
| 正式目录条目（普通 96 + NG+ 48） | 144 |
| 独立资源/朝向/外观变体（接地轮廓标注） | 158 |
| 审计 CSV 行（普通 158 + NG+ 100） | 258 |
| 修复前直接符合标准（`passed`，原始配置 s=1/无偏移） | 29 |
| R11.4 旧配置在新规则下通过（含 `harbor_hut`） | 30 |
| 按 R11.4 原宽松标准列出（其中 7 项错判） | 60 |
| 工程修复后通过（`fixed_and_passed`） | 40 |
| 仍需重绘（`needs_redraw`） | 19 |
| 需要调整逻辑占地（`needs_design_decision`，本轮未实施） | 0 |
| 无法可靠测量（`uncertain`） | 0 |
| 缺失正式美术（`missing_art`，占位菱形） | 8 |
| 废弃历史配置（`inactive_legacy`） | 0 |

独立资源状态：`passed 29 + fixed_and_passed 40 + needs_redraw 19 + missing_art 8 = 96` 普通目录项；按行（258）状态：`passed 34 / fixed_and_passed 125 / needs_redraw 90 / missing_art 9`。

### 优先 15 项比例冲突结果

| 资源 ID | 中文名 | 逻辑占地 | R11.4 判定 | R11.5 状态 | 主要问题（实测 vs 逻辑，朝向0） |
|---|---|---|---|---|---|
| `stone_house` | 石砌民居 | 4×6 | fit（错判） | `needs_redraw` | 实测 4.05×3.90，宽 +21.8% / 深 −21.8%，IoU 0.668 |
| `row_house` | 联排住宅 | 8×4 | fit | `needs_redraw` | 实测 4.02×4.02，宽 −33.3% / 深 +33.3%，IoU 0.545 |
| `fish_shop` | 鱼铺 | 4×6 | fit（错判） | `needs_redraw` | 实测 4.23×3.80，宽 +25.1% / 深 −25.1%，IoU 0.630（3 外观 × 2 朝向） |
| `pottery_shop` | 陶艺店 | 6×4 | fit（错判） | `needs_redraw` | 实测 4.02×4.02，宽 −20.0% / 深 +20.0%，IoU 0.690 |
| `coastal_restaurant` | 海滨餐厅 | 8×6 | fit（错判） | `needs_redraw` | 实测 4.02×4.02，宽 −14.3% / 深 +14.3%，IoU 0.764 |
| `bench` | 长椅 | 2×1 | pending_ratio | `needs_redraw` | 实测 2.78×1.06，宽 +13.5%，IoU 0.624；o1 中心偏移 0.394 |
| `r59_color_terrace` | 彩色联排屋 | 6×6 | fit（错判） | `needs_redraw` | 实测 6.06×3.96，宽 +20.9% / 深 −20.9%，IoU 0.678 |
| `r59_white_stone_cottage` | 白石小屋 | 4×6 | fit | `needs_redraw` | 实测 3.01×3.01，宽 +20.0% / 深 −20.0%，IoU 0.690 |
| `r60_clock_shop` | 钟表店 | 6×4 | fit（错判） | `needs_redraw` | 实测 3.88×4.13，宽 −23.0% / 深 +23.0%，IoU 0.654 |
| `r60_instrument_shop` | 乐器店 | 6×4 | fit（错判） | `needs_redraw` | 实测 4.01×3.99，宽 −19.7% / 深 +19.7%，IoU 0.693 |
| `r60_seafood_restaurant` | 海鲜餐厅 | 8×6 | fit（错判） | `needs_redraw` | 实测 6.01×6.00，宽 −14.2% / 深 +14.2%，IoU 0.764 |
| `cafe` | 咖啡馆 | 6×6 | pending_ratio | `needs_redraw` | 实测 3.97×4.07，零越界需放大 1.47×（>4/3 上限，分辨率 <75%），需按大尺寸重绘 |
| `r59_flower_vine_cabin` | 花藤木屋 | 6×6 | pending_ratio | `needs_redraw` | 实测 3.99×4.01，零越界需放大 1.49×（>4/3） |
| `r60_ice_cream` | 冰淇淋店 | 6×6 | pending_ratio | `needs_redraw` | 实测 3.11×2.94，零越界需放大 1.93×（>4/3）且深误差 −5.6% |
| `r60_dessert_house` | 甜品屋 | 6×6 | pending_ratio | `needs_redraw` | 实测 3.99×4.03，零越界需放大 1.49×（>4/3） |

另有 4 项同批 `needs_redraw`：`flower_shop`（实测 5.29×4.77 vs 4×4；零越界缩放 0.76× 时深误差 −9.8%）、`r60_wine_bar`（5.14×4.87 vs 6×6；零越界缩放 1.17× 时深误差 −5.2%，略超 5%）、`r60_flower_cart`（开放摊位 1.79×1.93 vs 2×2；零越界缩放 1.04× 时宽误差 −7.1%，IoU 0.852）、`r60_vegetable_stall`（开放摊位 2.07×1.87 vs 2×2；零越界缩放 0.97× 时深误差 −9.6%，IoU 0.803）。合计 19 项。

### 工程修复
- 配置：`Assets/Resources/R115/visual_fit.json`（96 项，schema 2），由 `Tools/r115/build_r115.py` 从 `R115_ground_annotations.json` 生成；运行时 `R114VisualFit` 读取 `R115/visual_fit`，按真实地面轮廓做**等比缩放 + 居中偏移**，并同步 `BoxCollider`/气泡位置与尺寸；Day10 Art03 帧共用同一变换。
- 40 项 `fixed_and_passed`：等比缩放 `s`（多数 0.60～0.97）使实测接地落地图占地且零越界，误差 ≤5%、中心偏移 ≤0.15、IoU ≥90%（开放摊位 ≥75%）；未修改任何美术文件。
- 29 项 `passed`：原始配置已满足，不改（`scale=1, dx=dy=0`）。
- 未做的禁止项：无非等比拉伸、无切主体/压扁、无改投影；未改逻辑占地/经济/造价/产出/道路规则/人口/解锁/存档结构；未用程序化占位替代缺少的正式美术。

## 验收方法与标准（详见 `01_量化验收数据/数据说明.md`）
- 读取 `Assets/Scenes/SampleScene.unity` 真实 `BuildManager`/`GridSystem` 参数（100×130、cell 0.2、45° 旋转、父级 Y 0.5 压缩、gridOrigin −4.10/−12.422），把原画贴图坐标换算到地图平面格坐标比较。
- 指标：宽度相对误差、深度相对误差、中心偏移（切比雪夫，格）、四侧越界（格）、IoU（精确多边形裁剪/面积）。验收线：宽/深 ≤5%、中心 ≤0.15 格、越界 ≤0.15 格（工程对建筑类按 0 越界执行以保证相邻重叠 0）、IoU ≥90%（建筑）；开放摊位 IoU ≥75%；树/灯/小件/围栏单独分类与规则。
- 相邻建筑渲染后地面重叠：`BuildSpecTests.AdjacentBuildings_RenderedGroundOverlapZero` 对 12+12 栋相邻建筑逐对多边形相交面积 <1e-4 平方格（实际 0）。
- 预览/落成、移动/旋转、存读档、正常/受损/倒塌首帧：均以“正式建筑实例化 → 完整视觉变换 → 读运行时 sprite/ppu/pivot/collider/世界坐标”的方式断言 ≤ 容差（详细断言见下文测试）。

## 目录索引

### `01_量化验收数据/`
`R115_footprint_audit.csv`（258 行，含证据图相对路径）、`R115_visual_fit.json`（96 项配置）、`R115_art_todo.csv`（27 项）、`summary.json`、`数据说明.md`。

### `02_接地轮廓标注/`
`R115_ground_annotations.json`（158 个独立资产的多边形/四方向边界/中心/依据/可信度/遮挡）、`标注方法摘要.md`。逐项可视化标注图在 `07_美术重绘输入包/` 各 `needs_redraw` 目录的 `ground_annotation.png` / `ground_annotation_o1.webp`。

### `03_修复前后对比/`
`实机全目录_修复后/`（R11.5 `r114_catalog` 208 个状态实机 WebP）、`全目录修复后_总览_*.webp`、`对比_*.webp` 与 `修复前后代表对比_总览.webp`（R11.4 旧构建左 vs R11.5 右，同机位 12 项代表）、`R115_catalog_shots.json`、`检查入口R11.5/`（截图与操作录像，窗口消息驱动）、`对比说明.md`。

### `04_真实城镇验证/`
`历史城镇_R8_R9_R10/`（R8 79 栋、R9 484 栋、R10 519 栋存档副本实机，`missingVisuals=0`，含 `R11.4_*` 修复前截图与报告）、`布局A-I/`（9 个布局截图+报告）、`布局A-I_总览.webp`、`流程与存读档/`（flow 18 项、reload 10 项含 R11.5 新增 3 项一致性断言）、`第十日/`（倒塌 3D 序列首帧/中段/末帧/废墟 + 正式战斗冒烟结果）、`验证说明.md`。

### `05_测试回归/`
`R115_regression.md`、EditMode 全量日志（518 通过/0 失败/2 跳过）、BuildSpec 单项日志（8/8 通过）、PlayMode 全量日志（379 通过/12 失败，与 R11.4 基线 12 项完全相同）、`scenarios_summary.json`（19 次场景运行）、`代码与提交.md`（分支/SHA/变更文件）。

### `06_占位建筑调查/`
`R115_placeholder_audit.md`（8 项逐项调查：解锁/菜单/建造/教程任务事件/历史存档/NG+/第十日/正式美术/替代/废弃）与 `占位实机_8项.webp`。

### `07_美术重绘输入包/`（R11.5 美术重绘输入包）
`索引.md` + `01_住宅/`、`02_商铺/`、`03_公共与装饰/`（均在 `07_美术重绘输入包/` 内）共 19 个 `needs_redraw` 子目录（每个含 `original.png`、`original_other_orientation.png`（如有）、`variants/`（r56 三外观其余原图）、`reference_ingame.webp`、`reference_grid.webp`、`ground_annotation.png`、`target_grid.png`（1200×1200 透明底等距目标网格，四角/锚点已标）、`target_overlay.png`、`spec.json`、`brief.md`，有 Day10 素材的另附受损/废墟/倒塌首帧参考 webp）+ `90_缺失美术_无原画/`（8 项目标网格+规格+简要需求，无原画）+ `风格参考/`（5 栋已验证建筑原画与实机）+ `比例参考/`（同格网并排对比）+ `day10_art_index.json`。画布 1200×1200、锚点 (600,1150)px 上原点、PPU 100、根缩放 0.2、`x=600+(u−v)*70.710678`、`y=1150−(u+v)*35.355339`；风格与美术方向保持不变。

## 测试与真实游戏验证摘要（详见 `05_测试回归/R115_regression.md`）
- **EditMode 全量**：518 通过 / 0 失败 / 2 跳过（共 520）；2 项跳过为既有 EconomyR3 fixture 回放（R11.4 相同）。
- **BuildSpecTests（恢复+新增，8 项全通过）**：恢复碰撞盒宽/高/水平中心/垂直中心四项断言；覆盖 144 正式目录项全部状态（动态枚举）、两地面方向、中心偏移、越界、IoU、朝向/换占地坐标转换、点击区域与中心、预览/落成一致性、移动旋转一致性、存读档视觉一致性、正常/受损/倒塌首帧一致性、相邻地面穿插为 0、4×4→5×5 错配 4×6 与 6×4 错配 6×6 反例、R11.4 旧配置 7 项错判拒绝；未跳过、未扩大容差、未写死 144×2。
- **PlayMode 全量**：379 通过 / 12 失败 / 0 跳过（391）；12 项失败与 R11.4 基线逐项一致（0 新增/0 消失），R11.1 道路与标签 5 项、R11.2 教程布局 4 项、R11.3 广场 2 项全部 Passed；R11.2/R11.3/FountainZone EditMode 5+4+8 项全 Passed。
- **Release Player（19 次运行，真实存档前后哈希一致）**：`r114_catalog` 4/0（208 镜头，172 个拟合精灵）；布局 A–I 全部 0 失败（G 布局 2 项，其余 3 项）；`r114_flow` 18/0；`r114_reload` 10/0（新增 collider 中心/PPU/视觉中心一致性 3 项）；历史城镇 R8/R9/R10 各 4/0（缺失可视 0）；Day10 倒塌展示 `r7_r8` 3 次均 35/0；Day10 战斗 `r7_battle formal_natural_full9` 12/0（victory / good / 好结局）。
- **`loaded=4 expect=1`**：R11.4 构建曾失败（34/1，loaded 4/2/3/4，evictions 32 起）；R11.5 构建 3/3 通过（35/0，1/2/3/4，evictions 35 起）；totalLoads 135、最终每序列仅 1 帧完全一致；根因为 `RunR8` 禁用控制器前 2.2 s 实时战斗预取 + `seqWanted` pin 的启动时序差异，与视觉资源缓存无关；断言未放宽。

## 试玩入口与操作（`Builds/Windows_Unity6/`，本地）
- `试玩R11.5全新存档.bat`（仅清空自己的 `R11.5试玩存档\R11.5试玩_全新存档`）、`试玩R11.5保留进度.bat`、`试玩R11.5高密度城镇.bat`（从 `R11.5试玩存档\seed_highdensity` 复制到自己的隔离目录）、`建筑占地检查R11.5.bat`（`-r115inspect -savedir R11.5试玩存档\R11.5试玩_建筑占地检查`）。正式存档与 R11.4 及之前试玩进度未被读写（所有场景实测哈希一致）。
- 检查入口按键：`G` 逻辑网格、`B` 接地轮廓标注、`O` 原画/修复切换、`R` 旋转、`V` 变体、`F` 拟合/原画、`Q/E` 缩放、`1–8` 分类、`Tab` 选择、`Esc` 退出；仅 `-r115inspect` 参数进入，正式入口不显示；信息框显示 ID/状态/规则/误差/IoU/可信度/依据。颜色：绿=目标占地、青=实测接地、红=越界、黄=缺失。

## 占位建筑 8 项
`apartment、orchard、fishery、ranch、well、clinic、market、clock_tower`：均可正常解锁（day 2–7）并进入正式目录/建造、历史 R8–R10 存档与第十日战斗在用，无正式美术（无被替代、非废弃）；`apartment` 另有 NG+ `apartment_True`。全部列为**高优先级美术待办**（`R115_art_todo.csv` 与 `07_美术重绘输入包/90_缺失美术_无原画/`）；本轮不删除、不自绘替代、不改逻辑占地。

## 已知问题与未测项
- 桌面锁屏：未做真实鼠标操作验收；`建筑占地检查R11.5.bat` 操作录像与截图由窗口消息/前台截图驱动，不等同真实鼠标验收；自动场景覆盖了目录/布局/城镇/流程/存读档/第十日。
- PlayMode 12 项既有失败（R11.4 前基线遗留，本轮未处理）：`R7Day10PlayTests.ArtLibrariesLoadInPlayMode`、`EconomyTests.BatchChips_RemovedFromHud`、`FinaleTests.Ending_BackdropIsIslandCapture_WithKiraBesideBody`、`FinaleTests.Ending_FallsBackToSolidColor_WhenCameraUnavailable`、`FinaleTests.Ending_ShowsDayOneMemoryBehindCurrentIsland`、`GameplayTests.HighPopulation_UnpreparedTown_ReachesBadEnding`、`GameplayTests.NewGamePlus_HeartPath_ReachesTrueEnding`、`GroundLayerTests.DoorstepPath_ConnectsConnectedHouseToRoad`、`GroundLayerTests.GroundLayers_ApronFollowsDemolishAndBuild`、`GroundLayerTests.GroundLayers_ResidenceHasEntranceApron`、`LightingTests.StreetLanterns_PlacedAlongRoads`、`Zenject.Tests.TestSceneContextEvents.TestScene`。
- 19 项 `needs_redraw` 保持逻辑占地与自然比例，当前合理拟合已记录在配置与 spec；8 项 `missing_art` 仍为占位菱形；重绘后需同步更新 Day10 受损/倒塌素材并重跑 `BuildSpecTests`。
- 部分测量依据为间接推断（`row_house、pottery_shop、coastal_restaurant、bench` 标 `confidence=medium`），详细依据见 `R115_ground_annotations.json`。
- Android 未构建。

## 复现方法
```powershell
cd D:\others\TapTapGameJam\11days_U6_R11
python Tools/r115/build_r115.py                       # 生成 out/* 与 Assets/Resources/R115/visual_fit.json
python Tools/r115/build_redraw_pkg.py --catalog _r115/runs/catalog
python Tools/r115/run_scenarios.py Tools/r115/scenarios_r115.json
```
- 数据由 `Tools/r115/build_r115.py` 从 `Assets/Resources/R115/visual_fit.json` + `Tools/r115/input/` + `Tools/r115/out/R115_ground_annotations.json` 可重复生成；EditMode 测试命令：`unity.exe command --project-path <P> test run -- --mode editor`。

## 本地未上传内容与位置（完整原始资料）
- 完整工程、Unity `Library/Temp/Logs`、Windows 构建 `Builds/Windows_Unity6/`（约 4.5 GB）留在本地。
- 原始截图 PNG：`_r115/runs/`（catalog 208×2、layouts 9×2、flow 15、reload 2、town 6、day10 17）；原始录像 `_r115/inspect/inspect_ops_raw.mp4`；标注中间图 `_r115/redraw/`；审计脚本与输入 `Tools/r115/`；检查存档 `_r115/saves/`、`_r115/inspect_save/`。
- 云盘只放筛选后的 WebP/PNG 证据与数据；原始美术 PNG（19 项原画+变体 59 张）与 1200×1200 目标网格模板 27 张按要求保留无损 PNG（属原始美术/模板，不计入普通评审预算）。

## 云盘交付与容量报告（实际统计，上传后填写）
- 交付路径：`G:\我的云端硬盘\11days-review\02_开发任务\R11.5_建筑真实占地校准_{{TS}}\`
- 文件数 / 总容量：{{STATS}}
- 历史版本：R11.4 评审包尚未经外部验收，本轮不退役（保留 `02_开发任务/R11.4_建筑占地与视觉对齐_20261224_2319/`）。
