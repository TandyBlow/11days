## Context
[旧反馈记录](https://drive.google.com/file/d/17ielcIQhIpX9Olt8uqlDISMXK5pQRhVD/view)。先留基线，记录各问题操作、期望、实际、根因及修前失败用例。已符合者附可复验证据，未复现与已解决分开。飞书附图不可读就标记，不能称已对照原图。
## Goals / Non-Goals
按 A–I 返修，J 单列。先复用已有转场、水彩砖面、烟尘和按钮。美术核查按 art.md，优先查旧素材库。无需新增玩法。缺绘图能力时输出原画、网格、相邻阶段和尺寸锚点到 art_input.zip。
## Decisions
按旧编号补测 F06 道路取消、跨日和连点，F09 低于收租下限点击，F10 日结后次日操作再确认返回并继续，F11 热区与透明边对照，F12 实机经验任务及解锁，F15 两店错峰补货售罄收钱，F17 固定镜头比较岸线和零倍速，F20 点击琪拉头像，F23 固定时间移动镜头再放行时间检查云影树影。每项补操作证据，禁止照抄上轮状态。
## Risks / Trade-offs
窗口输入用隔离桌面系统事件，不干扰用户，不把注入写成人工。自动化不足时明确待手测。窄屏与正常比例同机位前后对照，标注视频时间码。保留逐帧原始记录。按功能分提交，异常可逐项回退。
## Verification
干净及复用编辑器分别跑 EditMode、PlayMode，排查 R1213UiAssetsEditTests 缓存异常，不删断言。单份 Windows 构建跑原45场景及新增专项，保留失败运行。独立 -savedir，前后核对真实档和旧试玩档哈希。新增从头和继续 R1243 启动器，实跑并报告绝对路径。执行 openspec validate refine-player-feedback --strict 及 status。
## Delivery
上传至 G:/我的云端硬盘/11days-review/02_开发任务/R12.4.3_Player_Feedback/review/
README.md、feedback.csv、tests.csv、build.json、assets.md、data/frame_metrics.csv、data/wheel.csv、screens/geometry.png、screens/dust.png、screens/speed.png、video/01_transition.mp4、video/02_placement.mp4、video/03_construction.mp4、video/04_window.mp4、SHA256SUMS.txt。缺图另附 art_input.zip。窗口录像不得包含私人桌面。逐文件回读核对，报告净增量，评审媒体目标20MB内，原帧、构建、缓存留D盘。列明基线、构建和远端提交、未通过及待目测项。
