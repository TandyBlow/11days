# -*- coding: utf-8 -*-
"""Publish the R54 street review folder (cloud review materials only) with a Chinese index.html."""
import json, shutil, sys
from pathlib import Path
from PIL import Image

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
S1 = ROOT / "_simshots/r54/stage1"
S2 = ROOT / "_simshots/r54/stage2"
WORK = ROOT / "_simshots/r54_work"
INTER = ROOT / "_simshots/r54/interact"
RES = ROOT / "Assets/Resources/R54"
CLOUD = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
DST = CLOUD / "R54_街区评审"


def jpg(src_png, dst, size=(1280, 720), quality=85):
    im = Image.open(src_png).convert("RGB")
    if size and im.size != size:
        im = im.resize(size, Image.Resampling.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, quality=quality)


def copy(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def fig(folder, fn, cap):
    return f'<figure><img loading="lazy" src="{folder}/{fn}" alt="{cap}" onclick="lb(this.src,this.alt)"><figcaption>{cap}</figcaption></figure>'


def sec_html(folder, items):
    return "\n".join(fig(folder, fn, cap) for fn, cap in items)


def main():
    if DST.exists():
        shutil.rmtree(DST)
    DST.mkdir(parents=True)

    # 00 hero & street shots
    hero = [
        ("hero_street_normal.png", "街区主图 · 水彩直街（R53 红瓦庭院住宅 + R54 蓝瓦/绿瓦/花园洋房/面包店 + 石板路 + 阔叶树）"),
        ("hero_close.png", "街角近景：面包店开放式临街铺装与道路衔接、花园洋房 8×8 明显大于 6×6 住宅"),
        ("hero_close_tree.png", "行道树与住宅近景：树根接地、树冠超出占地、柔和地面阴影"),
        ("hero_street_grid_grid.png", "街区网格叠加（绿色=合法可建格，建筑未越界）"),
        ("double_row_plaza_normal.png", "双排住宅街 + 4 格宽石板广场"),
        ("corner_commercial_normal.png", "街角商业街：面包店 + R52 商铺 + 广场"),
        ("dense_3x3_normal.png", "3×3 密排住宅"),
        ("trees_houses_normal.png", "树木与住宅混排（大树遮挡住宅时的淡出）"),
    ]
    for fn, _ in hero:
        jpg(S2 / fn, DST / "00_街区主图" / (fn[:-4] + ".jpg"))

    # 01 sources: linked in html (../R54_水彩街区原画)
    # 02 per-asset closeups: raw | corrected | grid
    assets = [
        ("blue", "蓝瓦海风住宅 6×6（01 · 围栏入户小径开口局部修补）"),
        ("green", "绿瓦木廊住宅 6×6（02 · 围栏入户小径开口局部修补）"),
        ("garden", "双山墙花园洋房 8×8（03 · 8×8 占地保持体量，不缩小）"),
        ("bakery", "街角面包店 6×6（04 · 开放式临街石板铺装直接接路）"),
        ("r53_6x6", "R53 庭院住宅 6×6（同图两种占地测试）"),
        ("r53_8x8", "R53 庭院住宅 8×8"),
    ]
    for tag, _ in assets:
        for suf in ("_raw", "", "_grid"):
            srcp = S2 / f"close_{tag}{suf}.png"
            if srcp.exists():
                jpg(srcp, DST / "01_单栋对照" / f"{tag}{suf or '_fixed'}.jpg")
    trees = [("small", "海岛阔叶树 · 小 1×1"), ("medium", "海岛阔叶树 · 中 2×2"), ("large", "海岛阔叶树 · 大 3×3")]
    for tag, _ in trees:
        for suf in ("", "_grid"):
            jpg(S2 / f"close_tree_{tag}{suf}.png", DST / "01_单栋对照" / f"tree_{tag}{suf or '_fixed'}.jpg")
    for s, d in [("s2_blue_pair.jpg", "蓝瓦_原图直入_vs_校正.jpg"), ("s2_green_pair.jpg", "绿瓦_原图直入_vs_校正.jpg"),
                 ("s2_garden_pair.jpg", "花园洋房_原图直入_vs_校正.jpg"), ("s2_bakery_pair.jpg", "面包店_原图直入_vs_校正.jpg"),
                 ("tree_variants_sheet.jpg", "阔叶树_形态变体与三尺寸.jpg"), ("polygons_sheet.jpg", "原画轮廓与校正区标注.jpg")]:
        copy(WORK / s, DST / "01_单栋对照/对比拼图" / d)

    # 03 roads
    for fn, cap in [("road_close_cross.png", "new"), ("road_close_cross_old.png", "old"), ("road_close_wide.png", "new"), ("road_close_wide_old.png", "old"),
                    ("road_close_plaza.png", "new"), ("road_close_plaza_old.png", "old"), ("road_showcase_normal.png", "new"), ("road_showcase_old.png", "old")]:
        jpg(S1 / fn, DST / "02_道路系统" / (fn[:-4] + ".jpg"))
    for fn in ["mixed_normal", "mixed_normal_oldroad", "mixed_close", "mixed_close_oldroad"]:
        jpg(S2 / (fn + ".png"), DST / "02_道路系统" / (fn + ".jpg"))
    for s, d in [("road16_sheet.jpg", "16种连接状态_16变体_新石板路.jpg"), ("road_masks_sheet.png", "16种连接遮罩.jpg"),
                 ("road_test_mixed.png", "程序预览_混排路口.png"), ("road_test_plaza.png", "程序预览_广场.png"), ("road_test_straight.png", "程序预览_直路.png"),
                 ("road_surface_preview.jpg", "无限拼接世界纹理路面.jpg"), ("road_single_5_2x.png", "单格石板路_2x_边缘过渡.png")]:
        if s.endswith(".jpg"):
            copy(WORK / s, DST / "02_道路系统" / d)
        else:
            jpg(WORK / s, DST / "02_道路系统" / (d[:-4] + ".jpg"), size=None)

    # 04 street layouts
    for base in ["dense_3x3", "corner_commercial", "double_row_plaza", "trees_houses", "hero_street"]:
        for suf, label in [("_normal", ""), ("_far", "_远景"), ("_grid_grid", "_网格")]:
            src = S2 / f"{base}{suf}.png"
            if src.exists():
                jpg(src, DST / "03_街景布局" / f"{base}{label}.jpg")
    for fn, cap in [("dense_close.png", "3×3 密排近景"), ("commercial_close.png", "商业街近景"), ("double_close.png", "双排街广场近景"),
                    ("trees_close.png", "树木住宅近景"), ("trees_close_grid.png", "树木住宅网格"), ("mixed_gridview.png", "混排街景网格视角")]:
        jpg(S2 / fn, DST / "03_街景布局" / (fn[:-4] + ".jpg"))

    # 05 town scale
    for base in ["hero_street", "town_20", "town_40"]:
        for suf, label in [("_normal", ""), ("_far", "_远景")]:
            jpg(S2 / f"{base}{suf}.png", DST / "04_小镇规模" / f"{base}{label}.jpg")
    for fn in ["hero_street_grid_grid", "town_20_grid_grid", "town_40_grid_grid", "town_20_far", "town_40_far", "hero_island", "town40_island", "hero_close", "hero_close_tree", "town20_close", "town40_close", "mixed_far"]:
        jpg(S2 / (fn + ".png"), DST / "04_小镇规模" / (fn + ".jpg"))

    # 06 random layouts
    for i in range(1, 13):
        jpg(S2 / f"random_{i:02d}.png", DST / "05_随机合法布局" / f"随机布局_{i:02d}.jpg")
    for fn in ["random_01_far", "random_06_far"]:
        jpg(S2 / (fn + ".png"), DST / "05_随机合法布局" / (fn + ".jpg"))

    # 07 interaction
    it = DST / "06_真实鼠标交互"
    (it / "关键帧").mkdir(parents=True, exist_ok=True)
    copy(INTER / "R54_自由建造实操.mp4", it / "R54_自由建造实操.mp4")
    jpg(INTER / "final_scene.png", it / "交互结束_最终街区.jpg", size=(1280, 749), quality=88)
    frames = [
        (40, "01_打开建筑图鉴"), (180, "02_道路页选中石板路"), (220, "03_按住拖动连续铺路"), (280, "04_11格直街连续无缝"),
        (330, "05_住宅页卡片与缩略图"), (380, "06_花园洋房8x8绿格预览"), (560, "07_选择绿瓦木廊住宅"), (700, "08_装饰页三种尺寸阔叶树"),
        (1050, "09_选择R53庭院住宅"), (1120, "10_移动模式拾起拖动"), (1160, "11_拖动到新位置"), (1200, "12_拆除点选确认"),
        (1265, "13_读取布局恢复"), (1296, "14_结束状态"),
    ]
    for idx, name in frames:
        im = Image.open(INTER / "video/frames" / f"f_{idx:05d}.jpg").convert("RGB")
        im.save(it / "关键帧" / (name + ".jpg"), quality=86)
    copy(INTER / "final_layout.json", it / "最终布局_存档隔离.json")
    copy(INTER / "interact_log.txt", it / "交互日志.txt")

    # 08 finals
    fin = DST / "07_透明成品"
    for p in sorted((RES / "Sprites").glob("*.png")):
        copy(p, fin / "住宅" / p.name)
    for p in sorted((RES / "TreeSprites").glob("*.png")):
        copy(p, fin / "阔叶树" / p.name)
    copy(RES / "road_surface.png", fin / "道路/road_surface.png")
    for p in sorted((RES / "Road").glob("road_*_0.png")):
        copy(p, fin / "道路/Road" / p.name)
    for p in sorted((RES / "RoadMasks").glob("road_*_0.png")):
        copy(p, fin / "道路/RoadMasks" / p.name)

    # 09 editable sources
    src = DST / "08_可编辑源文件"
    for n in ["01_patched.png", "01_warped.png", "02_patched.png", "02_warped.png", "03_patched.png", "03_warped.png",
              "04_patched.png", "04_warped.png", "05_clean_alpha.png", "05_variant_0.png", "05_variant_1.png", "05_variant_2.png", "05_variant_3.png"]:
        copy(WORK / "out" / n, src / n)
    for p in sorted((WORK / "out").glob("*_warp_overlay.jpg")):
        copy(p, src / "校正位移叠加" / p.name)
    copy(WORK / "out/houses_meta.json", src / "houses_meta.json")
    copy(WORK / "out/tree_meta.json", src / "tree_meta.json")

    # 10 repro tools
    tools = DST / "09_复现工具"
    for p in sorted((ROOT / "Tools/r54").glob("*.py")):
        if p.name == "_patch.py":
            continue
        copy(p, tools / "scripts" / p.name)
    for p in sorted((S2 / "layouts").glob("*.json")):
        copy(p, tools / "layouts" / p.name)
    for p in sorted(S2.glob("plan_*.json")):
        copy(p, tools / p.name)
    copy(S1 / "shotplan.json", tools / "stage1_shotplan.json")
    (tools / "复现说明.md").write_text(REPRO, encoding="utf-8")

    (DST / "index.html").write_text(build_html(), encoding="utf-8")
    total = sum(p.stat().st_size for p in DST.rglob("*") if p.is_file())
    print("published", DST, "files", sum(1 for p in DST.rglob("*") if p.is_file()), "MB", round(total / 1e6, 1))


REPRO = """# R54 水彩街区复现说明

脚本在 `scripts/`（源仓库 `Tools/r54/`），Python 3.11 + Pillow / numpy / scipy / opencv-headless，命令在仓库根目录执行。

## 素材与预处理
原画副本在 `_simshots/r54_work/src/`（01–04 住宅/面包店、05 阔叶树、06 石板路）。

1. `build_houses.py`：对 01–04 逐栋处理：alpha 去彩边（主连通体蒙版、alpha/250 归一、最近核心色去污染）→ 围栏入户小径开口局部修补（01/02 原画围栏在小径前无开口，`patched` 局部重绘开口）→ A+C 网格校正（住宅主体刚性平移保留像素、庭院/围栏垂直位移场求解拉普拉斯方程、底角锚点对齐 2:1 网格）→ 按 R52 精灵契约（1200²、PPU 100、rootScale 0.2、pivot(0.5, 50/1200)）打包 `Assets/Resources/R54/Sprites/r54_*`，同时输出原图直入基线 `Assets/Resources/R54Baseline/Sprites/raw_r54_*`。中间产物在 `08_可编辑源文件/`（`*_patched.png` 修补后、`*_warped.png` 网格校正后、`*_warp_overlay.jpg` 位移叠加）。
2. `build_tree.py`：05 阔叶树去彩边 → 4 组树冠形态/叶色微变体 → 三种占地 1×1 / 2×2 / 3×3 打包 `Assets/Resources/R54/TreeSprites/r54_tree_{size}_{0..3}.png`，以树根为锚点与排序依据。
3. `build_roads.py`：06 石板路制作无缝世界纹理 `Assets/Resources/R54/road_surface.png`（去深色宽阴影、调色）；生成 16 种连接状态 × 3 变体带自然边缘的补边精灵 `Assets/Resources/R54/Road/road_{mask}_{var}.png` 与遮罩 `Assets/Resources/R54/RoadMasks/`（草叶/石子/小花装饰仅在不连通边缘，防重复）；程序预览图见 `02_道路系统/程序预览_*`。
4. `make_icons.py`：生成图鉴缩略图 `Assets/Resources/TownIcons/r54_*.png`、`r53_*.png`、`Assets/Resources/R54/TownIcons/Road_01.png`。

## Unity 侧
5. 编辑器菜单 `Tools/R54/Install All Assets`（`Assets/Editor/R54LabInstaller.cs`）：配置贴图导入（道路 pivot (0.5, 72/427)、PPU 200；树精灵 pivot (0.5, 50/1200)；图标）、由模板预制体生成 `Assets/Resources/R54/Prefabs` 与 `Buildings`（蓝瓦 6×6、绿瓦 6×6、花园洋房 8×8、面包店 6×6、树 1×1/2×2/3×3）。
6. 运行时 `R54LabRuntime`（`-r54` / `-r54lab` / `-r54plan` 或 SessionState `R54.LabEnabled`）在场景加载前注入 R54 + R53 两项资产；`R54RoadStyle`（`R54/Road` shader 世界坐标连续路面 + 精灵遮罩，`-r54oldroad` 对照旧路）；`R54TreeVisual`（树冠局部风摆、遮挡半透明、点击穿透）；`R54SoftShadow`（柔和椭圆地面阴影）。
7. `gen_stage1.py` / `gen_stage2.py`：生成布局 JSON（`layouts/`）与镜头计划 `plan_*.json`；`R54Runner` 读活动计划（`-r54plan` 或 `_simshots/r54/active_plan.txt`）在实机相机 RT 逐镜截图（1920×1080）。
8. `interact_final.py` + `recorder.py` + `mouse_lib.py`：真实操作系统鼠标/键盘驱动本地构建 `Builds/Windows_R54/第十一日.exe`（参数 `-freebuild -r54`，存档自动隔离），后台 12fps 抓帧叠加光标与字幕，ffmpeg 合成 `R54_自由建造实操.mp4`。
9. `sync_review.py`：生成本评审目录与 index.html（本脚本）。

依赖：Unity 2022.3.27f1c1；ffmpeg 7.1。
"""


def build_html():
    # hero
    hero_html = f'''<div class="hero"><img src="00_街区主图/hero_street_normal.jpg" alt="街区主图" onclick="lb(this.src,this.alt)"><div class="herocap">R54 水彩街区主图 · 同一相机同一网格，全部使用正式自由建造系统放置</div></div>'''
    street_sec = "\n".join(fig("00_街区主图", fn[:-4] + ".jpg", cap) for fn, cap in [
        ("hero_street_normal.png", "街区主图：蓝瓦 + 花园洋房 8×8 + 绿瓦 + 面包店沿 11 格直街；R53 庭院住宅同场"),
        ("hero_close.png", "街角近景：面包店临街石板铺装与公共道路直接衔接，无草地隔断/重复边框/悬浮"),
        ("hero_close_tree.png", "树根落在占地根部、冠幅超出占地；住宅与树木同屏"),
        ("hero_street_grid_grid.png", "街区网格叠加"),
        ("double_row_plaza_normal.png", "双排住宅街 + 4 格宽广场（同侧可见）"),
        ("corner_commercial_normal.png", "街角商业街（面包店 + R52 商铺 + 宽路广场）"),
        ("dense_3x3_normal.png", "3×3 密排住宅（不同住宅交错）"),
        ("trees_houses_normal.png", "树木 + 住宅混排（大树遮挡住宅半透明反馈）"),
    ])
    srcs = [("01_蓝瓦海风住宅.png", "01_蓝瓦海风住宅"), ("02_绿瓦木廊住宅.png", "02_绿瓦木廊住宅"), ("03_双山墙花园洋房.png", "03_双山墙花园洋房"),
            ("04_街角面包店.png", "04_街角面包店"), ("05_海岛阔叶树.png", "05_海岛阔叶树"), ("06_石板路素材.png", "06_石板路素材")]
    src_html = "\n".join(f'<figure><img loading="lazy" src="../R54_水彩街区原画/{fn}" alt="{t}" onclick="lb(this.src,this.alt)"><figcaption>{t}（原画原件，未修改）</figcaption></figure>' for fn, t in srcs)
    src_html += f'\n<figure><img loading="lazy" src="../02_繁花小镇.png" alt="氛围参考" onclick="lb(this.src,this.alt)"><figcaption>氛围参考：02_繁花小镇（父目录）</figcaption></figure>'

    asset_sec = ""
    for tag, cat, title in [("blue", "蓝瓦海风住宅", "蓝瓦海风住宅 6×6（01）"), ("green", "绿瓦木廊住宅", "绿瓦木廊住宅 6×6（02）"),
                            ("garden", "双山墙花园洋房", "双山墙花园洋房 8×8（03）"), ("bakery", "街角面包店", "街角面包店 6×6（04）"),
                            ("r53_6x6", "R53 庭院住宅 6×6", "R53 庭院住宅 6×6"), ("r53_8x8", "R53 庭院住宅 8×8", "R53 庭院住宅 8×8")]:
        cap_raw = f"{cat} · 原图直入 Unity（未校正）"
        cap_fix = f"{cat} · 校正后成品"
        cap_grid = f"{cat} · 网格叠加（绿色=合法占地）"
        figs = []
        if (DST / "01_单栋对照" / (tag + "_raw.jpg")).exists():
            figs.append(fig("01_单栋对照", tag + "_raw.jpg", cap_raw))
        figs.append(fig("01_单栋对照", tag + "_fixed.jpg", cap_fix))
        figs.append(fig("01_单栋对照", tag + "_grid.jpg", cap_grid))
        asset_sec += f'<h3>{title}</h3><div class="grid3">' + "\n".join(figs) + "</div>\n"
    for tag, cat in [("small", "海岛阔叶树·小 1×1"), ("medium", "海岛阔叶树·中 2×2"), ("large", "海岛阔叶树·大 3×3")]:
        asset_sec += f'<h3>{cat}</h3><div class="grid2">' + "\n".join([
            fig("01_单栋对照", f"tree_{tag}_fixed.jpg", f"{cat} · 根部落点与体量"),
            fig("01_单栋对照", f"tree_{tag}_grid.jpg", f"{cat} · 网格叠加"),
        ]) + "</div>\n"
    asset_sec += '<h3>处理过程拼图</h3><div class="grid2">' + "\n".join(fig("01_单栋对照/对比拼图", fn, fn[:-4]) for fn in
        ["蓝瓦_原图直入_vs_校正.jpg", "绿瓦_原图直入_vs_校正.jpg", "花园洋房_原图直入_vs_校正.jpg", "面包店_原图直入_vs_校正.jpg",
         "阔叶树_形态变体与三尺寸.jpg", "原画轮廓与校正区标注.jpg"]) + "</div>"

    road_sec = "\n".join(fig("02_道路系统", fn[:-4] + ".jpg", cap) for fn, cap in [
        ("mixed_normal.png", "新石板路（同机位）"), ("mixed_normal_oldroad.png", "旧道路（同机位对照）"),
        ("mixed_close.png", "新石板路近景"), ("mixed_close_oldroad.png", "旧道路近景（深褐宽阴影、每格重复砖纹）"),
        ("road_close_cross.png", "新路：十字路口近景"), ("road_close_cross_old.png", "旧路：十字路口近景"),
        ("road_close_wide.png", "新路：宽路"), ("road_close_wide_old.png", "旧路：宽路"),
        ("road_close_plaza.png", "新路：广场（冗余内边已收敛）"), ("road_close_plaza_old.png", "旧路：广场"),
        ("road_showcase_normal.png", "新路：展示拼图"), ("road_showcase_old.png", "旧路：展示拼图"),
        ("16种连接状态_16变体_新石板路.jpg", "16 种连接状态 × 3 变体（含自然边缘草叶/石子/小花）"),
        ("16种连接遮罩.png", "16 种连接遮罩"),
        ("无限拼接世界纹理路面.jpg", "世界坐标无缝路面纹理（R54/Road shader）"),
        ("程序预览_混排路口.png", "程序预览：混排路口"), ("程序预览_广场.png", "程序预览：广场"), ("程序预览_直路.png", "程序预览：直路"),
        ("单格石板路_2x_边缘过渡.png", "单格石板路 2×：草地过渡、无深色菱形阴"),
    ])

    layout_sec = "\n".join(fig("03_街景布局", fn[:-4] + ".jpg", cap) for fn, cap in [
        ("dense_3x3.jpg", "3×3 密排住宅"), ("dense_3x3_网格.jpg", "3×3 密排 · 网格"), ("dense_3x3_远景.jpg", "3×3 密排 · 远景"),
        ("corner_commercial.jpg", "街角商业街"), ("corner_commercial_网格.jpg", "街角商业街 · 网格"), ("corner_commercial_远景.jpg", "商业街 · 远景"),
        ("double_row_plaza.jpg", "双排住宅街 + 广场"), ("double_row_plaza_网格.jpg", "双排街 · 网格"), ("double_row_plaza_远景.jpg", "双排街 · 远景"),
        ("trees_houses.jpg", "树木 + 住宅混排"), ("trees_houses_网格.jpg", "树木 + 住宅 · 网格"), ("trees_houses_远景.jpg", "树木 + 住宅 · 远景"),
        ("dense_close.jpg", "密排近景"), ("commercial_close.jpg", "商业街近景"), ("double_close.jpg", "双排街近景"),
        ("trees_close.jpg", "树木住宅近景"), ("trees_close_grid.jpg", "树木住宅近景 · 网格"), ("mixed_gridview.jpg", "混排街 · 网格视角"),
    ])

    town_sec = "\n".join(fig("04_小镇规模", fn[:-4] + ".jpg", cap) for fn, cap in [
        ("hero_street.jpg", "主街 · 自然视角"), ("hero_street_远景.jpg", "主街 · 远视距"), ("hero_street_grid_grid.jpg", "主街 · 网格"),
        ("town_20.jpg", "约 20 栋自然小镇"), ("town_20_远景.jpg", "约 20 栋 · 远视距"), ("town_20_grid_grid.jpg", "约 20 栋 · 网格"),
        ("town_40.jpg", "约 40 栋成熟小镇"), ("town_40_远景.jpg", "约 40 栋 · 远视距"), ("town_40_grid_grid.jpg", "约 40 栋 · 网格"),
        ("town40_island.jpg", "约 40 栋 · 全岛视图"), ("hero_island.jpg", "主街 · 全岛视图"),
        ("hero_close.jpg", "主街近景"), ("hero_close_tree.jpg", "主街近景（树）"), ("town20_close.jpg", "20 栋近景"), ("town40_close.jpg", "40 栋近景"), ("mixed_far.jpg", "混排街远景"),
    ])

    rnd = "\n".join(f'<figure><img loading="lazy" src="05_随机合法布局/{"随机布局_%02d" % i}.jpg" alt="随机布局 {i}" onclick="lb(this.src,this.alt)"><figcaption>随机合法布局 {i:02d}（种子 {5400 + 37 * (i - 1)}）</figcaption></figure>' for i in range(1, 13))
    rnd += "\n" + fig("05_随机合法布局", "random_01_far.jpg", "随机布局 01 · 远景") + "\n" + fig("05_随机合法布局", "random_06_far.jpg", "随机布局 06 · 远景")

    kf = [("01_打开建筑图鉴", "① 点击「建造」打开建筑图鉴（住宅页 R54/R53 卡片与缩略图）"),
          ("02_道路页选中石板路", "② 道路页选中石板路"), ("03_按住拖动连续铺路", "③ 按住左键拖动连续铺路"),
          ("04_11格直街连续无缝", "④ 拖出 11 格直街：相邻无边框、无色差、无透明缝隙"),
          ("05_住宅页卡片与缩略图", "⑤ 住宅页卡片：图标、名称、造价、占地、效果"), ("06_花园洋房8x8绿格预览", "⑥ 选择双山墙花园洋房 8×8：绿格合法预览"),
          ("07_选择绿瓦木廊住宅", "⑦ 选择绿瓦木廊住宅"), ("08_装饰页三种尺寸阔叶树", "⑧ 装饰页：三种占地的海岛阔叶树"),
          ("09_选择R53庭院住宅", "⑨ 选择 R53 庭院住宅 6×6"), ("10_移动模式拾起拖动", "⑩ 移动 M：按住住宅拖动（半透明跟随）"),
          ("11_拖动到新位置", "⑪ 拖动到新位置后松开落位"), ("12_拆除点选确认", "⑫ 拆除模式：点一次选中，再点确认（返还 0）"),
          ("13_读取布局恢复", "⑬ 保存布局后拆除，再读取布局恢复"), ("14_结束状态", "⑭ 交互结束：20 个对象（11 路格 + 4 住宅 + R53 + 4 树）完整")]
    kf_html = '<div class="grid3">' + "\n".join(fig("06_真实鼠标交互/关键帧", fn + ".jpg", cap) for fn, cap in kf) + "</div>"

    return HTML_HEAD + f"""
<header>
  <h1>R54 · 水彩街区：蓝瓦海风住宅 / 绿瓦木廊住宅 / 双山墙花园洋房 / 街角面包店 / 海岛阔叶树 / 石板路</h1>
  <p class="sub">第十一日 · 2026-12-15 · 分支 <code>experiment/town-street-r54</code> · 基于 R53 提交 <code>3319737</code> · 本地提交，未推送</p>
  <div class="status"><b>状态：</b>全部资产、街景、道路系统、真实鼠标交互验证与评审材料已交付；<b>美术验收待人工评审</b>。</div>
</header>

{hero_html}

<section id="street">
  <h2>① 水彩街区主图与街景</h2>
  <p class="note">全程使用正式自由建造系统与合法网格（100×130，cell 0.2，45° 旋转 + Y 0.5，2:1 等距）；所有截图由实机相机 RT 直出（1920×1080），未为截图调整单栋位置/深度/缩放。保留清新明亮的日系水彩风格。</p>
  {street_sec}
</section>

<section id="src">
  <h2>② 原画素材（只读引用）</h2>
  <p class="note">原画位于同级目录 <code>../R54_水彩街区原画/</code>，本评审目录不重复拷贝大图。六张原画全部实际打开阅读后进入生产流程（见 ③ 校正）。</p>
  <div class="grid3">{src_html}</div>
</section>

<section id="assets">
  <h2>③ 单栋资产：原图直入 vs 校正 vs 网格</h2>
  <p class="note">处理路线沿用 R53 A+C：alpha 去彩边 → 逐栋局部修补与网格校正（01/02 围栏入户小径开口局部修补；03 8×8 占地、体量明显大于 6×6 住宅；04 开放式临街铺装直接衔接公共道路，无草地隔断/重复边框/悬浮）→ R52 精灵契约打包。每栋先拍「原图直入 Unity」再对照「校正后」。</p>
  {asset_sec}
</section>

<section id="road">
  <h2>④ 道路系统：石板路重构 + 同机位新旧对照</h2>
  <p class="note">06 石板路做成世界坐标无缝纹理（去深褐宽阴影、调色），16 种连接状态 × 3 变体带自然草地边缘（草叶/石子/少量野花仅出现在不连通边），相邻路格共享遮罩无边框/色差/透明缝；宽路与广场收敛冗余内边。保留现有道路连接规则与功能。</p>
  {road_sec}
</section>

<section id="layout">
  <h2>⑤ 街景布局验收（网格叠加）</h2>
  {layout_sec}
</section>

<section id="town">
  <h2>⑥ 小镇规模：约 20 栋 / 约 40 栋 / 全岛视图</h2>
  {town_sec}
</section>

<section id="random">
  <h2>⑦ 12 组随机合法布局</h2>
  <p class="note">由 <code>gen_stage2.py</code> 随机种子生成，全部在自由建造系统中载入并通过合法性校验（网格越界 0、重叠 0）。</p>
  <div class="grid">{rnd}</div>
</section>

<section id="interact">
  <h2>⑧ 真实鼠标操作验证（本地 Windows 构建）</h2>
  <p class="note">真实操作系统鼠标事件驱动 <code>Builds/Windows_R54/启动R54街区.bat</code>（<code>-freebuild -r54</code>，存档自动隔离）。依次验证：打开图鉴（住宅/商业/装饰/道路页缩略图）→ 选择资产绿格预览 → 放置蓝瓦/花园洋房/面包店/绿瓦/R53 → 拖拽连续铺路 11 格 → 放置三种占地树木 → 移动 M 拖动庭院住宅 → 保存布局 → 拆除（点选+确认）→ 读取布局恢复。视频含真实光标与步骤字幕；日志与最终布局存档在 <code>06_真实鼠标交互/</code>。</p>
  <video controls width="100%" src="06_真实鼠标交互/R54_自由建造实操.mp4"></video>
  <figure class="wide"><img loading="lazy" src="06_真实鼠标交互/交互结束_最终街区.jpg" alt="最终街区" onclick="lb(this.src,this.alt)"><figcaption>交互结束后的最终街区（存档隔离）：蓝瓦 6×6、花园洋房 8×8、绿瓦 6×6、面包店 6×6 沿 11 格直街；R53 庭院住宅移动后经拆除再读取布局恢复；4 棵阔叶树；共 20 对象</figcaption></figure>
  {kf_html}
</section>

<section id="deliver">
  <h2>⑨ 交付文件与构建</h2>
  <ul>
    <li><b>透明成品 PNG：</b><code>07_透明成品/住宅/</code>（4 栋 1200² 精灵契约）、<code>07_透明成品/阔叶树/</code>（3 尺寸 × 4 变体）、<code>07_透明成品/道路/</code>（世界纹理 <code>road_surface.png</code>、16 状态变体 0 精灵 <code>Road/</code> 与遮罩 <code>RoadMasks/</code>）。</li>
    <li><b>可编辑源文件：</b><code>08_可编辑源文件/</code>：<code>*_patched.png</code>（局部修补后母版）、<code>*_warped.png</code>（网格校正后母版）、<code>校正位移叠加/</code>（位移场叠加图）、<code>05_*</code>（树冠去彩边与变体母版）、<code>houses_meta.json</code> / <code>tree_meta.json</code>。全部处理由 <code>build_houses.py</code> / <code>build_tree.py</code> 可重复生成。</li>
    <li><b>复现工具：</b><code>09_复现工具/scripts/</code>（<code>build_houses.py</code>、<code>build_tree.py</code>、<code>build_roads.py</code>、<code>make_icons.py</code>、<code>gen_stage1.py</code>、<code>gen_stage2.py</code>、<code>interact_final.py</code>、<code>recorder.py</code>、<code>mouse_lib.py</code>、<code>sync_review.py</code>、<code>config.py</code>）+ <code>layouts/</code>（20 个布局）+ <code>plan_*.json</code> + <code>复现说明.md</code>。</li>
    <li><b>本地 Windows 构建（未上传）：</b><code>Builds/Windows_R54/启动R54街区.bat</code>（<code>第十一日.exe -freebuild -r54</code>，存档由 SaveIsolationBootstrap 隔离到 Temp；无 <code>-r54</code> 时保持原 18 项建筑，不含任何 R54/R53 资产）。</li>
    <li><b>共享代码改动（均保护正式存档与玩法）：</b><code>BuildManager.cs</code>（树木点击穿透/遮挡与道路外观挂钩）、<code>BuildingFade.cs</code> / <code>BuildingInstance.cs</code> / <code>BuildingListItemUI.cs</code>（树木遮挡淡出、图鉴图标与长名称自适应、仅人口&gt;0 显示人口）、<code>BuildMenuUI.cs</code>（页签高亮精灵切换）、<code>SaveIsolationBootstrap.cs</code>（<code>-r54*</code> 隔离）、<code>BuildTool.cs</code>（R54 构建入口、构建前清理试玩注入残留）、<code>R54LabRuntime.cs</code> / <code>R54RoadStyle.cs</code> / <code>R54TreeVisual.cs</code> / <code>R54SoftShadow.cs</code>、<code>R54/Road.shader</code> / <code>R54/Tree.shader</code>。未改剧情、主菜单、序章、塔防与经济数值。</li>
  </ul>
</section>

<section id="open">
  <h2>⑩ 待人工美术验收 / 已知事项</h2>
  <ul>
    <li>美术验收：请对照 <code>00_街区主图</code>、<code>01_单栋对照</code>、<code>02_道路系统</code> 与 <code>03_街景布局</code> 判定风格统一性（清新明亮日系水彩，不偏 HD-2D/像素/低模/微缩模型）。</li>
    <li>已知：自由建造中住宅/商铺会显示原有互动气泡（金币/面包），为正式玩法 UI；正式经营模式下如需替换外观，R54 资产可兼容接入，但本轮未改其经济与解锁规则（成本 0、仅在 <code>-r54*</code> 下注入自由建造图鉴）。</li>
    <li>已知：读取布局后自由建造状态仍停留在建造模式（可右键或「取消」退出），不影响布局与交互。</li>
    <li>树木 4 个树冠变体差异克制（轻微形态/叶色变化），树冠风摆仅在树冠 UV 区域生效，树根不移动。</li>
  </ul>
</section>

<div id="lightbox" onclick="this.classList.remove('on')"><img id="lbimg" src="" alt=""></div>
<script>
function lb(src, alt){{var b=document.getElementById('lightbox');document.getElementById('lbimg').src=src;document.getElementById('lbimg').alt=alt||'';b.classList.add('on');}}
document.addEventListener('keydown',function(e){{if(e.key==='Escape')document.getElementById('lightbox').classList.remove('on');}});
</script>
</body></html>
"""


HTML_HEAD = """<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>R54 水彩街区评审</title>
<style>
:root{--bg:#f4f1e8;--card:#fffdf7;--ink:#2b2a26;--mut:#6b675c;--line:#ded8c8;--acc:#9a5a2f;--acc2:#3f6b46;}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font-family:"Microsoft YaHei","PingFang SC",system-ui,sans-serif;line-height:1.55}
header{background:#243026;color:#f2efdf;padding:26px 30px 22px}
header h1{margin:0 0 6px;font-size:24px;letter-spacing:.3px}
.sub{margin:0 0 12px;color:#c9d3c2;font-size:13px}
.sub code{color:#ffe39a}
.status{background:#33422f;border-left:4px solid #e2b45a;padding:8px 12px;font-size:14px;border-radius:4px}
main,section{max-width:1380px;margin:0 auto;padding:0 22px}
section{margin:26px auto 0;background:var(--card);border:1px solid var(--line);border-radius:10px;padding:18px 20px 20px}
h2{margin:0 0 10px;font-size:20px;color:var(--acc2);border-bottom:2px solid var(--line);padding-bottom:8px}
h3{margin:18px 0 8px;font-size:16px;color:var(--acc)}
ul{margin:8px 0 0 20px;padding:0}
li{margin:5px 0}
.note{color:var(--mut);font-size:14px;margin:4px 0 12px}
.hero{max-width:1380px;margin:22px auto 0;padding:0 22px;position:relative}
.hero img{display:block;width:100%;border-radius:10px;cursor:zoom-in;box-shadow:0 6px 24px rgba(0,0,0,.18)}
.herocap{background:#243026;color:#f2efdf;font-size:14px;padding:9px 14px;border-radius:0 0 10px 10px;margin-top:-4px}
.grid,.grid2,.grid3{display:grid;gap:14px;margin-top:10px}
.grid{grid-template-columns:repeat(auto-fill,minmax(320px,1fr))}
.grid2{grid-template-columns:repeat(auto-fit,minmax(420px,1fr))}
.grid3{grid-template-columns:repeat(auto-fit,minmax(360px,1fr))}
figure{margin:0;background:#1c1c1a;border-radius:8px;overflow:hidden;border:1px solid #2c2c28}
figure.wide{margin-top:12px}
figure img{display:block;width:100%;height:auto;cursor:zoom-in;background:#1c1c1a}
figcaption{color:#e8e2cf;background:#2a2a26;font-size:13px;padding:7px 9px}
code{background:#ece6d4;padding:1px 5px;border-radius:4px;font-size:13px}
video{display:block;width:100%;max-height:640px;background:#000;border-radius:8px;margin:8px 0 12px}
#lightbox{position:fixed;inset:0;background:rgba(10,10,8,.92);display:none;align-items:center;justify-content:center;z-index:99;cursor:zoom-out;padding:20px}
#lightbox.on{display:flex}
#lightbox img{max-width:96vw;max-height:92vh;box-shadow:0 0 40px #000}
footer{max-width:1380px;margin:22px auto 40px;padding:0 22px;color:var(--mut);font-size:13px}
</style></head><body>
"""


if __name__ == "__main__":
    main()
