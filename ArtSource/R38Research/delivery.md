# Round 38 交付说明：可复现的建筑美术生产流程

日期：2026-12-07。目标：统一透视（地面轴 ±26.565°、竖直线 90°）、结构完整、保留原画设计，并能在本机（RTX 4060 Laptop 8GB / 16GB RAM）复现。

## 结论

生产管线 = **逐平面单应变换（几何，Tools/vertex_assembler.py）→ 结构参考低强度修复（质感，ComfyUI V2 Cheyenne / V3 SDXL）→ 整合锚定（Tools/integrate_r38_redraw.py）→ 固定验收（Tools/accept_building.py）**。

依据：
- 18 张对照矩阵（高脚屋/鱼店 × 3 方案 × 3 种子）：整图 img2img（V1）必然弯底（鱼店实测 29.74°/147.26°，偏差 3.2–6.2°，底宽 389–414 vs 566）；结构参考（V2 Cheyenne / V3 SDXL）保几何（鱼店 3/3 双角 26.57/153.43、底宽 565–568）。记录：`ArtSource/R38Plane/matrix/report.md`、`clean_analysis.json`。
- 四栋试点拼合稿经整合后通过固定验收（旧原画四栋全部不通过：底宽 494/28/445/456 vs 566）。

## 交付物

| 项 | 路径 |
|---|---|
| 外部研究（引用）| `ArtSource/R38Research/research.md`、`sources.json` |
| 实验矩阵记录 | `ArtSource/R38Plane/matrix/report.md`、`matrix_log.json`、`clean_analysis.json`、`hut_sheet.png`、`fishshop_sheet.png` |
| 可导入 ComfyUI 工作流 | `ArtSource/R38Workflows/{normal,struct,repair}.json`（API 格式，拖入画布即自动排版；先运行 `Tools/r38_batch.py` 的 stage 函数准备输入图）|
| 统一结构模型 | `ArtSource/R38Plane/r01_plan_v2.json`、`r02_plan_v5.json`、`r04_plan_v2.json`、`tower_plan.json`（顶点共享；世界单位 500px/unit，4×4 占地 → 566px）|
| 渲染模板 | `Assets/Editor/IsoRefRig.cs`、`BuildingStructRig.cs`（SplashScene 内渲染 _sil/_depth/_block）|
| 验收工具 + 负例 | `Tools/accept_building.py`、`Tools/test_accept_building.py`（6/6 用例）|
| 四栋试点成品 | `ArtSource/R38PilotOut/`（house/hut/tower/shop + four_pilots_sheet.png）|
| 生成器 / 整合器 | `Tools/vertex_assembler.py`、`Tools/integrate_r38_redraw.py`、`Tools/r38_batch.py`、`Tools/r38_matrix.py` |

## 验收工具规则（固定，含负例）

1. 裁切：左右/上边 2px 内无内容；底缘 3px 内且触底段中心在画布中线 ±10px（pivot 0.5,0 锚定；偏心=裁切或锚点错误）。
2. 实际线段（Canny+Hough）：≥1 条 ≥40px 竖线偏差 ≤1°；轴线段总长 ≥100px；左半 ≥80px 上行轴（26.565±2°）、右半 ≥80px 下行轴（153.435±2°）。
3. 接地：菱形双角 ±2°，或支撑点跨度与占地相符，或左右两侧实测轴向线段成立。
4. 底宽：下缘包络跨度 ±20px；开敞底层（包络列 <180/侧）记 `unverified`，宽度由结构模型侧保证。
5. 负例：正确等距盒 PASS；30° 斜底、3° 歪柱、偏心裁切、侧边出血、平底盒全部 FAIL。

## 成本（实测）

- SDXL/Cheyenne 单张 640×1000、28 步：45–78 s（8GB 显存单队列，模型切换含加载）。
- 逐平面拼合：四栋试点人工标定顶点/平面（每栋 1–3 小时量级）；脚本运行 <10 s。
- 磁盘：模型 26GB checkpoints；4.78GB diffusers UNet 中间件可重建、无引用、未删除。

## 失败案例（不要重走）

- 整图 img2img（含 Cheyenne）：底边必弯（26.57°→23.2–29.7°）。
- SDXL Inpainting 补甲板：InpaintModelConditioning 可用，但只改色不重建结构。
- 结构灰模重绘（struct mode）：结构保住了，原画设计（平房蓝顶、高脚屋原貌）丢失。
- 自行添加的栏杆柱（无横梁）被评审判为设计污染；原画无栏杆 → 已删除（r02_plan_v5）。
- 用结构剪影强制缩放整合（旧 integrate 行为）：平房被误缩 1.45×，且 alpha 被旧剪影裁掉构件。

## 方向实验结论（B/C 已测，A 待下载）

