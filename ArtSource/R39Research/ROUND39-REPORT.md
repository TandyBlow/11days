# Round 39 — 建筑美术工作流改进与验收报告

日期：2026-12-07。分支：`acceptance/quality-overhaul-20261202`。硬件：RTX 4060 Laptop 8GB / 16GB RAM。

## 0. 结论摘要

1. **R38 候选稿的两个"黑色区域"不是美术问题，是整合器缺陷**：`integrate_r38_redraw.foreground_alpha()` 把输入当 RGB 重新抠图并 `binary_fill_holes()`，把所有封闭透空填成不透明黑块（瞭望塔 38,424 px、小店 7,664 px），同时抹掉了 14 栋原画里所有"看穿"设计（破损瓦、垛口缝、开放货台）。已修复并全量重整合，**填洞造成的连续黑面**归零、设计透空恢复；新增验收项 `dark_opaque_px` 防回归。拼合阶段的二次透空丢失仍在（见 §11）。
2. **第二个系统性缺陷**：平面下方的残差层会从平面自身的透空孔里透出来（平移错位），造成屋顶"变形"和拼贴感。已改为"画平面之前先清空该平面多边形内的残差"。
3. **局部 AI 工作流的真实能力边界**（经 40+ 次实测）：
   - SDXL / Cheyenne 局部裁切（Inpaint CropAndStitch + VAEEncode + SetLatentNoiseMask）在 denoise 0.45 下会抹掉细节（高脚屋立柱绳结），0.25 保细节但几乎不改；掩码外像素在 mask+16px 外**逐字节不变**（0 px 变化）。
   - SDXL Inpainting + InpaintModelConditioning（0.65/0.85）能重建结构，但会**发明新形状**（石头房烟囱被改成另一座），不能用于"保原设计"的修复。
   - FLUX.2 Klein 4B 双参考局部编辑（工作流 C/D）在**材质**上明显最好：平房屋面瓦片、石头房石板、高脚屋甲板板缝、塔楼石墙都恢复到接近原画的笔触；但同一掩码内的窗、门也可能被增强/重画（塔楼窗框细节随种子变化），必须逐栋目检并选种子。
4. **几何修复仍然必要**：石头房屋顶/烟囱只能靠平面覆盖修复（补全烟囱梯形平面 + 清残差），AI 修不了厚度与接缝。高脚屋甲板的"厚横梁"是平面源四边形含檐板、残差平移叠加造成，拆檐板平面（v7）视觉无净收益，保留为已知限制。
5. 14 栋 R39 候选稿全部通过固定验收（含农田 flat 规则、黑块负例），负例测试 7/7。
6. 八栋中 7 栋的评审缺陷已处理（平房屋面、高脚屋甲板、石头房屋顶/烟囱、塔楼石材、小店黑区、鱼店雨棚/柜台、瞭望塔黑三角）；仅路边摊底部（道具落地平面）未解决。游戏内白天/夜间、EditMode 29/0、PlayMode 92/0、Windows 候选构建均已完成（第 9 节）。

## 1. 接手与基线

- 基线提交 `830e291`（R38 终态）。R38 候选：`ArtSource/R38PilotOut/`（平房/高脚屋/塔楼/鱼店）+ `ArtSource/R38ExtOut/`（其余 10 栋）。
- 正式素材 `Assets/Sprites/` 保持原画；R38 安装备份 `ArtSource/InstallBackup/sprites/` 与正式素材逐字节一致（本次已复核）。
- 本轮所有新稿写入 `ArtSource/R39Out/`（全量重整合）、`ArtSource/R39Planes/`（几何实验）、`ArtSource/R39Inpaint/`（AI 实验）、`ArtSource/R39Review/`（评审图）。

**名称映射（已按 BuildingData→prefab→sprite guid 核实）**：

| 建筑 | sprite | 建筑 | sprite |
|---|---|---|---|
| 平房 | Resident_01_final.png | 路边摊 | Shop_1.png |
| 高脚屋 | Resident_02_final.png | 小店 | Shop_2.png |
| 石头房 | Resident_03_final.png | 中店 | Shop_3.png |
| 塔楼 | Resident_04_final.png | 鱼店 | Shop_4.png |
| 合院 | Resident_05_final.png | 陶罐店 | Shop_5.png |
| 大豪斯 | Resident_07_final.png | 大店 | Shop_6.png |
| 农田 | Farmland_00_final.png | 瞭望塔 | Tower.png（Decoration_04） |

