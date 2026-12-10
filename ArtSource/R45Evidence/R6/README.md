# R6 调查报告：地貌资产、人工委托与实时风格化渲染方案（2026-12-11）

范围：按 2026-12-10 评审指令开展。**全部为预览调查：未购买任何资产、未下载任何资产包、未改动正式游戏版本。** 价格与许可证均取自调查当日商品页；无法核实的项标 unknown。浏览器/API 阻塞清单在各 JSON 的 blockers 字段。

四路调查原始数据：`terrain_commercial.json`、`terrain_free_commission.json`、`test_scenes.json`、`rendering_tech.json`；预览拼图 3 张（见文末）；缩略图本地保留。

## 0 结论概要

- 地貌资产：没有任何单一资产包同时满足"连续崖面 + 横向层理 + 宽阔不规则崖顶 + 沙滩过渡 + 2022.3 兼容"。最接近的四个：**Coast & Dunes（$60，写实，四项全中，URP/HDRP）**、**Big Coastal Cliff Scan（$24.99，单块扫描崖，含沙滩过渡）**、**Vampawn Cliff Pack（$39.99，最优连续崖网格，FBX 导入）**、**WonderFuel Stylized Cliff & Boulder（$18.99，风格化层理最强的模块件）**。免费档最佳参考：Poly Haven Coastal Cliff 04（CC0，2.88M 面）与 Blendswap Tropical Island（CC-BY 4.0 整岛场景）。
- 人工委托：三个渠道有公开价格可查（猪八戒 ¥30–¥5,000、PeoplePerHour $10–$300、Freelancer 均价 $51–$2,904/项目）；Fiverr/Upwork/ArtStation 被 403 拦截，未能取证。实际报价需线下询价。
- 测试场景：免费可起步的完整场景 = Boat Attack（五类内容齐全、需从 2020 URP 升级）；2022.3 原生付费首选 Idyllic Woodlands（$39.99，缺建筑）与 Windvale（$39.99，有建筑、水未证实）；两个 CC-BY Sketchfab 场景可零成本补齐建筑/水面验证。
- 渲染技术：Unity 2022.3 直接可用五个开源件——**KinoAqua 3.0.0（水彩后处理，必须用 3.0.0 标签）**、lilToon、UTS 0.9.7-preview、TxN Kuwahara、Robinsseibold 描边；学术蓝图 Bousseau 2006 + 各向异性 Kuwahara（2009/2010）。
- 建议：渲染研究立即用免费场景启动（不依赖地貌决策）；地貌决策二选一——按方案组合购买资产，或对 1–2 个渠道发起委托询价（用 ARCHIVE.md 五项验收点做 brief）。

## 1 地貌资产（商业，10 候选，`sheet_r6_terrain_commercial.png`）

| # | 候选 | 价格 | 管线/版本 | 五项验收点对照 |
|---|---|---|---|---|
| 1 | Yanshi Stylized Rocky Island (UAS) | $39.99 | URP，2022.3.51 | 沙滩过渡有；崖=堆叠块状台地，层理无；接近被否的块体感 |
| 2 | Pure Nature 2: Islands (UAS) | $40.00 | 2022.3.10 内置+URP | 岩石有机不规则、水/沙滩好；无横向层理；整岛风格化 |
| 3 | ToonScapes: Spring Isles (UAS) | $57.00 | 仅 Unity 6 | 美术质量高；崖被植被覆盖、层理无；2022.3 不可用 |
| 4 | Coast & Dunes (UAS) | $60.00 | 2022.3.51，URP/HDRP | **四项全中**（连续崖面、水平层理、不规则顶、沙滩）；写实扫描，需风格化重着色 |
| 5 | Dritvik Basalt Coast (UAS) | $119.99 | 2022.3，三管线兼容 | 连续崖面+不规则顶；层理为玄武岩柱而非沉积层；整场景（海崖+海滩+浪） |
| 6 | POLYBOX Stylized Cliffs (UAS) | $109.99 | 内置 | 极简平板崖，仅适合体块研究 |
| 7 | WonderFuel Stylized Cliff & Boulder (Fab) | $18.99 | FBX/GLB，引擎通用 | 19 件手绘模块：海蚀柱/层色台地/拱门；**风格化层理最强**；无连续崖墙与地形 |
| 8 | Vampawn Cliff Pack (Fab) | $39.99 | FBX，Unity 导入 | **连续崖网格最优**（20 件，柱状、锯齿脊、裂缝）；无沙滩语境 |
| 9 | 8 Modular Cliff Rocks (Fab) | $29.99 | FBX/OBJ/BLEND | 独立石块，无连续面——用作点缀 |
| 10 | Big Coastal Cliff Scan (Fab) | $24.99 | FBX/GLB/glTF | 单块扫描崖：连续面+层理+不规则顶+沙滩过渡齐全；边缘有扫描裁切痕 |

