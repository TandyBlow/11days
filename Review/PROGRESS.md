# 进度报告（2026-12-04 00:15）

## 第 18 轮：玩家体验与视听品质（进行中）
- 第一天不再弹晨务焦点卡，先给“建第一栋建筑”目标；晨务卡从第 2 天起，移到底部空带，面板不再挡点击。
- 教程顺序改为 建造→收租→收获；新增 `totalBuildingsPlaced` 统计。
- 第一天拆除全额返还；首栋建筑只留一句琪拉台词。
- 建造菜单首次打开即填充（修复监听器未注册时的空列表）；运行时拉满旧场景 0 尺寸 Viewport，避免构建里整套卡片被 Mask 裁空。
- 建造卡字号提高（名称 30 / 价格 20 / 效果 18），买不起时价格转红；无道路的住宅/商铺落地即提示。
- 悬浮提示加宽到 420×200，操作行与升级行分开；禁用按钮不再吃悬停/按下反馈。
- 作物选择卡加入生长秒数；生长中点同一作物不再重置计时；建造模式再点“建造”=取消；晨务卡在暂停时停表。
- **音乐导入修复**：`music_day_real.ogg` 与 `sting_bad_real.ogg` 带 Theora 封面视频流，Unity 一直导入失败；已去视频流并重采样，七首配乐现在都能加载（`Review/AUDIO.md`）。
- **琪拉配音**：Qwen3-TTS VoiceDesign 1.7B（Apache-2.0）本地跑通；5 套音色 × 7 情绪样片（35 条）后，扩展到全部 79 条运行时台词（按情绪分组批量生成，`clear_soft` 音色，24kHz）；语音通道、独立音量滑块（95%）与按台词匹配的 `KiraVoice` 已接入；响度 -22.9…-16.6 LUFS（中位 -19.4），峰值 ≤ -1.9 dBFS；技术检查见 Drive `voice_samples/audio_check_full.csv`，未人耳试听。
- **美术实验**：SDXL 三套风格 × 五类对象（15 张）已生成；A/C 平房去背导入 Unity 与 R3 同机位对比（`evidence/presentation_art_compare_720.jpg`）；细节更强但比例/基座不匹配，暂保留正式素材。
- **前五分钟录像**：编辑器 Recorder + `RepaintAllViews` 后台录制成功，`_simshots/first5_720.mp4`（4:26，含音频），已同步 Drive `videos/`。
- **城镇生活**：已完工住宅定时冒炊烟；第 2 天起 3 名居民沿道路走动、2 名顾客走向商铺、2 名农夫走向农田；商铺窗口有暖光呼吸（`TownLife`/`TownWalker`/`ChimneySmoke`/`WindowGlow`），`evidence/presentation_walkers_720.jpg`、`presentation_townlife_720.jpg`、`presentation_townlife_day2_720.jpg`。
- **配音字幕同步**：有语音的台词按音频时长逐字显示，气泡停留不短于语音；`KiraVoice.GetClip` 供字幕查询。
- **嘴部口型**：立绘嘴部加肤色小贴片，语音播放时开合、静音时闭嘴；普通/举牌/结局立绘共用，`presentation_kira_mouth_720.jpg`、`presentation_kira_mouth_closeup.jpg`。
- **闪回串联**：第 4/6/8 日闪回底部各加一句木牌线索（风吹木牌 → 她一笔一笔写 → 她拦住你不只是为了岛），把闪回与第十日反转连起来；`presentation_flashback4_caption_720.jpg`。
- **三结局构图与 CG**：好/坏/真各用一张独立 SDXL 场景 CG（黎明岛、焦土废墟、樱花日出），琪拉按结局缩放/偏移、背景缩放不同；结算回望卡按文字收窄。截图 `presentation_ending_{good,bad,true}_cg.jpg`。
- **指针路径**：新增 `PointerPath_BuildButtonMenuAndWorldHit`，用 EventSystem 射线点中建造按钮开关菜单，住宅屏幕射线命中建筑碰撞体（真实 OS 鼠标受“不跳前台窗口”限制，见未解决问题）。
- **构建内通关（最终 Round18 功能）**：240 MB（08:14 build26，含全量配音/表情/跳过/反转近景/人口联动居民）；build24 无头重跑至第 9 日 26.8 分钟、232 交互、0 Exception 后被系统内存看门狗终止（非游戏错误），完整构建内通关待重跑。部分 CSV `evidence/round18_build_playthrough_final4_partial.csv`；build23 完整跑通 28.7 分钟/229 交互/好结局。
- **录像**：前五分钟 `first5_720.mp4`；第十日+坏结局 `finale_r18_720.mp4`（67s）；好/真结局片段、建造交互片段在 Drive `videos/`。
- **表情与口型**：新增 困惑/隐瞒/释然 三种表情（`presentation_kira_expressions.jpg`）；口型改由语音电平驱动（`VoiceMeter`），无音频设备时回退 9Hz 摆动；空格可跳过当前台词并停止语音，结束页台词也接入配音。
- 720p/1080p 实机画面：`evidence/presentation_first_open_720.jpg`、`presentation_first_open_1080.jpg`、`presentation_buildmenu_720.jpg`、`presentation_settings_720.jpg`；1080p 建造/设置界面已用 Game View 1920×1080 真实渲染补拍（`presentation_buildmenu_1080.jpg`、`presentation_settings_1080.jpg`），无需前台窗口。
- 待做：真实 OS 鼠标路径（需用户允许一次前台操作）、更多居民活动、第十日分镜再打磨。

