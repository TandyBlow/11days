# 进度报告（2026-12-03 19:45）

## 仓库
- 分支：`acceptance/quality-overhaul-20261202`（不合并 main）。
- 最新已推送：`e2a22e2`（3.6 镜头/塔血条 + 最终 1×/三结局证据）；同批 `063224d`、`331105c`。
- 本轮未提交：用户改动的 `Day1ColorGrade.mat`、`ProjectSettings/*`、两张 Day1 纹理；构建包含工作区版本。

## 第 16 轮：表现力专项（已完成）
### 经营画面
- 岛屿草地/树木/放置树木/喷泉 HSV 调色：绿色饱和度 ×0.54–0.78、色相偏黄、整体暖化；屏幕调色降低绿饱和、暖高光。原件备份在 `ArtSource/Backup/Day1_pre_presentation/`。
- 5 种 SDXL 街景道具（木牌/木箱/木桶/蓝绣球花盆/木栅栏）沿道路随机撒放，纯视觉无碰撞；`TownProps.cs` 每日重建，进第十日隐藏。道具原图与 workflow 见 `ArtSource/Props/`。
- 悬停住宅/商铺按 `U` 原地升下一档，按旧档 50% 折价；第 3 天有提示 toast。

### 第十日
- 建筑倒塌 0.85s（抖动/下沉/Y 压缩/-8° 倾倒/淡出）+ 尘土 + 受重力碎块；燃烧建筑世界空间暖光 + 烟；怪物冷紫调 + 两只红眼 + 紫灵光；22 个漂浮余烬。
- 全屏色罩从 0.32 降到 0.10；战斗镜头近景改为 **3.6**（2s 到位，保持到 55s），之后拉广到 **4.8**；新截图见 `evidence/presentation_finale36_*`。
- 琪拉第一波反转：换成举牌姿势（她用来劝你的木牌）、镜像、-4° 低头、下沉 16px、冷色；Hollow 表情。
- 血条缩窄：普通建筑 0.52 宽/alpha 0.66；树塔 0.32 宽（0.28–0.6）/alpha 0.42，避免 12 塔盖满城镇。

### 结局
- 好/真结局先熄火、恢复建筑颜色，再把相机切到 5.4 宽岛景截图；开局第 2.5s 的“第一日”岛景与当前岛景 2.2s 交叉淡入。
- 黑边、20s 慢推近、Kira 呼吸/微摆、名字牌；好结局冷蓝渐变、真结局暖金、坏结局深灰。
- 建议回收改为“你顺着她的安排做了 N 次，没听 M 次”。
- 三结局实机截图：`evidence/presentation_ending_good_final.jpg`、`presentation_ending_bad.jpg`、`presentation_ending_true.jpg`，对比图 `presentation_endings_compare.jpg`。

### 音频
- 6 首 Kevin MacLeod（incompetech.com）CC BY 4.0 曲目替换程序化音乐；截取+响度归一；主菜单“素材鸣谢”面板；`CREDITS.md` / `Review/AUDIO.md`。
- 20s 白天采样 -21.5 LUFS；19.5s 第 3 日片段 -21.5 LUFS / LRA 5.1；57.3s 第十日 -19.3 LUFS。未人工试听。

## 测试
- EditMode 22/22；PlayMode 55/55（152.3s，含镜头 3.6→4.8、塔血条、怪物红眼、街景道具）。

## 最终 1× 全流程（全部视觉与音频改动之后）
- 28.85 分钟、720p、不跳日、防御策略，`ENDING:好结局`。
- 期末现金 11,290、货物 1,596、人口 30、6 房/3 店/4 田/12 树/38 路；新建 15 栋；交互 384 次（13.3/分）；建议 38 条、伪建议 14 条；第十日 51.1 秒、建筑 21/30 居民、20/20 防御无损。
- 原始 CSV：`evidence/round16_final1x_defense.csv`；逐日截图 `_simshots/r15_1x_day1..9_720.png`（备份在 `_simshots/r16_1x_backup/`）。

## 构建
- `Builds/Windows/第十一日.exe`，`Succeeded 232 MB`，耗时 30.7s（2026-12-03 19:42，`Game.dll` 19:42）。
- 无窗口冒烟 14s（`-batchmode -nographics`）：程序集/存档读取/场景启动正常；Null 设备的 Shader 报错为预期，无异常退出（`_simshots/smoke_r16.log`）。

## 验收包
- `G:\我的云端硬盘\11days-review\archives\Acceptance_Round16_20261203.zip`（293,232,640 bytes）
- SHA256 `7cc778e4d59b9555b8fe9b36944acc65ccc8e6e8985b38ab76623539acf4bb50`

## 已知问题
- **音乐未人工试听**；循环点是首尾淡化，不是无缝；曲风匹配需人耳确认。
- 高人口局仍缺城防联动；12 塔+30 人可零损失，繁荣城镇的生存路线未完成。
- 城镇仍以低档建筑为主；升级入口是悬停+U，提示不够显眼。
- 结局仍是 2D 卡片式演出，没有新 CG/琪拉近景动画；结局页文字较密。
- 独立构建只做启动冒烟，未在构建内完整通关。
- 自动试玩 1× 交互 13.3/分，仍高于 ≤10/分的目标；批量收获阈值/冷却可继续优化。
- 第十日前期波次结束偏快（约 20s 清场），紧张感依赖后续波次与镜头，而非持续战斗。

## 证据
- 经营：`evidence/presentation_day1_1280.jpg`、`presentation_day3_1280.jpg`、`presentation_day8_1280.jpg`。
- 第十日：`evidence/presentation_finale36_10/20/30.jpg`、`presentation_finale_1280.jpg`、`_simshots/hero_finale_video_720.mp4`（57.3s）。
- 结局三张 + 对比：`presentation_ending_{good_final,bad,true}.jpg`、`presentation_endings_compare.jpg`。
- 改造前后：`evidence/presentation_before_after_final.jpg`。
- 全流程：`evidence/round16_final1x_defense.csv`、`round16_1x_defense.csv`（改版前）。
- 实机截图原始 PNG 与 CSV 日志在 `_simshots/`、`Acceptance_20261202/logs/`（本地工作区）。
