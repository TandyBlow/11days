# ArtSource

游戏内用到的、由脚本生成的素材源文件。**这个目录不在 Assets 下，Unity 不会导入。**

- `UI/`：UI 皮肤的 SVG 源（由 `tools/gen_ui.py` / `gen_wedge.py` / `gen_button.py` 生成）
- `Buildings/`：建筑 SVG 源
- `Backup/`：被脚本处理前的原始美术（改坏了好回滚）
- `Backup/iso45_ground/`：2:1 改版前的原始素材（道路、农田、喷泉、海洋之心、岛图、废墟）
- `tools/`：生成脚本

## 重新生成

```bash
pip install cairosvg          # 只第一次需要
python ArtSource/tools/gen_ui.py      # UI 图元 → Assets/Sprites/UI/*.png
python ArtSource/tools/gen_wedge.py   # 建造/拆除扇形按钮
python ArtSource/tools/gen_button.py  # 通用按钮
python ArtSource/tools/ground.py      # 岛屿草地贴图 → Library/_island_ground_preview.png
```

`ground.py` 只输出到 `Library/`，确认效果后需要手动覆盖 `Assets/Sprites/island_final_final.png`。
原始贴图备份在 `Backup/island_final_final.original.png`。

## 2:1 等距投影（方案 A）

当前主画面采用 **2:1 等距**（格子宽:高 = 2:1，边约 26.6°），但**岛保持原图不动**：

- 岛是自然地形，轮廓不规则；`BuildableArea` 继续用原来的地形多边形逐格判断，不限制成一个大菱形。
- 只把“玩法物件”改成 2:1：道路、农田、喷泉 / 海洋之心的底盘，以及建筑。
- 岛、角色、树、废墟不改。

```bash
pip install pillow scipy
python ArtSource/tools/iso21_redraw.py   # 道路/农田/喷泉底盘
python ArtSource/tools/buildings_iso21.py  # 12 栋建筑统一竖向比例
```

脚本从 `Backup/iso45_ground/` / `Backup/iso45_buildings/` 读原始素材，覆盖 `Assets/Sprites/`：

- `Road_01_final.png`、`Farmland_00/02/03_final.png`：整个贴图垂直压 0.5，宽高比变 2:1（轴心仍在底边中心）。
- `Decoration_02.png`（喷泉）、`Decoration_03.png`（海洋之心）：底盘原本是约 3:1 的椭圆，纵向拉伸 1.55 / 1.62 倍，让底盘在 2:1 投影下成为正圆。
- 岛图不参与转换。`--with-island` 是方案 B（连岛的水平面也重画）的开关，默认关闭；它会覆盖岛图，只在确定要做完整岛图重绘时使用。
- `Ruin.png` 没有动：废墟只在结局出现，原图底部本来就是 45° 菱形；直接压扁会把残墙变成薄片。
- 建筑（`Shop_1..6`、`Resident_01/02/03/04/05/07_final`）：整图竖向缩放到 0.821。这个系数来自 Shop_4 的脚底斜率 0.609，缩后约 0.5。所有建筑用同一个系数，保持相对楼高不变；原图内部斜率差异（0.5~0.76）不会被完全消除。

建筑图改完后必须在 Unity 里跑一次：

```
游戏工具 (Game Tools) / 刷新 2:1 建筑碰撞盒和气泡
```

它按新 Sprite 的 `bounds` 重算 `BoxCollider` 和 `InteractionBubble` 的位置。`ArtSource/tools/buildings_iso21.py` 负责改图，`Assets/Editor/BuildingVisualRefresher.cs` 负责改 prefab。

### 场景侧参数

这些值已经写进 `Assets/Scenes/SampleScene.unity`：

| 对象 | 参数 |
| --- | --- |
| `GameSystem/GridProjection` | `localScale = (1, 0.5, 1)` |
| `BuildManager` | 父级为 `GridProjection`，自身 `rotation.z = 45°`、`scale = 1` |
| `World/GridVisual` | `localScale = (1, 0.5, 1)` |
| `MyBuildableArea` | `scale = 1`（保持原来的地形多边形，不压） |
| `island_draw_1` | 原始位置、原始 BoxCollider |
| `BuildManager` | `gridWidth = 100`、`gridHeight = 130`、`gridOrigin = (-4, -12.4, 0)` |
| `InitialLayout` | 所有 `gridPosition.y += 22`（与原点下移 22 格抵消，世界位置不变） |
| `SaveData` | `CurrentVersion = 3`，加载 v2 存档时 `gridY += 22` |

注意 `BuildManager` 的 45° 旋转必须在父级缩放**之前**，否则缩放会沿格子轴而不是屏幕竖直方向，格子会变成 63° 的斜菱形。所以这里用 `GridProjection` 父级来做 Y 压缩。

2:1 会把这个 100×100 网格的纵向覆盖压到原来的一半。为了仍然覆盖岛底部的可建造区，网格原点下移 22 格、网格高度加到 130，同时把 `InitialLayout` 和旧存档的 y 坐标上移 22 格；这些改动互相抵消，所以布局的世界位置不变。

## 方案 B（暂不做）

把岛自身的水平面也重画成 2:1：草地/沙滩/水面/岩石顶面 2:1，竖直岩壁保持竖直和高度，海岸线仍按实际地形。这个方案会覆盖岛图，并且需要重新对齐 `BuildableArea` 和岛图位置；`iso21_redraw.py --with-island` 里保留了当前的实验实现。
