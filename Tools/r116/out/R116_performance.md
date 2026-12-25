# R11.6 性能与资源报告

- 环境：Windows 11，Release Player（`Builds/Windows_Unity6/第十一日.exe`），1600×900 窗口；未构建 APK，未测 Android 真机。

## 静态贴图与内存估算（`perf_static.json`）

- 正式普通目录 96 项，运行时引用唯一贴图 157 张；解码 RGBA32+mipmap 估算：修复前 1093.31 MB → 修复后 1149.90 MB（净增 +56.59 MB）。
- 新美术 53 张：全部 1200×1200 RGBA，源文件合计 37.61 MB，解码估算 388.18 MB（1200×1200×4×4/3 = 7.32 MB/张）；导入设置：PPU 100、maxTextureSize 2048、Uncompressed、mipmap on、Readable on、Trilinear。
- 图标：23 张 256×256（解码 5.75 MB），Uncompressed、无 mipmap、Bilinear。
- 修复前口径：A/B/C 原地替换的 45 张旧原画同样为 1200×1200（大小不变）；8 项 D 占位（`r3_placeholder_*`，256×256）替换为 1200×1200 新原画，是净增来源。
- 重复贴图：运行时引用的 157 张唯一贴图中 0 组重复；工程内另有 4 个 `_np` 档口无垫变体文件与普通版字节相同（`r60_flower_cart/vegetable_stall` o0/o1；`R60StallNoPad` 默认 true 时运行时加载 `_np`，两者同图因此碰撞盒一致），属冗余副本，记录待后续去重。

## 运行时实测（`r116_perf`，Release Player，空闲桌面）

- 启动到场景脚本可交互：**5.3 s**（`Time.realtimeSinceStartup`，含 splash/菜单→Continue 流程）。
- 目录打开/构建加载：逐项实例化 96 项目录并完成视觉对齐共 **36.74 ms**（平均 0.383 ms/项，最大 9.895 ms/项）；结束后贴图 274 张 / 1166.82 MB，Sprite 253 个（拟合副本 0）。
- 动态 Sprite 释放：拟合前 0 → 创建后 1 → 销毁后 0，released=True（`R114VisualFit.OnDestroy` 释放拟合 Sprite）。
- 密集城镇渲染（92 栋+道路，全景，120 帧）：avg 6.941 ms / p50 6.941 / p95 7.864 / p99 9.374 / max 9.431 ms，>33ms 帧 None / 120。
- 建造/拆除卡顿（引擎 Place/Demolish + 视觉）：放置 0.44 ms（帧 3.87 ms），拆除 1.06 ms（帧 5.82 ms）。
- 存档：密集城镇存档 72120 字节（此前 0 字节），SaveGameState 24.17 ms；重载时间见 `r114_reload` 场景用时与 `town_dense` 用时。
- 结束时内存：textures 349 张 / 1292.43 MB 估算；TotalAllocated 1049.59 MB，Reserved 1239.93 MB，Mono 8.54 MB。

## 第十日战斗峰值（`day10_battle_full9`，正式快照）

- 帧平均 7.27 ms / p95 6.96 ms / p99 6.96 ms / max 1937.28 ms；>33ms 帧 3 / 7189；WS 1288.3 MB；DrawCalls avg 178.7 / max 208；Batches avg 178.7 / max 208；SetPass avg 167.7 / max 197。
- Art01 运行时贴图：loadedTextures 11，textureEstMb 60.42，async uploads 11（avg None ms），runtimeMissingCount 1。

## 说明与限制

- 新美术 1200×1200 全部 Uncompressed + mipmap + readable，解码内存约 7.32 MB/张，是当前主要内存来源；若需压缩需单独做画质对比后再改导入设置，本轮未批量降采样/压缩以免糊化。
- 未在本机做 Android 构建或真机测试；Android 导入设置沿用默认（无单独覆盖）。
- 目录打开耗时用“逐项实例化+视觉对齐”代表目录构建与卡片/详情贴图加载成本，非真实手指点击帧时间。