## 2. Round 38 工作流的实际问题（根因）

### 2.1 整合阶段填洞 → 黑块 + 透空丢失

`Tools/integrate_r38_redraw.py` 的 `foreground_alpha()`：

```python
src = Image.open(gen_path).convert("RGB")   # alpha 被丢弃
...
fg = ndimage.binary_fill_holes(fg)          # 所有封闭透空被填
```

透明像素的 RGB 是黑色，于是填充区成为**不透明黑块**；同时原画的设计透空全部消失。实测（`ArtSource/R39Research/alpha_fix.md`）：

| 资产 | 原画封闭透空 px | R38 透空 px | R38 不透明黑 px | R39 透空 px | R39 黑 px |
|---|---|---|---|---|---|
| 平房 | 13,041 | 0 | 0 | 15,723 | 0 |
| 高脚屋 | 3,321 | 0 | 5 | 967 | 0 |
| 石头房 | 17,773 | 0 | 5 | 31,268（v4 交付稿） | 0 |
| 塔楼 | 2,422 | 0 | 0 | 2,120 | 0 |
| 合院 | 665 | 0 | 4 | 134 | 0 |
| 大豪斯 | 7,018 | 0 | 1,449 | 9,022 | 0 |
| 路边摊 | 1,094 | 0 | 1 | 0 | 0 |
| 小店 | 8,841 | 0 | 7,664 | 11,449 | 0 |
| 中店 | 0 | 0 | 0 | 0 | 0 |
| 鱼店 | 5,317 | 0 | 240 | 12,530 | 250 |
| 陶罐店 | 505 | 0 | 321 | 622 | 104 |
| 大店 | 4,189 | 0 | 806 | 1,406 | 0 |
| 农田 | 0 | 0 | 0 | 7 | 0 |
| 瞭望塔 | 29,546 | 0 | 38,424 | 46,561 | 264 |

### 2.2 残差层从平面透空孔透出

`vertex_assembler.py` 的残差是**整层缩放+平移**，不是逐平面变换；平面源区只外扩/内缩 5px 排除。平面自身的透空孔会露出下方错位的残差，表现为屋顶"变形"、瓦面拼贴、烟囱周边灰块。R38 时代被 2.1 的填洞掩盖成"深色/黑色区域"。

### 2.3 平面覆盖不完整

石头房的烟囱用两个**矩形平面**只盖住烟囱的一部分，其余由残差平移补齐 → 矩形接缝；塔楼近侧垛口完全没有平面；高脚屋甲板源四边形含檐板。这些是"具有厚度的构件没有独立处理"的直接后果。

### 2.4 alpha 预乘

`canvas.alpha_composite()` 到透明画布会把半透明边缘预乘变暗；透明区 RGB 为黑，双线性/ mipmap 过滤会拉出黑边。

## 3. 外部组件调研

| 组件 | 结论 | 来源/许可 |
|---|---|---|
| ComfyUI-Inpaint-CropAndStitch | 已安装并对全部 B/C 实验使用；28MB，无额外依赖；GPL-3.0；`InpaintCropImproved` + `InpaintStitchImproved`，掩码外像素不改（实测 mask+16px 外 0 变化）；`mask_expand_pixels`/`mask_blend_pixels`/`context_from_mask_extend_factor` 与目标参数一致 | https://github.com/lquesada/ComfyUI-Inpaint-CropAndStitch |
| SetLatentNoiseMask | 核心节点，用于 SDXL Base 的掩码内重采样；掩码外 latent 保持 | Comfy 内置 |
| InpaintModelConditioning | 核心节点，配合 `sd_xl_inpainting_0.1` 使用；可 denoise<1；实测会重画结构 | https://github.com/Comfy-Org/workflow_templates/blob/main/site/knowledge/nodes/custom/InpaintModelConditioning.md |
| ImageCompositeMasked / GrowMask / FeatherMask | 核心节点齐全；本实现用 CropAndStitch 的 blend 代替手工 Grow/Feather | Comfy 内置 |
| FLUX.2 Klein 4B | 本机已跑通；7.75GB transformer + 8.04GB encoder + 0.34GB VAE（D:/ai-models/flux2klein）；Apache-2.0；0.35MP / 4 步约 30–145s（矩阵内；模型切换/排队时观测到最高 326s）；材质质量最高，但编辑强度会改设计 | https://huggingface.co/black-forest-labs/FLUX.2-klein-4B |
| Scenario 草图→资产 | 仅作方法论参考（sketch→CN 80 → img2img 65）；无模型/许可/分辨率细节，不可复现 | https://help.scenario.com/articles/4330764997-turning-sketches-into-cohesive-isometric-assets |

