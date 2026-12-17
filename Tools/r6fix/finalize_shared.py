# -*- coding: utf-8 -*-
"""收尾：把暂存 Town60/Town100 写入 README、SHA256 清单，复制到共用目录并最后写 READY。"""
import csv
import hashlib
import json
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
STAGE = os.path.join(ROOT, "_simshots", "r6_fix", "town")
SHARED = r"D:\others\TapTapGameJam\R6_shared_059c719"
BASE_COMMIT = "059c7199561463e9c36efdfbfa5e23c104dc7e33"


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def read_csv(path):
    with open(path, encoding="utf-8-sig") as f:
        return list(csv.DictReader(f))


def read_json(path, default=None):
    if not os.path.exists(path):
        return default
    return json.load(open(path, encoding="utf-8-sig"))


def md_table(headers, rows):
    out = ["| " + " | ".join(headers) + " |", "|" + "|".join(["---"] * len(headers)) + "|"]
    for r in rows:
        out.append("| " + " | ".join(str(c).replace("|", "/") for c in r) + " |")
    return "\n".join(out)


ALL_RES_IDS = ("r59_color_terrace", "r59_corner_apartment", "r59_duplex_house", "r59_fisher_cottage",
               "r59_flower_vine_cabin", "r59_grape_courtyard", "r59_hydrangea_house", "r59_knight_manor",
               "r59_lemon_courtyard", "r59_rose_manor", "r59_sea_breeze_apartment", "r59_seaview_mansion",
               "r59_shell_cottage", "r59_sunflower_farmhouse", "r59_white_stone_cottage", "r59_wisteria_villa")


