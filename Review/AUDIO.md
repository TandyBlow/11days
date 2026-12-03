# 音频集成记录（2026-12-03）

## 来源与授权
- 作曲：Kevin MacLeod（[incompetech.com](https://incompetech.com/)）。
- 授权：Creative Commons Attribution 4.0（CC BY 4.0），https://creativecommons.org/licenses/by/4.0/
- 游戏内主菜单右下角“素材鸣谢”面板列出曲目与许可；仓库根 `CREDITS.md` 为完整清单。
- 原程序化音乐保留为回退，不参与播放。

## 集成文件
| 文件 | 原曲 | 场景 | 时长 | 集成响度 | LRA | 峰值 |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| `music_day_real.ogg` | Dreamy Flashback | 第 1-5 日 | 100s | -16.9 LUFS | 2.7 LU | -2.0 dBFS |
| `music_unease_real.ogg` | Darkest Child | 第 6-9 日 | 100s | -17.9 LUFS | 2.7 LU | -6.1 dBFS |
| `music_finale_real.ogg` | Five Armies | 第十日 | 80s | -16.2 LUFS | 5.9 LU | -1.8 dBFS |
| `music_menu_real.ogg` | Floating Cities | 主菜单 | 100s | -17.8 LUFS | — | -4.8 dBFS |
| `sting_good_real.ogg` | Floating Cities | 好结局 | 15s | -18.2 LUFS | — | -5.1 dBFS |
| `sting_bad_real.ogg` | Heartbreaking | 坏结局 | 15s | -18.2 LUFS | — | -1.9 dBFS |
| `sting_true_real.ogg` | Virtutes Instrumenti | 真结局 | 20s | -17.6 LUFS | — | -1.9 dBFS |

处理：截取中段 → 首尾 0.4–1.5s 淡入淡出 → `loudnorm=I=-16..-18:TP=-2:LRA=7` → OGG Vorbis q5。

**2026-12-04 修复**：`music_day_real.ogg` 与 `sting_bad_real.ogg` 原文件混有 Theora 封面视频流，Unity 的 AudioImporter 拒绝导入，运行时一直报“缺少音频资源”。已用 `ffmpeg -vn -ar 44100 -ac 2 -c:a libvorbis` 去掉视频流并重采样；原件备份在 `ArtSource/AudioCandidates/ogg_original/`。七首 `_real` 现在都能作为 AudioClip 加载（100/80/100/100/15/15/20 秒）。
`AudioManager` 音乐增益 0.6 × 主音量 0.9 × 音乐音量 0.7（约 -8.5 dB）。

## 实机采样
- 文件：`_simshots/pres_music_day_720.mp4`（1280×720，20s，含音乐/环境声/UI 音）。
- 实测：整体 **-21.5 LUFS**，LRA 3.8 LU，峰值 -8.7 dBFS。
- 与旧版白天录像（-19.0 LUFS）相比低约 2.5 dB；如听感偏轻，可把 `MusicGain` 从 0.60 提到 0.72（+1.6 dB），或把源曲归一化到 -15 LUFS。**尚未据此调整**，避免无试听反复调。
- 第十日片段：`_simshots/hero_finale_video_720.mp4`（1280×720，57.3s，含 Five Armies、心跳、倒塌/炮塔音效），整体 **-19.3 LUFS**、LRA 3.6 LU、峰值 -5.0 dBFS。
- 最终 1× 运行第 3 日片段：`_simshots/final_day_music_720.mp4`（1280×720，19.5s，含街景道具、Kira 木牌、收获反馈），整体 **-21.5 LUFS**、LRA 5.1 LU、峰值 -7.7 dBFS。

## 未确认
- 曲风、乐器质感与场景匹配度**未人工试听**。
- 循环点是首尾淡化，不是样本级无缝交叉淡化；循环时会有短暂音量起伏。
- 环境声仍是程序化生成，未替换真实采样。

## 琪拉配音（2026-12-04）
- 模型：Qwen3-TTS VoiceDesign 1.7B（Apache-2.0），本机 RTX 4060 Laptop 8GB 推理，24kHz 单声道 WAV。
- 音色：`clear_soft`（清澈、轻柔的少女声，语速稍慢，尾音轻）。
- 覆盖：79 条运行时台词——行为/关键节拍 28、每日问候 11（含二周目 2）、反转 2、建造点评 7、第十日与结局 3、建议 28。
- 生成：`Tools/voice/extract_lines.py` 从代码与 `SuggestionData` 抽取并标注情绪；`gen_full2.py` 按情绪分组批量生成；`install_full.py` 安装到 `Resources/Voice/clear_soft` 并重建 manifest。
- 技术检查：79 条响度 -22.9…-16.6 LUFS（中位 -19.4），真峰值 ≤ -1.9 dBFS；Drive `voice_samples/audio_check_full.csv`。**未人工试听。**
- 运行时：`KiraVoice` 按台词文本精确匹配；字幕按音频时长逐字显示，气泡停留不短于语音；空格跳过并停止语音；独立语音音量滑块（默认 95%）；`VoiceMeter` 读取语音电平驱动口型。
