# Unity 岛屿展示

在 Unity 2022.3.27f1c1 中直接打开 `Assets/StrataShowcase/Island.unity`，切到 Game 视图并播放。展示使用项目现有内置渲染管线。游戏场景、启动流程和 Build Settings 保持原样。

| 操作 | 功能 |
| --- | --- |
| 1 | 原画正交机位。1348 × 1167 与对照图同尺寸，其余比例保留整岛。 |
| 2 | 游戏正交机位。采用初始构图的中心与缩放，向下 30°。 |
| 3 | 重置自由透视机位。左键拖动环绕，右键或中键拖动平移，滚轮缩放。 |
| F | 显示或隐藏游戏初始占格。浅黄为路，砖红为住宅，蓝绿为装饰，棕色为农田。仅检查空间适配。 |

## 同步 Blender 和验证

在仓库根目录用 Windows PowerShell 运行以下命令。脚本的默认路径对应本机的 Blender 5.3 和 Unity，也可传入 `-Blender` 与 `-Unity`。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Tools/StrataUnityReview.ps1 -Export
```

去掉 `-Export` 可以直接验证现有 Unity 场景。脚本在临时目录创建独立工程并实际进入 Play Mode，在日志中输出碰撞体数量、三角面数与中心射线命中结果。脚本保留临时工程供复查，在命令行显示目录。unity.png、orbit.png、village.png 与 detail.png 分别记录原画、透视、游戏占格和西壁近景。临时工程只复制展示目录、版本号和质量设置，使用内置模块，需有显示设备。它不会启动主项目中未保存的场景。

如只需更新网格，可单独运行下方导出。场景中的根对象引用导入资产，保持 `.meta` 不变即可直接更新。首次导入若 Unity 正在编译，请等待结束。仅当要重新生成灯光或相机时，关闭展示场景，在另一个已命名场景内选择 `Tools/11days/Strata/Rebuild showcase scene`。此操作覆盖展示场景文件。

```powershell
& D:/software/Steam/steamapps/common/Blender/blender.exe -b ArtSource/Strata/Strata.blend -t 6 --python-exit-code 1 -P Tools/StrataUnityExport.py
```

## 数据说明

- `Island.strata` 为当前工程自定义二进制实时模型。Blender 后台导出取修改器求值网格，应用分组减面，烘焙局部环境遮蔽到浮点顶点色。坐标由 Blender XYZ 转为 Unity XZY，交换三角绕序。保留激活 UV，缺失时用主轴投影补足。重叠平铺 UV 适用于表面纹理，不可直接用作光照贴图。
- `StrataImporter.cs` 导入为包含子网格、材质与静态 MeshCollider 的模型。碰撞沿用实时三角面，Tide 与 Scrub_ 开头的植被无碰撞。近距离仍可见减面和低多边形植被棱角。未在移动设备测试性能。
- 岩面和植物材质处理顶点色与线性底色。Unity 水面独立采样相机深度模拟浅滩与动态浪花，和 Blender 的静态潮线纹理有差异。场景需保持相机深度纹理开启。
- `Footprints.csv` 来自 `ArtSource/Strata/Fit/placements.csv`。占格沿用 0.93 比例和地面 XZ 偏移 (-4.4,-4.8)，表面留少量缝隙便于读图。展示无游戏存档或逻辑依赖。
- 本目录的生成代码、材质及 Unity 资源均基于项目模型自行编写和生成。没有额外第三方美术素材。

第九版补充验证文件 game16.png 记录 16∶9 开局占地。同一相机在 1348 × 1167 下会裁掉左端部分农田，展示保留固定正交半高。验证脚本复制 Fit/buildable.npy 作为只读测试输入，对每个可建造格等距采样 5 × 5 条向下射线。若误命中其他碰撞体或偏离标称高度超过 0.04，批处理失败。重新导出后把验证目录中的五张图片复制到 ArtSource/Strata/Unity，再运行 review.py 更新索引。
