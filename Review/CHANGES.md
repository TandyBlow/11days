# 修改清单

## 已提交（`78dc3cb..f22e372`）
| SHA | 类型 | 内容 |
| --- | --- | --- |
| `18e2c8f` | feat | 5 种 SDXL 街景道具与 `TownProps`；好/真结局先熄火再截岛景；琪拉反转换举牌姿势；战斗镜头 55s 才拉广；怪物冷紫+红眼；血条缩窄；结局冷蓝渐变 |
| `a7955a1` | feat | 岛屿/树木/喷泉调色；建筑倒塌+尘土/碎块；燃烧局部暖光；怪物灵光；终局余烬；结局开局岛景交叉淡入/黑边/慢推近；6 首 CC BY 4.0 真实配乐与鸣谢面板；悬停 U 原地升级 |
| `f22e372` | feat | 全城需求按人口封顶、按每货收入加权分流；批处理/跳过代收租金/拆建升级；终局心跳与音乐压低 |
| `ece84e1` | test | 验收日志记录 `day_duration/time_scale/game_seconds/action_type`；锁定/买不起时继续尝试候选 |
| `2b6ff0b` | feat | 琪拉情绪轴、行为台词、第一波反转 |
| `a37610e` | feat | 怪物分批/分流、战斗状态条、受损血条、灾难运镜与色罩、塔伤造成建筑损失、留岛结局 |
| `1cc1939` | feat | 农田/商铺批处理、晨间焦点、作物快慢取舍、建造 ROI |
| `b20be1a` | fix | 强制眨眼后重置自动眨眼计时 |
| `cadcba1` | test | 强制眨眼检查当前可见立绘 |
| `78dc3cb` | feat | 自动结算/补种、终局经济残留清场、琪拉表情层、字幕底衬 |

## 未提交（第 15 轮，验证中）
| 文件 | 改动 |
| --- | --- |
| `Assets/Scripts/EconomyMath.cs` | 需求按人口上限、按商铺每货收入加权分摊；缓存商铺总权重；列表数值同源 |
| `Assets/Scripts/BuildingInstance.cs` | 售卖判定改用加权需求 |
| `Assets/Scripts/AcceptanceAutoPlayer.cs` | 批量操作计一次、第 3 天起跳过租金点击、按需求/现金选档、拆除重建升级、随机种子与运行标签 |
| `Assets/Scripts/AudioManager.cs` | 心跳源/强度/停止、音乐压低与恢复、终局收束音 |
| `Assets/Scripts/FinaleManager.cs` | 最后一波起心跳、强度随剩余怪物、最后一击留白、胜利/结局停止 |
| `Assets/Scripts/FinalePresentation.cs` | 琪拉字幕期间压低音乐 |
| `Assets/Tests/EditMode/EconomyEditTests.cs` | 需求上限与高档次吸引力测试 |
| `Assets/Tests/PlayMode/FinaleTests.cs` | 心跳/压低/恢复测试，含测试顺序隔离 |
| `Assets/Editor/TestKit.cs` | 支持按测试名过滤（仅编辑器测试工具） |
