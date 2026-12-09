# R45-A0a — Homestead 三层材质复现（v2 实验记录）

日期：2026-12-09。Unity 2022.3.27f1c1 + URP 14.0.11。实验工程 `_simshots/r45_urp3d`，源码镜像 `ArtSource/R45Project/`。
出处标注（A/T/O）与初始对应表见 `docs/R45-A0a-homestead-mapping.md`。本目录是 v2 结果；上一轮 8-bit 顶点色结果在 `../A0a/*.png`（v1），已被 v2 取代。

## 输入与测试对象
- B2 岛 `island_b2.fbx`：43,406 顶点，42,110 面；`island_ao.png` 1369×1185。
- R40 四栋建筑 FBX：bungalow / hut / shop / tower，共 648 个 renderer（大量分件）。
- 程序化占位贴图：三层 base/edge/moss 颜色 + 法线、triplanar noise，256²。仅用于分离各层与遮罩，不代表最终美术。
- 灯光：directional 1.0，旋转 (50,-30,0)，软阴影；环境色 `_AmbientColor=(0.45,0.47,0.52)`，`_AmbientBoost=1`。

## 实现（本轮）
- 遮罩写入浮点 UV 通道：UV2=(edge,cavity)，UV3=(ao,1)；顶点色保留供 dbg10 对照。
- 平滑曲率：1-ring `dot(n, normalize(pj-pi))`，scale=20。
- 硬边曲率：按位置焊接三角形边，二面角 `acos(dot(nFaceA,nFaceB))`，score=clamp01(angle*0.5)；凸边进 edge，凹边进 cavity。解决 FBX 硬边顶点被拆分、1-ring 曲率全 0 的问题。
- 扩散：2 轮 max 传播，系数 0.6，加宽磨损带（假设）。
- AO：岛按顶点采样 `island_ao`；建筑无 AO 贴图，回退 1。
- 着色：三层 lerp；edge 权重 `saturate((edgeMask-threshold)*contrast)*_EdgeAmount`；moss=`cavity*lerp(dir,1,1-_MossUpBias)*noise*_MossAmount`；法线按层权重 lerp，再比较 whiteout/RNM。
- 参数：阈值 0.02，对比度 2.5，moss 方向 (0,1,0)，upBias 0.35，noise tiling 6。

## 调试视图
0 final / 1 base color / 2 edge weight / 3 moss weight / 4 edge mask / 5 cavity / 6 ao / 7 noise / 8 world normal / 9 浮点遮罩三元组 / 10 顶点色 / 11 moss direction。

## 结果
1. 硬边遮罩修复有效。bungalow dbg4 可见屋脊、檐口、窗框边缘；dbg9 中心 (50,0,255)，即 edge≈0.196、cavity=0、ao=1。
2. B2 岛不是地面。dbg8 中心法线约 (0.40,-0.61,-0.69)，(400,300) 处约 (-0.29,-0.48,-0.83)，面朝相机（-z）；世界 up 方向点积≈0（dbg11 中心 0）。Homestead 的 world-up 苔藓方向与地面边缘逻辑在这块 2.5D 浮雕上语义不成立；岛高原 dbg4/dbg5 中心恒为 0，只有海岸折边出现白斑。A0a 不能把岛当作地形遮罩的验证对象，R45-B 必须用真正的 3D 地面几何。
3. 建筑层叠可见但幅度小：bungalow dbg0 vs novmask 平均通道差 2.17/255，12.0% 像素差 >8/255；layer_base / +edge / +moss 的平均亮度 109.7 / 111.2 / 111.0，苔藓只出现在右侧墙/屋面凹折处（dbg0 的绿色斑），不改变全图均值。
4. whiteout vs RNM 在当前占位法线下几乎相同：normal debug（strength 2.5）平均差 0.013/255，final 0.010/255。原因是至少一个参与混合的法线接近 (0,0,1)，z≈1 时两式收敛；有效对照需在 R45-B 用强对比的真实细节法线，本轮结论只到“此处不可分辨”。
5. 8-bit 顶点色不是主因：v1 与 v2 的差别主要来自扩散与二面角，不是量化；浮点 UV 仍保留，避免后续放大时出现台阶。

## 限制
- 遮罩精度受顶点密度限制；B2 岛平顶没有几何曲率，无法生成高原细节遮罩。要覆盖高原，需要从 island_normal/AO 做纹理空间 bake，或高模烘焙（Blender 未安装，本轮未做）。
- 建筑 AO 回退为 1；边缘磨损公式、扩散系数、moss 相乘、阈值/对比度均为假设，不是原作者参数（原作者未公开）。
- 三层贴图与法线是程序化占位；层混合目前用 lerp，未实现 multiply/screen/overlay 对照。
- 投影对照（UV vs triplanar 层贴图）未做；本轮 triplanar 只用于 noise。

## 复现
Unity batch：
`"D:/software/unity/2022.3.27f1c1/Editor/Unity.exe" -batchmode -projectPath "<repo>/_simshots/r45_urp3d" -executeMethod R45A0aCapture.Run -logFile "<repo>/_simshots/r45_urp3d/Logs/r45_a0a.log" -quit`

输出目录写死在 capture 脚本：`ArtSource/R45Evidence/A0a/v2`。导入设置（isReadable、Mikk tangents）由 `PrepareImports` 自动修改。

## 文件
- island_full_dbg0..11：全岛，含最终、各遮罩、法线、方向。
- island_coast_dbg{0,2,3,4,5,7,11}：海岸近景（自动选取 edge 最大的顶点）。
- bungalow_dbg0..11：平房近景，按 Renderer bounds 取景。
- bungalow_layer_base/edge/moss：逐层启用。
- bungalow_novmask_dbg0：关闭顶点遮罩对照。
- bungalow_rnm_dbg0：RNM 最终；bungalow_normal_whiteout/normal_rnm：法线混合对照（strength 2.5）。
- params.json：本轮参数。
