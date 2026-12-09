# R45-A1 — Unity 2022.3 + URP 14 风格化插件公开调查

日期：2026-12-09。方法：只读商店页、README、package.json、LICENSE、源码；不联系作者、不购买、不安装、不改仓库。目标：判断哪些笔触/分层/Kuwahara/水体方案能直接用于 Unity 2022.3.27f1c1 + URP 14.0.11。

## 结论
- 三个指名商店插件只声明 Unity 6000.x，商店无法向 2022.3 工程交付，全部搁置；三页的技术描述均为空，无法从公开页面确认实现方式。
- 2022.3 明确列出的商店资产只有 **Kuwahara Filter [Built-In/URP]**（$20，2022.3.5f1）。
- 开源侧最接近的是 **TxN/UnityURP_Kuwahara**（MIT），但 package.json 把 URP 依赖钉在 12.x.x；需要在 URP 14 工程里改依赖验证（A2）。
- **ayaha401/Unity-KuwaharaFilter** 是唯一明确写在 2022.3.2f1 + URP14 上测过的实现，但仓库没有 license，不能复用。
- 没有找到 URP 14 可用的开源 painterly lit shader 或 object-space brushstroke 实现；该类别只能自研或另找付费资产。

## 商店候选

| 名称 | 价格 | Unity 声明 | 管线 | 类别/实现 | 判定 |
| --- | --- | --- | --- | --- | --- |
| Painterly Style Shader (Namson Digital) | $5 | 仅 6000.3.11f1 | URP | 未文档化，VFX>Shaders | 不可用 |
| Leadwort Oil Paint Filter | $15 | 仅 6000.3.9f1 | Built-in + URP | 全屏后处理（VFX>Fullscreen） | 不可用 |
| Brushstroke Shader (Immerea) | $39.99 | 6000.1.17f1–6000.7.0b3 | URP | 未文档化，关键词 oilpaint/brushstroke | 不可用 |
| Kuwahara Filter [Built-In/URP] (Mikhail Gorobets) | $20 | 2020.3.48、2022.3.5、2023.1.5 | Built-in + URP | 屏幕空间 Kuwahara 后处理，v1.1.3（2023-11-07） | 2022.3 可用，需购买 |
| Oil Painting (flockaroo) | $30 | 2022.3.53f1 | Built-in/URP/HDRP | 全屏 NPR 滤镜，v1.7（2025-05-29） | 项目 2022.3.27 < 2022.3.53，商店版本门待确认 |

来源：https://assetstore.unity.com/packages/slug/413186 、/431864 、/398878 、/162009 、/136385 。

## 开源候选

| 仓库 | 许可 | 版本/依赖 | 实现 | 判定 |
| --- | --- | --- | --- | --- |
| TxN/UnityURP_Kuwahara | MIT (c) 2024 Anton | package.json：unity 2021.3，URP 12.x.x；最后 push 2024-06-26 | URP RenderFeature + Kuwahara（shader 来自 Acerola） | 最接近可用；需改 URP 依赖后在 14 验证 |
| ayaha401/Unity-KuwaharaFilter | 无 LICENSE（默认保留所有权利） | README 写明 Unity 2022.3.2f1 + URP14；push 2025-03-29 | URP Kuwahara 后处理 | 能跑但无授权，不能复用 |
| votizlov/OilPainting | MIT | 未标注；push 2023-07-06 | 仅 `UnityCG.cginc`，无 URP include、无 VPOS；README 声称支持 URP 但代码未落地 | Built-in 可参考，URP 需重写 |
| tantaneity/painterly-urp | 无 license | Unity 6+/URP 17+，Render Graph | 世界空间 Voronoi 笔触 + 有机描边 | 不可用 |
| miazhang2025/PainterlyShaderURP | MIT | ProjectVersion 6000.2.13f1 | painterly lit shader，可 dissolve/erode | 不可用 |

来源：https://github.com/TxN/UnityURP_Kuwahara 、https://github.com/ayaha401/Unity-KuwaharaFilter 、https://github.com/votizlov/OilPainting 、https://github.com/tantaneity/painterly-urp 、https://github.com/miazhang2025/PainterlyShaderURP 。

## 对 R45 的影响
- 笔触滤镜（surface-attached）在 2022.3 没有可复用的成熟实现；C2 维持“不自研笔触克隆”的边界，先做纹理/材质层的风格化。
- Kuwahara 走 A2：优先验证 TxN（MIT，改 URP 依赖）；如果 URP 14 编译失败，再评估商店 $20 版本，购买前请示。
- 分层材质、曲率烘焙、法线混合不依赖商店插件，继续自研实验（A0a 已完成第一轮）。
- 水体与树木资产不在本文件范围，另行调查。

## 复现与限制
本文件是公开资料调查记录，不含代码或截图；商店页内容会变化，链接与版本号以 2026-12-09 抓取为准。未验证任何付费资产的运行时效果。
