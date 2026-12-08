# R43 岛屿高清化与统一美术 — 交付报告

日期：2026-12-09。分支：`experiment/r42-art-recovery`。
建筑候选与岛屿对照在同一机位、同一 2:1 等距视角、同一时间（day, progress 0.25）下采集；E1/E2/E3 的昼/夜实验按各自文档说明采集。性能数据在 1920×1080 渲染目标上测量。

## 结论

1. **岛屿**：A3 Real-ESRGAN x4plus 再 2×（5476×4740，PPU 200）是唯一同时保住轮廓、alpha 和可读细节的候选；A2 Lanczos 与 A4 SDXL 放大没有增加有效信息，BC7 在该 NPOT 贴图上带 mips 会回退压缩格式。
2. **建筑**：C1（R40 模型 + 现有 C9/FLUX 合成，R42 sprite pass）四栋风格统一、清晰度最高、数据最全，推荐作为美术验收默认候选。C3（SDXL Union ControlNet 重绘 + 投影回模型）证明可行、轮廓 IoU=1.0，但对比度和细节只有 C1 的约 1/3。C2（Brushstroke Tools oil 风格）在本尺度失败。
3. **渲染**：保留 Built-in；现有 cel + 调色栈不会吃掉 A3 细节（cel 只作用于建筑）。E2 的 Built-in 3D 与 E3 的 URP 2D lit 都能跑通，但 URP 迁移不是本轮的必要条件。
4. **性能**：1080p 合成 120 栋压力场景下，精灵路线 avg≈11 ms、P95≈14.6 ms；R41 3D 路线 avg≈21 ms、P95≈26.7 ms（CPU render 线程 19.6 ms 为瓶颈）。真实 day2 存档（53 栋、45 人口）精灵路线 avg 8.15 ms、P95 10.62 ms。60FPS 目标在精灵路线成立（P95），3D 路线在 120 栋不成立。
5. **功能回归**：选定 26 个 PlayMode 用例全部通过（建造/拆除/地面层/道路/昼夜/悬停淡出/存档隔离）；含结局的完整套件仍复现已知的 Finale/HighPopulation 卡住，未作为本轮失败。真实存档 SHA256 全程未变。

## 证据索引

- 岛屿放大：`compare_island_day.png`、`roi_{flowers,cliff,beach,trees}_compare.png`、`sharpness.json`
- 3D 岛：`ArtSource/R43Island/b1/{color,normal,depth,ao}.png`、`b2/island_b2.fbx`
- 建筑参考板：`p3_reference_board.png`
- 建筑候选：`p3_c1_vs_current.png`、`p3_routes.png`、`p3_c2_attempts.png`
- 游戏内合成：`p3_island_routes.png`
- 渲染实验：`e1_fx_sheet.png`、`e1_night_sheet.png`、`e2_route_sheet.png`、`e2_time_sheet.png`、`E3-urp/e3_urp_{25,70,95}.png`
- 性能原始数据与截图：`perf/`
- 测试结果：`perf/tests_26.txt`

![岛屿放大对照](compare_island_day.png)
![建筑三路线](p3_routes.png)
![游戏内 current/HD/3D 合成](p3_island_routes.png)

## 三路线对比

| 维度 | current 精灵 | C1（R40 + C9/FLUX） | C3（ControlNet + 投影） |
| -- | -- | -- | -- |
| 清晰度（alpha 内 grad mean） | 16.9–33.6 | **19.8–22.6** | 6.6–9.3 |
| 饱和度（alpha 内） | 0.37–0.46 | 0.25–0.34 | 0.19–0.31 |
| 风格一致性 | 高对比动画描边，与岛面水彩割裂 | **与岛面同一水彩色域** | 更“绘画化”，但亮草地上发灰 |
| 生产成本 | 已有 | 复用 R40（单栋 FLUX 22–32 s）+ R42 pass | pass 10 s + SDXL 896² 30 步 + 投影 + pass；每栋 1 条 prompt |
| 数据完整度 | 仅 sprite | **color/normal/depth/AO/glass/shadow + anchors** | 同 C1，全部四栋 |
| 运行成本 | 低 | 低（同 sprite） | 低（同 sprite） |

C1 与 C3 的 alpha IoU = 1.0（四栋），色彩 MAE 54–73；说明两条路线的轮廓一致，差异在表面绘画。C2 两次尝试（Feathery / Fat）分别呈稀疏笔触和“绒毛”外溢，保留在 `p3_c2_attempts.png`，不作为候选。

## 岛屿与渲染

- P1：源画只有 1344 px 宽；A3 x4plus 2× 是清晰度上限；alpha 与源画一致（IoU 1.0，最大差 0），颜色漂移 MAE 3.07。
- P2：B1/B2 用 43,658 顶点 / 42,110 面反投影重建，轮廓 IoU 0.988；B2 的 NPOT 贴图必须关 mips，否则编辑器出现斜向棕色条带。Brushstroke Tools 1.2.3 在岛面和建筑上都未通过，记录在 P2/P3 文档。
- E1：cel 只作用于建筑（全图 MAE 0.48），调色层 MAE 5.2 但无纹理损失；两者都不吃 A3 细节。
- E2：Built-in 3D 用 Standard + 五套材质预设跑通；建筑落位用高原深度公式 `z=1.732*(y-islandY)-1.766`。
- E3：URP 14.0.11 + 2D Renderer + Sprite-Lit-Default 跑通；玩家构建里 Light2D 的排序层列表必须用反射写 `m_ApplyToSortingLayers`，否则精灵全黑。B1 法线是物体空间，Secondary Textures 的正确接线仍待补。

