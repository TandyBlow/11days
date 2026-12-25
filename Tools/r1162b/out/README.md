# R11.6.2-B 全建筑几何审计、前九日经营体验审查与第十日布局价值验证

交付对象：Unity 6 项目「第十一日」（`D:\others\TapTapGameJam\11days_U6_R11`，Unity `6000.3.31f1`）。
Git：分支 `experiment/r11-player-experience`，基线 `be5142e9`，本轮最终运行时提交 `11ea76bb`，工具/数据集提交 `08512f5a`，已推送 `origin`；交付物回填提交见文末 Git 记录。
构建：`Builds/Windows_Unity6/第十一日.exe`（Release，`第十一日.provenance.json` revision=`11ea76bb`，`dirty=true` 因未跟踪交付物与用户 `.vscode/settings.json` 未提交；未修改/未提交该用户文件）。
本轮单 agent 完成，不启动其他 agent。所有 Release Player 运行使用独立 `-savedir`，80 个运行 `_run.json` 的真实存档 SHA-256 前后全部一致（`real_unchanged=true`）。未修改正式建筑 PNG/贴图/Prefab 美术内容/原画/图标/映射/校准参数，未修改经济数值/占地/价格/解锁/人口/收入/战斗参数与胜负条件，未接入 R11.6.2-A 未交付素材，未构建 Android。

## 结论速览

- **方向/占地**：普通 109 个建筑 sprite 中，方向 85/109 通过（49 实测 aligned +36 未测边 aligned），占地 100/109 通过，方向+占地同时通过 80/109（73.4%）；9 偏斜→7 个资源 ID；旧建筑新增返修 7 条 +1 条功能庭院设计确认。
- **R11.6.1 纠错**：旧六策略 CSV 只有 8 天且第 9 日未结算、`net_cash` 被误当毛收入、9 栋价格写错、`wait_can_buy` 误读；“compact 唯一净正 +173”撤回，完整第 9 日结算后 compact +696.10 仍第一、四正两负；修正价格后 9 栋目标建筑价值重算。
- **十策略九日**：新校准六策略资金 residence_c 1738.78 > commercial_c 1104.36 > balanced_c 1074.48 > compact_c 909.06 > agriculture_c 744.80 > beautify_c 602.79；新增 defense 1219.90、expansion 1136.74、organic 787.88、mixed_city 267.23。10 策略全部完成 Release Player 九日+第十日。
- **九种目标建筑**：配对 A/B/C 显示 coastal_restaurant 明确正回报（+2581.36 vs C）但太晚/太贵；villa/stilt/pottery 被更便宜替代支配；apartment 仅人口价值；clinic/market/clock_tower/lookout 九日 0 直接收入、回本无限，第十日有塔效果但缺量化证据。10 策略里其中 6 栋仍 0 建造。
- **八占位建筑 UI**：8/8 全流程通过（卡面/信息/预览/确认/施工/详情/存读档/移动/拆除 70% 退款）；8 个均无旋转按钮（需设计确认）；市场“容量+0”文案含糊；密集存档出现一次中心点击命中邻栋鱼铺。
- **第十日**：10 策略 2 胜 8 负（balanced_c hp12.05、agriculture_c hp11.35 胜；其余 hp0 败，多为 fountain_destroyed）；同组成布局对可翻转胜负（concentrated 胜 vs dispersed 22 stranded→stalled；straight 胜 vs detour 32 stranded→stalled；single 34.45>multi 18.35；near 27.45>far 14.85）。
- **程序缺陷**：UI 拒绝 32 次不计入 `failed_actions`；`last_status` 从未赋值；8 占位无旋转入口；`art01` 缺 `stilt_house`/`row_house` 绑定；旧夹具 20 条/112 格与 344 格广场冲突（已提供合法新夹具）；首战 0.47–2.84s 渲染尖峰复现未修复。
- **回归**：EditMode 522/520/0/2 skip（与基线一致）；PlayMode 391/381/10 失败/0 跳过（与 R11.6.1 基线完全相同的 10 项历史失败，无新增）；R11.4 14 项、新旧夹具战斗、collapse 35/0、cycles 18/0、build8 8/8 通过；`full9_r1161` 最终构建重跑在 day4 t=457 被整机低内存终止，未完成、不计通过（提交前构建 `batch8.out` 曾 86/0、1465.1s）；详见 `09_程序回归与性能/R1162B_回归测试摘要.md`。
- **证据缺口**：真实鼠标键盘只覆盖入口/主菜单/序章/教程起始（D 类），完整九日自由经营、移动/拆除手感、断路/缺货/无人入住提示、夜间回放、解锁察觉度未验证；装饰的独立战斗贡献、人口非线性需更多种子。

