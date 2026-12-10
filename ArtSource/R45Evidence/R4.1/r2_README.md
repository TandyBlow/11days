# R4.1 第二轮 —— TripoSR 与资产路线（2026-12-10）

状态：完成并提交评审。按指令在 R4.1 第二轮后停止，不进入 R5。
批准执行：TripoSR、Poly Haven、Kenney Nature Kit 已下载；Rock Generator、SAM 3D Objects 未下载。
中央可建设地面保持冻结，未改动。

## 1. TripoSR 本机环境（已验证）

- 环境 `ArtSource/R45R/env_triposr`：Python 3.11.15、torch 2.5.1+cu121、transformers 4.35.0。
- 权重 `stabilityai/TripoSR` `model.ckpt` 1,677,246,742 字节（MIT），HF 非门控。
- 包装脚本 `vendor/triposr/infer_custom.py`：跳过 rembg/torchmcubes，用 skimage marching cubes；
  输入 RGBA 时按官方 `resize_foreground(0.85)` 裁剪到 alpha 包围盒（与 run.py 一致）。
- 8GB 显存（RTX 4060 Laptop）可跑：torch 峰值 2.32GB，单次 7–10 秒（含 MC 256³）。

## 2. 输入（`r2_inputs/`）

每样本 4 类输入 + 1 张真实照片对照：
- 原画精细抠图：手工多边形（JSON 存档），3px 收缩去绿边；
- 白底独立图 + SDXL 补全（`*_iso_repaint.png`）：掩码为植被覆盖带（A 36px、B 30px 带）；
- 整图重绘（`*_repaint.png`）：保留场景语境的对照输入；
- 真实照片对照：Wikimedia Commons，James St. John，CC BY 2.0（`photos/sources.json`）。

已知缺陷（未修饰）：A 抠图灌木接触带残留 10–15px 绿边（侵蚀减轻）；B 抠图为三块分离面
（顶岩台 + 中部突块 + 下部岩体），不是单一实体；B 的 SDXL 补全在掩码大的区域仍生成灌木。
输入总览：`r2_inputs_sheet.png`。

## 3. TripoSR 结果（`r2_triposr/`，每个 12 视角灰模）

| 输入 | 面数 | 时长 | torch 显存峰值 |
|---|---|---|---|
| rockA_cutout | 175,178 | 7.4s | 2.32GB |
| rockA_iso_rp | 177,066 | 7.6s | 2.32GB |
| rockA_repaint（语境） | 155,274 | 7.6s | 2.32GB |
| rockA_photo | 231,962 | 7.7s | 2.32GB |
| rockB_cutout | 90,268 | 7.5s | 2.32GB |
| rockB_iso_rp | 99,770 | 7.6s | 2.32GB |
| rockB_repaint（语境） | 203,450 | 7.8s | 2.32GB |
| rockB_photo | 180,814 | 7.1s | 2.32GB |

判断（见 `r2_triposr_sheet.png`）：
- 原画抠图与白底补全 → 薄浮雕块（A 侧面厚度约 0.1–0.15 倍宽；B 近薄片）。单图重建不能从“面”恢复体积。
- 整图重绘（含语境）→ 团块，形体不可用。
- 真实照片 → 有厚度的块状岩体，是唯一接近“独立岩石资产”的输入类型。
- 结论：概念图 A/B 是崖面局部而非独立岩石；TripoSR 只能给出浮雕片，可作背景小岩片来源，
  不能替代主美术岩石建模。

## 4. Poly Haven 资产（`r2_polyhaven/`）

- 来源与许可：`rock_07`、`rock_face_02`（CC0 1.0，polyhaven.com），glTF+BIN，MD5 已核对；
  面数 14,844 / 29,566。来源记录 `polyhaven_assets.json`；缩略图评审 `contact_sheet.png`。
- 选型理由：rock_07 有宽倾斜顶面与平面断裂侧；rock_face_02 呈不规则层理/错位，
  但为扫描壳体（侧视近零厚度），只能作层理参考。
- 修改（`r2_polyhaven_mod_sheet.png`，同机位原始→修改对照）：rock_07 比例调整
  （宽×1.15、高×0.88、前倾 7°）；rock_face_02 Solidify 0.12 加厚并倾斜——边缘出现壳层碎屑，
  判定不适合直接使用。
- 建议：B 类（层理岩体）需要封闭体量资产或另行建模；若继续资产路线需另选/申请下载。

## 5. Kenney 对照（`r2_kenney/`）

Nature Kit（CC0），`rock_largeA/C` 仅 80/72 面；低多边形风格与原画差距大，仅作对照。

## 6. 判断（待评审）

- 概念图岩石路线排序：Poly Haven 资产修改（rock_07 已有可用雏形）> 程序化（第一轮）>
  TripoSR（浮雕片）> Kenney（对照）。
- 下一步建议（未执行）：a) 以 rock_07 为基础做 A 类正式造型修改（顶点级调整断裂面/顶面）；
  b) B 类申请一件封闭层理岩石，或程序化+手工雕刻；c) 中央地面保持冻结；d) 不进入 R5。

## 7. 文件与复现

- 脚本：`Tools/r45r_r41_r2_{grid,zoom,matte,repaint,checkdiff,photos,manifest,isolate,alpha,sheets,modify}.py`、
  `r2_triposr/render_objs.py`。
- 复现要点：
  - 抠图/掩码：`python Tools/r45r_r41_r2_matte.py`
  - 补全：`python Tools/r45r_r41_r2_repaint.py rockA --seed 412 --base ... --mask ... --out ...`
  - 推理：`python vendor/triposr/infer_custom.py <in.png> <out.obj>`
  - 渲染与拼图：`blender -b --python r2_triposr/render_objs.py -- ...`、`python Tools/r45r_r41_r2_sheets.py`
- 权重、环境、原始 OBJ 在本地（`vendor/`、`env_triposr/`、`*.obj` 已 gitignore）；云盘只放评审图与本报告。
