# 经营区域与三维台地

[整岛占地](buildable.png) · [开局视野](gameplay.png) · [48 个对象的坐标](placements.csv) · [逐格检查摘要与模型哈希](measure.json)

两幅图在 Blender 渲染上标注占地。矩形标出 16∶9 开局镜头在标称台面的范围。格子内的颜色表示游戏数据规定的用地，不代表实装的建筑外形。未改动 SampleScene。

## 结果与建议

- 按 SampleScene 的 BuildManager、GridProjection、MyBuildableArea 复算，100 × 130 网格中有 5,065 个格心在可建造多边形内。初始布局占 324 格，包含 38 段道路、4 块农田、2 栋住宅、3 棵树和一座喷泉。全部在界内，互不重叠。
- 建议在模型局部坐标中保持以下映射。令 a = 0.2i − 4，b = 0.2j − 12.4。东向 X = −4.4 + 0.93(a − b)/√2，北向 N = −4.8 + 0.93(a + b)/√2。Blender 坐标为 (X,N,地表高度)，北为 Unity +Z 时坐标为 (X,地表高度,N)。每格边长 0.186。统一缩放和平移是为此模型拟合的设计选择，原场景的 45° 网格、相对间距及各对象的格子位置保持不变。
- 植被与礁石应避开 buildable.npy 中标记的格子，数组按 [i,j] 索引。布置地面模型请取 placements.csv 的 center 两列，复用以格子原点为锚点的预制体则应取 anchor。道路建议按地面起伏贴合，住宅与喷泉基座可按占地最高点定位并向下延伸。CSV 中 minHeight、maxHeight 为采样值。
- Day1Composition.Start 延迟 1.2 秒后应用默认镜头，原场景的中心为 (1.97,0.40)，正交半高 3.75。对齐三维台面时从南向北俯视 30°，中心取 (X,N) = (−2.5679,−4.056)，高度 0.75，正交半高 3.4875。这个角度恢复原有的 2∶1 网格投影。整岛概念机位另用 sin(俯角) = 0.56。开局图中最左侧的农田靠近画面边缘，应另验窄屏和角色立绘的遮挡。

## 复现与限制

从仓库根目录执行，使用 Blender 5.3.1 和带 NumPy、SciPy、PyYAML、OpenCV、Pillow 的 Python 环境。渲染完成并保存 Strata.blend 和 colour.png 后再运行。无需修改场景或存档。

~~~powershell
& D:/software/Steam/steamapps/common/Blender/blender.exe -b ArtSource/Strata/Strata.blend -t 5 -P ArtSource/Strata/Fit/probe.py
python ArtSource/Strata/Fit/overlay.py
~~~

fit.py 读取 Assets/Scenes/SampleScene.unity、Assets/Resources/InitialLayout.asset、BuildingDatabase.asset 及 Assets/Data 的 GUID、宽高。对应运行时代码为 Assets/Scripts 下的 GridSystem.GetWorldPosition、BuildManager.InitializeGrid、BuildableArea.IsWorldPointInside、LayoutData.GetBuildingSaveData 和 BuildManager.LoadBuildingsFromSave。脚本单独执行可搜索尺度与平移候选，正式检查固定使用上述映射，以便不同版本可比较。

probe.py 读取修改器求值后的网格，以 0.04 单位间隔向下测量 Terrace，Tide 不参与。其余可渲染网格按障碍物处理。每格含边界取 8 × 8 个点，查询最近的测量位置。若台面高度偏离 0.75 超过 0.04、上方有其他网格，或离地 0.03 朝开局相机的射线遭阻挡，则计入冲突。minMargin 是到高度不合格或有上覆网格区域的估算距离，未计入斜视遮挡。取样可漏掉比间距更细的细节。大幅调整地貌后应重新验证。该检查覆盖用地、地形和镜头射线，Unity 的预制体外挑、跟随镜头、HUD、物理碰撞与实时模型简化误差仍需实机验收。
