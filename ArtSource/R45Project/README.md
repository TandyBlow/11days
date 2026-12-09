# R45 实验工程源码镜像

本地工程：`_simshots/r45_urp3d`（Unity 2022.3.27f1c1 + URP 14.0.11，不入 git）。
本目录保存可复现的源码：`Assets/R45/{Editor,Shaders,Scripts,Scenes,Materials}` 及 `.meta`、`manifest.json`、`ProjectVersion.txt`。

资产不复制，来源：
- 岛：`Assets/Resources/R43E2/island_b2.fbx`、`island_{color,normal,ao}.png`
- 建筑：`Assets/Resources/R40Npr/{bungalow,hut,shop,tower}.fbx`、`*_paint.png`

重建步骤：
1. 拷贝 `_simshots/p1_urp14`（排除 Library/Temp/Logs）为 `_simshots/r45_urp3d`。
2. `Tools/sync_r45_project.ps1 -Restore` 恢复源码。
3. Unity `-executeMethod R45Setup.SetupAll` 创建 3D URP 资产与 `R45Lab.unity`。
4. 按上面的来源导入 FBX/贴图。

同步用 `Tools/sync_r45_project.ps1`（默认 project -> mirror）。镜像不做删除，过期文件需手动清理。
