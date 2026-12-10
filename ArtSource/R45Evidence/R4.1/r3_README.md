# R4.1 第三轮：rock_07 顶点修改 v2 + 左右岩壁组合小样

日期：2026-12-10。状态：待评审。证据图 4 张（见文末）；完整旋转序列在本地 `docs/r3_orbit/`（36 张，每壁 12 视角 + 岩石 12 视角），不进 git。

## 1. 对上一轮评审的回应

- TripoSR、Kenney、程序化岩石实验已按评审结束，证据保留。上一轮报告措辞已纠正：**失败的是 TripoSR 与该组输入图像的组合，不代表其他三维重建模型不可用**，本轮不再重复该类大规模单物体生成。
- rock_07 接受为 A 类造型基础，本轮做顶点级修改 v2。
- 本轮新增左右两侧岩壁组合小样（西壁 = west_upper 区域，后壁 = north_wall 区域），研究尺度、旋转、倾斜、错位、层叠。
- 中央地面保持冻结，未改动。
- B 类成熟资产调研：商业部分已提交（见第 5 节），免费部分调研仍在进行，返回后补交；本轮**不下载、不购买**任何资产包。

## 2. rock_07 顶点修改 v2

资产：Poly Haven `rock_07`，CC0 1.0，14,844 三角面。可编辑源文件与脚本：`ArtSource/R45R/04_whitebox/r41_r3_walls.blend`、`Tools/r45r_r41_r3_walls.py`。

坐标系：本地 Y 为长轴（归一化后 1.0），X 为厚度方向，Z 为高度。修改只做整体变换与单平面修正，无任何随机噪声：

| 项目 | 原始（归一化） | v2 | 说明 |
|---|---|---|---|
| 厚度 X | 0.498 | 0.762（×1.55） | 解决"偏扁" |
| 长轴 Y | 1.000 | 1.000 | 长度不动 |
| 高度 Z | ≈0.41 | 0.614（×1.22 + 斜顶贡献） | 斜顶 `z += 0.14x`（顶面朝厚度方向倾斜） |
| 断裂面 | — | p95 单平面微调平（最大面积三角面法向） | 修掉主断裂面上的孤立凸点 |
| 轮廓 | — | 顶部厚度线性收 6% | 侧影收束 |

修改前后五视角灰模对照图：`r3_walls/sheet_a_rock07.png`（front=+X 宽阔面 / side / top / 3/4 透视）。

自评：厚度与体量的改善在 side/top 视角明确；宽断裂面主要由原模型的平直面承担，本轮只做了凸点修剪，没有新增断裂面雕刻。

## 3. 岩壁组合方法

场景上下文：`r41_whitebox.blend` 中的 r4_whitebox（高度场地形），世界坐标 `world_pos(X,Y,Z) = E1·X + E2·Y + N·(Z−D)`。

摆放流程（`Tools/r45r_r41_r3_walls.py`）：

1. 从 `r4_faces.json` 取 west_upper / north_wall 面片凸包的 PCA 主轴，作为布置参数线。
2. 沿垂直于墙的方向逐 0.4 单位射线扫描地形，取脊线（最高点）作为该 t 位置的锚点。
3. 每块岩石在"锚点 + 外偏 out"处再向下射线取实际地表高度，基座按岩石高度的 35–55% 埋入地表（贴坡，不悬空）。
4. 三层层级：up（脊线上，埋 45–55%）、mid（外偏 1.5–1.8，下移一档）、lo（外偏 3.3–3.8，坡面下部）；每条壁再放 1 个 boulder_01（271,976 面，Poly Haven CC0）作圆润补充体量。
5. 朝向：岩石长轴沿墙方向（yaw = 墙向 −90°），带 ±22° 抖动；roll ±12°、pitch 2–8°；比例 4.2–6.8，同一资产靠比例/旋转/埋深区分形态。

每条壁 10 块（5 up + 2 mid + 2 lo + 1 boulder）。为满足"避免规则排列、重复形状、连续直立墙面"：t 位置不等距、簇状两两靠拢（west 0.36/0.40、north 0.42/0.46）、脊线两端留空、尺寸与埋深逐块变化。

## 4. 渲染与观察

- 概念同机位：概念相机（原点朝 −Z_gl，up +Y_gl，fov_x 33.6°，1348×1167）整岛渲染，再对两壁区域裁切放大 2×：`r3_walls/sheet_walls_crops.png`。壁面质心投影：west px≈(272,409)，north px≈(779,195)。
- 概念图并排对照：`r3_walls/sheet_walls_concept.png`（左：本轮灰模；右：概念图）。
- 局部多角度（每壁 3 个透视角度，带白模上下文）：`sheet_wall_west.png`、`sheet_wall_north.png`。
- 本地旋转序列 36 张：`docs/r3_orbit/`。

结果自评：

