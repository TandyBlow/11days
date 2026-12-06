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

## 未决问题

- FLUX（FLUX.2 Klein 4B 8.4GB / FLUX.3 Klein int8 ~11GB）未测：需先把模型库迁到 D:（extra_model_paths.yaml），显存临界。Qwen-Image-Edit-2511 需 ~31GB 权重，排除。
- 实机同机位截图：已完成（`_simshots/r38_ingame_four_1080.png` / `_720.png`，Drive `round38/ingame/`）。四栋为手工实例化、不经过网格注册与 GroundShadow/窗光/排序逻辑，接触阴影缺失；网格内建造流程与阴影重标定未验证。
- 其余 10 栋建筑尚未建顶点共享平面；批量前需用户确认四栋试点的美术质量。
- 高脚屋底宽只能由模型侧保证（开敞底层栅格不可测）。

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