## 仓库
- 分支：`acceptance/quality-overhaul-20261202`（不合并 main）。
- 最新已推送：`f5bdb17`（三结局构图）；同批 `a47d40e`（最终构建验证）、`c303555`（居民/结局/录像）、`f7ef752`、`6d16d60`（居民与顾客）。
- 本轮未提交：用户改动的 `Day1ColorGrade.mat`、`ProjectSettings/*`、两张 Day1 纹理；构建包含工作区版本。

## 第 17 轮：交互自动化与构建内通关
- 第 5 天起镇务自动收割：农田成熟后 1.2s 内自动收获并补种；玩家保留换作物、扩田、建造与卖货决策。第 5 天 toast 提示。
- 自动试玩器在第 5 天后不再点收割，模拟知道规则的玩家。
- `HudDirector.ToastRoutine` 在 toast 被清场后安全退出，修复无窗口构建中的 `CanvasGroup` 空引用。
- 新增 `BuildAutoPlayLauncher`：命令行 `-autoplay` 时独立构建直接进入 SampleScene 并挂自动试玩器，用于构建内完整流程验证；正常启动不受影响。
- 交互：981 基准 → 271（1×，-72.4%，9.35/分）；第 7 天起自动补货后 → **201（6.92/分，-79.5%）**；构建内 293（-70.1%）。
- 独立构建完整流程：`-batchmode -nographics -autoplay`，28.72 分钟到 `ENDING:好结局`，日志无异常（`Review/evidence/round17_build_ending.txt`、`round17_build_playthrough.csv`）。
- 高人口验证（30×）：10 房 + 12 塔、人口 50 两局均好结局；种子 2 损失 1 房（`round17_prosperity_seed{1,2}.csv`）。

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
- EditMode 22/22；PlayMode 56/56（170.5s，新增 `AutoHarvest_StartsOnDayFive`）。

## 最终 1× 全流程（全部视觉/音频/自动化之后）
- 29.04 分钟、720p、1×、不跳日、防御策略，`ENDING:好结局`。
- 期末现金 11,998、货物 1,496、人口 30、6 房/3 店/4 田/12 树/38 路；交互 201 次（6.92/分，较 981 基准 -79.5%）；第十日 52.6 秒、20/20 防御无损。
- 原始 CSV：`evidence/round17_final1x_restock.csv`（第 7 天自动补货）；前一版 `round17_final1x_defense.csv`（271 次）。

