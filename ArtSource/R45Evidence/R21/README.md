# R21 — R2.1 几何提取实验（2026-12-10）

状态：R2.1 完成，提交人工评审。R1 白模修订与 R4 未开始。
依据：R2 评审——原始网格未通过资产验收，需按对象处理表做几何提取实验；不做整岛自动封闭/全局平滑/详细资产。

## 1. 按标签分层的点云

手工标注 `ArtSource/R45R/01_analysis/structures_20261210.json`（建筑 5、树冠 5、农田 2，粗定位 ±15 px，仅用于剔除）；结合 R0 v3（岩面/植被/可建设）与 v2（岛轮廓/沙滩）掩码把 1,454,095 个有效点分为 9 类：

| 类别 | 点数 | 相对水面 z p1/p50/p99 |
|---|---|---|
| sea | 884,140 | -0.90 / 0.08 / 10.71 |
| beach | 30,401 | 0.08 / 0.45 / 1.58 |
| ground | 213,008 | 0.37 / 1.63 / 15.97 |
| cliff | 123,927 | 0.34 / 7.04 / 13.39 |
| vegetation | 84,388 | 2.78 / 10.17 / 15.14 |
| buildings | 55,725 | 0.78 / 2.48 / 5.98 |
| trees | 36,484 | 0.59 / 3.42 / 8.18 |
| fields | 19,964 | 0.74 / 1.40 / 2.38 |
| shore_rock | 6,058 | 0.42 / 1.27 / 2.33 |

叠加核对：`labels_overlay.png`；各类点云 `03_depth/r21/pc_*.ply`（本地，不进 git）。

## 2. 连续地表拟合（可信地表点，二次曲面，稳健迭代）

- 可信点：ground 类剔除深度断边（rtol 0.04）后 52,558 点（stride 2），内点 43,050（81.9%）。
- 残差（内点）：median 0.50、p90 1.27、p99 2.10、RMS 0.77（模型单位）。
- 可建设区局部坡度（拟合面梯度）：build_upper p50 21.5°/p90 24.8°、z_p50 2.87；build_village 9.9°/16.7°、1.43；build_lower 4.3°/9.1°、0.90。上层台地比 R0 的“平缓候选”读法陡，需评审确认。
- 图：`ground_height_top.png`、`ground_residual_top.png`（残差在台地转换带呈系统性条带，二次曲面欠拟合台地）。

## 3. 海面：近场拟合 + 远场弯曲

- 近场（r < 岛半径 25.7）：残差中位 0.063、p90 |0.32|——水面平面可信。
- 远场（r > 1.5×岛半径）：残差单调上翘至 +10.6——MoGe 远海曲面是伪影；R2.1 起几何只用近场水，远海点云剔除（灰模网格已删海面）。
- 曲线：`water_residual_curve.png`；数据 `03_depth/r21/water_check.json`。

## 4. 崖体统计（8 个 R0 岩面）

`03_depth/r21/cliffs_stats.json`，关键值（模型单位）：

| 岩面 | 平面 bbox e1×e2 | z p2/p50/p98 | 凸包面积 | bbox 体积线索 | 相机朝向中位 |
|---|---|---|---|---|---|
| west_upper | 6.0×21.5 | 2.35/6.31/8.98 | 55.7 | 368.9 | 0.73 |
| west_lower | 7.0×7.6 | -0.12/1.40/4.83 | 26.6 | 131.5 | 0.89 |
| nw_band | 12.5×15.4 | 4.08/6.69/8.20 | 58.1 | 239.3 | 0.77 |
| north_wall | 15.3×12.5 | 5.84/9.58/13.53 | 142.3 | 1093.4 | 0.91 |
| east_tower | 11.3×31.1 | 2.77/7.04/10.50 | 197.0 | 1523.5 | 0.83 |
| east_boulders | 8.2×16.2 | 1.73/4.19/6.47 | 82.0 | 389.2 | 0.91 |
| shore_rock_a | 2.4×3.4 | 0.07/0.85/1.29 | 5.9 | 7.3 | 0.79 |
| shore_rock_b | 3.5×4.2 | 0.46/1.42/2.31 | 11.5 | 21.3 | 0.87 |

