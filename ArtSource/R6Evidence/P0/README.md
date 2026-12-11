# R6 P0 — 成熟场景接入（Boat Attack）

状态：P0 技术验收通过（2026-12-11）；灯探针修复与证据保留；Sea House / Medieval Farm 未接入。
日期：2026-12-11

## 交付

- `BoatAttack/compare/contact_sheet.png`：13 组原版/迁移版上下并排总览。
- `BoatAttack/compare/metrics.json`：每组 MAE。
- `BoatAttack/original/`、`migrated/`：3 个关键机位的 1280×720 对照图（全分辨率原图在本地 `_simshots/boat_attack_captures/`）。
- `BoatAttack/shots_original.json`、`shots_migrated.json`：全部机位参数与光照/时间条件。
- `BoatAttack/run.mp4`：2:1 等距游戏视角 dolly，1280×720 @10fps。
- `BoatAttack/run_bay.mp4`：FishermansBay authored 视角比赛实拍，1280×720 @10fps。
- `BoatAttack/compare/boat_livery.jpg`：原版/迁移版 Play Mode 船体特写。
- `BoatAttack/fix/root_cause.md`：赛道道具发黑根因与修复记录。
- `BoatAttack/fix/fishermansbay_props_3way.png`：原版 / 修复前 / 修复后 局部对照。
- `BoatAttack/fix/bay_props_3way.png`：1280×720 探针机位局部对照。
- `BoatAttack/fixed_1080/`：修复后重采的 13 张 1920×1080 截图。
- `BoatAttack/validate.json`：资源完整性校验结果。
- `BoatAttack/perf_player.json`：独立 Player 性能基线。
- `BoatAttack/issues.md`：兼容性问题与未闭合项。
- `BoatAttack/changes.md`：迁移修改记录。
- `BoatAttack/license.txt`：Unity Companion License 原文与来源。

## 工程

- 迁移工程：`_simshots/p0_urp_scenes`（本地，gitignored），Unity 2022.3.27f1c1 + URP 14.0.11。
- 源码镜像：`ArtSource/R6Project/`。
- 原版工程：`_simshots/boat_attack_work`（Boat Attack master @ 6acf5f7，由 `boat_attack_origin` 复制）。
- 正式游戏工程未改动。

## 方法

- 原版：Unity 2020.3.49f1c1 打开未修改的 Boat Attack 工程；按场景相机与 Cinemachine 机位渲染 1920×1080。demo 场景没有 `DayNightController`（Play Mode 探测为空），冻结调用是空操作；两版都用场景序列化光照（太阳 35/240/0，强度 4.0），质量档位 Medium（`PipelineAsset_Medium`）。
- 迁移版：同一场景、同一机位、同一时间；URP 14 管线保留原 Renderer Feature；未加任何风格化效果。
- 游戏视角：正交、旋转 `(26.565°, 45°, 0)`，对应 11days 的 45° 旋转 + Y×0.5 的 2:1 等距；场景未缩放。
- 截图条件、太阳角度/强度、雾、环境光、管线与质量档位记录在 shots JSON。

## 结果

- 13 个同机位全部产出；质量档位对齐 Medium 后重采，MAE 1.9–15.3/255。
- 水体、平面反射、天空盒、云、植被、悬崖 Shader 均保留并正常渲染。
- 差异集中在 BlimpCamera（15.3）、DroneCam（10.5）、Shot4（10.1）、Cutscene_TopDown（9.9）的曝光/色温；其余 9 个机位 ≤7.2；无风格变化。
- 已知限制：原版使用 2020.3.49（非工程声明的 2020.3.23）；精确版本安装失败，详见 `issues.md`。
- 资源完整性：删除 `Library` 后干净重建，`P0BuildAddressables` 成功，`P0Validate` pass=true（缺脚本 0、null Shader 0、Shader 错误 0、Addressables 设置/catalog 正常），随后重采 13 机位成功。
- 性能（独立 Player，1920×1080，vsync 0，均按原版 per-platform 默认以 High 启动）：原版 4.30 ms / 232 FPS（p95 5.74 ms），迁移版 4.57 ms / 219 FPS（p95 6.18 ms）。CPU/GPU 帧耗时与显存读数不可用，按 null 记录；硬件 i7-13700H / RTX 4060 Laptop 8GB / 16GB RAM。
- 运行视频：`run.mp4` 用 11days 等距机位；该机位非 demo 原始取景，地形/水面 LOD 边缘可见，属取景问题。`run_bay.mp4` 为 demo authored 视角，用于判断原始观感。
- 运行时赛道道具：发黑物体不是 checkpoint 圆环，而是 `Props_Floating/Arrows` 的 ArrowSign 与 `Buoys` 浮标，二者均使用 URP Lit + `Matr_Props`。根因是 Unity 2022 对 2020 烘焙灯探针的插值失效：两版 probe 位置与 SH 数据逐字节一致，但同一位置 `LightProbes.GetInterpolatedProbe` 在 2022 返回 0，在 2020 返回正常 SH。修复方式为实验场景内将这两类物体的 `LightProbeUsage` 设为 `Off`（使用环境探针），材质/Shader 未改；修复后颜色接近原版，详见 `BoatAttack/fix/root_cause.md`。

## 许可与署名

- Boat Attack: Unity Companion License，Unity Technologies ApS。原件与资产仅本地，未再分发。
- 截图与对照图作为评审材料提交。

## 复现

1. 复制 `_simshots/p1_urp14` 为 `_simshots/p0_urp_scenes`。
2. 按 `ArtSource/R6Project/README.md` 恢复脚本与包配置。
3. Unity 2022.3.27f1c1 打开，执行 `P0BoatAttackSetup.Setup`、`P0BuildAddressables.Run`。
4. 执行 `P0Capture.CaptureAll`（环境变量 `P0_OUT` 指向输出目录）。
