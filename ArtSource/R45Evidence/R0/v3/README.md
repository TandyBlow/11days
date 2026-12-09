# R0 — 概念图地貌解析 v3（完整 R0 区域）

- 日期：2026-12-09
- 状态：R0 v3 有条件通过；已按第二轮意见完成局部修正，不再安排整轮重描，下一步进入 R1。
- 继承 v2（岛体外轮廓 + 沙滩水线/草沙线，已通过）。

## 第二轮修正（本轮）

- 西北植被 `veg_nw_cap` 顶边上收至海岸线内侧 2–8 px，不再圈入海水（`fix_nw_3x.png`）。
- 左侧岩面 `west_upper` / `west_lower`：左缘贴海岸、右缘贴花园边界，不再跨越植被/岩面/海水（`fix_west_4x.png`）。
- 补标右下岸两组浅棕色岩体：`shore_rock_a`（小、右）、`shore_rock_b`（大、左），坐标为 6× 原图直接读取（`fix_shore_5x.png`）。
- 置信度分级 observed / inferred / uncertain 写入 `regions_v3.json`；uncertain 与 inferred 线条在 PNG 与 SVG 中改为虚线。

## 方法（不变）

- 4–6× 带坐标网格局部图逐区读取；颜色阈值只用于辅助找边界，不用于判断高度、坡度与岩体结构。
- 每个区域回读放大图后修正；粗描，不追逐像素。
- 岩体只分“可见岩块”；阴影面按岩块的一部分处理；被前岸大岩遮挡的地形水线不补。
- 重要约束：岛体外轮廓包含岩壁高度与植被高度，**不能直接作为俯视地形边界**。R1 需分开处理可见外轮廓、实际水陆交界、岩体几何边界与植被外轮廓；坡地与台地划分均为结构解读，不是测量。

## 交付物

- `final_thin_v3.png`：全部细线叠加（黑=岛体轮廓与岩面，蓝=沙滩水线，绿=草沙线/植被，紫红=岩壁顶线，橙=岩壁底线，棕=岩体分界，青=层理，深蓝=坡地边线；虚线=非 observed）。
- `final_fill_v3.png`：半透明区域填充 + 区域编号。
- `mask_rock.png`、`mask_veg.png`、`mask_buildable.png`：二值遮罩。
- `r0_v3.svg`：全部分区路径；uncertain/inferred 线及可建设候选为虚线。
- `regions_v3.json`：全部坐标、类型、certainty、confidence。
- 区域放大：`zoom_west_4x`、`zoom_north_4x`、`zoom_east_tower_5x`、`zoom_east_4x`、`zoom_nw_band_5x`、`zoom_village_3x`。
- 修正核对：`fix_nw_3x`、`fix_west_4x`、`fix_shore_5x`。

## 区域与容差

| 类型 | 对象 | 容差 |
|---|---|---|
| 岩面 | west_upper、west_lower、nw_band、north_wall、east_tower、east_boulders | 可见边 ±4 px；被植被/阴影遮挡边 ±8 px |
| 岸礁 | shore_rock_a、shore_rock_b | 可见边 ±6 px；阴影侧 ±8–10 px |
| 顶线/底线 | 北壁顶/底、东塔顶/底、西下岩顶 | ±4–6 px |
| 岩体分界 | 北壁 3 条、东岩 1 条 | ±5–8 px（阴影缝），uncertain |
| 层理 | 北壁 3 条、西北 1 条 | 粗线 ±8 px，uncertain，不代表真实层数 |
| 植被 | north_cap、nw_cap、tower_cap、nw_garden、east_ledge、east_low | 粗轮廓 ±10 px |
| 坡地/台地 | terrace_edge_upper / lower | inferred，待 R1 校正 |
| 可建设候选 | build_upper / village / lower | inferred 区域，pending R1/R2 |

## 不确定性标记

- north_seam_1/2/3、bedding_n1/n2/n3/nw、boulders_seam：uncertain（真实裂缝 vs 阴影未决），虚线。
- terrace_edge_upper/lower：inferred，虚线。
- east_tower 与 east_boulders 保持两个候选岩体，实际连接关系未确认。

## 待决

- 岩壁层理只标 4 条粗线，不代表真实层数；层理间距与倾角待 R1 剖面。
- east_tower / east_boulders 是否为同一岩体待 R1 剖面复核。
