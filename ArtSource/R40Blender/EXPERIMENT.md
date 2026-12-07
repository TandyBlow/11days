# R40 Blender + Unity 三渲二实验（第一栋：平房）

分支：`experiment/blender-npr-r40`（本地，不推远端）。

## 用户提供的 GPT 实验包（2026-12-07 09:06–09:23）

来源：`D:\others\11days_art_pilot.zip`、`D:\others\11days_watercolor_C7-C10.zip`；仓库/Drive 里此前没有这两包，已复制到 `ArtSource/R40Blender/gpt_source/`。

- **Art pilot**（Blender 4.3，1200×1200，43° 正交）：`build.py` 用真实几何（4.2×4.0 世界、双层、独立瓦片、烟囱、窗框/百叶、石砌散水）建了模型；`texture.py` 用 AI 生成的四象限材质图集按材质投影 + 暖/冷三点光，`C_texture_day/night` 证明几何/相机不变；`export.py` 输出窗玻璃遮罩、烟囱/旗杆/地面锚点（`anchors.json`）。A_full 是整图 AI paintover，B_* 是局部 AI 编辑（无硬遮罩）。
- **C7–C10 水彩 NPR**：C7 世界空间晕染 + 屏幕空间纸纹/枯笔；C8 3px 湿画扩散 + 预乘 alpha 归一；C9 7px 邻域梯度形成颜料沉积边；C10 更强的方向笔触（陶瓦过橙）。C9 是当前最佳基线；六张输出 alpha 与 C6 完全一致（`verification.txt`），RGB-MAE 不是美术评分。引用 Montesdeoca et al. 2016（简化近似）。
- **明确限制（作者自述）**：43° 仰角与游戏 2:1 地格不兼容；没有 Unity 安装/测试；没有替换正式素材；无动画。

## 与现有工作的关系

- GPT 包解决的是"**3D 模型 + AI 材质图集 + 程序化水彩 NPR**"的美术表现；缺的是**游戏相机/足迹**与 Unity 集成。
- 本轮 R40 proxy 解决的是"**按 plan 的游戏 2:1 几何**"；缺的是**分面材质/NPR**。
- 合并路线：以 R40 proxy 的 2:1 几何为骨架，移植 GPT 的材质图集投影 + C9 水彩节点/合成器（Blender 5.3 需适配 4.3 节点），在 4×4 足迹、640×752/游戏尺度下重渲，再进 Unity URP 内置管线做同一套 NPR，与 R39 精灵同机位对比。

## 已能看到的既有 Blender 实验（R38）

- `ArtSource/R38Blender/uvproj_render.png`、`uvproj_baked.png`、`uvproj_report.json`：Blender 单相机 UV Project + 烘焙 + 正交重渲染（`Tools/blender_r38_uvproj.py`）。
  - 结论：几何跟随代理网格（26.0/153.9 达标），但单相机把整张原画按一套视锥铺到所有面，墙面贴错区域、严重拉伸；逐面投射等价于 Python 单应，且更手工。
- `ArtSource/R38Blender/r01_block.png`：顶点共享平面 + 平涂色块的 3D 结构块（`Tools/blender_r38_block.py`）。左墙未渲染（单面法线朝外）——结构块只用于 AI 水彩化的结构参考，不是成品。
- `ArtSource/R38Blender/r01_struct_style.png`：结构块 + SDXL repair（lineart 0.55 + IP 0.55 + denoise 0.45）→ 结构保留、材质仍近平涂，未达原画纸感。
- `flux2_*`：FLUX.2 风格/结构参考/多参考（非 Blender），出图质量高但相机约束不可控。
- Drive `round38/R38Blender/`、`struct_compare.png`、`struct_redraw_compare.png` 为同一批证据。

## 本轮第一栋：平房（Resident_01）

- 输入：`ArtSource/R38Plane/r01_plan_v2.json`（顶点共享平面）+ `Assets/Sprites/Resident_01_final.png`。
- 方法：Blender 5.3 headless，每个平面建面片、按原画 src 角点写 UV、Emission+Alpha 材质、2:1 正交相机（RotX 60 / RotZ 45，ortho_scale 752/500），自动对齐底边中点；再对全部面片加 Solidify（0.03）渲染厚度版。
- 输出：`ArtSource/R40Blender/r01_proxy_flat.png`、`r01_proxy_solid.png`（640×752）。
- 发现：
  1. 平涂/纹理的**单面法线**决定可见性：左墙平面法线背向相机，flat 版不渲染；Solidify 后可见，但背面 UV 镜像，左墙采到屋面纹理。
  2. 逐面 UV 投影在 3D 内与 2D 单应同源，几何正确，但**每个面必须独立材质/法线/UV 校正**，否则出现"左墙贴屋面"这类错误——与 R38 单相机 UV Project 的结论一致。
  3. Solidify 证明显式厚度可行：屋檐/墙体/烟囱可以成为真实体积，这是 2D 平面拼合做不到的。
- 结论：Blender 的正确用法是**几何 + 分面材质**，不是把整张原画投上去；材质应由 AI 水彩生成或专用 NPR 材质节点提供。

## 下一步（同一实验分支）

1. 为四个平面建立**朝相机的法线 + 每面独立 AI 水彩贴图**：先渲染 material-ID / mask pass，按面裁剪原画对应区域，用 FLUX/SDXL 做水彩材质（原画作 style ref），再按面赋予。
2. Unity 侧：正交相机 + 自定义 NPR（纸纹、边缘光、颜色分级、轮廓）在 URP 内置管线/自定义 shader 中复现，比较同一机位/同一足迹的 R39 2D 精灵。
3. 四栋：平房（已建）、高脚屋、鱼店、塔楼；每栋保留 proxy、材质 pass、Unity 截图与 R39 对照。
4. 评估长期可维护性：模型/材质/预制体/动画部件/昼夜材质的制作成本，与 2D 精灵管线的对比。