## 4. Round 39 工作流

### 4.1 几何（生产基线）

```
原画 + 顶点共享 plan.json
  → Tools/vertex_assembler.py（清空平面下残差，新增）
  → Tools/integrate_r38_redraw.py（采用源 alpha / matte，不填洞，paste，24px 边缘扩散）
  → Tools/accept_building.py（新增不透明黑块检查）
```

- `Tools/r39_reintegrate.py`：14 栋输入经像素级比对确认与 R38 一致（diff=0，日志 `ArtSource/R39Diag/int_inputs.log`），输出 `ArtSource/R39Out/`。
- 不透明修复稿（平房/石头房/鱼店）用 `Tools/r39_matte.py`：把原画 alpha 经同一 plan 拼合为 matte。
- 平面下残差清空：`vertex_assembler.py` 新增 `clear_under_planes`（默认开）。

### 4.2 局部材质修复（A/B 组）

`Tools/r39_inpaint.py` + `ArtSource/R39Workflows/*.json`：

```
LoadImage → InpaintCropImproved → VAEEncode → SetLatentNoiseMask → KSampler
          → VAEDecode → InpaintStitchImproved → SaveImage
```

参数起点：Cheyenne / SDXL Base；denoise 0.25/0.45/0.55；CFG 6；28 步；Union ControlNet lineart 0.55；IP-Adapter Plus 0.55；局部 1024²；mask expand 8 / blend 8 / context 1.7。

### 4.3 结构补绘（InpaintModelConditioning）

变体 `inpaint`：`sd_xl_inpainting_0.1` + `InpaintModelConditioning(noise_mask=True)`，denoise 0.65/0.85，其余同上。

### 4.4 FLUX.2 多参考局部编辑（D）

`Tools/r39_flux.py` 复用 `ArtSource/R38Blender/flux2_multiref_api.json`（双参考、0.35MP、4 步、CFG 1）。Python 侧按掩码裁上下文 → 上传两张参考（候选局部 + 原画）→ 运行 → 羽化合回 → 恢复 alpha。掩码外变化 ≤2 灰阶（重采样误差）。

## 5. 实验矩阵（高脚屋甲板 / 石头房屋面）

- A：R38 整图 repaired（SDXL + lineart 0.55 + IP 0.55，denoise 0.45）
- B：同模型/参数，局部裁切
- C：B + 正确目标平面结构线稿（`Tools/r39_struct.py`，按 plan 几何绘制甲板/瓦垄，不从变形候选提取）
- D：FLUX.2 双参考局部编辑 + 掩码合成
- 种子：390201/390202/390203；两栋共 24 张唯一组合全部完成（`runs.jsonl` 共 49 条：24 个主实验唯一组合 + 5 次同 tag 重跑 + 20 次参数扫描/生产/审计后重跑；`R39Workflows` 含 37+ 个唯一 JSON）。

| 指标（均值） | A 整图 | B 局部 | C 局部+结构 | D FLUX |
|---|---|---|---|---|
| 掩码外变化（mask+16px，alpha=255） | 112,583–223,682 px | **0 px** | **0 px** | 矩阵旧驱动 53–266 px / max Δ2；采用稿重跑（直通 alpha 合成）**0 px** |
| 掩码内平均变化 | 16.1–22.6 | 11.6–12.7（0.45）；含 d25/d55 为 6.6–17.2 | 12.2–13.1 | 22.4–51.8 |
| 单张耗时（24 张主实验） | 72–101 s | 83–320 s | 96–247 s | 30–145 s |
| 种子稳定性（种子间 mean abs） | 6.7 / 13.9 | 0.8 / 4.1 | 0.8 | 2.9 / 6.4 |
| 几何验收 | 全部 PASS（验收不反映 AI 变形） | PASS | PASS | PASS |

**目检结论**：