- 北壁：脊线上 5 块成簇、大小与倾斜错开，读作"崖顶岩体带"，与概念图后侧岩壁的团块感方向一致；mid 层两块在崖面上形成第二层叠。
- 西壁：因概念机位下西缘近乎侧掠，整组读作沿崖缘下降的岩块链；locals 中 up/mid 层叠关系成立。
- 主要弱点：(a) 白模崖壁在最陡处是高度场薄片，局部近看会出现"岩块立在白色薄脊上"的底座感，属白模表现限制；(b) 岩石宽断裂面朝外，但由于长轴沿墙，局部看以石块侧面为主，断裂面的"面感"不足；(c) boulder_01 偏圆润，只适合作体量补充，不宜作 A 类基础。
- 尺度关系：up 层单块长度 4.8–6.8、高 1.9–2.6，对应概念图中崖顶单块岩石约占壁高的 1/3–1/2 的比例。

## 5. B 类成熟资产调研（商业部分，预览 only）

Fab 4 个 + Unity Asset Store 2 个，均已查看商品页图片（未购买、未下载网格）。明细 JSON：`ArtSource/R45Evidence/R4.1/r3_b_assets/commercial.json`，缩略图 10 张在 `r3_b_assets/thumbs/`。

| 候选 | 价格 | 平台/许可 | 体积 | 层理 | 断裂面 |
|---|---|---|---|---|---|
| Cliff pack H bundle (rvdesignab) | $44.99 | Fab Standard | 5 个摄影测量崖体，独立块读作闭合体积 | 弱 | 宽阔，最强 |
| Realistic Cliffs and Rocks (Highpoly Forehead) | $30.00 | Unity Extension Asset | 大板状，件数/面数未取到 | 中 | 宽阔，强 |
| Vampawn Cliff Pack | $39.99 | Fab Standard | 大块尖锐崖体，20 件 | 弱 | 强 |
| Modular Stratified Cliffs (6173 Studio) | $37.99 | Fab Standard | UE-only，体积未验证 | 规则水平砂岩层（最明显） | 块状 |
| Wall builder rocks volume one (lucidstormcg) | $15.00 | Unity Extension Asset | 约 20 块扫描碎石，闭合体积明确 | 无 | 碎块 |
| Rocky Cliffs Modular Pack (Friday Night Studio) | $14.99 | Fab Standard | 12 件模块化，Unity+UE | 中 | 偏碎 |

没有任何候选同时清晰满足"闭合体积 + 不规则层理 + 宽阔断裂面"：B 类首选 Cliff pack H（体积+断裂面），层理需求需要二次加工或组合。

## 5b. B 类成熟资产调研（免费部分，预览 only）

数量 5 个，来源 Blendswap / Sketchfab。明细 JSON：`r3_b_assets/free_cc.json`。预览拼图：`r3_b_assets/sheet_b_free.png`。

| 候选 | 来源 | 许可 | 体积 | 层理 | 断裂面 |
|---|---|---|---|---|---|
| Layered Desert Rock Structure | Sketchfab | CC BY 4.0 | 闭合（预览判断） | **有**，分层凿面 | 有，边需锐化 |
| Eroded Cliffside 3D Rock 2 | Sketchfab | CC BY 4.0 | 闭合 | 弱 | 有，宽面好 |
| Free_cliff_rock | Sketchfab | CC BY 4.0 | 未知（底切断） | **强**水平层+垂直节理 | 有 |
| Alaskan Cliff Rock 9 Free | Sketchfab | CC BY 4.0 | 闭合 | 无 | 大而干净的断裂面，1M 面需减面 |
| Rock Pack Vol.1 | Blendswap | CC0 1.0 | 闭合（6 块全 360°） | 弱 | 有 |

其他检索结果：Fab 免费档 Megascans 崖体为 1×1–2×2m 表面扫描；Sketchfab 下载需登录（API 401）；Blendswap 下载需登录；Smithsonian/Thingiverse 403；ambientCG 无 3D 岩石；itch.io 免费页为低模。**均未下载任何网格**，体积与面数依据商品图/页面文字判断，购买或下载前需再核。

综合判断：免费档中 Layered Desert Rock Structure（层理最强 + 闭合体积）最接近 B 类需求；Free_cliff_rock 层理最好但体积未验证、仅适合作形态参考。B 类最终选择建议：商业 Cliff pack H 做主岩体 + 免费 Layered Desert 补层理，或先只买 Cliff pack H。

预览拼图（商业）：`r3_b_assets/sheet_b_commercial.png`；明细：`commercial.json`。价格均为页面标价，未选档、未购买。

## 6. 限制与下一步建议

- 本轮全部为无贴图灰模；不做贴图掩盖几何的评价。
- 组合仅含岩石，未与建筑、植被、道路组合；中央地面保持冻结等待岩体方案认可。
- 若岩壁小样方向获认可，建议下一步：在完整崖线上按本方法铺满西/后两壁，并把 mid/lo 层的密度提高一倍，再与中央地面同机位组合验证。
- 复现脚本：`Tools/r45r_r41_r3_walls.py`（灰模渲染）、`Tools/r45r_r41_r3_sheets.py`（拼图）、`Tools/r45r_r41_r3_orbit.py`（本地旋转序列）。

## 证据图（git / 云盘提交）

- `r3_walls/sheet_a_rock07.png` — rock_07 原始 vs v2 五视角
- `r3_walls/sheet_wall_west.png` — 西壁 3 角度
- `r3_walls/sheet_wall_north.png` — 北壁 3 角度
- `r3_walls/sheet_walls_crops.png` — 概念同机位两壁裁切
- `r3_walls/sheet_walls_concept.png` — 灰模与概念图并排