## 构建与构建内通关
- `Builds/Windows/第十一日.exe`，`Succeeded 232 MB`，14.2s（2026-12-03 20:34，`Game.dll` 20:34）。
- 独立构建完整流程：`-batchmode -nographics -autoplay`，28.72 分钟、交互 293（-70.1%）、`ENDING:好结局`，日志无 Exception/NullReference。
- CSV：`evidence/round17_build_playthrough.csv`；结尾日志 `evidence/round17_build_ending.txt`。
- 正常启动无 `-autoplay` 时自动试玩器不激活；手玩流程仍与编辑器一致。

## 验收包
- `G:\我的云端硬盘\11days-review\archives\Acceptance_Round18_20261204_r183.zip`（≈136 MB）
- SHA256 `a88465c96e88d26430c39db07b30e62bc7eec5e1bb1dde04ee91ad546e87191e`
- 内容：build26（240 MB，全量配音/表情/跳过/反转近景/人口联动居民）、`Review/`、79 条配音样片、30× 全流程与部分构建内通关证据；不含视频（视频在 Drive `videos/`）。
- 上一版：`Acceptance_Round18_20261204_r182.zip`（SHA256 `97303e18…42d4`）；更早 `Acceptance_Round18_20261204.zip`（SHA256 `2c79d7a4…8143`，build23 完整通关）。
- 上一轮：`Acceptance_Round17_20261203.zip`（251 MB，SHA256 `b49ca7b3…a181`）。

## 已知问题
- **音乐未人工试听**；循环点是首尾淡化，不是无缝；曲风匹配需人耳确认。
- 高人口防御路线已验证（50 人 + 12 塔可好结局，种子 2 损失 1 房）；尚未做布局/人口专门联动。
- 城镇仍以低档建筑为主；升级入口是悬停+U，提示不够显眼。
- 结局仍是 2D 卡片式演出，没有新 CG/琪拉近景动画；结局页文字较密。
- 补货仍需手动点击（第 5 天后约 15–22 次/日），是仅剩的主要机械交互。
- 第十日前期波次结束偏快（约 20s 清场），紧张感依赖后续波次与镜头。

## 证据
- 经营：`evidence/presentation_day1_1280.jpg`、`presentation_day3_1280.jpg`、`presentation_day8_1280.jpg`。
- 第十日：`evidence/presentation_finale36_10/20/30.jpg`、`presentation_finale_1280.jpg`、`_simshots/hero_finale_video_720.mp4`（57.3s）。
- 结局三张 + 对比：`presentation_ending_{good_final,bad,true}.jpg`、`presentation_endings_compare.jpg`。
- 改造前后：`evidence/presentation_before_after_final.jpg`。
- 全流程：`evidence/round17_final1x_defense.csv`（本轮）、`round16_final1x_defense.csv`、`round16_1x_defense.csv`。
- 构建内通关：`evidence/round17_build_playthrough.csv`、`round17_build_ending.txt`。
- **编辑器 30× 全流程**：build24 版 100.0 秒/170 交互到 `ENDING:好结局`（`evidence/round18_editor30_final4.csv`）；build25 版（含反转近景）103.1 秒/164 交互、0 Exception（`evidence/round18_editor30_final5.csv`）。
- **反转近景**：反转时立绘推近到脸 0.55s、停留 3.6s、退回 0.65s（`presentation_reversal_closeup.jpg`、`presentation_reversal_return.jpg`）。
- **真实鼠标补充尝试**：向最小化编辑器窗口后台 `PostMessage` 鼠标消息不更新 `Input.mousePosition`（客户区原点 -32000,-32000），后台注入不可行；真实 OS 鼠标仍需一次前台许可。
