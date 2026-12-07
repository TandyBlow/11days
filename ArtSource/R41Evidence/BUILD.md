# R41 候选构建

- 路径：`Builds/Windows_R41/`（本地，gitignore）。
- 结果：Succeeded，359 MB，构建耗时 00:00:58.97（2026-12-07 19:19）。
- 内容：`R41/NprBuilding`、`R41/IslandGround`、`R41/SoftShadow`、`R41/AdditiveGlow`、`R40/NprGlass`、`R40/NprFlag` 均在 `第十一日_Data/resources.assets`；合并 prefab、草叶/接触/法线/AO/阴影贴图在 `resources.assets`。
- 启动：
  - `-batchmode -nographics -savedir ... -autoplay`：正常启动、隔离存档、无异常（Null 设备会报所有 shader 不支持，属预期）。
  - `-batchmode`（真实 GfxDevice，隐藏窗口）运行 25s：无异常、无 R41 shader 缺失。
  - `-batchmode ... -shot`：`ScreenCapture` 得到纯黑图（后台缓冲限制），720p 截图改用编辑器 Game view；窗口内可视化复检按“不弹窗”约定未做。
- 隔离：`-savedir _simshots/r41/build_run`；真实存档未触碰。
- 720p：`town_720.png`（1280×720 编辑器 Game view，UI 完整）。
