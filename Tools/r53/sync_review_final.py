# -*- coding: utf-8 -*-
"""Publish the final R53 review folder (local review materials only) with a Chinese index.html."""
from pathlib import Path
import json, shutil
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
R53 = ROOT / "_simshots/r53"
DST = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215/R53_庭院住宅_20261215")
PARENT = DST.parent


def jpg(src_png, dst, size=(1280, 720), quality=85, crop=None):
    im = Image.open(src_png).convert("RGB")
    if crop:
        im = im.crop(crop)
    if size and im.size != size:
        im = im.resize(size, Image.Resampling.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, quality=quality)


def copy(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def main():
    DST.mkdir(parents=True, exist_ok=True)
    # remove superseded first-sync artifacts (created earlier this session)
    for old in ("baseline", "refs", "index.html"):
        p = DST / old
        if p.is_dir():
            shutil.rmtree(p)
        elif p.exists():
            p.unlink()

    # refs
    for fn in ("03_庭院住宅_配色与细节.png", "04_庭院住宅_造型主参考.png"):
        copy(PARENT / fn, DST / "参考原图" / fn)

    # baseline (raw04)
    base = R53 / "baseline"
    for n, d in [
        ("single_4x4", "基线_单栋_4x4"), ("single_4x4_grid", "基线_网格_4x4"),
        ("single_5x5", "基线_单栋_5x5"),
        ("single_6x6", "基线_单栋_6x6"), ("single_6x6_grid", "基线_网格_6x6"),
        ("single_7x7", "基线_单栋_7x7"),
        ("single_8x8", "基线_单栋_8x8"), ("single_8x8_grid", "基线_网格_8x8"),
        ("single_8x8_normal", "基线_正常视距_8x8"), ("single_8x8_far", "基线_全岛视距_8x8"),
        ("row5_8x8", "基线_沿路五栋_8x8"), ("row5_8x8_grid", "基线_沿路五栋网格_8x8"),
        ("row5_6x6", "基线_沿路五栋_6x6"),
        ("dense3x3_8x8", "基线_3x3密排_8x8"), ("dense3x3_8x8_grid", "基线_3x3密排网格_8x8"),
        ("dense3x3_6x6", "基线_3x3密排_6x6"),
    ]:
        jpg(base / (n + ".png"), DST / "01_基线原图直入" / (d + ".jpg"))

    # route A rejected
    copy(WORK / "routeA_compare.jpg", DST / "02_路线A_整图仿射(淘汰)" / "整图仿射对比_原图_仿射_AC.jpg")
    jpg(WORK / "routeA_affine_on_grass.jpg", DST / "02_路线A_整图仿射(淘汰)" / "整图仿射_围栏对齐但房屋压扁.jpg", size=(960, 960), quality=88)

    # A+C warp
    warp = R53 / "warp04"
    for n, d in [
        ("single_4x4", "成品_单栋_4x4"), ("single_4x4_grid", "成品_网格_4x4"),
        ("single_5x5", "成品_单栋_5x5"),
        ("single_6x6", "成品_单栋_6x6"), ("single_6x6_grid", "成品_网格_6x6"),
        ("single_7x7", "成品_单栋_7x7"),
        ("single_8x8", "成品_单栋_8x8"), ("single_8x8_grid", "成品_网格_8x8"),
        ("single_8x8_normal", "成品_正常视距_8x8"), ("single_8x8_far", "成品_全岛视距_8x8"),
        ("row5_8x8", "成品_沿路五栋_8x8"), ("row5_8x8_grid", "成品_沿路五栋网格_8x8"),
        ("row5_6x6", "成品_沿路五栋_6x6"),
        ("dense3x3_8x8", "成品_3x3密排_8x8"), ("dense3x3_8x8_grid", "成品_3x3密排网格_8x8"),
        ("dense3x3_6x6", "成品_3x3密排_6x6"),
        ("entrance_8x8", "成品_入口衔接道路_8x8"),
        ("mixed", "成品_混排_道路喷泉树木老建筑"), ("mixed_grid", "成品_混排网格"),
    ]:
        jpg(warp / (n + ".png"), DST / "03_成品网格修正" / (d + ".jpg"))

    # detail & comparisons
    ex = WORK / "review"
    det = DST / "04_对照与细节"
    for fn in ("inengine_3way.jpg", "inengine_3way_zoom.jpg", "alpha_clean_compare.jpg", "grid_before_after.jpg", "yard_before_after.jpg", "gate_before_after.jpg"):
        copy(ex / fn, det / fn)
    copy(WORK / "detail_single_8x8.jpg", det / "成品细节_8x8.jpg")
    copy(WORK / "detail_single_6x6.jpg", det / "成品细节_6x6.jpg")
    copy(WORK / "g8_crop.jpg", det / "成品网格叠加近景_8x8.jpg")
    copy(WORK / "g6_crop.jpg", det / "成品网格叠加近景_6x6.jpg")

    # interaction
    it = DST / "05_交互验证"
    (it / "校验帧").mkdir(parents=True, exist_ok=True)
    caps = ["起点_空地与道路", "预览_可建绿格", "预览_占用格变红", "确认放置", "移动_拾起", "移动_新址预览", "放下确认",
            "拆除_第一次点击选中", "拆除_确认", "撤销恢复", "清空岛屿", "读取保存布局恢复"]
    vdir = R53 / "interact" / "video"
    for i, c in enumerate(caps):
        im = Image.open(vdir / f"f_{i:02d}.png").convert("RGB").resize((1280, 720), Image.Resampling.LANCZOS)
        im.save(it / "校验帧" / f"{i:02d}_{c}.jpg", quality=88)
    copy(R53 / "interact" / "R53_交互验证录屏.mp4", it / "R53_交互验证录屏.mp4")
    copy(R53 / "interact" / "interact_log.txt", it / "交互校验日志.txt")

    # final files
    fin = DST / "06_成品文件"
    for fn in ("r53_warp04_8x8.png", "r53_warp04_6x6.png", "r53_warp04_5x5.png", "r53_warp04_4x4.png"):
        copy(ROOT / "Assets/Resources/R53/Sprites" / fn, fin / fn)
    copy(WORK / "ref04_warp_v1.png", fin / "ref04_warp_master_1254.png")
    copy(WORK / "ref04_clean_alpha.png", fin / "ref04_clean_alpha_1254.png")

    # layered source
    src = DST / "07_分层源文件"
    (src / "layers").mkdir(parents=True, exist_ok=True)
    copy(WORK.parent / "r53/source/r53_courtyard_house_layers.ora", src / "r53_courtyard_house_layers.ora")
    for p in (R53 / "source").glob("*.png"):
        if p.name in ("composite_check.png",):
            continue
        copy(p, src / "layers" / p.name)
    copy(R53 / "source/layers_info.json", src / "layers_info.json")

    # tools
    tools = DST / "08_复现工具"
    tool_dir = tools / "scripts"
    tool_dir.mkdir(parents=True, exist_ok=True)
    for p in sorted((ROOT / "Tools/r53").glob("*.py")):
        copy(p, tool_dir / p.name)
    copy(R53 / "interact/start_layout.json", tools / "interact_start_layout.json")
    copy(R53 / "warp04/shotplan.json", tools / "warp04_shotplan.json")
    copy(WORK / "measurements.json", DST / "measurements.json")
    (tools / "复现说明.md").write_text(REPRO, encoding="utf-8")

    (DST / "index.html").write_text(build_html(), encoding="utf-8")
    total = sum(p.stat().st_size for p in DST.rglob("*") if p.is_file())
    print("published", DST, "files", sum(1 for p in DST.rglob('*') if p.is_file()), "MB", round(total / 1e6, 1))


REPRO = """# R53 庭院住宅复现说明

所有脚本位于 `scripts/`（源仓库 `Tools/r53/`），Python 3.11 + Pillow/numpy/scipy/opencv-headless，命令在仓库根目录执行。

1. `clean_reference.py`：读取 `_simshots/r53_work/ref04.png`（04 原图副本），按 alpha>=128 生成干净蒙版，alpha/250 归一，最近核心色去污染 → `ref04_clean_alpha.png`。
2. `warp_reference.py`：输入干净图；围栏外边界（底角/左右角）实测 → 目标 2:1（左右角下移 70.386px）；住宅轮廓多边形内刚性平移 +38px；庭院区域解拉普拉斯位移场并逐列逆映射；输出 `ref04_warp_v1.png` 与校验图。
3. `make_variant_sprites.py r53_warp04 ref04_warp_v1.png 4 5 6 7 8`：按 R52 精灵契约（1200²，pivot 600,1150 底角，8×8 围栏宽 1131.4px）输出 `Assets/Resources/R53/Sprites/r53_warp04_{n}x{n}.png`。
4. Unity 编辑器执行 `R53LabInstaller.Install(tag, cells, displayName)` 安装 prefab/BuildingData；`gen_layouts.py r53_warp04` 生成布局与镜头计划；`-r53` 或 SessionState["R53.LabEnabled"] 启用运行时注入；自由建造 `-freebuild`。
5. `measure_final.py`：量化围栏角、底角误差、出界余量、结构线角度 → `measurements.json`。
6. `make_layered_source.py`：拆分住宅/庭院图层并打包 OpenRaster `.ora`。
7. `make_interaction_video.py`：把 12 帧交互校验帧加字幕合成 mp4（ffmpeg）。
8. `sync_review_final.py`：生成本评审目录与 index.html。

依赖脚本：`make_baseline_sprites.py` / `gen_baseline_layouts.py`（首轮基线）、`route_a_preview.py`（路线 A 淘汰证据）、`measure_lines.py`（角度审计）、`make_interact_plan.py` / `make_clean_plan.py`（镜头计划）。
"""


def build_html():
    m = json.loads((WORK / "measurements.json").read_text(encoding="utf-8"))
    w = m["warp04_8x8"]; r = m["raw04_8x8"]
    rows = [
        ("围栏左下底边角度（实测）", f"{r['bottom_left_angle_deg']}°", f"{w['bottom_left_angle_deg']}°", f"网格轴 26.565°；成品偏差 {w['angle_error_vs_grid_deg'][0]:+.3f}°"),
        ("围栏右下底边角度（实测）", f"{r['bottom_right_angle_deg']}°", f"{w['bottom_right_angle_deg']}°", f"成品偏差 {w['angle_error_vs_grid_deg'][1]:+.3f}°（右半宽因参考图底角偏心 1.7px 存在 0.2° 残差）"),
        ("底角位置（画布像素，锚点 600,1150）", f"{r['bottom_corner'][0]}, {r['bottom_corner'][1]}", f"{w['bottom_corner'][0]}, {w['bottom_corner'][1]}", f"成品锚点误差 {w['corner_error_vs_anchor_canvas_px']} px = {w['corner_error_vs_anchor_cells']} 格（含围栏外草边 1px）"),
        ("8×8 理想足迹菱形（画布像素）", "—", "左 34.31,867.16 / 右 1165.69,867.16", "成品左右角：32.36 / 1163.8（−1.95px，即 0.02 格，未做水平重采样以保持竖线锐度）"),
        ("8×8 内容越出足迹（单侧）", "—", f"左 {w['protrusion_px']['left_of_left_corner']}px / 右 {w['protrusion_px']['right_of_right_corner']}px", "≈0.12~0.13 格，为围栏外草边/端柱，密排时被相邻精灵自然盖住"),
        ("6×6 围栏角度", "—", f"{m['warp04_6x6']['bottom_left_angle_deg']}° / {m['warp04_6x6']['bottom_right_angle_deg']}°", f"底角 {m['warp04_6x6']['bottom_corner']}"),
        ("沿路五栋 / 3×3 密排占地间隙", "—", "0 格（共享格边界，无重叠）", "视觉间隙由围栏外草边与屋顶前后遮挡构成"),
    ]
    trs = "".join(f"<tr><td>{a}</td><td>{b}</td><td>{c}</td><td>{d}</td></tr>" for a, b, c, d in rows)

    def figs(folder, items, cls="grid"):
        out = []
        for fn, cap in items:
            out.append(f'<figure class="{cls}"><img loading="lazy" src="{folder}/{fn}" alt="{cap}" onclick="lb(this.src,this.alt)"><figcaption>{cap}</figcaption></figure>')
        return "\n".join(out)

    base_sec = figs("01_基线原图直入", [
        ("基线_单栋_4x4.jpg", "单栋 4×4（近景 ortho 2.2）"), ("基线_单栋_5x5.jpg", "单栋 5×5"), ("基线_单栋_6x6.jpg", "单栋 6×6"),
        ("基线_单栋_7x7.jpg", "单栋 7×7"), ("基线_单栋_8x8.jpg", "单栋 8×8"), ("基线_网格_8x8.jpg", "8×8 网格对照：围栏角高于绿色足迹约 34px（31.8° vs 26.57°）"),
        ("基线_网格_6x6.jpg", "6×6 网格对照"), ("基线_网格_4x4.jpg", "4×4 网格对照"),
        ("基线_正常视距_8x8.jpg", "正常游玩视距（ortho 4.4）"), ("基线_全岛视距_8x8.jpg", "全岛视距（ortho 10.5）"),
        ("基线_沿路五栋_8x8.jpg", "沿路五栋 8×8"), ("基线_沿路五栋网格_8x8.jpg", "沿路五栋 8×8 网格"), ("基线_沿路五栋_6x6.jpg", "沿路五栋 6×6"),
        ("基线_3x3密排_8x8.jpg", "3×3 密排 8×8"), ("基线_3x3密排_6x6.jpg", "3×3 密排 6×6"), ("基线_3x3密排网格_8x8.jpg", "3×3 密排 8×8 网格"),
    ])
    warp_sec = figs("03_成品网格修正", [
        ("成品_单栋_4x4.jpg", "单栋 4×4（ortho 2.2）"), ("成品_单栋_5x5.jpg", "单栋 5×5"), ("成品_单栋_6x6.jpg", "单栋 6×6"),
        ("成品_单栋_7x7.jpg", "单栋 7×7"), ("成品_单栋_8x8.jpg", "单栋 8×8（推荐占地）"),
        ("成品_网格_8x8.jpg", "8×8 网格对照：绿色足迹与围栏底边重合"), ("成品_网格_6x6.jpg", "6×6 网格对照"), ("成品_网格_4x4.jpg", "4×4 网格对照"),
        ("成品_正常视距_8x8.jpg", "正常游玩视距（ortho 4.4）"), ("成品_全岛视距_8x8.jpg", "全岛视距（ortho 10.5）"),
        ("成品_沿路五栋_8x8.jpg", "沿路五栋 8×8：围栏连成街道立面，门径全部接路"), ("成品_沿路五栋网格_8x8.jpg", "沿路五栋 8×8 网格"),
        ("成品_沿路五栋_6x6.jpg", "沿路五栋 6×6"),
        ("成品_3x3密排_8x8.jpg", "3×3 密排 8×8"), ("成品_3x3密排网格_8x8.jpg", "3×3 密排 8×8 网格"), ("成品_3x3密排_6x6.jpg", "3×3 密排 6×6"),
        ("成品_入口衔接道路_8x8.jpg", "入口衔接道路近景：栅栏门石径直接落在路砖上"), ("成品_混排_道路喷泉树木老建筑.jpg", "与 R52 老建筑、喷泉、树木、道路混排"), ("成品_混排网格.jpg", "混排网格对照"),
    ])
    detail_sec = figs("04_对照与细节", [
        ("inengine_3way.jpg", "实机三联：① 原图直入 ② 去彩边 ③ A+C 成品（同机位）"),
        ("inengine_3way_zoom.jpg", "屋檐/围栏 2× 放大：半透明彩边与背景污染被清除，手绘描边保留"),
        ("alpha_clean_compare.jpg", "原图透明边缘 vs 去彩边（草地底色 2×）"),
        ("grid_before_after.jpg", "网格叠加前后：围栏从 31.8° 校正到 2:1"),
        ("yard_before_after.jpg", "参考原图庭院 vs A+C 庭院（住宅主体保持像素不变）"),
        ("gate_before_after.jpg", "栅栏门/石径 2×：角度校正后门径连续性保持"),
        ("成品细节_8x8.jpg", "成品 8×8 原尺寸细节"),
        ("成品细节_6x6.jpg", "成品 6×6 原尺寸细节"),
        ("成品网格叠加近景_8x8.jpg", "8×8 网格叠加近景（红框=精灵包围盒，白十字=锚点）"),
        ("成品网格叠加近景_6x6.jpg", "6×6 网格叠加近景"),
    ])
    inter_sec = figs("05_交互验证/校验帧", [
        ("00_起点_空地与道路.jpg", "① 起点：自由建造，草地上只有道路"), ("01_预览_可建绿格.jpg", "② 选中 8×8 网格修正住宅：虚影 + 绿色可建格"),
        ("02_预览_占用格变红.jpg", "③ 悬停到道路占用区：虚影变红，提示「这里已经有建筑」"), ("03_确认放置.jpg", "④ 点击确认放置 (42,38)"),
        ("04_移动_拾起.jpg", "⑤ 移动模式：拾起（半透明跟随）"), ("05_移动_新址预览.jpg", "⑥ 移到新址：虚影与落位格"), ("06_放下确认.jpg", "⑦ 放下确认 (43,39)"),
        ("07_拆除_第一次点击选中.jpg", "⑧ 拆除模式：第一次点击选中（红色高亮）"), ("08_拆除_确认.jpg", "⑨ 再次点击确认拆除"),
        ("09_撤销恢复.jpg", "⑩ 撤销：住宅与坐标恢复"), ("10_清空岛屿.jpg", "⑪ 清空岛屿"), ("11_读取保存布局恢复.jpg", "⑫ 读取保存布局：住宅恢复"),
    ])

    html = HTML_HEAD + f"""
<header>
  <h1>R53 · 单栋水彩庭院住宅生产实验</h1>
  <p class="sub">第十一日 · 2026-12-15 · 分支 <code>experiment/town-courtyard-r53</code> · 仅实验住宅，不改岛屿 / UI / 剧情 / 经济</p>
  <div class="status"><b>状态：</b>实验资产、实机验证与评审材料已交付；<b>美术验收未通过判定</b>，等待人工评审。</div>
</header>

<section id="summary">
  <h2>结论摘要</h2>
  <ul>
    <li><b>采用路线 A+C：</b>原图 alpha 去彩边 + 庭院/围栏谐波垂直位移场校正 + 住宅主体刚性保留（仅整体下移 38 原图像素，零重采样）。围栏底边从 31.79° / 32.03° 校正为 <b>26.55° / 26.78°</b>（网格轴 26.565°，偏差 −0.014° / +0.213°）；底角锚点误差 0.2 / 1.15 画布像素 ≈ 0.002 / 0.012 格。</li>
    <li><b>路线 A（整图仿射）淘汰：</b>唯一能同时满足三角点的仿射是绕底角垂直压扁 0.806，房屋整体变矮 19.4%，比例损坏（对比见下）。</li>
    <li><b>路线 B（Blender 辅助几何投影）未开展：</b>A+C 已把庭院边界精确对齐网格并 100% 保留住宅手绘像素；继续分面投影会重采样/重绘屋顶与墙面，风险高、收益低。</li>
    <li><b>占地建议：</b>8×8 为主推（缩放 0.968，近原生像素密度）；6×6 为紧凑备选（缩放 0.726，细节略软但街景比例更接近 R52 4×4 住宅群）；4×4 / 5×5 可放置但偏小。</li>
    <li><b>交互验证通过：</b>预览（可建/占用变红+原因）、放置、移动、拆除（二次确认）、撤销、清空、保存/读取布局全部在真实自由建造接口上跑通（存档在隔离目录）。</li>
    <li><b>保留的偏差：</b>住宅手绘结构本身不是严格轴测（前檐 +22.5°~+25.3°、右墙底梁 −24.4°~−24.9°、右墙石基 −24.6°~−26.3°、前墙石基底边约 +14°~+17°）；遵照「不为数学对齐损坏绘画品质」未对房屋二次变形，偏差留待人工裁定。</li>
  </ul>
</section>

<section id="refs">
  <h2>参考原图</h2>
  <div class="grid2">
    <figure><img loading="lazy" src="参考原图/03_庭院住宅_配色与细节.png" alt="03 配色与细节" onclick="lb(this.src,this.alt)"><figcaption>03_庭院住宅_配色与细节.png</figcaption></figure>
    <figure><img loading="lazy" src="参考原图/04_庭院住宅_造型主参考.png" alt="04 造型主参考" onclick="lb(this.src,this.alt)"><figcaption>04_庭院住宅_造型主参考.png（全部校正以它为母版）</figcaption></figure>
  </div>
</section>

<section id="baseline">
  <h2>① 首轮基线：04 原图未经结构修改直入 Unity</h2>
  <p class="note">按调整后的执行方式，先将 04 原图（仅等比缩放进 1200² 精灵契约，未改任何像素结构）接入自由建造实机，拍摄单栋 4–8、网格对照、沿路五栋、3×3 密排。可见：① 围栏底边 31.8° 明显比绿色足迹陡，角部高出约 34px（1920×1080）；② 屋檐/围栏外沿存在半透明彩边与杂色污染；③ 草坪与岛屿草地基本协调，入口石径接路成立。</p>
  {base_sec}
</section>

<section id="routeA">
  <h2>② 路线 A：整图仿射校正（淘汰）</h2>
  <p class="note">对围栏三角点 L/B/R 解唯一仿射：x 不变、y 绕底角压缩 β = 0.8059。围栏恰好 2:1，但房屋屋顶/墙体一并被压扁 19.4%，高宽比例明显变矮变宽 —— 违反「保持建筑主体合理宽高比例」，淘汰。对比图：左=原图，中=整图仿射，右=A+C 谐波变形。</p>
  <div class="grid2">
    <figure><img loading="lazy" src="02_路线A_整图仿射(淘汰)/整图仿射对比_原图_仿射_AC.jpg" alt="路线A对比" onclick="lb(this.src,this.alt)"><figcaption>整图仿射（中）压扁房屋；A+C（右）保持住宅比例</figcaption></figure>
    <figure><img loading="lazy" src="02_路线A_整图仿射(淘汰)/整图仿射_围栏对齐但房屋压扁.jpg" alt="路线A全图" onclick="lb(this.src,this.alt)"><figcaption>整图仿射后的完整精灵预览（围栏 2:1 但房屋压缩）</figcaption></figure>
  </div>
</section>

<section id="ac">
  <h2>③ 路线 A+C 成品：去彩边 + 庭院谐波校正 + 住宅刚性保留</h2>
  <p class="note">做法：<b>去彩边</b>（alpha&ge;128 主连通体蒙版、alpha/250 归一、以最近不透明核心色替换边缘污染 RGB）→ <b>位移场</b>（左右围栏角下移 70.386 原图像素、底角固定、住宅轮廓内 D=+38 恒定、两者之间解拉普拉斯方程；垂直位移仅改变 y，x 不重采样，竖线保持垂直）→ <b>R52 契约打包</b>（1200²，PPU 100，rootScale 0.2，pivot=(0.5,(h-1150)/h)）。</p>
  {warp_sec}
</section>

<section id="detail">
  <h2>④ 对照与细节</h2>
  {detail_sec}
</section>

<section id="measure">
  <h2>⑤ 量化测量（原图 1254px 母版 / 1200px 精灵画布）</h2>
  <table>
    <tr><th>项目</th><th>原图直入</th><th>A+C 成品</th><th>说明</th></tr>
    {trs}
  </table>
  <h3>住宅结构线角度（LSD 实测，成品住宅与参考图一致 —— 刚性保留）</h3>
  <table>
    <tr><th>结构线</th><th>实测角度</th><th>与网格轴 ±26.565° 偏差</th></tr>
    <tr><td>左前檐口（3 段长线）</td><td>+25.3° / +25.2° / +22.5°</td><td>−1.3° ~ −4.1°</td></tr>
    <tr><td>右墙石基（2 段）</td><td>−24.6° / −26.3°</td><td>+0.3° ~ +2.0°</td></tr>
    <tr><td>右山墙底梁（3 段）</td><td>−24.4° / −24.6° / −24.9°</td><td>+1.7° ~ +2.2°</td></tr>
    <tr><td>前墙石基底边（人工读图 + 边界取样）</td><td>约 +14° ~ +17°</td><td>约 −10° ~ −12°（参考图前立面本身收得更平）</td></tr>
  </table>
  <h3>占地候选缩放</h3>
  <table>
    <tr><th>占地</th><th>缩放（相对 1254 母版）</th><th>精灵足迹宽（画布 px）</th><th>实机观感</th></tr>
    <tr><td>4×4</td><td>0.4839</td><td>565.7</td><td>偏小，细节损失明显</td></tr>
    <tr><td>5×5</td><td>0.6049</td><td>707.1</td><td>可用，稍小</td></tr>
    <tr><td>6×6</td><td>0.7259</td><td>848.5</td><td>紧凑备选，细节仍清晰</td></tr>
    <tr><td>7×7</td><td>0.8468</td><td>989.9</td><td>介于两者之间</td></tr>
    <tr><td>8×8</td><td>0.9678</td><td>1131.4</td><td><b>主推</b>：近原生像素密度，细节最完整</td></tr>
  </table>
</section>

<section id="interact">
  <h2>⑥ 基本交互验证（自由建造 · 存档隔离）</h2>
  <p class="note">由于不能抢占桌面焦点，本轮用测试钩子（<code>BuildManager.r53PointerOverride</code>，默认 null 行为不变）代替鼠标位置，在 Editor Play 的 SampleScene 自由建造模式下驱动<b>游戏原有代码路径</b>：预览虚影/高亮（UpdateBuildPreview → ConfirmPreviewPlacement）、拾起/落位（BeginCarry → UpdateCarryPreview → CommitCarry）、拆除（HandleTapInDemolishMode 两次点击）、撤销（Undo）、清空（ClearIsland）、保存/读取（SaveLayoutNow / LoadSavedLayout）。截帧来自相机 RenderTexture（不含 Screen Space Overlay HUD）。日志见 <code>05_交互验证/交互校验日志.txt</code>。</p>
  <video controls width="100%" src="05_交互验证/R53_交互验证录屏.mp4"></video>
  {inter_sec}
</section>

<section id="deliver">
  <h2>⑦ 交付文件</h2>
  <ul>
    <li><b>透明成品 PNG：</b><code>06_成品文件/r53_warp04_8x8.png</code>、<code>r53_warp04_6x6.png</code>、<code>r53_warp04_5x5.png</code>、<code>r53_warp04_4x4.png</code>（1200² 精灵契约）；母版 <code>ref04_warp_master_1254.png</code>、<code>ref04_clean_alpha_1254.png</code>。</li>
    <li><b>可编辑分层源文件：</b><code>07_分层源文件/r53_courtyard_house_layers.ora</code>（OpenRaster，可用 Krita/GIMP 直接打开；分层 PNG 也在 <code>layers/</code>）：顶层网格导引 → 住宅刚性层 → 庭院变形层 → 隐藏的参考原图；合成校验与原成品逐像素一致（最大差 0）。</li>
    <li><b>实际操作录像：</b><code>05_交互验证/R53_交互验证录屏.mp4</code>（38 秒，12 步 + 结果卡；自动驱动说明如上）。</li>
    <li><b>复现工具：</b><code>08_复现工具/</code>（脚本 + 复现说明.md + 镜头计划 + 布局）。</li>
    <li><b>本地 Windows 验证构建：</b><code>Builds/Windows_R53/启动R53实验住宅.bat</code>（参数 <code>-freebuild -r53</code>，存档经 SaveIsolationBootstrap 自动隔离；<b>未上传云盘</b>）。</li>
    <li><b>代码改动（均可回滚，正常模式零影响）：</b>新增 <code>Assets/Editor/R53LabInstaller.cs</code>、<code>Assets/Scripts/R53LabRuntime.cs</code>、<code>R53</code> 资源（Sprites/Prefabs/Buildings）；<code>BuildManager.cs</code> 仅新增指针覆盖静态量并替换 6 处 Input.mousePosition/IsPointerOverUi 读取（默认值与原行为一致）；<code>SaveIsolationBootstrap.cs</code> 增加 <code>-r53*</code> 隔离判定；<code>BuildTool.cs</code> 增加 R53 构建入口与 bat。</li>
  </ul>
</section>

<section id="open">
  <h2>⑧ 待人工裁定 / 已知局限</h2>
  <ul>
    <li>美术验收：请人工对照 <code>03_成品网格修正</code> 与 <code>04_对照与细节</code> 判定是否达标；本轮不自行通过。</li>
    <li>前墙石基底边与前檐角度差（前立面手绘收分）是否需要在下一轮局部重绘/分区变形中处理。</li>
    <li>围栏与 2:1 轴线的 0.2° 右半残差（参考图底角 x 偏心 1.7px）：当前为保竖线锐度未做水平重采样，可接受或按需修正。</li>
    <li>交互录像为接口自动驱动（无 HUD）；真实鼠标在本地构建 <code>Builds/Windows_R53</code> 中手动复验待做。</li>
    <li>未推广到其他建筑、未改岛屿/UI/剧情/经济；实验 BuildingData 仅在 <code>-r53*</code> 或 Editor SessionState 下注入。</li>
  </ul>
</section>

<div id="lightbox" onclick="this.classList.remove('on')"><img id="lbimg" src="" alt=""></div>
<script>
function lb(src, alt){{var b=document.getElementById('lightbox');document.getElementById('lbimg').src=src;document.getElementById('lbimg').alt=alt||'';b.classList.add('on');}}
document.addEventListener('keydown',function(e){{if(e.key==='Escape')document.getElementById('lightbox').classList.remove('on');}});
</script>
</body></html>
"""
    return html


HTML_HEAD = """<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>R53 庭院住宅评审</title>
<style>
:root{--bg:#f4f1e8;--card:#fffdf7;--ink:#2b2a26;--mut:#6b675c;--line:#ded8c8;--acc:#9a5a2f;--acc2:#3f6b46;}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font-family:"Microsoft YaHei","PingFang SC",system-ui,sans-serif;line-height:1.55}
header{background:#243026;color:#f2efdf;padding:26px 30px 22px}
header h1{margin:0 0 6px;font-size:26px;letter-spacing:.5px}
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
.grid,.grid2{display:grid;gap:14px;margin-top:10px}
.grid{grid-template-columns:repeat(auto-fill,minmax(320px,1fr))}
.grid2{grid-template-columns:repeat(auto-fit,minmax(420px,1fr))}
figure{margin:0;background:#1c1c1a;border-radius:8px;overflow:hidden;border:1px solid #2c2c28}
figure img{display:block;width:100%;height:auto;cursor:zoom-in;background:#1c1c1a}
figcaption{color:#e8e2cf;background:#2a2a26;font-size:13px;padding:7px 9px}
table{width:100%;border-collapse:collapse;margin:8px 0 6px;font-size:14px}
th,td{border:1px solid var(--line);padding:7px 9px;text-align:left;vertical-align:top}
th{background:#efe9d8}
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
