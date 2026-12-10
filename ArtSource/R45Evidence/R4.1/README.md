# R4.1 — 中央地面修复与局部岩体建模样本（第一轮，2026-12-10）

状态：第一轮完成，提交人工评审。R4 v1 被驳回，R5 保持暂停。
依据：R4 评审意见——中央可建设地面残留建筑/树木/灌木凸起；岩体不能用凸包棱柱；
选型结论撤回；先验证单块岩石形体质量。

## 1. 中央可建设地面修复

方法（`Tools/r45r_r4_height.py`）：
- 地面样本排除 `vegetation/buildings/trees/fields`（类 4–7），掩码膨胀 31×31。
- 5×5 中值离群剔除（阈值 1.0，最多 3 轮）；2 遍 3×3 中值平滑。
- 25×25 中值残差清理：|残差|>0.45 的格替换为局部中值，迭代 6 轮；
  崖区保护带内上限收紧到 1.2。
- 连通分量整块替换：残差分量 ≤400 格整体替换，迭代 2 轮，保留崖体大结构。
- 地表填充高度上限 `ta+1.0`（全标签表面），消除崖壁填充生成的尖锥。
- 岛屿内部空网格补洞（`binary_fill_holes`）。

结果（168×177，步长 0.5）：有效格 6,151；地面格 6,214；物体填充格 4,451；
共替换 10,744 格。概念机位对照：`whitebox_concept.png`。

残留（未修饰）：东侧崖区保护带内仍有少量 1–2 单位小丘；南岸个别尖锥；
0.5 格阶梯与崖壁鳍片仍在（R4 已知问题，按评审要求不做整岛平滑）。
背面与底部仍为推断补充。

## 2. 局部岩体建模样本（传统网格建模路线）

两个样本取自概念图（3x 局部裁切 `crops/`）：
- A `rockA_topright`：右上方大岩石，倾斜顶面 + 宽阔断裂面 + 上层台阶。
- B `rockB_west_bedding`：左侧具层理岩体，水平层理带与侵蚀凹槽。

实现（`Tools/r45r_r41_rocks.py`，Blender bmesh，无贴图）：
- A：icosphere(subdiv 4) → 立方化混合(0.42) → 各向异性缩放 (3.6, 3.0, 3.1)
  → 低频噪声 0.22 → 斜顶平面 `z=2.35−0.45x+0.08y` → 三组平面切割
  （断裂面 (0.55,0.74,0.38)/2.35、角切 2 组）→ 细节噪声 0.05
  → `dissolve_limit 6°` 合并共面片；上层台阶为独立小体块 (1.8,1.6,1.3)。
- B：12 环放样柱体（16 段，R=2.2，6 层，层高 0.60–1.20），逐层缩放 0.80–1.06、
  水平偏移、椭圆比例 (1.18, 0.74)、径向噪声 0.13+0.05、前倾 0.10·z
  → `dissolve_limit 6°`。层间半径跳变形成层理台阶。

输出（每样本）：三视图 `*_front/side/top.png`、8 向旋转 `*_turn0..7.png`、
原画局部对照 `*_views.png`、旋转拼图 `*_turns.png`。

## 3. 判断（供评审）

- 传统网格建模能快速得到体量正确、可复用的灰模；但与原画的“绘制平面感、
  断裂细节、层理走向”仍有明显差距，头less 程序化手段接近上限。
- 资产修改与 AI 单物体重建两条路线需要下载，申请见 `ArtSource/R45R/R41_research.md`。

## 4. 交付物

- 本轮证据 33 张：`ArtSource/R45Evidence/R4.1/`。
- 数据：`04_whitebox/r4_grid.npz`、`r4_faces.json`、`r41_whitebox.blend`、`r41_rocks.blend`。
- 脚本：`Tools/r45r_r4_height.py`、`Tools/r45r_r4_build.py`（沿用）、
  `Tools/r45r_r41_crops.py`、`Tools/r45r_r41_rocks.py`、`Tools/r45r_r41_montage.py`。

## 5. 复现

```
python Tools/r45r_r4_height.py
blender -b --python Tools/r45r_r4_build.py -- ArtSource/R45R/04_whitebox/r4_grid.npz \
  ArtSource/R45R/04_whitebox/r4_faces.json ArtSource/R45Evidence/R2/r2_meta.json \
  ArtSource/R45Evidence/R4.1 ArtSource/R45R/04_whitebox/r41_whitebox.blend
blender -b --python Tools/r45r_r41_rocks.py
python Tools/r45r_r41_montage.py
```