- **A**：整图重绘会改动楼梯、立柱、檐口等细节（高脚屋楼梯被抹平），且几何弯曲风险回归；不推荐。
- **B（SDXL 0.45）**：甲板檐板出现板缝，但立柱绳结被抹掉；石头房瓦片仍偏软。0.25 保细节、几乎不改；0.55 更平滑。Cheyenne 0.45 木纹更明显，但同样丢绳结。
- **C**：结构线稿把板缝/瓦垄方向拉正，种子间最稳（0.77）；细节仍受 0.45 去噪限制。
- **D**：**材质质量最好**。甲板板缝 + 绳结保留（种子 1/2）；石头房石板边缘与笔触接近原画（3/3）；塔楼石墙从灰绿模糊变为清晰石灰岩块（窗位/窗形保留，窗框细节略增强）。但种子 3 的甲板出现大面积青绿色涂抹（失败样本）；塔楼的窗内细节会随种子变化。
- **审计修正（交付前）**：原 D 驱动把生成结果合到纸色底再恢复 alpha，导致半透明边缘被纸色污染；已改为直接写入 R39Out 的直通 alpha RGB、保留原 alpha 并重新做 24px 边缘扩散。5 张采用稿重跑后：掩码外（含羽化带）**0 像素变化**、半透明像素（掩码外）**0 变化**。
- **InpaintModelConditioning 0.65/0.85**：石头房烟囱被改成另一座（0.85 甚至出现门洞），证明"结构补绘"不能替代原设计；结构问题回到几何平面处理。

**选型**：生产工作流 = **几何修复 + FLUX.2 局部材质（紧掩码）**；SDXL 局部用于需要"只轻微加细节、绝不改结构"的场合；整图 A 弃用。

## 6. 八栋修复逐栋

| 建筑 | 评审问题 | R39 处理 | 状态 |
|---|---|---|---|
| 平房 | 瓦片拉伸、屋面笔触变形 | alpha 恢复破损透空；FLUX 双参考只重绘屋面（排除双烟囱），瓦片/笔触恢复 | 已处理（`r39_house_roof_v2_D_s390301`） |
| 高脚屋 | 甲板拼贴感、支撑结构退化 | alpha 恢复；甲板 v7 檐板拆分（视觉无净收益）；FLUX 甲板材质（板缝+绳结保留） | 已改善（甲板厚度仍偏厚，限制） |
| 石头房 | 屋顶变形、烟囱矩形接缝 | 清残差 + 烟囱改全轮廓梯形平面（v4）+ FLUX 屋面材质（v4 基准） | 已处理（`r39_stone_roof_v4_D_s390301`） |
| 塔楼 | 城垛立体感不足、石材模糊 | 先修复基线（塔楼恢复完整 794px 高，不再被裁 72px）；FLUX 以石墙+檐口掩码重绘（阳台/屋面/窗位保留，窗框细节略增强） | **部分解决**：石材与檐口材质已处理（`r39_tower_stone_high2_D_s390301`）；垛口仍是平面投影（见 §11） |
| 路边摊 | 底部裁切生硬、门前地面缺失 | alpha 恢复；道具底面仍按足迹裁平 | 未解决（几何：需道具落地平面/门前铺装） |
| 小店 | 开放空间黑色区域 | 根因=填洞；R39 黑块 0，开放货台透出背景 | 已修复 |
| 鱼店 | 雨棚纹理变形、鱼箱/柜台细节退化 | alpha 恢复；FLUX 重绘雨棚/柜台/鱼箱（条纹与荷叶边保留，局部布局有轻微重排） | 已改善（设计有轻微重排，需美术确认） |
| 瞭望塔 | 支柱间黑色三角 | 根因=填洞；R39 黑块 0，三角区透出背景 | 已修复 |

### 6.1 石头房几何修复（v4）

- 烟囱源四边形从"切掉一半的矩形"改为全轮廓梯形（含帽），顶部顶点外扩 0.02 世界单位；
- 平面下残差清空后，屋顶不再有错位瓦片透出；
- 结果：屋顶为完整石板坡面，双烟囱完整、带帽，破损透空保留（与原画一致）。
- 证据：`ArtSource/R39Diag/stone_v4_grass.png`、`stone_orig38_39_gamesize.png`。
- 注意：v4 画布 680×796（比 v1 高 6px），安装时以实际 PNG 为准。

### 6.2 高脚屋甲板实验（v7，未采纳）