- B（结构渲染→AI 水彩化）：用真实结构块（原木墙层/窗/门/烟囱/台阶/屋檐）+ SDXL repair（lineart 0.55 + IP 原画 0.55 + denoise 0.45）→ 结构完整保留、材质仍接近平涂色块，未达原画纸感。可作"缺件补建后的统一质感"环节，不能替代逐平面保真。
- C（Blender UV Project 单视角投射）：几何由代理网格决定（26.0/153.9 达标），但单相机把整张原画按一套视锥铺到所有面，贴错区域、严重拉伸 → 单视角投射不可用；逐面投射等价于 Python 单应且更手工。负面警示范例：几何正确≠原画正确。
- A（FLUX.2 Klein 4B，Apache-2.0）已实测 4/5 项：原画+视角指令（左底 12.09°、宽 688 vs 566）、原画→结构参考（32.74°）、结构块+水彩材质（8.13°）、多参考图输入（展平 API 工作流 `flux2_multiref_api.json` 成功运行，出图质量最高但 32.74/147.26°）；视角 LoRA 经查不存在（multiple-angles LoRA 属 Qwen）。峰值显存约 4.4GB、RAM 约 2GB，640² 不 OOM。结论：出图质量高但相机约束不可控，作风格参考/掩码内贴图补绘，不替代几何管线。证据 `ArtSource/R38Blender/flux2_*.png`、Drive `round38/flux/`。

## 未决问题

- A 已补齐（见上）；多参考模板经展平 API 工作流运行成功，原 UI 模板在本机 comfy-cli 转换只执行单图分支（已绕开）。
- 实机已补并完成过一次完整安装验证：14 张新稿 + Tower meta + 14 prefab 气泡偏移曾安装并通过正常 prefab 路径的 dense 镇白天/夜间 1920×1080 验证（`round38/installed/`：气泡落屋顶正上方、窗光落窗、接地阴影齐全）。**按"候选资产不覆盖正式素材"的约束，安装已回退**（官方贴图恢复原样）；`Tools/install_r38_assets.py` 可在签核后一键重放同一安装（已验证的逻辑）。此前的换图验证（四栋/扩展/悬停/遮挡/战斗/全陈列）与 Round 37 对照（`r37_vs_r38_day/night.png`）均保留。
- 扩展已完成全部 14 个建筑资产：4 栋试点 + 石头房、合院、大豪斯(Resident_07)、路边摊(Shop_1)、小店(Shop_2)、中店(Shop_3)、陶罐店(Shop_5)、大店(Shop_6)、农田、瞭望塔(Tower) 共 10 栋初测后新增；全部通过拼合+整合验收（`asset_status.md` 28 行：新稿全 PASS、旧原画多数 FAIL），石头房/合院/路边摊已实机换图确认。平面见 `ArtSource/R38Plane/*_plan.json`，成品 `ArtSource/R38ExtOut/`。单栋成本 15–60 分钟（多数一次成型）；大豪斯右檐已修复（源画右缘加 48px + SDXL Inpainting 补画 + 平面右角点更新，集成稿 PASS，对比 `r06_v2_corner_int_compare.png`；此前记录为源素材上限，实为平面把墙缘钉在了画布外背景上）、中店沙地裙边按足迹裁切属设计取舍、大店已升级 v3（填充区域采样邻近石纹/灰泥纹理，3× 无可辨接缝）；合院内院与大店白墙已分别用 v2 修复（`r05_plan_v2.json`、`rshop6_v2_plan.json`）；瞭望塔安装时须用 `ArtSource/R38ExtOut/Tower.png.meta-ready`（pivot 0.5/0）。
- 高脚屋底宽只能由模型侧保证（开敞底层栅格不可测）。


## 自动化无法验证、需人工查看的项目

- 原画质感与笔触（水彩纸感、材质层次）——只能对照原画目检（见 five_before_after.png）。
- 设计元素完整性：高脚屋左檐破渔网、鱼店左侧垂布、屋顶破损透空的位置与形态。
- 窗口暖光/气泡的视觉位置是否自然（已用锚点数据+实机截图复核，但"好看"无法自动判定）。
- 接地阴影与道路的融合、建筑间遮挡排序在复杂布局下的观感。
- 合院内院立面的压缩感、平房屋顶雪损对比度。
上述项目在每轮评审中以原画对照+实机 1080p 截图人工确认；自动验收只兜底几何/裁切/宽度/锚点。

## 复现步骤

```
# 1) 拼合某个备选稿（例：高脚屋）
D:/software/Anaconda/python.exe Tools/vertex_assembler.py Assets/Sprites/Resident_02_final.png ArtSource/R38Plane/r02_plan_v5.json ArtSource/R38Plane/r02_v9.png
# 2) 结构参考修复（可选，ComfyUI 需运行）
R38_MODE=repair R38_REPAIR_SRC=ArtSource/R38Plane/r02_v9.png R38_REPAIR_OUT=ArtSource/R38Plane/r02_v9_repair.png D:/software/Anaconda/python.exe Tools/r38_batch.py
# 3) 整合（世界单位稿传 target_scale=1.0；AI 稿走默认自动缩放）
#    python -c "import sys;sys.path.insert(0,'Tools');import integrate_r38_redraw as I;I.OUT='ArtSource/R38PilotOut';I.integrate('Resident_02_final','ArtSource/R38Plane/r02_v9.png',target_scale=1.0)"
# 4) 验收
D:/software/Anaconda/python.exe Tools/accept_building.py ArtSource/R38PilotOut/Resident_02_final.png
```