体积为 bbox 线索（面积×z 跨度），不是封闭体积；背面不存在（单视图限制）。

## 5. 灰模渲染（统一材质 + 单一方向光）

- 陆地-only 网格：`03_depth/r21/mesh_land_stride2.ply`（141,403 顶点 / 279,000 面，剔除海面与深度断边后重建）；全海面网格保留在 R2 原文件。
- 四视角 `clay_concept.png` / `clay_top.png` / `clay_side.png` / `clay_three_quarter.png`：无原图颜色，Principled 灰材质 + Sun 方向光（EEVEE）。
- 已知：断边处白缝、树/屋处拉伸毛刺仍在（未平滑）。

## 6. 对照重绘实验（仅作对照，不替换原始）

- 工具链：本机 ComfyUI（127.0.0.1:8188）SDXL inpainting（`sd_xl_inpainting_0.1.safetensors`），掩码=建筑 5 + 树冠 5，两遍（seed 421 全掩码；seed 423 树区扩大重绘）。
- 结果：`03_depth/r21/concept_repaint.png`（第一遍）与 `concept_repaint2.png`（对照输入）。SDXL 仍少量重合成树木/帐篷/围栏——只作对照。
- 重跑 MoGe-2（同参数）：`control_stats.json`、`control_depth_compare.png`。
- 定量（各类相对“本推理自身”拟合地表的局部超出量，p50/p98）：树冠 2.96/7.57 → 0.58/5.67（树冠中位已贴地）；建筑 1.25/4.46 → 1.06/3.48。
- 注意：两次推理平面尺度不同（陆地区域宽 49.7 vs 42.5 单位，比例约 0.85–0.91），跨图比较只用各自基线内的相对量。

## 7. Depth Anything V2 Small 对照

- 模型 `depth-anything/Depth-Anything-V2-Small-hf`，Apache-2.0，transformers 5.27.0，30.6 s；输出为相对逆深度（越大越近），无公制尺度，仅作结构对照。
- 并排图 `da2_vs_moge.png`：整体布局一致（远海上高、岛中、近海前低）；DA2 更平滑，MoGe 保留掩码外无效区。
- `03_depth/da2/da2_meta.json` 记录版本与许可。

## 8. 模型与许可记录

| 模型 | 来源 | 版本/快照 | 许可 | 备注 |
|---|---|---|---|---|
| MoGe-2 ViT-L（含法线头） | hf-mirror → HF `Ruicheng/moge-2-vitl-normal` | snapshot `cb0e8bbd…` | MIT（Microsoft；repo LICENSE 另含 Apache-2.0 段落） | **流程偏差**：此前批准范围为 Small，R2 实际使用了 Large（vitl-normal）权重且未提前申请；已记录，后续扩大下载范围先报批 |
| Depth Anything V2 Small | HF `depth-anything/Depth-Anything-V2-Small-hf` | snapshot `5426e4f0…` | Apache-2.0（Large 为 CC-BY-NC-4.0，未使用） | 本次评审要求补充 |

权重缓存 `ArtSource/R45R/hf_cache`（gitignore）。

## 9. 交付物

- 本 README 与 10 张证据图（标签叠加、拟合高度/残差、水面曲线、四视角灰模、对照深度对比、DA2 对比）。
- 数据记录：`03_depth/r21/{labels_stats,ground_fit,cliffs_stats,water_check,control_stats}.json`、`labels.npz`、`concept_repaint(2).png`。
- 复现脚本：`Tools/r45r_r21_{labels,ground,cliffs,water,landmesh,clay,repaint,moge_repaint,control,da2}.py`。
- 原始点云/网格/深度数组只存本地（`03_depth/r21`、`moge_repaint`、`da2`，gitignore 覆盖大文件）。

## 待评审

1. 分层与剔除标注是否可用（建筑/树/农田粗框）。
2. 二次曲面拟合是否足以作为 R4 白模的地表基线，还是需要分台地/样条。
3. build_upper 坡度读数（21.5°）与 R0 “平缓候选”的冲突如何处理。
4. 对照重绘的残留在合成物是否影响结论采信。
