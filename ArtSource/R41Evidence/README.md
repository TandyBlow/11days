# R41 证据索引

全部截图 1920×1080（除 GIF 缩略），Unity 2022.3 Built-in Forward，SampleScene，隔离存档。

## 地面

- `ground_before_1080.png`：原岛面（R41 细节强度 0）/ 默认机位。
- `ground_after_1080.png`：R41 地面细节层开启，同机位、同时段。
- `town_close_1080.png`：放大后的草地/花/石铺/建筑关系。
- `contacts_off.png` / `contacts_on.png` / `contacts_compare.png`：接地过渡关闭/开启同机位对照。

## L0 / L1 / L2

- `L0_{day,sunset,night}.png`：R40 无光照 + 原昼夜染色（关闭 R41 地面/接地/阴影/窗光）。
- `L1_{day,sunset,night}.png`：+ 地面细节、接地过渡、剪影动态阴影、窗光/火光。
- `L2_{day,sunset,night}.png`：+ 建筑法线/AO NPR，LightMix 0.5。
- `L_compare_grid.png`：3×3 汇总。
- `anim_sun.gif` / `.mp4`：同一机位 0.20→0.90 时段，阴影方向/长度变化。
- `anim_windows.gif` / `.mp4`：夜间窗光呼吸/火焰闪烁。
- `anim_fire.gif` / `.mp4`：火灾地面光池与墙面暖光洗。
- `anim_flag.gif` / `.mp4`：塔楼旗帜/烟囱烟。

## 建筑与集成

- `build_shop.png`：真实建造鱼店，3D 视觉替换完成。
- `demolish_shop.png`：拆除后地面恢复。
- `upgrade_hut.png`：平房 → 高脚屋升级，3D 视觉随 `BuildingInstance` 重建。
- `load_hut_bungalow.png`：读档后高脚屋/平房 3D 视觉恢复。
- `night_windows.png`：夜间四栋、窗光、地面光池。
- `night_fire.png`：第十日火灾局部照明（燃烧平房）。
- `dense_57.png`、`dense_100.png`：57/100 栋密集城镇。

## 性能

- `PERF.md`、`perf_57_raw.txt`、`perf_100_raw.txt`。

## 可复现

- 地面 tile：`Tools/r41_grass_detail.py`
- 接触贴图：`Tools/r41_contact_textures.py`
- 法线/AO：`Tools/r41_light_bake.py`
- 合并 prefab：`Assets/Editor/R41MergeR40Prefabs.cs`
- 密度测试：`Assets/Scripts/R41DensityTest.cs`（`_simshots/r41_density.txt` 或 `-r41density N`）
