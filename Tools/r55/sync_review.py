# -*- coding: utf-8 -*-
"""Assemble the R55 cloud review folder (lightweight jpgs/mp4s + sources + tools)."""
import json, shutil, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
FINAL = ROOT / "_simshots/r55/final"
EXTRA = ROOT / "_simshots/r55/final_extra"
INTER = ROOT / "_simshots/r55/interact"
WORK = ROOT / "_simshots/r55_work/out"
RES = ROOT / "Assets/Resources/R55"
REV = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215/R55_广场评审")
FONT = "C:/Windows/Fonts/msyhbd.ttc"


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def ensure(p):
    p.mkdir(parents=True, exist_ok=True)


def save_jpg(src, dst, maxw=1600, q=90, crop=None):
    im = Image.open(src).convert("RGB")
    if crop:
        im = im.crop(crop)
    if im.width > maxw:
        im = im.resize((maxw, round(im.height * maxw / im.width)), Image.Resampling.LANCZOS)
    ensure(dst.parent)
    im.save(dst, quality=q)


def copy(src, dst):
    ensure(dst.parent)
    shutil.copy2(src, dst)


def composite(items, dst, cols=None, w=800, h=450, title=None, q=90):
    cols = cols or len(items)
    rows = (len(items) + cols - 1) // cols
    top = 34 if title else 0
    sheet = Image.new("RGB", (cols * w, rows * (h + 28) + top), (24, 26, 28))
    d = ImageDraw.Draw(sheet)
    if title:
        d.text((12, 7), title, font=font(20), fill=(240, 236, 220))
    for i, (label, path, crop) in enumerate(items):
        im = Image.open(path).convert("RGB")
        if crop:
            im = im.crop(crop)
        im = im.resize((w, h), Image.Resampling.LANCZOS)
        x = (i % cols) * w
        y = top + (i // cols) * (h + 28)
        sheet.paste(im, (x, y))
        d.rectangle([x, y + h, x + w, y + h + 28], fill=(18, 22, 26))
        d.text((x + 8, y + h + 3), label, font=font(17), fill=(235, 236, 226))
    ensure(dst.parent)
    sheet.save(dst, quality=q)


def main():
    if REV.exists():
        # clean only our generated review folder contents
        for child in REV.iterdir():
            if child.is_dir():
                shutil.rmtree(child)
            else:
                child.unlink()
    ensure(REV)

    # 00 hero
    d0 = REV / "00_广场主图"
    for n, cn in [("hero_day", "广场主图_日"), ("hero_dusk", "广场主图_黄昏"), ("hero_night", "广场主图_夜")]:
        save_jpg(FINAL / f"{n}.png", d0 / f"{cn}.jpg", 1600)
    composite([("同一相机 · 日", FINAL / "hero_day.png", None),
               ("同一相机 · 黄昏", FINAL / "hero_dusk.png", None),
               ("同一相机 · 夜", FINAL / "hero_night.png", None)],
              d0 / "同机位_昼_黄昏_夜.jpg", cols=3, w=640, h=360, title="喷泉广场主图：同一相机同机位 昼 / 黄昏 / 夜")

    # 01 videos
    d1 = REV / "01_动态录像"
    vids = [("v_dusk_to_night", "广场昼夜渐变_完整广场.mp4"),
            ("v_block_plaza", "完整广场街区_游戏视距.mp4"),
            ("v_fountain_close", "喷泉近景_动态水效.mp4"),
            ("v_block_town40", "约40栋小镇街区_游戏视距.mp4")]
    for name, out in vids:
        copy(FINAL / "videos" / f"{name}.mp4", d1 / out)
        fr = FINAL / "frames" / f"{name}_0000.jpg"
        if fr.exists():
            save_jpg(fr, d1 / (out.replace(".mp4", "_封面.jpg")), 1280)

    # 02 fountain
    d2 = REV / "02_喷泉与水流"
    for n, cn in [("fountain_close_day", "喷泉近景_日"), ("fountain_close_dusk", "喷泉近景_黄昏"),
                  ("fountain_close_night", "喷泉近景_夜"), ("fountain_flow_stopped", "喷泉_停止水流"),
                  ("fountain_pearl_amber", "珍珠_琥珀色_夜"), ("fountain_pearl_dim", "珍珠_熄灭_夜")]:
        save_jpg(FINAL / f"{n}.png", d2 / f"{cn}.jpg", 1600)
    composite([("水流开启 · 日", FINAL / "fountain_close_day.png", (480, 80, 1440, 600)),
               ("水流关闭 flow=0", FINAL / "fountain_flow_stopped.png", (480, 80, 1440, 600))],
              d2 / "水流开关对照.jpg", cols=2, w=800, h=433, title="喷泉控制参数预留：flow 1.0 → 0.0（同一机位，正式剧情未改）")
    composite([("默认珍珠 · 夜", FINAL / "fountain_close_night.png", (480, 80, 1440, 600)),
               ("pearlColor=#FFB84D", FINAL / "fountain_pearl_amber.png", (480, 80, 1440, 600)),
               ("pearlLight=0.0", FINAL / "fountain_pearl_dim.png", (480, 80, 1440, 600))],
              d2 / "珍珠控制对照.jpg", cols=3, w=640, h=346, title="珍珠预留控制参数：颜色 / 光照")

    # 03 paving
    d3 = REV / "03_铺装与道路衔接"
    for n, cn in [("paving_16", "圆形铺装_16格"), ("paving_20", "圆形铺装_20格_默认"), ("paving_24", "圆形铺装_24格"),
                  ("paving_off", "关闭铺装_对照")]:
        save_jpg(FINAL / f"{n}.png", d3 / f"{cn}.jpg", 1600)
    composite([("16 格", FINAL / "paving_16.png", None), ("20 格（采用）", FINAL / "paving_20.png", None),
               ("24 格", FINAL / "paving_24.png", None)],
              d3 / "铺装尺寸_16_20_24.jpg", cols=3, w=640, h=360, title="06 俯视圆形铺装 → 真实网格投影椭圆（地面独立视觉层）")
    composite([("有圆形铺装", FINAL / "hero_day.png", None), ("无铺装（paving off）", FINAL / "paving_off.png", None)],
              d3 / "铺装开关对照.jpg", cols=2, w=800, h=450, title="同机位有 / 无铺装；铺装不占用地格、不破坏道路连通")

    # 04 assets
    d4 = REV / "04_资产对照"
    assets = [("asset_bed_daisy", "花坛_雏菊_2x2"), ("asset_bed_hydrangea", "花坛_绣球_2x2"), ("asset_bed_tulip", "花坛_郁金香_2x2"),
              ("asset_bush_a", "灌木_圆叶_1x1"), ("asset_bush_b", "灌木_粉花_1x1"), ("asset_bush_c", "灌木_白花_1x1"),
              ("asset_bench_front", "长椅_正视_2x1"), ("asset_bench_back", "长椅_背视_2x1"),
              ("asset_lamp_day", "街灯_日"), ("asset_lamp_dusk", "街灯_黄昏"), ("asset_lamp_night", "街灯_夜"),
              ("asset_tree_pine", "海岸松_2x2"), ("asset_tree_orange", "橙子树_2x2"),
              ("asset_tree_broadleaf", "阔叶树中_2x2"), ("asset_tree_large", "阔叶树大_3x3"),
              ("boardwalk_close", "海边木栈道_近景")]
    for n, cn in assets:
        save_jpg(FINAL / f"{n}.png", d4 / f"{cn}.jpg", 1600)
    composite([("街灯 · 日", FINAL / "asset_lamp_day.png", None), ("街灯 · 黄昏渐亮", FINAL / "asset_lamp_dusk.png", None),
               ("街灯 · 夜暖光池", FINAL / "asset_lamp_night.png", None)],
              d4 / "街灯_昼夜对照.jpg", cols=3, w=640, h=360, title="街灯 1×1：日 / 黄昏渐亮 / 夜；灯罩、发光与地面暖光池分层")
    composite([("雏菊花坛", FINAL / "asset_bed_daisy.png", None), ("绣球花坛", FINAL / "asset_bed_hydrangea.png", None),
               ("郁金香花坛", FINAL / "asset_bed_tulip.png", None)],
              d4 / "花坛三种_同经济.jpg", cols=3, w=640, h=360, title="3 种 2×2 花坛外观（同造价 0、同功能）")
    composite([("阔叶树中 2×2", FINAL / "asset_tree_broadleaf.png", None), ("橙子树 2×2", FINAL / "asset_tree_orange.png", None),
               ("海岸松 2×2", FINAL / "asset_tree_pine.png", None), ("阔叶树大 3×3", FINAL / "asset_tree_large.png", None)],
              d4 / "树木三品种_四种占地.jpg", cols=4, w=520, h=293, title="树木三品种：阔叶树（中/大）/ 橙子树 / 海岸松")

    # 05 layouts
    d5 = REV / "05_场景布局"
    lays = [("coast_day", "海岸木栈道与休憩区_日"), ("coast_night", "海岸木栈道与休憩区_夜"),
            ("garden_day", "住宅小花园_日"), ("garden_night", "住宅小花园_夜"),
            ("town20_day", "约20栋小镇_日"), ("town20_night", "约20栋小镇_夜"),
            ("town40_day", "约40栋成熟小镇_日"), ("town40_night", "约40栋成熟小镇_夜"),
            ("island_day", "全岛视图_日"), ("island_night", "全岛视图_夜"),
            ("occlusion_lab_day", "树木遮挡测试场景")]
    for n, cn in lays:
        save_jpg(FINAL / f"{n}.png", d5 / f"{cn}.jpg", 1600)
    grids = [("grid_plaza_grid", "广场_网格叠加"), ("grid_coast_grid", "海岸_网格叠加"), ("grid_garden_grid", "花园_网格叠加"),
             ("grid_town20_grid", "20栋_网格叠加"), ("grid_town40_grid", "40栋_网格叠加")]
    for n, cn in grids:
        save_jpg(EXTRA / f"{n}.png", d5 / f"{cn}.jpg", 1600)

    # 06 technical
    d6 = REV / "06_技术对照"
    composite([("实机 · UI 开启", ROOT / "_simshots/r55/ui_compare/ui_on_day.png", None),
               ("实机 · UI 关闭（相机 RT）", ROOT / "_simshots/r55/ui_compare/ui_off_day.png", None)],
              d6 / "UI开关_实机对照.jpg", cols=2, w=800, h=450, title="同一布局同一机位：游戏内 UI 开 / 关")
    composite([("常态：树冠完整", INTER / "occ_01_intact.png", (520, 270, 1080, 600)),
               ("指针指向被遮挡建筑：局部树冠平滑淡出", INTER / "occ_02_faded.png", (520, 270, 1080, 600)),
               ("指针移开：平滑恢复", INTER / "occ_03_restored.png", (520, 270, 1080, 600))],
              d6 / "树木遮挡_常态_淡出_恢复.jpg", cols=3, w=640, h=377, title="局部遮挡淡出与恢复（真实鼠标指针，R54 整棵半透明问题修复）")
    # diag + metrics
    diag = (FINAL / "_diag.txt").read_text(encoding="utf-8", errors="replace")
    notes = [
        "R55 实机诊断（编辑器镜头计划，最终构建前同一资产与布局）",
        diag.splitlines()[0] if diag else "",
        diag.splitlines()[1] if diag else "",
        diag.splitlines()[4] if diag else "",
        diag.splitlines()[5] if diag else "",
        diag.splitlines()[6] if diag else "",
        "",
        "真实鼠标交互（Windows_R55 构建，存档隔离）：",
        "13 个 R55 对象：长椅×2（含旋转 rot=1）、灌木×2、花坛×3、街灯、木栈道、阔叶树中/大、橙子树、海岸松",
        "花坛经 M 拖动移动；保存布局后拆除粉花灌木、再读取布局恢复；读取后按钮回到「建造」，不再停留建造模式",
        "日志：Tools/r55/interact_r55.py 运行记录见 06_真实鼠标交互/操作日志_节选.txt",
    ]
    (d6 / "技术统计.txt").write_text("\n".join(notes), encoding="utf-8")

    # 07 transparent finals
    d7 = REV / "07_透明成品"
    for src in sorted((RES / "Fountain").glob("*.png")):
        copy(src, d7 / "喷泉" / src.name)
    for src in sorted((RES / "FountainFx").glob("*.png")):
        copy(src, d7 / "喷泉水效与灯光贴图" / src.name)
    for sub, dstsub in [("Sprites", "建筑与装饰"), ("TreeSprites", "树木"), ("Plaza", "广场铺装")]:
        for src in sorted((RES / sub).glob("*.png")):
            copy(src, d7 / dstsub / src.name)
    copy(RES / "road_wood.png", d7 / "道路" / "road_wood.png")

    # 08 editable sources
    d8 = REV / "08_可编辑源文件"
    for name in ["fountain_base_sr.png", "fountain_front_sr.png", "fountain_pearls_sr.png", "fountain_pools_sr.png",
                 "fountain_clean_02.png", "garden_cut_0.png", "garden_cut_1.png", "garden_cut_2.png",
                 "garden_cut_3.png", "garden_cut_4.png", "garden_cut_5.png", "prop_bench_cut.png",
                 "prop_lamp_cut.png", "tree_orange_cut.png", "tree_pine_cut.png", "plaza_topdown_clean.png",
                 "fountain_meta.json", "garden_meta.json", "props_meta.json", "tree_meta.json", "plaza_meta.json"]:
        src = WORK / name
        if src.exists():
            copy(src, d8 / name)

    # 09 tools
    d9 = REV / "09_复现工具"
    for src in sorted((ROOT / "Tools/r55").glob("*.py")):
        copy(src, d9 / "scripts" / src.name)
    for src in sorted((ROOT / "_simshots/r55/layouts").glob("*.json")):
        copy(src, d9 / "layouts" / src.name)
    for n in ["final_plan.json", "ui_plan.json", "extra_plan.json"]:
        p = ROOT / "_simshots/r55" / n
        if p.exists():
            copy(p, d9 / "plans" / n)
    (d9 / "复现说明.md").write_text("""# R55 复现说明

- 资产处理脚本：`scripts/build_fountain.py`、`build_garden.py`、`build_props.py`、`build_trees.py`、`build_plaza.py`、`build_wood.py`、`make_icons.py`、`config.py`、`common.py`。输入源图按 `config.py` 指向本地 `_simshots/r55_work/src/`（与云盘 `../R55_喷泉与广场原画/` 同源）。
- 布局生成：`scripts/gen_layouts.py` 输出 layouts 到 `_simshots/r55/layouts/`；本目录 `layouts/` 为最终使用的 7 个布局。
- 镜头/录像：`plans/final_plan.json` 生成 40 张 1080p 截图与 4 段帧序列；`plans/ui_plan.json` 用于 Windows 构建 U I开关对照；`plans/extra_plan.json` 生成网格叠加。
- 真实鼠标：`scripts/interact_r55.py`、`scripts/interact_occlusion.py`、`scripts/recorder.py`、`scripts/mouse_lib.py`，在 `Builds/Windows_R55/启动R55广场.bat`（`-freebuild -r55`，存档隔离）上运行。
- 构建：Unity 2022.3.27f1c1，菜单「游戏工具/生成 R55 构建」或 `BuildTool.BuildWindowsR55()`，输出本地 `Builds/Windows_R55`（未上传）。
- 校验：`scripts/road_vis.py` 估算道路可见率；最终布局：广场 0.92、海岸 0.90、花园 0.96、20 栋 0.95、40 栋 0.94。
""", encoding="utf-8")

    # 06 real mouse interaction folder
    dm = REV / "06_真实鼠标交互"
    copy(INTER / "R55_自由建造实操.mp4", dm / "R55_自由建造实操.mp4")
    copy(INTER / "R55_树木遮挡恢复.mp4", dm / "R55_树木遮挡恢复.mp4")
    keys = [("r55_01_decor_catalog", "01_装饰图鉴_R55长椅灌木花坛街灯"),
            ("r55_02_bench_preview", "02_长椅绿格预览"),
            ("r55_03_bench_rotated_preview", "03_长椅按R旋转预览"),
            ("r55_04_bush_preview", "04_灌木预览"),
            ("r55_05_daisy_preview", "05_雏菊花坛预览"),
            ("r55_06_catalog_scrolled", "06_横滚图鉴_绣球与郁金香"),
            ("r55_08_lamp_preview", "07_街灯预览"),
            ("r55_09_catalog_trees", "08_横滚到末尾_三类树"),
            ("r55_10_broadleaf_med_preview", "09_阔叶树中预览"),
            ("r55_12_all_assets_placed", "10_全部R55资产放置完成"),
            ("r55_13_road_catalog", "11_道路页_木栈道"),
            ("r55_16_carry_preview", "12_移动M_拖动花坛"),
            ("r55_17_moved", "13_花坛移动落位"),
            ("r55_18_saved", "14_保存布局"),
            ("r55_19_demolish_selected", "15_拆除点选确认"),
            ("r55_20_demolished", "16_拆除生效"),
            ("r55_21_loaded", "17_读取布局恢复_退出建造模式"),
            ("r55_22_final", "18_交互结束")]
    for n, cn in keys:
        p = INTER / f"{n}.png"
        if p.exists():
            save_jpg(p, dm / "关键帧" / f"{cn}.jpg", 1400)
    for n, cn in [("occ_01_intact", "遮挡01_常态完整"), ("occ_02_faded", "遮挡02_局部淡出"),
                  ("occ_03_restored", "遮挡03_移开恢复"), ("occ_04_faded2", "遮挡04_再次淡出"),
                  ("occ_05_restored2", "遮挡05_再次恢复")]:
        p = INTER / f"{n}.png"
        if p.exists():
            save_jpg(p, dm / "关键帧" / f"{cn}.jpg", 1400)
    for p in [Path(r"C:/Users/26494/AppData/Local/Temp/玉振翼工作室/第十一日/SaveIsolation")]:
        pass
    # latest session saved layout
    saves = sorted(Path(r"C:/Users/26494/AppData/Local/Temp/玉振翼工作室/第十一日/SaveIsolation").glob("session_*/freebuild_saved.json"), key=lambda x: x.stat().st_mtime)
    if saves:
        copy(saves[-1], dm / "布局存档_freebuild_saved.json")
    log = INTER / "interact_r55.log"
    if log.exists():
        lines = [l for l in log.read_text(encoding="utf-8", errors="replace").splitlines()
                 if any(k in l for k in ["[R55]", "布局已保存", "建造模式", "拆除模式", "进入自由"])]
        (dm / "操作日志_节选.txt").write_text("\n".join(lines[-60:]), encoding="utf-8")
    print("review assets done:", sum(1 for _ in REV.rglob("*") if _.is_file()))


if __name__ == "__main__":
    main()