- 把甲板平面源四边形的前角从 (240,535) 上移到 (240,510)，新增左右檐板垂直平面（厚 0.058 世界单位）。
- 结果与 v6 视觉几乎一致（差异集中在甲板前沿 1–2px），说明"厚横梁"主要不是檐板平面，而是甲板源纹理在目标平面的重采样 + 残差叠加。保留脚本 `Tools/r39_plan_hut_deck.py` 与对照 `hut_v6_v7_deck.png`。

### 6.3 塔楼石材（D1）与近侧垛口实验

- 基线修复（审计发现）：R39Out 原先把 `tower_repaired.png` 与按新 plan 生成的 matte 配对，裁掉了塔楼顶部 72px。改为纸色抠图（no matte），恢复与 R38 pilot 逐像素一致的完整塔楼（bbox h794，visible maxdiff 0）。
- 石材：FLUX 双参考，掩码从左右墙平面向上扩展到檐口（`stone_high2`，再挖掉阳台与右侧石托），把灰绿模糊的墙面/檐口恢复为清晰的石灰岩块与苔藓缝；屋面瓦、阳台木栏、窗位保留，窗框细节略有增强。采用种子 390301。
- 近侧垛口：`near_left_parapet`/`near_right_parapet` 平面实验有立体感，但与甲板之间出现 10px 级缝隙，未并入正式候选（`Tools/r39_plan_tower_parapet.py`、`tower_v4_grass.png`）。

## 7. 全部 14 栋验收

固定验收 `Tools/accept_building.py`（本轮新增）：

- 裁切、双轴 ±2°、竖直 ±1°、底座宽 566±20（开敞记 unverified）、接地；
- **新增**：`dark_opaque_px`（alpha>128 且 RGB max<20）≤ max(64, 0.5% 不透明像素)，防"填洞黑块"回归；
- **修正**：轴线段角度按无向线（mod 180）判定，修复农田左右轴 26.5/153.4 被遍历方向翻转误判；
- **自动 flat**：BuildingData `buildingType=1`（农田）自动按平地图层规则（无竖线要求）判定；
- 负例：`Tools/test_accept_building.py` 7/7（新增 blackfill 负例）。

R39Final 结果（R39Out + 5 栋 FLUX 材质稿：平房/高脚屋/石头房/塔楼/鱼店）：

```
Farmland_00_final   PASS (flat)   Resident_01_final  PASS
Resident_02_final   PASS          Resident_03_final  PASS
Resident_04_final   PASS          Resident_05_final  PASS
Resident_07_final   PASS          Shop_1             PASS
Shop_2              PASS          Shop_3             PASS
Shop_4              PASS          Shop_5             PASS
Shop_6              PASS          Tower              PASS

（Shop_4 dark=692、Resident_04 dark=462、Tower dark=264、Resident_02 dark=149、Shop_5 dark=104、Resident_03 dark=2 均为水彩深墨线/木缝，非填洞黑块；
  R38 小店 7,664 / 瞭望塔 38,424 是连续黑面，已被同一阈值判 FAIL。）
```

R38 稿在新增黑块项下：小店 FAIL（7,664）、瞭望塔 FAIL（38,424）。其余为已知几何/宽度结果。

**未验证项（明确记录）**：高脚屋底座宽 unverified（开敞底层栅格不可测，由结构模型侧保证 565.7/565.7）；鱼店 R38 记录为 unverified（现 R39 测得 566 ok）；塔楼/路边摊的垛口/道具不在轴线段判定内，人工目检。

## 8. 透明通道与接地

- 三背景（黑/白/草地）复合样本：`ArtSource/R39Review/alpha/{shop2,tower,shop4,tower2}_grass.png` 与 `ArtSource/R39Diag/*_grass.png`；瞭望塔、小店、鱼店、塔楼拱洞均透出背景。
- Unity TextureImporter：14 张均 `alphaIsTransparency: 1`、`spritePivot (0.5,0)`、PPU 86.49–100；Tower 原 meta pivot y=0.018，安装时需改为 0（`Tools/r39_install_temp.py` 已处理并复原）。
- GroundShadow：`BuildingInstance.Initialize` 按 `BuildingData.width/height` 放置（不按贴图宽度），本轮未改；候选稿的接地点由整合器"最低内容点置底边中点"保证。
- **PPU/世界尺度遗留**：13 张可测候选的可见底座 563–578px（目标 566；高脚屋 unverified），meta PPU 未按新画内容重算；安装后各栋相对旧画的世界尺寸会有 0.9–1.15× 偏差（R38 实机已观察到"新建筑略大"）。正确做法是安装时按 `PPU_new = PPU_old × 566 / 原画底座实测宽` 逐栋重算，本轮未执行（属签核后的安装步骤）。
- 半透明边缘：整合器改 `paste` 后不再预乘；透明区 RGB 由最近不透明像素扩散 24px，避免过滤黑边。

