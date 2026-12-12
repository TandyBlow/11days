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

## 第九版交付

- 实时模型、碰撞体、展示场景、验证脚本与按键见 [Unity 使用说明](../../Tools/StrataUnity.md)。打开 Assets/StrataShowcase/Island.unity 并播放。按 1 看原画角度，按 2 看开局，按 3 自由观察。按 F 查看 48 组占地。
- Blender 地貌原始网格包含 1,174,688 个三角面，不含植被和海面。海床封底，岩体独立闭合并相互嵌入。草簇和叶片为装饰网格。附带的 Fit/buildable.npy 用于生成植被时避开经营区。
- 以第九版 .blend 单独重跑 probe.py 和 overlay.py。Blender 经营区地势与视线检查无冲突。Unity 2022.3.27f1c1 同版本独立工程播放验证通过，原游戏场景未覆盖。运行时 216,159 个三角面，31 个地貌碰撞体。对 5,065 个可建造格各取 5 × 5 个位置，126,625 次射线均命中 Terrace。采样高度 0.743589 至 0.761856。
- 局限包括近距离叶片棱角和岩体拼接痕迹，远海在 Blender 中渐变为纯色，窄幅游戏镜头会裁到最左侧的开局农田。占地检验没有替换成完整建筑，未在移动真机测量帧率。实时模型的岩石法线以 31 度分割，近景和 Blender 的面着色略有差异。
- v1 至 v8 图片和 Git 提交 cbce4b3、e3b7e82 保存了中间体量。ArtSource/R45R/ARCHIVE.md 记录前序实验。当前设计用各自的岩冠、岩脚轮廓和气蚀裂隙确定岩体，未使用前序点云、白模或现成岩石。

## 参考与许可

本次未复制外部模型、贴图或示例代码。外部资料仅作研究，相关权利归原作者。原画来自仓库 00_source，完整路径见上。制作依赖使用本机已有软件，第三方软件本体未打包。Blender 的 bpy、bmesh、mathutils 脚本在 Blender 内运行，Unity 代码在项目编辑器中运行。

- [隐式岩块建模研究](https://perso.liris.cnrs.fr/apeytavi/website/publication/hal-04360946/) 涉及单体控制与成组构造。
- [风格化自然环境制作访谈](https://80.lv/articles/breakdown-how-to-create-a-peaceful-fantasy-nature-environment) 供植被轮廓、岩石和草地分层参考。
- [Rare 美术方向分享](https://www.gamedeveloper.com/art/video-how-rare-crafted-the-look-and-feel-of-i-sea-of-thieves-i-) 供造型一致性研究。
- [Poly Haven 浏览器插件](https://github.com/Poly-Haven/polyhavenassets) 和 [Rock Lab](https://github.com/smithmw7/rock-lab) 仅调查，未引入资产。
