# 第十一日 R12.4.2 飞书返修

- 需求来源：飞书开发文档 23 项（2027-01-01 版面）。本机 Feishu MCP 连接关闭（CONNECTION_CLOSED），wiki 需登录，无法读取附图；以本包 `specs/player-feedback/spec.md` 逐条拆分核对，并逐项标注「缺飞书附图待核」，不编造对照结果。
- 基线：`experiment/r1241b-ui-regression` @ `a59c5107f25001b8f7017117a441faeab993b287`（R12.4.1-B，Windows 交付构建 2027-01-01 17:26，Game.dll SHA-256 `7cefedda…`）。
- 分支：`experiment/r1242-feishu-fixes`。不合并 main，不归档 OpenSpec，不进入下一版本。
- 工作目录：`D:\others\TapTapGameJam\11days_r123`。
- 禁止调整：教程时间、补货数量、经济数值、经营节奏；公共建筑去留与新增道路类型只给建议（F16、F18）。
- 执行顺序：先核原文与资源（见 art.md）→ 逐项复现并记录证据 → 直接修复 → 同一构建全量复测（EditMode、PlayMode、原 42 场景 + 新增回归）→ 打包上传回读。
- 文件：`proposal.md`、`design.md`、`specs/player-feedback/spec.md`、`tasks.md`、`art.md`、`delivery.md`、`PROGRESS.md`。
- 校验：`openspec validate fix-feishu-feedback --strict`。
