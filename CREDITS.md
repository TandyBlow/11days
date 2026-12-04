# 素材鸣谢与授权

## 音乐
全部曲目由 Kevin MacLeod 创作，来自 [incompetech.com](https://incompetech.com/)，按 **Creative Commons Attribution 4.0（CC BY 4.0）** 使用。
许可全文：https://creativecommons.org/licenses/by/4.0/

| 文件 | 原曲 | 使用场景 | 处理 | 时长 | 集成后响度 |
| --- | --- | --- | --- | ---: | ---: |
| `music_day_real.ogg` | Dreamy Flashback | 第 1-5 日经营 | 截 6-106s，首尾 1.2s 淡入淡出，loudnorm -17 LUFS | 100s | -16.9 LUFS，峰值 -2.0 dBFS |
| `music_unease_real.ogg` | Darkest Child | 第 6-9 日经营、异常 | 截 20-120s，首尾 1.2s 淡入淡出，loudnorm -18 LUFS | 100s | -17.9 LUFS，峰值 -6.1 dBFS |
| `music_finale_real.ogg` | Five Armies | 第十日战斗 | 截 6-86s，首尾 1s 淡入淡出，loudnorm -16 LUFS | 80s | -16.2 LUFS，峰值 -1.8 dBFS |
| `music_menu_real.ogg` | Floating Cities | 主菜单 | 截 10-110s，首尾 1.5s 淡入淡出，loudnorm -18 LUFS | 100s | -17.8 LUFS，峰值 -4.8 dBFS |
| `sting_good_real.ogg` | Floating Cities | 好结局 | 截 30-45s，首尾淡入淡出，loudnorm -18 LUFS | 15s | -18.2 LUFS，峰值 -5.1 dBFS |
| `sting_bad_real.ogg` | Heartbreaking | 坏结局 | 截 4-19s，首尾淡入淡出，loudnorm -18 LUFS | 15s | -18.2 LUFS，峰值 -1.9 dBFS |
| `sting_true_real.ogg` | Virtutes Instrumenti | 真结局 | 截 40-60s，首尾淡入淡出，loudnorm -17 LUFS | 20s | -17.6 LUFS，峰值 -1.9 dBFS |

- 循环方式：截取中段并做首尾淡入淡出，由 `AudioManager` 循环播放；**未做样本级无缝交叉淡化**，循环点可能有轻微起伏。`shortcut: 歌曲循环点未无缝化，正式发行前需用交叉淡化重做`。
- 原曲 MP3 缓存在 `ArtSource/AudioCandidates/`（本地，不入库）；集成文件在 `Assets/Resources/Audio/Music/`。
- 旧版程序化音乐 `music_day.wav` 等保留作回退，不参与播放。

## 环境声与音效
- `amb_sea.wav` / `amb_wind.wav` / `amb_birds.wav` 及全部音效由 `Tools/audio_gen.py` 程序化生成，无第三方授权问题。
- 后续若替换为真实采样，需在此补来源与授权。

## 字体
- MaoKenZhuYuanTi（项目既有字体资源）。

## 美术
- 建筑、树、农田、喷泉贴图：ComfyUI + SDXL Base 1.0 img2img（以原工程占位贴图为 init），CreativeML Open RAIL++-M 许可。
- 街景道具（木牌/木箱/木桶/蓝绣球花盆/木栅栏）：ComfyUI + SDXL 生成，同许可；原始 workflow 见 `ArtSource/Props/workflows/`。
- 岛屿地形、琪拉立绘：原工程素材；本轮做调色、表情叠加与局部动画增强，未更换原图。
- UI 面板、气泡、图标：项目程序化绘制（`Tools/`）。

## 未确认
- 以上曲目**未经过人工试听**。响度、峰值、时长与路由为技术检查；曲风与场景匹配度需人耳确认。
- CC BY 4.0 要求署名与许可链接；游戏内主菜单右下角“素材鸣谢”面板与本文档共同满足。

## Round 19 生成素材
- 四间商店（路边摊/小店/中店/鱼店）细化贴图：SDXL Base 1.0 + ControlNet Union SDXL（xinsir，Apache-2.0）；以项目原占位贴图为控制图与 init，原占地/透视不变；原图备份在 `ArtSource/Backup/r19_pre_refine/`。
- 琪拉表情整张立绘与三种结局/反转 CG：Animagine XL 3.1（CreativeML Open RAIL++-M）+ IP-Adapter Plus SDXL（Apache-2.0）+ CLIP ViT-H-14（MIT）；均以项目自有琪拉立绘为参考，未输入第三方画师作品。
- UI 木框、和纸、绘本卡、玻璃面板、分类图标、划掉的木牌涂鸦：`Tools/gen_ui19.py` 程序化绘制，项目自有。
