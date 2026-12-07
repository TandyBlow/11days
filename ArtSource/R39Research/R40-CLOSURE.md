# Round 40 — R39 评审收尾（2026-12-07）

评审结论：R39 暂不通过美术验收，不合并 main。按评审给出的收尾范围执行，不开展大规模二维修图。

## 1. 屋顶透明错误（平房 / 石头房）

- 平房 `Resident_01_final`：封闭透空 9,168 px、石头房 `Resident_03_final`：20,832 px。用 FLUX 局部编辑按周围瓦片/石墙补绘，然后把孔内 alpha 置 255。
- 结果：两栋封闭透空归零；屋面连续、无绿色斑块。证据 `ArtSource/R39Diag/Resident_01_final_filled_grass.png`、`Resident_03_final_filled_grass.png`。
- 说明：原画的"破损瓦"透空属设计行为，按评审要求改为实体瓦面；如后续要保留破损，应作为明确的局部设计重新制作。

## 2. 路边摊落地结构（Shop_1）

- 新增 `apron` 地面平面（原画石铺散水，z=0），道具（果摊/木箱/手推车）原先落在 z<0（埋进地面），底部抬回 z=0.002。
- 结果：石铺散水、果摊/木箱底座、门前地面完整；`Tools/r40_plan_stall_ground.py`、`ArtSource/R39Planes/rshop1_plan_v2.json`。
- 验收：PASS；底座宽因散水外缘不规则记 `unverified`（足迹以 BuildingData 4×4 为准）。

## 3. 瞭望塔水晶光效

- 根因：`vertex_assembler` 用 `alpha_composite` 产生预乘 RGB，半透明光晕的 RGB 被乘以 alpha，整合后光晕发暗/消失。
- 修复：整合前对拼合稿做 straight-alpha 还原（`unpremultiply`），恢复光晕与光线。
- 结果：`ArtSource/R39Out/Tower.png` 与 `R39Final/Tower.png` 水晶高光/光线恢复；对比 `tower_top_orig.png` / `tower_top_newbase.png`。

## 4. PPU 校准

- 按 prefab 实际缩放与 4×4 足迹世界宽重算：`PPU = 566 × 0.2 / 1.131 = 100.1`（14 栋 lossyScale 均为 0.2；原 PPU 86.5–100）。
- `Tools/r39_install_temp.py` 安装时写 PPU 100.1、Tower pivot 0.5/0；恢复时还原 14 份 meta（`ArtSource/InstallBackup/metas/`）。
- 实机验证：底座菱形与网格足迹一致（截图中建筑与喷泉/道路/树的比例正确）。

## 5. 候选构建运行验证

- 构建：`Builds/Windows_R39`（11:33，12.8 s 增量，Succeeded；构建时安装最终素材 + PPU 100.1）。
- 运行：`第十一日.exe -savedir _simshots/build_r39_run -loadsave -shot _simshots/build_r39_shot.png -shotdelay 6 -screen-width 1920 -screen-height 1080`。
- 结果：退出码 0；截图 1920×1080（`_simshots/build_r39_shot.png`）；日志 `[BuildAutoPlay] 存档隔离`；真实存档 md5 `2de8db01…` 未变。

## 6. 稳定夜间光照

- 场景加载后先以 timeScale=1 等待 300 帧（第 4 日开场横幅结束），再冻结并同时应用 `DayCycleVisual.Apply(0.99)` + `DayLighting.ProgressOverride=0.99`。
- 结果：`ArtSource/R39Review/ingame/final_dense_night.png`（1920×1080，深蓝夜色、窗光、喷泉光、无开场横幅）。白天同机位：`final_dense_day.png`（PPU 100.1）。

## 7. 仍留给 Blender + Unity 三渲二实验分支的问题

- 高脚屋支柱/楼梯/平台的空间关系；
- 塔楼顶部厚度与平面拼贴感；
- 鱼店雨棚与其他建筑的绘画风格差异；
- 透视统一不能只靠二维测量验收（14/14 PASS ≠ 实际透视全部正确）。

## 8. 本轮证据索引

- 屋顶填充：`ArtSource/R39Diag/Resident_0{1,3}_final_filled_grass.png`
- 路边摊：`ArtSource/R39Diag/shop1_v2_grass.png`
- 瞭望塔：`ArtSource/R39Diag/tower_top_orig.png`、`tower_top_newbase.png`
- 实机白天/夜间：`ArtSource/R39Review/ingame/final_dense_day.png`、`final_dense_night.png`
- 构建运行：`_simshots/build_r39_shot.png`、`_simshots/build_r39_run/player.log`
- 构建元数据：`ArtSource/R39Review/build.md`