## 逐条回答

`R1162B_审计逐条回答.md` 直接回答任务书 22 问（每条标注【事实】/【推断】/【主观】/【未验证】）。问题优先级见 `R1162B_问题优先级.md`，R12 设计依据见 `R1162B_R12设计依据.md`。

## 验证层级（不混合统计）

| 层级 | 本轮内容 | 证据 |
|---|---|---|
| A Python 离线 | 计划器筛选、9 栋建筑 A/B/C 分支继续到 t=1080、layout pair 快照生成 | `06_逐建筑价值/paired.json`、`08_第十日布局价值/布局快照与清单/` |
| B Unity 正式经营引擎接口 | 10 个新校准策略（新档经内部输入 C 过主菜单/序章/教程，之后 `T7PlaceOne` 调 `BuildManager` 预览/确认+引擎 API 执行计划，逐日 120s 自然结算） | `_r1162b/runs/new_*`、`fix_new_*`（Release Player，独立存档） |
| C Release Player 内部输入事件 | 八占位建筑 UI（`R5Touch.InjectDown/Up` 卡面/信息/确认/详情/移动/拆除）；`full9_r1161` 教程/道路触摸 | `_r1162b/runs/build8_*`、`full9_r1161`、`04_真实经营与操作体验/` |
| D Windows 前台真实鼠标键盘 | **未完成**：输入桌面为 `Screen-saver`（非交互），按任务书不绕过；脚本已就绪可恢复后补测 | `_r1162b/tierd/player.log`（尝试记录）；无有效 D 类画面/录像 |

说明：十策略九日的入口过场由内部点击（C）完成，但逐日建造不是卡面点击而是 B 类引擎接口，因此**不标为 C/D 真实玩家输入**；`full9_r1161` 与历史 R11.6.1 的“真实输入”仅指内部 R5Touch 事件（C），不等于 D 类真实 OS 鼠标。本轮未完成 D 类完整九日自由经营，不伪造、不以注入冒充。

## 目录索引（00–10）

- `00_结论与问题优先级/`：逐条回答、问题优先级、R12 设计依据。
- `01_全建筑方向与占地审计/`：258 行审计 CSV、158 普通精灵表、109 行主体/底板统计、原始结构线 JSON 摘要（叠加证据在 02，不重复）。
- `02_旧建筑美术返修输入/`：48 行返修清单（含旧建筑 7 条+1 条设计确认）与 25 张无损 WebP 叠加图（像素保留自本地 jpg 源；历史 R11.6.1 原画/补充包见云盘 `R11.6.1_方向经营与性能修复_20261225_2148`，不重复上传）。
- `03_R11.6.1数据纠错/`：纠错报告、DayN_start/before/after 时间点、累计与资产、资金对账、逐日数据。
- `04_真实经营与操作体验/`：build8 三份报告、8 栋建筑 UI 六态接触表与信息文本无损裁图、操作体验清单、C 类市场 UI 连续操作录像（`R1162B_市场UI连续操作_C类.mp4`，29.5s 720p，内部 `R5Touch` 注入，非真实鼠标）与单栋报告；D 类真实鼠标键盘未完成（输入桌面 `Screen-saver`，无录像）。
- 本地 `_r1162b/tierd/` 仅保留 D 类尝试日志 player.log（已关闭进程、真实存档未变）。
- `05_十种经营策略/`：策略汇总/逐日/累计、10 张 Day1-3-5-7-9 接触表、10 张 Day9 全岛全分辨率 WebP、45 张 Day9 街区图、计划 JSON（`plans/`）与 plans_meta。
- `06_逐建筑价值/`：26 栋×54 列经济价值表、27 行 A/B/C 配对经济表、Python 配对原始 JSON。
- `07_经营节奏/`：144 行逐日节奏 CSV 与聚合 JSON。
- `08_第十日布局价值/`：16 策略战斗结果、37 行配对战斗表（含 9 组布局对+预算对+27 替换对）、战斗/布局截图、布局快照清单。
- `09_程序回归与性能/`：EditMode/PlayMode NUnit XML、回归测试摘要、三轮内存 `cycles_report.json`、首战尖峰定位与聚合 JSON。R11.6.1 逐帧 `R1161_frame_spikes.csv` 与 `R1161_performance.md` 在云盘 `R11.6.1_方向经营与性能修复_20261225_2148/` 及本地 `_r1161/`，不重复上传。
- `10_试玩入口与复现方式/`：复现命令、9 个试玩入口说明与验证结果 JSON。