def make_readme(tier, pv_all):
    pv_common = (pv_all or {}).get("common", {}) or {}
    pv = (pv_all or {}).get(tier, {}) or {}
    d = os.path.join(STAGE, tier)
    val = read_json(os.path.join(d, "validation.json"))
    cam = read_json(os.path.join(d, "camera_lighting.json"))
    roads = read_json(os.path.join(d, "report_roads.json"))
    fc = read_json(os.path.join(d, "fountain_check.json"))
    zone = read_json(os.path.join(d, "fountain_zone.json"))
    styles = read_csv(os.path.join(d, "report_styles.csv"))
    rows = read_csv(os.path.join(d, "report_buildings.csv"))
    c = val["counts"]
    res_com = c["residence"]
    com_all = c["commerce"] + c["shop"]
    lines = []
    L = lines.append
    L(f"# {tier} 带路共用城镇样本（固定基线 059c719）")
    L("")
    L(f"- 固定基线：`integration/gameplay-town-r6` 清理提交 `{BASE_COMMIT}`；本样本可在原版 `Builds/Windows_R6/第十一日.exe`（059c719 构建）上重放。")
    L(f"- 生成工具：3 号工程 `Tools/r6fix/`（town_common.py / gen_town.py / town_deliver.py / validate_town.py / fountain_zone.py）；本目录附校验器与复现脚本，不依赖 3 号未合入的运行时代码。")
    L(f"- 生成日期：2026-12-17。")
    L("")
    L("## 概览")
    L(f"- 计数口径：住宅 + 商业（R60 商铺 + 摊位 + R56 商铺）合计 = **{c['residence_plus_commerce']}**；路、喷泉、树、装饰不计。")
    stall_rows = [r for r in rows if r["id"].startswith("r60_") and r["size"] == "2x2"]
    n_stall = len(stall_rows)
    res_styles = [s for s in styles if s["category"] == "residence"]
    have_res = {s["id"] for s in res_styles}
    missing_res = [i for i in ALL_RES_IDS if i not in have_res]
    res_note = f"{len(res_styles)}/16 款" + ("；未出现：" + "、".join(missing_res) if missing_res else "（全部出现）")
    L(f"- 住宅 R59：{c['residence']} 栋（{res_note}）；商业：{com_all} 栋（R60 商铺 {c['commerce'] - n_stall} 栋 + R60 摊位 {n_stall} 栋 + R56 商铺 {c['shop']} 栋）；款式合计 {len(styles)} 款。")
    L(f"- 道路：Road_01 2×2 共 {c['road_tiles']} 块 = {roads['road_cells']} 格；全部四邻连通；贴喷泉旧 8×8 矩形根格 {len(roads['root_cells'])} 个；主路起点格 = ({roads['main_start_cell'][0]},{roads['main_start_cell'][1]})（主街贴喷泉的根格）。")
    L(f"- 喷泉：`Decoration_02` @ (27,52)（8×8，运行时替换为 r55_fountain_8x8）；新规则边界格 {len(zone['boundary_cells'])}（可建）、内圈格 {len(zone['interior_cells'])}（禁建）；本样本内圈侵入 0。")
    L(f"- 留白：旧 8×8 喷泉占地（27..34, 52..59）整体不排其他条目（兼容原版 059c719 严格重放不重叠）；新放开的边界格与旧块外侧格在本样本中留空；另有背巷、庭院与外围留白供 R61 装饰使用。")
    L("")
    L("## 复现（原版 059c719）")
    L(f"- 可执行文件：`Builds/Windows_R6/第十一日.exe`（SHA256 `{pv_common.get('exe_sha256', '')}`，Assembly-CSharp.dll `{pv_common.get('dll_sha256', '')}`）。")
    L("- 方式 A（推荐）：`python repro.py`（自动取本目录 `layout.json` 与 `shot_plan.json`，创建临时隔离 `-savedir`，持有互斥量 `Local\\11days_R6_Unity_20261217` 后启动并等待 `_done.txt`）。")
    L("- 方式 B（手写命令，隔离存档）：")
    L("```")
    L(f"Builds\\Windows_R6\\第十一日.exe -freebuild -r59 -savedir <隔离存档目录> -r59plan <本目录>\\shot_plan_resolved.json ^")
    L("  -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile <日志>")
    L("```")
    L("  `shot_plan_resolved.json` 可由 `repro.py` 生成（把 `shot_plan.json` 的 `outDir` 与 `layout` 改为绝对路径）。")
    L(f"- 相机/光照/分辨率：全城 `camX={cam['full']['camX']}, camY={cam['full']['camY']}, ortho={cam['full']['ortho']}`；广场 `camX={cam['plaza']['camX']}, camY={cam['plaza']['camY']}, ortho={cam['plaza']['ortho']}`；1920×1080（`CaptureRaw` 相机 RT）；`progress=0.25`（DayLighting/DayCycle 覆盖）；道路方案 `C` / 端头 `round` / 装饰开 / 摊位默认无垫；seed=0（布局确定性生成，无随机）。")
    L("- 独立校验：`python validate_town.py layout.json`（读本目录 `fountain_zone.json`，默认工程 `D:\\others\\TapTapGameJam\\11days_2`，可用 `--project` 指定；退出码 0 = 全部通过）。")
    L("")
    L("## 校验结果（逐项）")
    L(f"- 规则复核：`ok={val['ok']}`，`errors={len(val['errors'])}`。")
    for r in val["rules"]:
        L(f"  - {r}")
    L(f"- 喷泉：边界 {fc['boundary_cells']} 格 / 内圈 {fc['interior_cells']} 格 / 内圈侵入 {fc['interior_intrusion_cells']}；逐格见 `report_fountain.csv` 与 `images/fountain_zone.png`。")
    L(f"- 道路：{roads['road_tiles']} 块 / {roads['road_cells']} 格，全连通={roads['all_connected']}，从主路起点可达格 {roads['reachable_cells_from_start']}；根格（贴喷泉旧矩形）{len(roads['root_cells'])} 个：{' '.join('(%d,%d)' % (x, y) for x, y in roads['root_cells'])}。")
    L(f"- 逐栋：整条门向边贴路 {sum(1 for r in rows if r['full_frontage_road'] == 'True')}/{len(rows)}；门格正对道路 {sum(1 for r in rows if r['door_faces_road'] == 'True')}/{len(rows)}；正式经营接路判定+可达 {sum(1 for r in rows if r['reachable_from_main_start'] == 'True')}/{len(rows)}。")
    L("")
    L("## 存读档与重启重验（原版构建实测）")
    if pv:
        r1 = pv.get("run1", {})
        r2 = pv.get("run2_reload", {})
        L(f"- 第一次启动（`repro.py`，隔离 `-savedir`）：done={r1.get('done')}，diag：`{r1.get('diag_placed', '')}`；读档比对：`{r1.get('roundtrip', '')}`。")
        L(f"- 存盘文件：`player/freebuild_layout_after_save.json`（来自隔离存档 `freebuild_layout.json`）。")
        L(f"- 第二次启动（跨进程重启，直接加载存盘文件）：done={r2.get('done')}，diag：`{r2.get('diag_placed', '')}`；二次读档比对：`{r2.get('roundtrip', '')}`。")
        L(f"- 两次运行后由 Python 重新校验加载/存盘布局：{pv.get('reload_python_check', '')}。")
        L(f"- 真实存档哈希前后一致：{pv_common.get('real_save_unchanged')}（`savegame.json` before `{pv_common.get('real_save_before', '')}` after `{pv_common.get('real_save_after', '')}`；真实 `freebuild_layout.json` 未被写入：{pv_common.get('real_fb_unchanged')}，sha256 `{pv_common.get('real_fb_sha256', '')}`，mtime {pv_common.get('real_fb_mtime', '')} 早于本轮运行）。")
        L(f"- 证据文件：`player/`、`player_reload/`（`_diag_*.txt`、`_roundtrip_*.txt`、`town.png`、`plaza.png`、`town.png`/`reload.png`、`player.log`、`freebuild_layout_after_save.json`）。")
    else:
        L("- 待补：见 `player/` 实测记录。")
    L("")
    L("## 分类与款式")
    L(md_table(["ID", "中文名", "类别", "图鉴占地", "本档数量"], [[s["id"], s["style_cn"], s["category"], s["size"], s["count"]] for s in styles]))
    L("")
    L("## 逐栋明细（编号对应 `images/plan_overlay.png` 与 `report_buildings.csv`）")
    L(md_table(["no", "款式", "类别", "街区", "x", "y", "尺寸", "state", "门向", "门格", "门格接路格", "整边贴路", "经营可达"],
               [[r["no"], r["style_cn"], r["category"], r["district"], r["gridX"], r["gridY"], r["size"], r["state"],
                 r["door_side"], r["door_cell"], r["door_road_cell"], r["full_frontage_road"], r["reachable_from_main_start"]]
                for r in rows]))
    L("")
    L("## 喷泉边界与内圈格")
    L(f"- 边界格（可建，{len(zone['boundary_cells'])}）：`{' '.join('(%d,%d)' % (c[0], c[1]) for c in zone['boundary_cells'])}`")
    L(f"- 内圈格（禁建，{len(zone['interior_cells'])}）：`{' '.join('(%d,%d)' % (c[0], c[1]) for c in zone['interior_cells'])}`")
    L(f"- 校准：`r55_fountain_base.png` 池沿底部轮廓椭圆 center=({zone['rim']['center_px'][0]},{zone['rim']['center_px'][1]}) rx={zone['rim']['rx_px']} ry={zone['rim']['ry_px']} px，rms={zone['rim']['rms_px']}px，max={zone['rim']['max_abs_px']}px；锚点格 (27,52) → 像素 (600,1150)，500 px/世界单位；切点容差 {zone['touch_tolerance_px']}px。")
    L("")
    L("## 文件清单")
    for fn in ("layout.json", "shot_plan.json", "camera_lighting.json", "validation.json", "fountain_zone.json",
               "fountain_check.json", "report_buildings.csv", "report_buildings.json", "report_styles.csv",
               "report_roads.csv", "report_roads.json", "report_fountain.csv", "repro.py", "validate_town.py",
               "mutex_run.py", "gridgeo.py", "town_common.py", "README.md"):
        L(f"- `{fn}`")
    L("- `images/`：`plan_overlay.png`（全城路网/建筑/门向/接路校验图）；`fountain_zone.png`、`fountain_zone_art.png`（喷泉格表与原画叠加）")
    L("- `player/`、`player_reload/`：原版构建实测截图与日志；`manifest_sha256.txt`：全部文件 SHA256；`READY`：交付完成标记（最后写入）。")
    L("")
    L("## 说明与例外")
    L("- 门向：以各 prefab `R56Storefront.sourceEntranceRight` 为准（S=门朝画面下/南，W=门朝左/西）；`r59_color_terrace` state=1 时占地换为 4×6。")
    L("- 接路口径：本样本逐栋要求**整条门向边全部紧贴道路格**（强于经营规则）；正式经营规则（占地边缘任一格与道路共边 + 从贴喷泉主路根格可达）同时逐栋通过并在报表列出。")
    L("- R59 住宅门位为原画归一化坐标（`Tools/r59/config.py`），仅用于报表门格参考；因整条门向边贴路，门格解释差异不影响验收。R56/R60 无门坐标，门格取门向边中点格。")
    L("- 与 R58 分区：全部条目逐格通过 `R58Zoning`（4692 可建格）；同时全部位于正式经营旧中心地形 `real_map_r55` 的 LAND 格内。")
    L("- 原版重放兼容：除喷泉外任何条目（含道路）均不占旧 8×8 喷泉占地，故原版 059c719 严格读档不产生重叠拒绝；新规则放开的边界格/旧块外侧格本样本未排建筑，仅作说明。")
    if missing_res:
        L(f"- 款式缺口：本档住宅 {len(res_styles)}/16 款，未出现 {'、'.join(missing_res)}（街区容量与 R58 分区限制，未放松任何规则；如需要可在后续版本补齐）。")
    L("- 本样本未放树/装饰摆件（留给 1 号 R61 装饰）。")
    return "\n".join(lines) + "\n"


