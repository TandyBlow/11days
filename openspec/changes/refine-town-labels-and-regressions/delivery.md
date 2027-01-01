# 交付与验收
执行 EditMode 和 PlayMode 全量，核对原 621/621、391/396 的用例名单及增删。交付 Windows 构建记录 Game.dll 哈希和日志。用同一构建与独立 -savedir 覆盖原 42 条场景与新增用例，保持真实存档哈希不变。修后重建则重新跑交付验证。区分人工输入、UI 注入、直接调用。记录连续双击、边缘、近远镜头、1280×720、1920×1080 和窄屏；同地点同倍率对照路边摊和设置。确认既有开场、施工、道路、拆除、掉落、教程、存档、九日到 Day10 无新增回归。保留旧试玩档，提供 点击试玩第十一日_R1241B.bat、01_继续试玩_R1241B.bat 及绝对路径。
上传 G:\我的云端硬盘\11days-review\02_开发任务\R12.4.1-B_UI_Regression\review\，不覆盖输入包。遵循 AGENTS.md，目标 15 MB 内，上限 40 MB。精简交付清单如下。
- README.md（提交、构建、命令、入口、结果、未决、磁盘与本地日志路径）
- 01_修前修后.md、02_失败归因.md
- data/failure_map.csv（34 条原始失败逐条对应旧名、原因、证据、修复或替代、反例、复测状态）
- data/tests.csv、data/placements.csv、data/save_hashes.csv
- images/01_labels.png、images/02_settings.png、images/03_seams.png、images/04_tutorial.png
- video/01_ui.mp4、video/02_regression.mp4
- SHA256SUMS.txt（排除自身）
回读大小和 SHA256、检查视频可播放。完整构建和原始证据留 D 盘。推送 experiment/r1241b-ui-regression 并核对 SHA，严格校验本轮 change。明确区分已验证、待目测、失败、未执行。不得勾选未完成的验收项。