根目录必备 CSV/MD 均按任务书命名；`R1162B_配对实验.csv` 为建筑经济 27 行 + 战斗 37 行合并宽表（108 列，`experiment_kind` 区分；分表在 06/08）。

## 数据与口径要点

- 合法可建造格 4729 = 陆地 5073 − 喷泉广场 344；旧 R8“5052”已过时，不再引用。
- 时间点：`DayN_start` / `DayN_before_settlement` / `DayN_after_settlement` 每日 3 行；引擎在 `FinalizeDay()` 强制守恒 `start+gross_res+gross_shop+refund−spend == funds`，误差阈值 <1e-5；本轮 16 完整运行 144 日+16 CUM9 最大绝对误差 ≤0.0002。引擎无结算额外派发，before=after。
- `net_cash` = 当日 `funds − start_funds`（`ER3Engine.cs:1223`），不是毛收入；`gross_income = gross_res + gross_shop`；`spend` 含建筑/道路/移动/拆除；`refund` 为拆除退款。
- `wait_broke`=资金<最便宜已解锁入口；`wait_can_buy`=资金≥入口但未操作；`last_status` 未赋值导致 `saving/idle/observing/cooldown=0`，不能把 `wait_can_buy` 当“可购买却无法购买”或“无聊”。
- 单位：`prod/sold/waste/unsold/life/life_short/stock` 为货物单位；`shortage_seconds` 秒；`waste_events` 为事件数；`actions/failed_actions` 为引擎计数；计划 `action_log_rows` 为计划条目（1 road 可含多格）；`effective_decisions` 为非装饰功能建筑 place+move+demolish+crop。
- 夹具：旧 `formal_natural_full9.json` 保留作兼容输入（56 建筑/16 人口/plaza.cells 缺省/keepOut 21；与 344 广场冲突 20 条/112 格：14 道路条目 + stall/harbor_hut/garden_cabin/farm/lamp/bakery）；新 `formal_natural_full9_r1162.json`（297 建筑/人口198/plaza & keepOut 344/冲突 0/`fixtureVersion=r1162_legal_1`/`compatOf=formal_natural_full9`）已提交 Git。
- 经济数值/占地/价格/解锁/战斗参数零改动；仅新增审计场景 `R1162Build8`/`R1162Cycles`/`R1162BattleFile` 与工具。

## 未验证与证据缺口（明确列出，不自行判通过）

1. D 类真实鼠标键盘：本轮执行时 Windows 输入桌面为 `Screen-saver`（`GetForegroundWindow()=0`；未出现 LogonUI 登录界面但桌面非交互），按任务书不绕过系统锁屏/安全设置，D 类有效画面为 0、无真实输入录像；完整 Day1–Day9 自由经营、入口/序章/教程真实鼠标、移动/拆除手感、断路/缺货/无人入住提示、夜间回放、解锁察觉、每日目标/琪拉建议、第九日前防御提示均未验证。脚本 `Tools/r1162b/tierd_record.py` 已就绪，桌面恢复 `Default` 后可补测。
2. 首次玩家胜率/体验：无真实新手样本，只有脚本策略 2/10 胜；不据脚本推断新手胜率。
3. 装饰对第十日的独立贡献：无纯装饰 A/B 对照（只有 triggers/rescues/kills 相关观察）。
4. 人口非线性与 stilt_house 单栋翻转：单种子/单次，需 ≥5 种子复核。
5. 移动/拆除的真实费用数值与玩家使用率：计划 0 次移动/拆除，build8 仅验证流程/退款 70%，移动费用未测。
6. 旋转中心/旋转手感：8 占位无旋转按钮；其他可旋转建筑未复测。
7. 旧建筑主体覆盖率为 alpha bbox 代理，非语义分割；不能据此判“空底板”。
8. 首战尖峰未做资源级 GPU/Shader profiler 拆分，只确认帧位与 Update 外耗时。
9. `full9_r1161` 最终构建重跑未完成（后台任务被系统因整机内存低终止于 day4 t=457，未产出结果；按系统通知未自行重启）；提交前构建 `_r1162b/logs/batch8.out` 为 86/0、1465.1s，最终提交差异只在 `R5ScenarioRunner.R1162.cs`，不能替代最终构建复测。

## 本地完整记录与未上传内容

