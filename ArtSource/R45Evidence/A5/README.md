# R45-A5 — 成熟风格化树木资产导入（Quaternius）

日期：2026-12-09。Unity 2022.3.27f1c1 + URP 14.0.11。实验工程 `_simshots/r45_urp3d`。

## 素材与授权
- 资产：Quaternius **Ultimate Stylized Nature**（CC0）。本次使用 `NormalTree_1/2/3`、`BirchTree_1`、`MapleTree_1`，另下载 `Bush_Large`、`Rock_1` 备用。
- 获取渠道：GitHub 镜像 `walterpalladino/godot-quaternius-ultimate-stylized-nature`，commit `d36a06461359a8e60039e17b95d50bedc96c1edc`。仓库 packaging 为 MIT（© 2025 Walter H. Palladino），原始资产为 CC0；`LICENSE` 留存于 `_simshots/r45_trees_quaternius/LICENSE`。
- 下载/缩放脚本：`Tools/fetch_r45_trees.ps1`（固定 commit；bark/normal 1024、其余原尺寸；输出到 `Assets/R45/Content/Trees`）。FBX 与纹理是外部素材，未进 git；恢复镜像后需先跑该脚本。

## 导入实测
- 每棵树是单节点 FBX：1 个 Renderer、2 个材质槽，名字分别为 `<Tree>_Bark` / `<Tree>_Leaves`，按名字替换即可，不需要拆子网格。
- **轴向不一致**：`NormalTree_1/2/3`、`BirchTree_1` 的根节点自带 `+89.98° X` 旋转，实例化后横躺；`MapleTree_1` 根节点为 0。实例化后把根节点旋转置 0 即竖直，无需改 Mesh 或导入设置。
- 材质：`Universal Render Pipeline/Lit`；树皮 `_Smoothness` 0.1；树叶开 `_ALPHATEST_ON`、`_Cutoff` 0.5、`renderQueue` 2450。树叶卡片镂空正常。
- 归一化：按包围盒把每棵缩放至 3 单位高（`NormalTree_1` 0.44、`_2` 0.46、`_3` 0.57、`Birch` 0.55、`Maple` 0.45），再把包围盒 `min.y` 对齐地面。

## 场景与截图
- 5 棵排成一行（x = −9, −4.5, 0, 4.5, 9），100×100 地面，方向光 (35°, −25°) 强度 1.1，平环境光 (0.30, 0.33, 0.28)。
- `a5_trees_line.png`：1280×720 正交，相机 (0, 6, −40)，俯角 6°，size 5.5。
- `a5_tree_close.png`：相机 (−9, 5.5, −40)，size 2.2，对应第一棵 NormalTree_1。

## 看到的结果
- 五棵树均竖直、接地，树皮/树叶材质分开，叶片镂空边缘可见，方向光投影正常。
- 三种叶色（亮绿、桦树黄绿、枫树红）来自原始贴图，饱和度高，与概念图的灰调水彩差距明显；这是素材原貌，没有调色。
- 树干细、冠幅大，风格接近低多边形手绘，但没有风摆、没有 LOD、没有与地形的融合层。
- 尺寸是为本实验统一归一的 3 单位；R40 建筑约 1 单位量级，B 场景需要按建筑重新定比例。

## 限制
- 只验证了 5 棵乔木；灌木/岩石未进场景。
- 没有检查材质在 URP 14 的 SRP Batcher 兼容性，也没有性能数据。
- 没有实现植被生成/散布工具；B 阶段先手摆，量大再评估。

## 复现
```
Unity.exe -batchmode -quit -projectPath _simshots/r45_urp3d -executeMethod R45TreeTest.Run -logFile Logs/tree.log
```
输出目录：`ArtSource/R45Evidence/A5`。日志会打印每棵树的 `preRot` 与归一化 `scaledBounds`。