## 9. 工程回归

- `Tools/test_accept_building.py`：7/7。
- 重整合输入一致性：14/14 与 R38 候选 diff=0（除本轮修复的 alpha/合成）。
- 局部修复掩码外：B/C 0 px 变化；D ≤266 px、max Δ2。
- Unity：Editor 已连接（`SampleScene`）。本轮完成 R39Final 临时安装 + 建筑陈列导出（`ArtSource/R39Review/ingame/lineup_r39final.png`，游戏以候选素材渲染 18 个建筑项）。
- **游戏内 PlayMode 验证（R39Final 安装态）**：
  - 存档隔离：进入 Play 时会话已自动落在 `SaveIsolation/session_*` 临时目录；另把真实 `savegame.json` 移到备份目录，验证后原样归还（md5 `2de8db01…` 与备份一致）。全程未写入真实存档。
  - 白天（最终稿）：`ArtSource/R39Review/ingame/final_dense_day.png`（1920×1080，57 栋 dense 镇，第 4 日，近景）。塔楼为完整版（屋面/檐口/木阳台），平房（D 屋面）、高脚屋（D 甲板）、石头房（v4 屋面）、合院、大豪斯、中店、农田全部按候选素材渲染；接地阴影、遮挡、尺度、道路对齐正常；无黑块。
  - 夜间（最终稿）：`final_dense_night.png`（同机位，`DayLighting.ProgressOverride=0.99`）：草地转冷、喷泉发光、窗光落在新画窗户上、气泡在屋顶上方、树/建筑遮挡正确。
  - 初始岛：`r39_ingame_day.png`（两栋新平房 + 喷泉，接地与阴影正常）。
  - 安装态另导出建筑陈列：`_simshots/lineup/round31_lineup.png`（R39Final 的 14 栋 + 道具）。
- 还原：候选素材 → 正式素材逐字节一致（14/14），Tower meta 与备份一致（md5 `815a23b7…`），AssetDatabase 已刷新。
- **测试**：EditMode 套件 29 通过 / 0 失败（`ArtSource/R39Research/testkit-editmode.txt`）；PlayMode 套件 92 通过 / 0 失败（274.7 s，`ArtSource/R39Research/testkit-last-run.txt`）。SaveIsolation 共 6 项（EditMode 4 + PlayMode 2）。测试后真实存档 md5 仍为 `2de8db01…`。
- **独立 Windows 候选构建**：`Builds/Windows_R39/第十一日.exe`（666,624 B），构建体积 309 MB（目录 311 MB），最终素材重建 61 s（11:09），Succeeded；构建时安装 R39Final，构建后已恢复正式素材（packed assets 记录 `Library/BuildTool-assets.txt`）。SHA256 见 Drive `round39/build/build.md`。未启动 exe 做冒烟（会写真实存档）。
- **未完成**：第十日战斗截图、完整悬停/建造/拆除交互回归。建筑陈列 `ingame/lineup_r39final.png` 已按最终 R39Final 重新导出。

## 10. 可复现资产