关键判断：**写实扫描类（4/5/10）满足几何验收点但需要大幅风格化重着色；风格化类（1/2/7）风格就绪但几何不达标。** Unity 页面的网格/面数不可读（前端渲染），购买前需要在编辑器中核。

### 免费档（`sheet_r6_terrain_free.png`）

| 候选 | 许可 | 体量 | 用途 |
|---|---|---|---|
| Poly Haven Coastal Cliff 04 | CC0 | 2.88M 面 + LOD，8K | 崖面形态参考/减面后可用 |
| Poly Haven Mountainside | CC0 | 288K 面 | 崖面细节嵌块 |
| Sketchfab Tropical Island | CC-BY | 111,908 面 | 小测试场景 |
| Sketchfab Fantasy_Island | CC-BY | 49,994 面 | 风格化对照场景 |
| Sketchfab Cliff Rock Boulder Field | CC-BY | 122,310 面，.blend 源 | 岩石/砾石散布源 |
| Blendswap Tropical Island | CC-BY 4.0 | 16.1 MB .blend | 唯一免费整岛场景（2012 年代材质需重做） |

### 建议方案（三选一或组合）

- **方案 A（预算优先）**：Big Coastal Cliff Scan（$24.99）+ WonderFuel Cliff & Boulder（$18.99）→ 用扫描崖做主体、手绘层理件补风格，岛地形用现有白模改造。总计 ≈$44。
- **方案 B（质量优先）**：Coast & Dunes（$60）做地形/崖主体 + 风格化重着色管线（R6 渲染方案），沙滩/植被/水自带。需 URP。
- **方案 C（整场景）**：Dritvik（$119.99）三管线兼容，海崖整景，层理偏柱状。
- 购买前动作：在 Unity 里先用免费 Coastal Cliff 04 + Blendswap 岛验证"扫描几何 + 风格化着色"的组合观感，再决定买哪套。

## 2 人工三维美术委托（`terrain_free_commission.json` Task B）

| 渠道 | 公开价格证据 | 备注 |
|---|---|---|
| 猪八戒 zbj.com | 游戏场景类目 ¥30–¥5,000，多为 ¥100–¥1,000；有 Unity 场景专类 ¥100–¥260 | 平台托管；质量不均，需看作品 |
| PeoplePerHour | 固定价 $10–$300；$100+ 档 178 个服务 | 需筛环境专精卖家 |
| Freelancer.com | 项目均价出价 $51–$2,904；$4–$18/h | 竞标制 |
| 3D-Ace 等外包 studio | 报价制；其博客引用市场时薪 $15–$100/h | 需正式询价 |

Fiverr / Upwork / ArtStation / Guru 全部 403，无公开价，渠道存在但本次未取证。
**建议**：用 `ArtSource/R45R/ARCHIVE.md` 的五项验收点 + 概念图（`概念图.png`）做询价 brief；要求交付 FBX + PBR/风格化贴图 + 已在 Unity 2022.3 中验证的场景；至少询价 3 家做比价（zbj 2 家 + 1 家海外）。

## 3 实时风格化渲染测试场景（8 候选，`sheet_r6_test_scenes.png`）

| 候选 | 价格/许可 | 地形 | 岩石 | 植被 | 水 | 建筑 | Unity 2022.3 |
|---|---|---|---|---|---|---|---|
| Boat Attack (GitHub 官方) | 免费 / UCL | ✔ | ✔ | ✔ | ✔ | ✔ | 需升级（2020 URP 项目） |
| Book of the Dead (UAS) | 免费 | ✔ | ✔ | ✔ | ? | ? | HDRP only |
| Windvale (UAS) | $39.99 | ✔ | ✔ | ✔ | ? | ✔ | 2022.3.62（需升 patch） |
| Idyllic Woodlands (UAS) | $39.99 | ✔ | ✔ | ✔ | ✔ | — | 2022.3.7 原生 |
| Ultimate Stylized Bundle (UAS) | $99.99 | ✔ | ✔ | ✔ | ✔ | 部分 | URP only，2022.3.58 |
| Sea House (Sketchfab) | 免费 / CC BY | ✔ | — | ✔ | ✔ | ✔ | glTF/FBX 转换，319K 面 |
| Medieval Farm Village (Sketchfab) | 免费 / CC BY | ✔ | — | ✔ | — | ✔ | 1.35M 面 |
| ElderBoom Hollow (Fab) | 免费 / 许可未明 | ✔ | ? | ✔ | ✔ | ✔ | UE5 定向，12GB，Unity 许可未确认 |

