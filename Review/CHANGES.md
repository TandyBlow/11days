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

## 未提交（第 17 轮，本次提交）
| 文件 | 改动 |
| --- | --- |
| `Assets/Scripts/BuildManager.cs` | 第 5 天起 1.2s 节拍自动收割成熟农田；`AutoHarvest` 不弹 toast |
| `Assets/Scripts/GameManager.cs` | 第 5 天 toast：农夫自动收割 |
| `Assets/Scripts/AcceptanceAutoPlayer.cs` | 第 5 天后不再点收割（模拟知道规则的玩家）；移除 editor-only 编译开关，供构建验收 |
| `Assets/Scripts/BuildAutoPlayLauncher.cs` | `-autoplay` 命令行启动时跳过菜单直接开局并挂自动试玩器 |
| `Assets/Scripts/HudDirector.cs` | toast 被清场后协程安全退出，修复 `CanvasGroup` 空引用 |
| `Assets/Tests/PlayMode/EconomyTests.cs` | 新增 `AutoHarvest_StartsOnDayFive` |
| `Review/evidence/round17_*` | 最终 1× CSV、构建内通关 CSV 与结尾日志 |

## 近几轮提交
| SHA | 类型 | 内容 |
| --- | --- | --- |
| `4e14e6e` | docs | 记录 1× 运行、音频测量与素材鸣谢 |
| `8d01b09` | docs | 最终表现力证据、1× 数据与构建报告 |
| `18e2c8f` | feat | 街景道具、结局灭火截岛、举牌反转、红眼、战斗镜头 |
| `af6158b` | docs | 授权音乐与响度测量 |

## 未提交（第 16 轮收尾，本次提交）
| 文件 | 改动 |
| --- | --- |
| `Assets/Scripts/FinaleManager.cs` | 战斗近景 4.2→3.6，55s 后拉广 4.8 |
| `Assets/Scripts/WorldHealthBar.cs` | 树塔血条更短更淡（0.32 宽、alpha 0.42） |
| `Assets/Tests/PlayMode/FinaleTests.cs` | 镜头断言改为 3.6/4.8 |
| `Review/PROGRESS.md`、`EXPERIMENTS.md`、`CHANGES.md`、`AUDIO.md` | 最终 1× 数据、三结局截图、构建与音频记录 |
| `Review/evidence/presentation_finale36_*`、`presentation_ending_*` | 新镜头与三结局实机 JPG + b64 |
| `ArtSource/Props/prop_*.png` | 街景道具源图 |

## 用户工作区改动（未提交、未触碰）
`Assets/Resources/Day1ColorGrade.mat`、`ProjectSettings/EditorSettings.asset`、`ProjectSettings/TimeManager.asset`、`ArtSource/Day1/textures/road_stone.png`、`ArtSource/Day1/ui/ui_day_badge.png`。构建使用工作区版本，但仓库不提交这些改动。