## 性能（1920×1080，2× MSAA，编辑器 Play Mode）

合成压力场景 120 栋（每型 30 栋）：

| 路线 | avg ms | P95 | P99 | GPU ms | CPU render ms | VRAM MB | 纹理 MB |
| -- | -- | -- | -- | -- | -- | -- | -- |
| current 精灵 | 11.11 | 14.62 | 53.96 | 2.88 | 5.94 | 329 | 179 |
| C1 精灵 | 10.93 | 14.83 | 46.38 | 3.52 | 7.49 | 302 | 152 |
| R41 3D | 21.08 | 26.67 | 57.88 | 7.66 | 19.57 | 378 | 201 |

真实 day2 存档（53 栋、45 人口）：

| 路线 | avg ms | P95 | P99 | GPU ms | CPU render ms | VRAM MB | 纹理 MB |
| -- | -- | -- | -- | -- | -- | -- | -- |
| current 精灵 | 8.15 | 10.62 | 31.80 | 7.00 | 3.65 | 318 | 179 |
| C1 精灵（4 栋替换） | 8.16 | 11.06 | 21.69 | — | 3.47 | 321 | 183 |

说明：P99 的 20–54 ms 是少量顿帧（GC/加载），不是持续掉帧；精灵路线 P95 均在 16.67 ms 内。3D 路线在 120 栋时 CPU render 线程 19.6 ms，已超过 60FPS 预算。测量为编辑器 Play Mode，玩家构建通常更快（R42 构建版 57 栋 avg 1.21 ms），因此上述数字是保守上界。

构建版 `Builds/Windows_R43` 可用 `-r43c1` / `-r43c3` 预览候选；`-batchmode -r41density 120` 的构建版读数为 avg 0.32 ms，但 `gpuMs=0`、`Screen=1422×693`、截图为空白，判定为无窗口/无真实呈现，不作为 1080p 证据（`perf/perf_build_batchmode_c1_120.txt` 仅留档）。60FPS 结论基于编辑器 1080p RT 的 avg/P95。运行时替换已在编辑器 Play Mode 验证：四栋根 SpriteRenderer 的纹理分别为 `c1_bungalow` / `c1_hut` / `c1_shop` / `c1_tower`。

## 功能回归

- `R41TestRunner.StartPlayNames` 选定 26 个用例：Gameplay 10（开局/换日/施工/作物/租金/道路/存档/商业/农田）、TownLife 1、GroundLayer 4（门前土台/拆除重建）、Lighting 9（窗光/方向/色罩/夜蓝/悬停淡出）、SaveIsolation 2。结果 **26 / 26 通过**（`perf/tests_26.txt`）。
- 未直接覆盖：建筑遮挡排序、走位寻路。遮挡依赖 `IsometricSorter` 的 order 公式，寻路由 TownLife 走位间接观察；需要时补专门用例。
- 完整套件仍会在 Finale/HighPopulation 处长时间不结束（R41/R42 已记录的机器相关 flake），本轮未计入失败。

## 存档安全

- 真实存档：`C:\Users\26494\AppData\LocalLow\玉振翼工作室\第十一日\savegame.json`，day 2 / 53 栋 / 45 人口。
- 所有 Play Mode、密度测试、真存档测量前后 SHA256 均为 `c15e99d1dc42eb89bb87f2b00b42385ab56a68020469b39f4217f1deea8ea841`。
- 真存档测量通过 `SaveIsolationBootstrap` + 固定隔离目录复制运行，写入只落在 `_simshots/r41_dense_save_run`。

## 复现

```bash
# 岛屿 A3（已有产物）
blender.exe -b --python Tools/blender_r43_island.py -- passes
# 建筑 C1（R42 pass）
blender.exe -b --python Tools/blender_r42_sprite_pass.py -- bungalow hut shop tower
# 建筑 C3
blender.exe -b --python Tools/blender_r43_c3_passes.py -- bungalow 896
comfy run --workflow ArtSource/R43Workflows/c3_bungalow.json
blender.exe -b --python Tools/blender_r40_project.py -- bungalow \
  ArtSource/R40Blender/guides/bungalow_guide.blend \
  ArtSource/R43Buildings/c3/bungalow_paint_1200.png ArtSource/R43Buildings/c3/proj
R42_SRC=ArtSource/R43Buildings/c3/proj R42_OUT=ArtSource/R43Buildings/c3/sprites \
  blender.exe -b --python Tools/blender_r42_sprite_pass.py -- bungalow
# 1080p 性能（编辑器；density 文件为数量，load 文件触发真实存档副本）
echo 120 > _simshots/r41_density.txt
# Play Mode -> _simshots/r41/perf_dense_<tag>_<n>.txt

# 构建版候选预览（默认资产不变）
BuildTool.BuildWindowsR43()          # -> Builds/Windows_R43
Builds/Windows_R43/第十一日.exe -r43c1
```

## 已知问题 / 下一步

- C3 的红瓦/披屋投影有方向性拉伸，饱和度不足；需要更强结构控制或二轮 prompt 后再评估。
- C2 需要自定义水彩笔刷与部件 mask，成本高于 C1/C3。
- E3 的法线 Secondary Textures 未接线；URP 迁移不作为默认。
- 遮挡/寻路无专门用例；3D 路线在 120 栋时需合批或减少可见建筑才能守住 60FPS。
- 全部候选停留在 `Assets/Resources/R43P3/`，未替换任何默认资产；等待美术验收后再接入。