- 全部原始运行、日志、存档、截图：`_r1162b/`（`runs/` 80 个运行、`tests/`、`launchers/`、`tierd/`、`seeds_fix/`、`deliver/` 本地完整 PNG 与帧序列）。
- 未上传云盘（按要求保留本地）：Unity `Library/Temp/Logs/Obj/Bee` 缓存、完整 Windows 构建 `Builds/Windows_Unity6`（4.5GB 级）、原始 PNG 序列与全部自动化截图（仅保留精选 WebP 与接触表）、逐帧录像帧序列（仅上传 1 段压缩 MP4）、完整种子存档与 `_r1162b` 全套原始记录、R11.6.1 历史已有素材/原画、其他任务目录内容、Git 仓库副本。

## 验证状态

- EditMode：522 总 / 520 通过 / 0 失败 / 2 跳过（与基线完全一致；2 跳过同为 `FixtureReplay_RealAll32/RealP1` 旧夹具已知原因）
- PlayMode：391 总 / 381 通过 / 10 失败 / 0 跳过（`_r1162b/tests/playmode_final.xml`；与 R11.6.1 基线 381/10 失败集合逐项一致：FinaleTests 3、GameplayTests 2、GroundLayerTests 3、LightingTests 1、Zenject.TestSceneContextEvents 1；未改断言/未新增跳过）
- 场景回归/三轮内存/首战尖峰：见 `09_程序回归与性能/R1162B_回归测试摘要.md` 与 `R1162B_首战尖峰定位.md`。
- 构建 provenance：`Builds/Windows_Unity6/第十一日.provenance.json` revision=`11ea76bb`，dirty=true（原因见上）。
- 试玩入口：9/9 通过场景验证（`_r1162b/launchers/verify_launchers.json`）：8 个存档入口 report 的 `t7 runtime ready` 与种子 day/t/funds/pop/buildings 逐一吻合（如自然第九日 day=9 t=960 funds=477.388 pop=150 b=242；繁荣 day=9 t=960 funds=1225.883 pop=502 b=303；防御 day=9 funds=483.633 pop=310 b=253；紧凑 day=9 funds=970.34 pop=266 b=219），全新入口进入新游戏 day=1；建筑检查入口进程存活并截图（std=45.2）。真实 `savegame.json`/`freebuild_layout.json` SHA-256 前后不变（`fe73c01a…`/`164346f3…`，mtime 保持 2026-12-24）；原脚本因把真实目录内 Unity 默认 `Player.log/Player-prev.log` 也计入而报 `real_save_unchanged=false`，已修正为只比对存档文件并留存 `real_save_hash_evidence.json`。
- Git：运行时 `11ea76bb`；工具/数据集 `08512f5a`；交付物回填提交为 `origin/experiment/r11-player-experience` 当前 HEAD（本文件回填后提交，完整哈希见 `git log`）；均已推送 `origin/experiment/r11-player-experience`。
- 云盘：`G:\我的云端硬盘\11days-review\02_开发任务\R11.6.2-B_建筑与经营审查_20261226_0255\`（00–10 子目录；payload 216 文件 / 51,644,130 字节 = 49.25 MiB；含 `MANIFEST.json` 共 217 文件 / 51,684,541 字节 = 49.29 MiB；上传后逐文件 SHA-256 核对）。

## 存储报告（交付后回填实测）

- 云盘交付路径：`G:\我的云端硬盘\11days-review\02_开发任务\R11.6.2-B_建筑与经营审查_20261226_0255\`
- 本次新增：216 个文件（不含 MANIFEST；含 MANIFEST 217 个），51,644,130 字节（49.25 MiB；含 MANIFEST 51,684,541 字节 / 49.29 MiB）
- 本次替换或退役：0 文件 / 0 字节（新建任务目录，未删除、未修改任何历史交付包）
- 本次净新增：216 文件 / 51,644,130 字节（49.25 MiB）
- 当前任务目录总容量：216 文件 / 51,644,130 字节（49.25 MiB；与本次新增相同）
- 本地完整记录与构建：`D:\others\TapTapGameJam\11days_U6_R11\_r1162b\`（80 个 `_run.json`、全部原始运行目录、日志、测试 XML、录像帧、完整 PNG/存档）；构建 `Builds\Windows_Unity6\`（未上传）
- 磁盘剩余：D: 103.62 GiB，G: 6.39 GiB（上传前 2026-12-26 02:42 实测）
- 未上传内容及原因：Unity Library/Temp/Logs/Obj/Bee 缓存、完整 Windows 构建、原始 PNG 序列与逐帧录像、完整种子存档与 `_r1162b` 原始记录、R11.6.1 历史已有素材、其他任务目录、Git 仓库副本；按存储规范不重复上传历史素材，评审包 49.29 MiB（含 MANIFEST）在 60 MiB 内。