**推荐组合**：先 **Boat Attack（免费）+ Sea House + Medieval Farm（CC BY）** 三件套启动全部渲染阶段（岛屿+水面、建筑内景、村落+人物尺度四种材质语境齐全）；若升级麻烦再买 **Idyllic Woodlands（$39.99，原生 2022.3）为植被/水主场景 + Windvale（$39.99）为建筑主场景**。不推荐 ElderBoom（许可未明 + 12GB）。

## 4 渲染技术调查（12 候选，`rendering_tech.json`）

Unity 2022.3 直接可用（开源）：

| 件 | 许可 | 用途 | 注意 |
|---|---|---|---|
| KinoAqua 3.0.0（Keijiro） | Unlicense | URP 全屏水彩后处理（扩散+overlay） | **必须 3.0.0 标签**（master 需 Unity 6.3） |
| lilToon | MIT | 角色/物体卡通着色、多层阴影、描边 | 偏角色，环境需改造 |
| Unity Toon Shader 0.9.7-preview | Unity Companion | UTS 卡通着色（内置/URP/HDRP） | 0.16.x 需 Unity 6 |
| TxN UnityURP_Kuwahara | MIT | URP Kuwahara 后处理 | 声明 URP 12，URP 14 未声明（可试） |
| Robinsseibold URP Outlines | MIT | 屏幕空间描边 | 不支持位移/ MSAA |

商业/学术参考：TF2（NPAR 2007，唯一有实际渲染技术记录的商业案例）；Genshin GDC 2021 与 GGXrd GDC 2015 均为美术向演讲，无可验证的 shader 细节；水彩蓝图 = Curtis 1997（离线仿真）、Hertzmann 1998（笔触）、**Bousseau 2006（可交互 3D 水彩 + 时序一致，最相关）**、**Kyprianidis 各向异性 Kuwahara 2009/2010（实时绘画化核心算法）**。已上市水彩游戏（Dordogne、Child of Light）无公开渲染技术分享。

## 5 Unity 实时风格化渲染研究计划（草案 v0.1，待批）

目标：在**不等待岛屿重建**的前提下，验证水彩感实时风格化（光照/材质/描边/后处理）在 Unity 2022.3 中的观感与性能，形成可复用的风格管线规格。管线前提：需确认项目用 Built-in 还是 URP（KinoAqua/Kuwahara 需 URP；UTS/lilToon 内置可用）。

- **P0 场景接入（1 周）**：Boat Attack 升级至 2022.3 + 两个 CC-BY 场景导入；基线截图（同机位/同光照三件套）。
- **P1 基础 NPR**：光照 ramp + 屏幕空间描边（Robinsseibold / UTS 对照），岩石/建筑/植被三类材质分别调；A/B 对照图。
- **P2 材质分组**：岩石（扫描法线 + 三色分层）、植被（边缘光 + 风动开关）、水（Boat Attack 水面改色调）、建筑（贴图简化）；每组单独展示页。
- **P3 水彩后处理**：KinoAqua 3.0.0 基线 → 叠加/替换 TxN Kuwahara → 参数扫描（浓度/笔触/边缘加深）；输出 A/B 对比序列。
- **P4 一致性评估**：多时段（晨/昼/暮）+ 多天气（晴/雾）同机位组图，检验光照-后处理耦合是否稳定。
- **P5 性能**：RTX 4060 Laptop 8GB，1080p 目标 60fps；记录每层开销（描边/Kuwahara/水彩 overlay/阴影）。
- 每阶段产出：对照拼图 + 参数 JSON + 可回放场景提交（不进正式游戏）。

## 6 待批事项

1. 测试场景采购：免费启动（Boat Attack + 2 CC-BY）还是直接买 Idyllic + Windvale（共 $79.98）。
2. 地貌路线：方案 A（≈$44）、B（$60）、C（$119.99），或人工委托（先询价）。
3. 项目渲染管线确认（Built-in / URP）——决定 P1–P3 工具选型。
4. 如启动委托：确认由我用 ARCHIVE.md 五项验收点起草询价 brief。

## 附件

- `sheet_r6_terrain_commercial.png`（10 商业候选）、`sheet_r6_terrain_free.png`（6 免费候选）、`sheet_r6_test_scenes.png`（8 测试场景）
- JSON ×4（上述）；缩略图 `thumbs_*` 本地保留（可再生成）
