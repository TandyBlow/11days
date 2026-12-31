# 验收与交付
使用 Unity 6 工程原有构建方式。D 盘项目内存临时输出，复用本地缓存，不在 C 盘拉项目或放新增产物。先检查空间，不删除真实存档及其他工作。独立 -savedir。禁止改正式数据来让测试通过。
每个规格场景对照原始日志与截图。跑 EditMode、PlayMode、Windows 玩家进程。PlayMode 若仍卡住，留日志、定位并尝试修复，明确未运行范围，补实机覆盖，不冒充通过。真实输入、事件注入、模拟器分别标明。
Windows 正式包独立新档跑住宅优先、种植优先、延迟领取三条到 Day 3，至少一条到 Day 10。通过正式操作，无送资源、跳计时、改存档或绕解锁。记录首栋、首次收租、首批售罄、升级、首个新解锁的模拟秒与实际秒、可操作空窗和卡点。检查新档初始资源足够、无装饰可通、普通路线前三日能体验建造→种收→补货→售罄→领款与新解锁。失败先定位并调本轮配置再重跑，禁止偷偷加长一天。全目录另做可达性测试。测窄宽屏、近中远景和 UI 遮挡。回归教程、速度、暂停、转场、琪拉、海水、旧图标、道路、跨日、真实存档哈希。
推送 experiment/r124-town-progression，不合并 main，不自动归档或同步正式规格。生成独立试玩入口，报告绝对路径，保留旧档。上传到 G:\我的云端硬盘\11days-review\02_开发任务\R12.4_Town_Progression\，遵守 AGENTS.md，评审包目标 40 MB 内，上限 100 MB，不上传完整构建。
- README.md（提交、试玩路径、结果、已知问题、复现、存储前后）
- 01_逐项验收.md（15–18 每条对应代码、测试、结果与未验证处）
- 02_美术清单.md、03_数值与存档.md
- data/unlocks.csv、data/playthrough.csv、data/transactions.csv、data/decoration.csv、data/save_cases.csv、data/tests.csv
- images/01_assets.png、02_tasks.png、03_drops.png、04_bonus.png、05_shop.png（均在 images 下）
- video/01_collect.mp4、video/02_shop.mp4（实机含岛钟和面板）
- SHA256SUMS.txt（不含自身）
上传后回读核对文件大小、哈希、录像可播放性，报告云盘链接。完整日志、构建和复现命令留 D 盘，写清位置。失败如实记录，不以报告代替运行。