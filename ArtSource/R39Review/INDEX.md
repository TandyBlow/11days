# Round 39 评审材料索引

所有图为 PNG，草地背景 `#76924E`；游戏尺度按 4×4 足迹底座 163px（1080p、144px/世界单位）。

## 1. 全量陈列

- `all14_r38_gamesize.png` — R38 候选 14 栋同背景游戏尺度
- `all14_r39_gamesize.png` — R39 final 候选 14 栋同背景游戏尺度
- `pairs_r38_r39_gamesize.png` — 逐栋 R38（左）/ R39final（右）并排

## 2. 八栋逐栋三联（原画 / R38 / R39final，2×）

`closeup_Resident_01_final.png` 平房 · `closeup_Resident_02_final.png` 高脚屋 · `closeup_Resident_03_final.png` 石头房 · `closeup_Resident_04_final.png` 塔楼 · `closeup_Shop_1.png` 路边摊 · `closeup_Shop_2.png` 小店 · `closeup_Shop_4.png` 鱼店 · `closeup_Tower.png` 瞭望塔

## 3. 实验（`experiment/`）

- `hut_deck_ABCD.png` — 高脚屋甲板：base / A 整图 / B 局部 / C 局部+结构线稿 / D FLUX
- `stone_roof_ABCD.png` — 石头房屋面：同上
- `hut_denoise_model.png` — B d0.25 / d0.45 / d0.55 / Cheyenne d0.45
- `stone_chimney_inpaint.png` — SDXL Inpainting + InpaintModelConditioning 0.65/0.85（证明会改设计）
- `tower_stone_D.png` — 塔楼石材 FLUX（证明会改窗）

## 4. 透明通道证据

- `alpha/tower_dark.png` — R38 瞭望塔支柱间 38,424 不透明黑像素（红）
- `alpha/shop2_dark.png` — R38 小店开放货台黑区（红）
- `alpha/src01_holes.png` — 平房原画封闭透空（红）
- `alpha/src03_holes.png` — 石头房原画破损瓦透空（红）
- `alpha/shop2_grass.png`、`alpha/tower_grass.png` — R39 同区域透出草地

## 5. 游戏内与构建（`ingame/`、`../round39/build/`）

- `ingame/final_dense_day.png` — R39Final 安装态，dense 镇第 4 日近景白天，1920×1080
- `ingame/final_dense_night.png` — 同机位夜间（DayLighting 0.99），喷泉/窗光/气泡/遮挡
- `ingame/r39_ingame_day.png` — 初始岛，两栋新平房接地与阴影
- `ingame/lineup_r39final.png` — 安装态建筑陈列导出
- 构建：`Builds/Windows_R39/第十一日.exe`（309 MB，Succeeded），元数据见 Drive `round39/build/build.md`

## 6. 可复现

- `workflows/*.json` — 可导入 ComfyUI 的 API 工作流（A/B/C/D + SDXL Inpainting + Cheyenne）；LoadImage 使用 `r39_base/mask/line/ref/struct.png` 占位名
- `R39Final/manifest.json` — 14 栋最终稿来源
- `R39Research/matrix.json`、`stability.json`、`out_of_mask.json`、`alpha_fix.md`
- `R39Inpaint/runs.jsonl` — 每次运行的参数/耗时/掩码外变化

## 7. R40 评审收尾（`r40/`）

- `../R39Research/R40-CLOSURE.md` — 评审意见的逐项处理（屋顶透明、路边摊落地、瞭望塔光效、PPU、构建运行、稳定夜间）
- `r40/Resident_01_final_filled_grass.png`、`r40/Resident_03_final_filled_grass.png` — 屋顶透空填充后
- `r40/shop1_v2_grass.png` — 路边摊石铺散水与道具落地
- `r40/tower_top_orig.png`、`r40/tower_top_newbase.png` — 瞭望塔光效恢复
- `r40/build_r39_shot.png` — 候选构建运行截图（隔离存档，1920×1080）

## 8. 未决

- 塔楼垛口立体感（石材/檐口已处理）、路边摊底部、PPU 重算、第十日战斗/交互回归 — 见 `docs/ROUND39-REPORT.md` 第 11 节。
