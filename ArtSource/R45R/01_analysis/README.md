# R0 概念图解析 v1

- 源图：`../00_source/concept.png`，1348×1167，SHA256 `DDB930B4B14C9573818E8BAAE92D2769DBF15CFDFB076597D035A9EE7A730B7E`
- 方法：在 100px 坐标网格（`grid.png`）上手工描多边形与折线；`Tools/r45r_masks.py overlay` 生成 `overlay.png`、`masks/*.png`、`stats.json`。
- 坐标系：像素，左上角为原点；y 向下。

## 区域与含义

- `coast_land`：岛体轮廓（含顶部植被与小岩块），31.9%。
- `beach`：前左侧沙滩（干沙区），2.2%。
- `cliff_left` / `cliff_back` / `cliff_top_right`：可见岩面；岩壁主要在左侧与后侧。右侧只有 `cliff_top_right` 的收尾与 `rock_right_coast`，不构成围合。
- `rock_right_coast`、`rock_front_a/b`、`rock_offshore`：独立岩石；离岸大岩在岛前水中，不与岛体相连。
- `veg_left_upper/lower`、`veg_back_top`、`veg_top_right`：岩壁顶部与崖架植被覆盖区。
- `flat_main` / `flat_front`：平缓台地（可建设候选）；R1 剖面与 R2 深度对照后再定。
- `slope_left` / `slope_back` / `slope_right`：坡地过渡带。

## 折线与点

- `cliff_left_top/base`、`cliff_back_top/base`：岩壁顶线与底线（可见部分，非测量等高线）。
- 树冠：`tree_01`–`tree_04`（中心 + 半径）。
- 岩石：`rock_*`（中心 + 半径）。

## 待确认 / 不确定

- 海岸线取岛体轮廓，不是湿沙/泡沫水线；泡沫边界未单独分割。
- 岩面区与植被区允许重叠（语义不同）；面积占比不做互斥统计。
- `flat` / `slope` 是地貌推测，R1 剖面与 R2 深度结果出来后允许修订。
- 建筑、农田、道路未分割：它们属于玩家内容，不作为地貌依据。

## 评审问题

1. 海岸线与前左沙滩边界是否贴合原图？
2. 左/后岩壁顶线与底线位置是否正确？右侧是否只应保留独立岩块？
3. `flat` / `slope` 的划分是否符合你对地势的理解？
4. 独立岩石（右岸、前岸两块、离岸一块）是否有遗漏？
