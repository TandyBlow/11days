# R6 成熟风格化作品复现 — 候选调查

日期：2026-12-12  
状态：第一轮候选调查完成（2026-12-12）；只做公开资料与画面调查，未下载工程、未安装 Unity、未运行构建。

## 目的

为 11days 的 2:1 等距海岛建设玩法寻找视觉质量高、可复现或可借鉴的成熟风格化渲染作品。先看实际画面，再决定是否投入原工程运行、Unity 2022.3 / URP 14 迁移和 Boat Attack 应用。

## 候选范围

商业插件、开源工程、学术研究实现、成熟游戏的公开技术方案。完整源码、作者运行视频、示例工程是优先条件，不作为统一淘汰条件；按候选类型分别判断可用性和复现条件。

## 报告字段

- 原作者的实际游戏画面、截图、视频链接。
- 视觉特征：色彩、线条、形状、纹理、光照、阴影、笔触、整体构图。
- 这些特征由哪些渲染技术产生，哪些依赖手绘贴图、模型造型、专门设计的材质或场景美术。
- 哪些效果可以通过渲染管线迁移，哪些必须保留原有美术生产方式。
- 可获得的源码、插件、示例工程、技术资料、许可、价格、额外软件。
- 与 11days 等距视角、海岛环境、建设经营玩法的适配程度。
- 风险，尤其是“Shader 移植成功但画风不成立”的风险。

## 本轮结果

- 视觉评审页：`index.html`（7 个候选，作者画面 + 视频 + 技术/资产拆分）。
- 完整数据：`shortlist.json`、`workflow_result.json`。
- 关键结论：Shader 移植不等于画风复现。Sumi-e / MK / Dorfromantik 高度依赖资产；Sable / A Short Hike / Flat Kit 更偏渲染器主导；SW2 只解决水面。
- 口径：本报告不使用百分比。“主要/更偏/很轻”都是定性判断，尚未做对照实验；`shortlist.json` 与 `workflow_result.json` 中的数字是调查阶段 agent 的估计，不是实验数据。
- 管线：已核对正式工程 `ProjectSettings/GraphicsSettings.asset`（`m_CustomRenderPipeline: {fileID: 0}`）、`QualitySettings.asset`（`customRenderPipeline: 0`）与 `Packages/manifest.json`（无 URP 包）：11days 当前 Built-in；Boat Attack 是 URP 14 试验场。未迁移正式工程。
- 可复现性：7 个里，Sumi-e 是唯一含完整 URP 14 工程、可立即跑通的候选；其余是视觉基准、单层水面或商业插件。Flat Kit 仍是后续候选（未购买）。
- 付费：MK $59.90、Flat Kit $39.90、SW2 $35；Sumi-e 免费 MIT。
- 下一步：用户视觉筛选 1–2 个方向；Sumi-e 已获选并完成复现（见 `../SumiE/`）。第二轮调查已完成，见下节。

## 第二轮（2026-12-12 完成）

- 范围：SIGGRAPH 相关实现、Unity 技术美术社区、GitHub 独立项目、非 Unity 专业项目；不局限 Asset Store。
- 流程：14 个发现 → 校验 13 → 选出 5 个；6 个唯一候选 + 2 个重复条目被排除。只查作者画面与资料，未 clone/下载工程、未安装 Unity、未跑构建；作者图片/GIF 已下载到 `images/08–12`，供本地/云盘评审。
- 新增候选（全部 MIT 代码，页面 `round2.html`）：
  1. WaterColorFilter（nobnak）— Unity 2022.3 / Built-in / PPv2，屏幕空间水彩；与 11days 最近。
  2. CIPR（sacshadow）— Unity 2019.1 / Built-in，水墨 shader 系列（勾线/皴擦/渲染），俯视院落预览。
  3. Summer Cycle（StarKnightt）— Three.js 完整游戏源码，cel + 墨线 + Kuwahara，画面上限参照。
  4. Kamakura Shaders（Kayac）— Unity 5.6 时代 / Built-in，NPR shader 套件，同模型多风格对照；示例角色 CC-BY-SA。
  5. Clay Shader（Joe Binns）— Unity 2021.3 / URP 12，黏土材质，未烘焙、性能重。
- 排除：Madumpa（无许可证）、JTRP（UTS2/Unity-Chan 许可）、Acerola 后处理（无 demo、与已停止的自研滤镜重叠）、StyleBlit（无许可证、图像空间）、UE5 后处理（非 Unity）、Unity 6 像素等距管线（占位美术）。
- 数据：`round2.json`（discovered / verified / report / verifyNotes）。
- 口径：不使用百分比；贡献判断为定性，作者画面未逐帧核对。

作者图片/视频来自各候选链接；仅内部评审，不再分发，版权归原作者/发行商。

## 执行顺序

1. 候选调查与视觉展示（已完成）。
2. 用户视觉筛选 1–2 个方向。
3. 在原作者工程/场景运行，确认与作者展示一致。
4. 迁移 Unity 2022.3 / URP 14，保留原效果。
5. 在 Boat Attack 完整场景区域应用并测实时性能。
6. 用户视觉评审；通过才考虑下一步集成。

## 约束

- GitHub 不推送；正式游戏工程不改。
- 付费资产或额外软件先列具体需求，等用户确认。
- 不把读论文后自写简化滤镜当作复现。
- 采集复用现有 P0 脚本；不新建采集工具链。
