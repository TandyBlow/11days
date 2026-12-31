# 验收与交付
遵守 AGENTS.md。使用隔离 -savedir，前后记录玩家存档哈希和磁盘。执行 EditMode、PlayMode、正式 Windows 构建，从同一个交付包复跑 11 个场景。比较 R12.4 基线 620/620、391/396 的失败名称和原因，单列新增失败。禁止删测试、跳过流程或用等待代替断言。报告注入输入与真人操作的区别。实际无法执行的记录原因。
1280×720、1920×1080 和窄屏检查控件，近中远景检查道路、文字、阴影、施工。逐帧检查跳过与施工，提供帧号、遮挡时点和跨日确认结果。回归教程、住宅、农业、商铺售罄、掉落冻结、装饰、任务、日结、失败恢复、旧档、九日到 Day10。设置四音量和开关重启回读。未确认的主观效果明确留给用户。
创建独立入口 点击试玩第十一日_R1241.bat 和 01_继续试玩_R1241.bat，使用隔离试玩档，不覆盖 R124。提交代码、测试、复现命令、规格和记录，核对远端 experiment/r1241-feedback。执行 openspec validate refine-town-interactions --strict，保留未归档，不合并 main。
交付至 G:\我的云端硬盘\11days-review\02_开发任务\R12.4.1_Feedback\review\，输入包不得覆盖。以下是相对文件名。
- README.md（提交、构建指纹、入口绝对路径、已知问题、存储、复现命令）
- 01_逐项验收.md（11 行对应反馈、改动、实测、截图或视频时间、未决事项）
- 02_素材与恢复.md（8 张图接入记录、旧转场恢复步骤）
- data/tests.csv、data/frames.csv、data/save_hashes.csv
- images/01_transition.png、images/02_blink.png、images/03_plaza.png、images/04_placement.png、images/05_settings.png、images/06_demolish.png、images/07_labels.png、images/08_shadows.png（可用修前修后拼图）
- video/01_entry.mp4（转场、眨眼、跳过）和 video/02_town.mp4（施工、摆放、倍速、设置水体、拆除、文字、阴影）
- SHA256SUMS.txt（排除自身）
目标 15 MB 内，上限 40 MB。回读核对清单、大小、哈希及录像可播放，报告云盘位置。完整构建与原始日志留 D 盘，不上传。主观验收前不声称玩家已认可。