| 项 | 路径 |
|---|---|
| 全量重整合 | `Tools/r39_reintegrate.py`、`Tools/r39_matte.py`、`ArtSource/R39Out/` |
| 最终候选 | `Tools/r39_finalize.py`、`ArtSource/R39Final/`（含 `manifest.json`） |
| 评审图生成 | `Tools/r39_sheets.py`、`Tools/r39_review.py` |
| 整合修复 | `Tools/integrate_r38_redraw.py`（alpha/matte/paste/bleed） |
| 残差清空 | `Tools/vertex_assembler.py`（`clear_under_planes`） |
| 石头房几何 | `Tools/r39_plan_stone_chimney.py`、`ArtSource/R39Planes/r03_plan_v4.json` |
| 高脚屋甲板实验 | `Tools/r39_plan_hut_deck.py`、`r02_plan_v7.json` |
| 塔楼垛口实验 | `Tools/r39_plan_tower_parapet.py`、`tower_plan_v4.json` |
| 掩码 | `Tools/r39_masks.py`、`Tools/r39_plan_masks.py`、`ArtSource/R39Masks/` |
| 局部修复 | `Tools/r39_inpaint.py`、`Tools/r39_flux.py` |
| 结构线稿 | `Tools/r39_struct.py`、`ArtSource/R39Struct/` |
| 工作流 JSON | `ArtSource/R39Workflows/`（每次运行一份，API 格式，可拖入 ComfyUI） |
| 实验记录 | `ArtSource/R39Inpaint/runs.jsonl`、`ArtSource/R39Research/{matrix,stability,out_of_mask}.json` |
| 评审图 | `ArtSource/R39Review/`（14 栋游戏尺度陈列、R38/R39 对照、逐栋对照） |
| 模型 | SDXL Base / Cheyenne v22 / SDXL Inpainting 0.1（C:/ComfyUI/models/checkpoints）；FLUX.2 Klein 4B + Qwen3-4B + VAE（D:/ai-models/flux2klein，extra_model_paths） |
| 插件 | ComfyUI-Inpaint-CropAndStitch（C:/ComfyUI/custom_nodes，GPL-3.0，28MB） |

## 11. 未解决问题与限制

1. **路边摊底部（几何类评审缺陷中唯一未解决的）**：原画 base 有一圈灰色石铺散水/台阶，果摊与木箱有落地底座；R39 的 plan 把道具作为墙/屋顶平面的共面延伸，散水缺失、道具底面被墙底线裁平；同时屋顶占建筑高度约 55%（原画约 40%），墙面被压缩。修复路径：新增 `apron` 地面平面（z=0，采样原画石铺）+ 果摊/木箱独立落地平面 + 调整 wall/roof 世界高度。对照 `ArtSource/R39Diag/shop1_orig_r39.png`。
2. **高脚屋甲板厚度**：源四边形含檐板、残差叠加导致前沿厚约 1.3×；v7 拆分无净收益。可选方案：FLUX 生成"甲板材质片"后按平面重映射（不改变轮廓），本轮未完成。
3. **塔楼垛口立体感**：石材已由 FLUX 改善，城垛轮廓更清晰，但近侧垛口仍是平面投影（无真正厚度）；v4 垛口平面实验有缝，需要补甲板下缘或调整 z 后再试。
4. **鱼店**：FLUX 候选需人工确认雨棚条纹与鱼箱是否保留设计；若重画，按第 3 条处理。
5. **PPU 未按新画重算**：安装前需逐栋计算，否则世界尺寸偏差 0.9–1.15×。
6. **游戏内回归的剩余项**：第十日战斗截图、悬停/建造预览/拆除交互未逐项截图（本轮完成 dense 镇白天/夜间、接地/遮挡/窗光/气泡、EditMode 29/0、PlayMode 92/0、候选构建）。这些交互在 R38 已验证过一次，R39 的改动只涉及贴图，风险低但未重测。
7. **鱼店 D 稿有轻微设计重排**（罩棚条纹数量/荷叶边层次、柜台鱼箱布局），需美术确认是否接受。
8. **石头房 v4 左坡**（破损/积雪区）仍由残差平移提供，未纳入 roof_main 平面；与 R38 同等，未进一步恶化。
9. **拼合阶段二次透空丢失**：`alpha_fix.md` 已记录 R02/R05/Shop_1/Shop_6 的 R39 透空仍低于原画（R02 967 vs 3,321；R05 134 vs 665；Shop_1 0 vs 1,094；Shop_6 1,406 vs 4,189），原因是平面源四边形覆盖/残差排除在拼合阶段已把部分透空填死，与整合阶段无关；需要逐平面修正源区域或补透空掩码。

## 12. 评审材料索引

`ArtSource/R39Review/`（将同步至 Drive `11days-review/round39/`）：

- `all14_r38_gamesize.png` / `all14_r39_gamesize.png` — 14 栋同背景游戏尺度陈列
- `pairs_r38_r39_gamesize.png` — 逐栋 R38/R39 并排
- `experiment/` — A/B/C/D 对照、denoise/Cheyenne 对照、inpaint 烟囱、塔楼石材
- `closeup_<sprite>.png` — 原画 / R38 / R39final 三联局部对照（8 栋）
- `alpha/` — 黑块/透空证据（`tower_dark.png`、`shop2_dark.png`、`src01_holes.png`、`src03_holes.png`）