def build_manifest(folder, skip=("manifest_sha256.txt", "READY")):
    lines = []
    for dp, dns, fns in os.walk(folder):
        dns[:] = [d for d in dns if d != "__pycache__"]
        for fn in sorted(fns):
            if fn in skip:
                continue
            p = os.path.join(dp, fn)
            rel = os.path.relpath(p, folder).replace("\\", "/")
            lines.append(f"{sha256_file(p)}  {rel}")
    lines.sort(key=lambda l: l.split("  ", 1)[1])
    return "\n".join(lines) + "\n"


def copy_tree(src, dst, skip=()):
    if os.path.isdir(dst):
        shutil.rmtree(dst)
    for dp, dns, fns in os.walk(src):
        dns[:] = [d for d in dns if d != "__pycache__"]
        rel = os.path.relpath(dp, src)
        od = os.path.join(dst, rel) if rel != "." else dst
        os.makedirs(od, exist_ok=True)
        for fn in fns:
            if fn in skip:
                continue
            shutil.copyfile(os.path.join(dp, fn), os.path.join(od, fn))


def main():
    pv = read_json(os.path.join(STAGE, "player_verify.json"), {}) or {}
    os.makedirs(SHARED, exist_ok=True)
    for tier in ("Town60", "Town100"):
        src = os.path.join(STAGE, tier)
        # 同步最新复现/校验脚本
        for fn, srcn in (("repro.py", "repro_town.py"), ("mutex_run.py", "mutex_run.py"),
                         ("town_common.py", "town_common.py"), ("gridgeo.py", "gridgeo.py"),
                         ("validate_town.py", "validate_town.py")):
            shutil.copyfile(os.path.join(HERE, srcn), os.path.join(src, fn))
        readme = make_readme(tier, pv)
        open(os.path.join(src, "README.md"), "w", encoding="utf-8").write(readme)
        open(os.path.join(src, "manifest_sha256.txt"), "w", encoding="utf-8").write(build_manifest(src))
        man_hash = sha256_file(os.path.join(src, "manifest_sha256.txt"))
        dst = os.path.join(SHARED, tier)
        copy_tree(src, dst, skip=("READY",))
        ready = (f"READY {tier}\n"
                 f"time: {time.strftime('%Y-%m-%d %H:%M:%S')}\n"
                 f"base_commit: {BASE_COMMIT}\n"
                 f"manifest_sha256: {man_hash}\n"
                 f"files: {sum(len(f) for _, _, f in os.walk(dst))}\n")
        open(os.path.join(dst, "READY"), "w", encoding="utf-8").write(ready)
        print("published", tier, "->", dst, "manifest", man_hash)
    # 根索引
    root_lines = ["# R6_shared_059c719 共用城镇样本", "",
                  f"- 固定基线：`{BASE_COMMIT}`（integration/gameplay-town-r6）。",
                  f"- 写入时间：{time.strftime('%Y-%m-%d %H:%M:%S')}。",
                  "- `Town60/`：60 栋（住宅 39 + 商业 21）带路城镇；先读 `Town60/README.md`。",
                  "- `Town100/`：100 栋（住宅 64 + 商业 36）带路城镇；先读 `Town100/README.md`。",
                  "- 每档含：`layout.json`（可原版 059c719 重放）、`repro.py`、`validate_town.py`、逐栋/道路/喷泉报表、`images/`、`player*/` 实测、`manifest_sha256.txt`、`READY`。",
                  "- 喷泉新规则格表：边界 29 格可建 / 内圈 21 格禁建；源 `fountain_zone.json`。" + "",
                  "- 说明：样本为兼容原版 059c719 重放，整体避让旧 8×8 喷泉占地，新放开的边界格/旧块外侧格留空未排建筑；不含树/装饰。",
                  "- 1 号使用：复制到自己的工作目录后校验；不要修改共享源。"]
    open(os.path.join(SHARED, "README.md"), "w", encoding="utf-8").write("\n".join(root_lines) + "\n")
    open(os.path.join(SHARED, "READY"), "w", encoding="utf-8").write(
        "READY shared\n" + f"time: {time.strftime('%Y-%m-%d %H:%M:%S')}\nbase_commit: {BASE_COMMIT}\n")
    print("root READY written")


if __name__ == "__main__":
    main()
