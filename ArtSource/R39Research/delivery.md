# Round 39 交付说明（2026-12-07）

完整报告：`docs/ROUND39-REPORT.md`；评审索引：`ArtSource/R39Review/INDEX.md`；Drive：`11days-review/round39/`。

## 结论

- R38 的"黑色区域"是整合器 `binary_fill_holes` 填洞缺陷（瞭望塔 38,424 px、小店 7,664 px 不透明黑），已修复；14 栋全量重整合到 `ArtSource/R39Out/`，透空恢复。
- 第二个系统性缺陷（残差从平面透空孔透出）已修复：`vertex_assembler.py` 画平面前清空平面多边形内残差。
- 生产工作流：几何修复（平面 + alpha/matte）→ 局部材质（FLUX.2 双参考，紧掩码）→ 固定验收。
- 最终候选：`ArtSource/R39Final/`（R39Out + 5 栋 FLUX 材质：平房屋面、高脚屋甲板、石头房屋面、塔楼石墙、鱼店雨棚/柜台）。
- 14/14 通过固定验收（新增不透明黑块项、农田 flat 规则、无向轴角）；负例 7/7。
- 游戏内：R39Final 安装态 dense 镇白天/夜间 1920×1080（`ArtSource/R39Review/ingame/`），真实存档隔离并原样归还；正式素材逐字节恢复。
- 测试：EditMode 29/0、PlayMode 92/0（`Library/TestKit-last-run.txt`）。
- 构建：`Builds/Windows_R39/第十一日.exe`，309 MB，Succeeded（构建时安装 R39Final，构建后恢复）。

## 未决

塔楼垛口/石材（FLUX 改窗，需紧掩码）、路边摊底部（道具落地平面）、PPU 按新画重算、第十日战斗/交互回归。

## 复现

```
Tools/r39_reintegrate.py                  # 14 栋重整合 → R39Out
Tools/r39_plan_stone_chimney.py           # 石头房 v4（全轮廓烟囱）
Tools/r39_masks.py / r39_plan_masks.py    # 缺陷掩码
Tools/r39_inpaint.py / r39_flux.py        # 局部修复（A/B/C/D）
Tools/r39_finalize.py                     # R39Final + manifest
Tools/accept_building.py ArtSource/R39Final/*.png
```

工作流 JSON：`ArtSource/R39Workflows/canonical/`（占位图名 `r39_base/mask/line/ref/struct.png`）。
