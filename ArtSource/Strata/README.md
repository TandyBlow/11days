# 第十一日 · Strata

打开 Strata.blend，以小键盘 0 切换原画机位，F12 使用 Cycles 渲染。相机正交投影，每单位 32 像素，北为 +Y，高度为 +Z。01 Coast 包含 Tide、Terrace，02 Bedrock 可逐岩体调整，03 Foliage 内各簇按基岩命名。保留原始高模，Chisel 修改器非破坏性减面，可关闭。海面贴图已打包，地表和岩体使用首个颜色属性 Pigment 乘材质线性底色。RockScale 是平铺 UV，不能当成无重叠光照 UV。

## 重建

从仓库根目录运行。需 Python、numpy、opencv-python、scipy、scikit-image、Pillow 和 Blender 5.3.1。studio.py 会重写同名工程，手工修改请先另存。独立启动各个 Blender 命令，避免复用补光和相机设置。

```powershell
$blender = 'D:/software/Steam/steamapps/common/Blender/blender.exe'
python ArtSource/Strata/form.py
& $blender -b --python-exit-code 1 -P ArtSource/Strata/studio.py
& $blender -b ArtSource/Strata/Strata.blend --python-exit-code 1 -P ArtSource/Strata/views.py
& $blender -b ArtSource/Strata/Strata.blend --python-exit-code 1 -P ArtSource/Strata/Fit/probe.py
python ArtSource/Strata/Fit/overlay.py
python ArtSource/Strata/review.py
```

review.py 使用项目内原图补全本地副本。传入评审目录作为可选参数可同步页面与图片。Fit/README.md 记录建设区坐标。模型依据 ArtSource/R45R/00_source/concept.png 目测取形，岩体底部、背面与水下部分为设计补全。模型、植被、贴图均由本项目脚本制作，未引入第三方资产。原画仅供内部评审，原有权利归属不变。

第七版已检查全岛和局部视角。当前需修正地表斜纹、水下颜色、礁石细节和远海。Unity 的模型与验证单独记录。
