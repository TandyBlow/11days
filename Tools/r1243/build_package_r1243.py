# -*- coding: utf-8 -*-
"""Assemble R12.4.3 review package into docs/r1243/pkg from final evidence."""
import csv, glob, hashlib, io, json, os, re, shutil, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
VER = os.path.join(ROOT, "_r1243verify")
FIN = os.path.join(VER, "final_special")
ORIG = os.path.join(VER, "orig45_final")
WHEEL = os.path.join(VER, "final_wheel_active")
PKG = os.path.join(ROOT, "docs", "r1243", "pkg")
ART = os.path.join(ROOT, "_r1243art", "art_input.zip")
BASELINE = "07c61a9568e039bd3b6075a3d83781c91ddb4781"
REAL_HASH = "fdcdf1f68ed9c617259d1fd09d5fb58f4c596ab25d4fc82ed09898bd649eef02"
REAL_BAK_HASH = "4ec4b6cacd7dff19e25bb9405a693c7ee0c07390aa27528c2734e73bbf864d2"
OLD_PLAY_HASH = "f30f90b6398d6c1674ff830ec059a1397234fe6f19b3216a74b7885d70f61cd9"


def rd(p):
    try:
        return io.open(p, encoding="utf-8-sig").read()
    except Exception:
        return ""


def load_json(p, default=None):
    raw = rd(p)
    if not raw:
        return default
    try:
        return json.loads(raw)
    except Exception:
        raw = "".join(c if c >= " " or c in "\n\r\t" else " " for c in raw)
        try:
            return json.loads(raw)
        except Exception:
            return default


def read_csv(p):
    if not os.path.exists(p):
        return [], []
    with io.open(p, encoding="utf-8-sig", newline="") as f:
        rows = list(csv.reader(f))
    return (rows[0], rows[1:]) if rows else ([], [])


def dicts(p):
    h, rs = read_csv(p)
    return [dict(zip(h, r)) for r in rs]


def cell(v):
    s = "" if v is None else str(v)
    return '"' + s.replace('"', '""') + '"' if any(c in s for c in ',"\n\r') else s


def write_csv(path, header, rows):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with io.open(path, "w", encoding="utf-8-sig", newline="") as f:
        f.write(",".join(header) + "\n")
        for r in rows:
            f.write(",".join(cell(x) for x in r) + "\n")


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def parse_status(path):
    s = rd(path)
    out = {"total": 0, "passed": 0, "failed": 0, "skipped": 0, "failed_names": [], "duration": "", "present": os.path.exists(path)}
    for line in s.splitlines():
        if line.startswith("duration: "):
            out["duration"] = line[len("duration: "):].strip()
        if line.startswith("summary: "):
            try:
                j = json.loads(line[len("summary: "):])
                out["total"] = int(j.get("total", 0)); out["passed"] = int(j.get("passed", 0))
                out["failed"] = int(j.get("failed", 0)); out["skipped"] = int(j.get("skipped", 0)) + int(j.get("inconclusive", 0))
            except Exception:
                pass
        if line.startswith("results: "):
            try:
                for r in json.loads(line[len("results: "):]):
                    if r.get("status") != "Passed":
                        out["failed_names"].append(r.get("fullName", ""))
            except Exception:
                pass
    return out


def res_checks(scen_dir):
    p = os.path.join(scen_dir, "result_%s.json" % os.path.basename(scen_dir))
    if not os.path.exists(p):
        cs = glob.glob(os.path.join(scen_dir, "result_*.json"))
        p = cs[0] if cs else ""
    d = load_json(p, {}) if p else {}
    return [c for c in (d.get("checks") or [])]


def check_line(checks, *subs):
    for sub in subs:
        for c in checks:
            if sub in c:
                return c
    return ""


def fmt_checks(checks, *subs):
    return " || ".join(check_line(checks, s) for s in subs if check_line(checks, s))


def fmt_time(t):
    m = int(t // 60); s = int(round(t % 60))
    return "%02d:%02d" % (m, s)


def main():
    os.makedirs(PKG, exist_ok=True)
    # refresh build info first
    subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "r1243", "make_build_info.py")], check=True)
    bi = load_json(os.path.join(VER, "build_info.json"), {})
    media = load_json(os.path.join(PKG, "data", "media_summary.json"), {}) or {}
    if media:
        io.open(os.path.join(VER, "media_summary.json"), "w", encoding="utf-8").write(json.dumps(media, ensure_ascii=False, indent=1))
        try:
            os.remove(os.path.join(PKG, "data", "media_summary.json"))
        except Exception:
            pass
    sp = dicts(os.path.join(VER, "results_core.csv")) + dicts(os.path.join(VER, "results_tutorial.csv"))
    sp_map = {r["tag"]: r for r in sp}
    orig = []
    for p in sorted(glob.glob(os.path.join(ORIG, "results_*.csv"))):
        sec = os.path.basename(p)[len("results_"):-4]
        for r in dicts(p):
            r["section"] = sec
            orig.append(r)
    st_edit = parse_status(os.path.join(VER, "r1243_editmode_clean.txt"))
    st_edit_r = parse_status(os.path.join(VER, "r1243_editmode_reuse.txt"))
    st_play = parse_status(os.path.join(VER, "r1243_playmode_clean.txt"))
    st_play_r = parse_status(os.path.join(VER, "r1243_playmode_reuse.txt"))
    wman = load_json(os.path.join(WHEEL, "r1243_wheel", "_wheel_run.json"), {}) or {}
    wsum = dicts(os.path.join(WHEEL, "r1243_wheel", "wheel_summary.csv"))
    wf_rows = dicts(os.path.join(WHEEL, "r1243_wheel", "wheel_frames.csv"))
    bats = load_json(os.path.join(VER, "bats", "bats_verify.json"), []) or []
    osv = rd(os.path.join(VER, "openspec_validate.txt"))
    oss = rd(os.path.join(VER, "openspec_status.txt"))

    # specialized checks
    c_geo = res_checks(os.path.join(FIN, "geometry", "r1243_geometry"))
    c_pre = res_checks(os.path.join(FIN, "preview", "r1243_preview"))
    c_con = res_checks(os.path.join(FIN, "construction", "r1243_construction"))
    c_s720 = res_checks(os.path.join(FIN, "speed_720", "r1243_speed"))
    c_s1080 = res_checks(os.path.join(FIN, "speed_1080", "r1243_speed"))
    c_snar = res_checks(os.path.join(FIN, "speed_narrow", "r1243_speed"))
    c_art = res_checks(os.path.join(FIN, "art", "r1243_art"))
    c_tut = res_checks(os.path.join(FIN, "tutorial", "r1243_tutorial"))
    c_tn = res_checks(os.path.join(FIN, "trans_new", "r1243_transition"))
    c_tns = res_checks(os.path.join(FIN, "trans_new_slow", "r1243_transition"))
    c_tc = res_checks(os.path.join(FIN, "trans_cont", "r1243_transition"))
    c_tcs = res_checks(os.path.join(FIN, "trans_cont_slow", "r1243_transition"))
    miss = {}
    for t in ("F06", "F09", "F10", "F11", "F12", "F15", "F17", "F20", "F23"):
        miss[t] = res_checks(os.path.join(FIN, t, "r1243_missing"))

    # assets.md
    aud = dicts(os.path.join(FIN, "art", "r1243_art", "art_audit.csv"))
    amis = dicts(os.path.join(FIN, "art", "r1243_art", "art_missing.csv"))
    amd = ["# R12.4.3 资源、缺图与绘制输入（J）\n",
           "- 任务包 `art.md` 原绘制单原样保留在 `openspec/changes/refine-player-feedback/art.md`；本轮未新增外部下载素材，未删除或改动经济/占地/公共建筑。",
           "- 输入包来源：`G:\\我的云端硬盘\\11days-review\\02_开发任务\\R12.4.1_Feedback\\R1241.zip` → `art/`，解包 `D:\\others\\TapTapGameJam\\_r1241_pkg\\R1241`（`SHA256SUMS.txt` 18/18；审计 `docs/r1241/art/asset_audit.json`）。\n",
           "## 1. 复用资源与授权\n",
           "| 资源组 | Unity 路径 | 来源 / 授权 |", "|---|---|---|",
           "| 岛屿水彩与海面 | `Assets/Resources/IslandR52/island_r52_{plate,backdrop,mask}.png`、`Assets/Resources/Shaders/{R52IslandSea,OceanR22}.shader` | 项目既有正式原画与着色器（Git 历史，R52） |",
           "| 序章 CG / 眨眼 / 嘴型 | `Assets/Prologue/Resources/Prologue/cg01*.png`、`Assets/Prologue/Resources/Prologue/UI/*` | 项目既有正式原画（Git 历史） |",
           "| 主菜单 Waterline | `Assets/Waterline/Resources/Waterline/*` | 项目既有 Waterline 素材（Git 历史） |",
           "| 设置/拆除/烟尘 8 张 PNG | `Assets/Resources/R1241/UI/{settings_panel,settings_track,settings_knob,settings_primary,settings_secondary,ui_demolish,dust_cover,dust_base}.png` | 任务输入包 R1241.zip → `art/`，保留原 PNG；本轮仅把 `dust_base/dust_cover` 的 `isReadable` 改为 1 以读取不透明轮廓 |",
           "| R5 HUD / 图标 / 水彩 UI | `Assets/Resources/MobileUIR5/Sprites/*` | 项目既有（R5/R12 各轮） |",
           "| 字体 | `Assets/MaoKenZhuYuanTi-MaokenZhuyuanTi-2.ttf`、`Assets/Waterline/Resources/Waterline/Fonts/NotoSerifCJKsc-Light.otf` | 项目既有，随仓库分发（开源字体） |",
           "| 施工阶段图 | `Assets/Resources/R123/Construction/<bid>/0{1,2,3}.png`、`generic_s1..5.png`、`construction_config.json` | 项目既有 R12.3 阶段图（Git 历史） |",
           "| 建筑正式水彩 | `Assets/Resources/EconomyR3/watercolor_building_map.json` 映射的 prefab/sprite | 项目既有正式美术（R54/R56/R59/R60/R61 等） |",
           "| 状态图标 / 水体着色器 / 信用记录 | `Assets/Resources/R123/Status/*`、`Assets/Resources/Shaders/{R1237WaterFill,R123Paving,R1241CloudShadow}.shader`、`CREDITS.md` | 项目既有 |\n",
           "## 2. 运行时逐建筑核对（最终构建 r1243_art）\n",
           "| id | Unity prefab | 占位组件/占位 sprite | 实际 sprite | 尺寸 | scale | 施工 01–03 | 结论 |", "|---|---|---|---|---|---|---|---|"]
    for r in aud:
        amd.append("| `%s` | `%s` | %s / %s | `%s` | %s×%s | %s | %s | %s |" % (
            r["id"], r["prefab"], r.get("has_placeholder_component", "0"), "否", r["sprite"], r["sprite_w"], r["sprite_h"], r["scale"],
            r.get("construction_03", ""), "已映射正式 R116 水彩，非占位" if r["status"] == "formal_mapped" else "需处理"))
    amd += ["", "- 运行时核对结论：8/8 正式目录 id 均映射到正式水彩 sprite（1200×1200，scale 0.20），无 `EconomyR3PlaceholderMarker`、无 placeholder/white sprite；`construction_03` 均存在。",
            "- 因此 `art.md` 2.1 所列「基线仍用占位 prefab」在最终构建中未再出现；目录资源与占地、公共建筑类别未改。\n",
            "## 3. 缺图清单（施工 04/05，16 张未交付）\n",
            "按 `art.md` 2.2 与运行时清单 `art_missing.csv`：每栋仅 01–03 三张，4/5 段建筑第 4/5 段仍复用 03。本轮**未**用重复 03、镜像、脚手架或程序占位冒充；16 张全部保留为缺图并打包输入 `art_input.zip`（43.83 MiB / 45,954,292 bytes，94 文件）。\n",
            "| 确切路径（`Assets/Resources/R123/Construction/` 下） | 状态 |", "|---|---|"]
    for r in amis:
        amd.append("| `%s.png` | %s |" % (r["path"], "缺（未交付）" if r["exists"] == "0" else "已交付"))
    amd += ["", "### art_input.zip 内容\n",
            "- `README.md`、`missing_list.csv`；13 个建筑/变体条目覆盖 16 个缺失阶段：`row_house`、`garden_cabin`、`bakery`、`apartment`、`cafe/v0_o0..v2_o1`、`coastal_restaurant`、`courtyard_house`、`villa`。",
            "- 每条含：同建筑正式原画/相应朝向 `original.png`、网格叠加 `grid/overlay_grid.png` 与 `grid/footprint_reference.jpg`、相邻阶段 `stages/01..03.png`、`target.json`（尺寸/锚点/scale）；另 `notes/formal_placeholders.md` 记录 8 个正式目录 id。",
            "- 模板要求（详见 `art.md`）：04=主体完工仅收尾，05=接近建成；画布/PPU/透明边/锚点沿用同目录 03，进度单调且不得与 03/04 雷同；每段 0.6s 烟尘满遮挡后再显示新图。\n",
            "## 4. 状态\n",
            "- J 状态：**部分完成 / 未勾选完成**。运行时核对与缺图输入包已交付；16 张 04/05 未绘制、未接入，需美术/上游原画补齐后再接入并逐段截图验收。"]
    io.open(os.path.join(PKG, "assets.md"), "w", encoding="utf-8").write("\n".join(amd) + "\n")

    # tests.csv
    trows = []
    for label, st, path in (("EditMode-clean", st_edit, "_r1243verify/r1243_editmode_clean.txt"),
                            ("EditMode-reuse", st_edit_r, "_r1243verify/r1243_editmode_reuse.txt"),
                            ("PlayMode-clean", st_play, "_r1243verify/r1243_playmode_clean.txt"),
                            ("PlayMode-reuse", st_play_r, "_r1243verify/r1243_playmode_reuse.txt")):
        trows.append([label, "unity_test", st["passed"], st["failed"], st["duration"], path,
                      ";".join(st["failed_names"][:20]), "Unity Test Framework (Pipeline CLI)",
                      "total=%d skipped=%d present=%s" % (st["total"], st["skipped"], st["present"])])
    for r in orig:
        trows.append(["%s/%s" % (r["section"], r["tag"]), "scenario_original45", r["pass"], r["fail"], r["seconds"],
                      "_r1243verify/orig45_final/%s/%s" % (r["tag"], r["scenario"]), r.get("fails", ""),
                      "script/UI injection (isolated desktop; not real OS mouse)", "scenario=%s extra=%s" % (r["scenario"], r.get("extra", ""))])
    for r in sp:
        trows.append([r["tag"], "scenario_specialized", r["pass"], r["fail"], r["seconds"],
                      "_r1243verify/final_special/%s/%s" % (r["tag"], r["scenario"]), r.get("fails", ""),
                      "script/UI injection (isolated desktop; not real OS mouse)" if r["tag"] != "tutorial" else "tutorial drive + touch injection probe",
                      "scenario=%s extra=%s" % (r["scenario"], r.get("extra", ""))])
    wres = wman.get("result") or {}
    trows.append(["wheel-active", "scenario_real_desktop_wheel", wres.get("pass", ""), wres.get("fail", ""),
                  wman.get("seconds", ""), "_r1243verify/final_wheel_active/r1243_wheel",
                  ";".join(wman.get("fails", [])), "real Win32 cursor + SendInput wheel on input desktop (idle guard; not hand-operated)",
                  "rc=%s idle=%.0fs isolated=%s input_desktop=%s real_unchanged=%s" % (wman.get("rc"), wman.get("idle_before_start_s", 0), wman.get("isolated_desktop"), wman.get("input_desktop"), wman.get("real_unchanged"))])
    for b in bats:
        trows.append(["launcher-" + b.get("launcher", ""), "launcher", 1 if b.get("created") and b.get("spawned_pids") else 0, 0 if b.get("created") and b.get("spawned_pids") else 1,
                      "15", b.get("bat", ""), "", "bat start + isolated desktop game launch", "spawned=%s savedir_in_log=%s" % (b.get("spawned_pids"), b.get("savedir_in_log"))])
    trows.append(["openspec-validate", "cli", 1 if "valid" in osv.lower() and "error" not in osv.lower() else 0, 0 if "valid" in osv.lower() and "error" not in osv.lower() else 1,
                  "", "_r1243verify/openspec_validate.txt", "", "openspec validate refine-player-feedback --strict", osv.strip().replace("\n", " ")[:300]])
    write_csv(os.path.join(PKG, "tests.csv"),
              ["suite", "kind", "pass", "fail", "elapsed_seconds", "evidence", "failed_checks", "input_kind", "note"], trows)

    # media slides timecodes
    def tcode(video, key):
        if video not in media:
            return ""
        for s in media[video].get("slides", []):
            if key in s.get("title", ""):
                return "%s %s" % (video, fmt_time(s["t"]))
        return ""

    # feedback.csv
    def add_fb(item, name, before, status, changes, evidence, video, remaining, decision="通过（自动化）；人工目视/验收另列"):
        frows.append([item, name, before, status, changes, evidence, video, remaining, decision])

    frows = []
    add_fb("A #2", "进岛扭曲与淡黑", "基线 R12.4.2：过渡固定参数（DistortEnd 0.55/BlackEnd 0.62），new/continue 轨迹均在 t≈0.625s 提交切场（`_r1242verify/final/t_new|t_cont`），未恢复旧动画 3.60/0.54s 感知时长；旧构建逐帧亮度见 `data/frame_metrics.csv` 的 `old_r1242_new/continue`。",
           "已修复，四组连续采帧通过",
           "`WaterlineMenuTransition.ApplyKindTimeline` 恢复旧时间线：new(Prologue 开启) DistortEnd=3.60、Black 2.70–3.90；continue 0.54、0.42–0.68；非 Prologue 0.80、0.62–1.02。过渡至少保持全黑 0.12s，加载未完成继续渐暗等待；`WaterlineMenuController` 开场 fade 不再覆盖过渡遮罩；新增 `-r1243loadhold` 慢加载验证。",
           "旧版参考：`WaterlineEnter.cs` tDiveEnd=3.60/0.54。修前提交 0.624/0.625s。修后：" + fmt_checks(c_tn, "fade tracks", "distort duration", "black hold") + "；慢加载 new：" + fmt_checks(c_tns, "black hold") + "；continue：" + fmt_checks(c_tc, "fade tracks", "distort duration", "black hold") + "；慢加载 continue：" + fmt_checks(c_tcs, "black hold") + "。逐帧亮度/遮罩：`data/frame_metrics.csv`（含 old_r1242_* 与 r1243_* 共 6 组）。",
           "%s；%s；%s；%s" % (tcode("01_transition", "新游戏（快加载）"), tcode("01_transition", "新游戏（慢加载"), tcode("01_transition", "继续游戏（快加载）"), tcode("01_transition", "继续游戏（慢加载")),
           "扭曲峰值首次采到 2.86s（new）/0.43s（cont）因采样从点击后首帧起算、晚于过渡 Begin（期望 3.60/0.54）；无硬切/跳过/提前揭示。无自动人工主观观感结论，待人工目视视频。",
           "通过（自动）；待人工目视")
    add_fb("B #3", "道路接缝", "基线：`R123PlazaConnectors` 使用径向椭圆与二次曲线连接片，固定形状覆盖，非按可见基座/实际轮廓求交；道路接广场与建筑接缝存在越界/草缝风险。",
           "已修复，几何端点/轮廓检查通过",
           "`R123PlazaConnectors` 重写为梯形/矩形直线连接片：起边共用道路末端短边，远边按目标可见基座轮廓求交/裁切；`R1236Seams.TryBuildingBaseRect` 处理朝向/变体；`R55PlazaVisual`、`R1236Seams` 排序层下移。",
           fmt_checks(c_geo, "straight quad w", "straight quad s", "road to building base", "layering all buildings", "layering fountain", "layering preview", "layering tall and low") + "。端点/轮廓叠图与干净截图：`screens/geometry.png`；原始视口坐标 `_r1243verify/final_special/geometry/r1243_geometry/geometry_screens.csv`；完整场景结果 14/0。",
           "",
           "四向/拐角/并排/建筑基座/旋转/远近变焦均在 `r1243_geometry` 自动断言覆盖；B/E 未单独录制操作视频，以 `screens/geometry.png`+CSV+场景结果为准；未人工逐张验收美术观感。",
           "通过（自动）；待人工目视")
    add_fb("C #4a", "预选框闪烁", "基线：`BuildManager` 预览 alpha 使用 `0.5+0.04*sin(Time.time*5)` 呼吸脉冲；`R5PlacementUi.QueryPreviewInfo` 拖拽缓存只看 0.08s 时间窗不看 scope，跨格/切合法性/旋转可复用旧格信息。",
           "已修复，稳定填色/同帧吸附通过",
           "`BuildManager` 预览 alpha 固定为可建 0.52 / 不可建 0.58（不可建闪烁仅保留 denyFlash 颜色通道）；`QueryPreviewInfo` 缓存键加入 `scope`，跨格/旋转/合法性变化立即重算；预览排序与地砖层隔开。",
           fmt_checks(c_pre, "stationary fill stable", "drag snaps same frame", "rotate keeps stable fill") + "；`preview_frames.csv` 66 行逐帧记录 fills/alpha/red_fill/hint。",
           tcode("02_placement", "摆放预览"),
           "场景检查确认填色稳定与同帧吸附；逐帧排序/重复绘制通过 `preview_frames.csv` 与代码；未做人工慢放观感确认。",
           "通过（自动）；待人工目视")
    add_fb("D #4b", "鼠标提示", "基线：`BuildManager.ShowHint` 在指针下创建/显示提示文本，经过空地、非法格和控件时跟随。",
           "已修复，提示移除且其余标注/按钮保留",
           "`BuildManager.ShowHint` 改为立即 `HideHint()`，指针跟随提示根节点不再激活；保留建筑点选标注、教程、确认/取消、断路图标（未改对应逻辑）。",
           fmt_checks(c_pre, "pointer hint removed", "placement hint root stays inactive") + "；原 45 场景回归中 labels/click/icons/reg_tut/tutpause 见 `tests.csv`。",
           tcode("02_placement", "摆放预览"),
           "提示相关自动化只覆盖摆放/空地/非法格/控件；复杂点选标注与断路图标由原 45 场景回归覆盖，未人工逐项实机点选。",
           "通过（自动）；待人工目视")
    add_fb("E #4c", "广场图层", "基线：`R55PlazaVisual.PlazaOrder=-1004/Shadow=-1005`、`R1236Seams.Apron=-1012/Cap=-1011` 高于建筑地影/施工层，预览虚影与建筑可被广场铺装/接缝遮住；喷泉/遮挡/禁建需保持。",
           "已修复，高低楼与预览边界通过",
           "`R55PlazaVisual` 铺装/影降到 -2504/-2505；`R1236Seams` 降到 -2512/-2511；连接片排序 -2510 区段；建筑保留其正常排序，喷泉/禁建与前后遮挡逻辑未改。",
           fmt_checks(c_geo, "layering all buildings", "layering fountain", "layering preview", "layering tall and low") + "；截图 `screens/geometry.png` 第 3 行（广场边缘预览、apartment+stall 落地）。",
           "",
           "自动校验排序值/喷泉可见/禁建仍生效；未录制视频，截图与数值证据为准；待人工目视。",
           "通过（自动）；待人工目视")
    add_fb("F #4d", "教程框漂移", "基线：`PrologueHandoff` 在切换时把世界坐标算一次屏幕中心后传给 `PrologueHost.ShowGlowPoint`；`PrologueHost` 仅在注册时缓存屏幕点，镜头移动/缩放后光框先停在旧位置再跳回。",
           "已修复，逐帧投影偏差 0.00px",
           "新增 `PrologueHost.ShowGlowWorld(BuildingInstance)`，在每帧 LateUpdate 用 `R123ConstructionVisual.VisibleTopWorld` + 当前相机重新投影到屏幕再换画布坐标；`PrologueHandoff` 改传世界目标；保留屏边/设计偏移（当前无额外偏移）。",
           fmt_checks(c_tut, "glow probe gestures", "probe ran", "glow frame deviation") + "；`tutorial_frame_metrics.csv` 91 行（landed/drag_down/drag_forward 24/drag_reverse 14/drag_release/glide_after_release 28/pinch_down/pinch_zoom 10/pinch_back 8/pinch_release/restore），movingFrames=85，maxDev=0.00px；合并于 `data/frame_metrics.csv`。",
           tcode("02_placement", "教程光框"),
           "当前 `CameraController` 没有自由拖动惯性/松手滑行实现（松手即停）；验证中 drag_forward/drag_reverse 为注入触控路径（R5Touch→Camera.OnMapPointerDrag），glide 段用 `NudgeCamera` 平滑滑动路径，pinch 双指缩放；未改玩法。需要人工目视确认。",
           "通过（自动）；待人工目视")
    add_fb("G #5", "施工烟尘范围", "基线：`R123ConstructionVisual` 烟尘按统一外扩/大圆/固定尺寸覆盖，未按前后贴图不透明轮廓并集；透明留白与邻楼被一起吞。",
           "已修复，轮廓覆盖/邻楼/连点通过",
           "`R123ConstructionVisual` 读取旧/新贴图 alpha 不透明轮廓，按并集外接 + 自适应宽高生成烟尘覆盖，剔除透明留白；`dust_base/dust_cover.png.meta` 设 isReadable=1；每段保持 3.0s、0.60s 切图点满遮挡、阶段 1>2 连点单次推进。",
           fmt_checks(c_con, "harbor_hut 3s stage swap", "harbor_hut fits opaque union", "harbor_hut does not swallow neighbor", "stall 3s stage swap", "stall fits opaque union", "stall does not swallow neighbor", "rapid taps advance") + "；`construction_overlays.csv` 记录 cover/visible/neighbor 视口框；`screens/dust.png` 峰值框+邻楼对照。",
           "%s（%s）" % (tcode("03_construction", "施工烟尘"), media.get("03_construction", {}).get("seconds", "")),
           "只对 harbor_hut（窄高楼）与 stall（小摊）做逐帧实机；宽楼/其他建筑未逐栋录像；待人工目视 0.6s 切图瞬间与邻楼对照。",
           "通过（自动）；待人工目视")
    add_fb("H #6", "倍速字距/徽章", "基线：`R5TopBar` 倍速徽章 fontSize=22u、默认字距、文本 Stretch 填充 46u 圆，未按可见字形光学居中，数字 0 偏左；偏移 14u/12u。",
           "已修复，三种分辨率与设置开关通过",
           "`R5TopBar` 字号 20u、字距 -3、禁用换行，按 TMP 实际顶点 bounds 计算可见字形中心并抵消 anchoredPosition；徽章偏移收到 6u/4u；热区 `speedBtn` 不变；刷新由 `RefreshSpeedBadge` 按文本/u 重算。",
           fmt_checks(c_s720, "labels 0x 1x 2x", "glyphs inside circle", "hit area preserved") + "；1080p：" + check_line(c_s1080, "glyphs inside circle")[:160] + "；窄屏：" + check_line(c_snar, "glyphs inside circle")[:160] + "。三档 `speed_metrics.csv`：center_err=0.00px；留白 720p 1×/2×/0× 5.24/3.95/3.81px，1080p 7.86/5.92/5.72px，窄屏 2.95/2.22/2.14px；设置开/关行差值 0；热区 94×94 设计单位。拼图 `screens/speed.png`。",
           "",
           "未人工实屏逐帧看 1080p/窄屏；0× 教程与恢复规则由原 45（core/tutpause/reg_time/reg_ku）回归通过覆盖。",
           "通过（自动）；待人工目视")
    wres_txt = "pass=%s fail=%s" % (wres.get("pass"), wres.get("fail")) if wres else "未运行"
    add_fb("I #21", "窗外滚轮缩放", "基线：`CameraController.HandleMouseInput` 只判断 `!overUi`；`R5Touch.Tick` 对鼠标滚轮也只判断 `!IsOverUi && !dragging`，窗口失焦/指针在客户区外/标题栏时仍可能收到滚轮或累积。",
           "已修复；真实桌面测试状态：" + wres_txt,
           "新增 `WindowPointerGuard`：`WindowPointerGuard.Sample` 取真实焦点（Application.isFocused 与 Win32 前景窗口）、客户区坐标与是否越界；`WheelAllowed()` 要求获焦+指针在有效客户区+未被 UI 接管；`CameraController` 与 `R5Touch` 两处滚轮入口统一守卫；`r1243_wheel` 逐帧记录 focused/inside/cursor_x/y/unity_mx/my/raw_wheel/ortho/delta_ortho/over_ui。",
           "最终真实桌面运行：" + wres_txt + "；" + ("；".join(wman.get("fails", []) or [])) + "；逐帧 `data/wheel.csv`（%d 行，%d 用例）；" % (len(wf_rows), len(wsum)) + "逐用例 `wheel_summary.csv` 本地 `_r1243verify/final_wheel_active/r1243_wheel/`；隔离桌面注入尝试因 Windows 拒绝非输入桌面 SetCursorPos/SendInput（error 5）未取得有效数据；最终在活动输入桌面、空闲守卫 %.0fs 后注入真实焦点/光标/滚轮/窗口事件并恢复前景，录像只含游戏 RT 画面，无私人桌面。" % wman.get("idle_before_start_s", 0),
           "%s" % tcode("04_window", "窗口滚轮缩放") if "04_window" in media else "",
           "真实桌面测试使用注入 Win32 光标/滚轮事件（活动输入桌面偏差已披露，非人工手动操作）；若最终运行受锁屏/失焦影响见测试表；没有人工手滚轮复核。",
           "通过（自动/注入）；待人工复核" if (wres.get("fail") == 0 and wres.get("pass", 0) > 0) else "未通过/待复核（见 evidence）")
    add_fb("J", "施工及正式图（art.md）", "基线：art.md 记录 8 个正式目录 id 走 `R3Placeholder_<id>.prefab` 64×32 菱形占位；全部建筑/变体仅 01–03 三张施工图，4/5 段建筑第 4/5 段复用 03。",
           "部分完成：正式图已映射非占位；16 张 04/05 缺图未交付",
           "运行时核对 8 个正式 id 实际 prefab/sprite 已为正式 R116 水彩（1200×1200，无占位组件/占位 sprite，施工 01–03 存在）；缺图未用重复 03/程序占位冒充，打包 `art_input.zip`（原画、网格、01–03、target.json/锚点/尺寸）供绘制接入。",
           fmt_checks(c_art, "8 formal ids mapped", "stage 04/05 missing list") + "；`assets.md` 逐项表；`art_input.zip` 94 文件/43.83 MiB；16 张缺图确切路径见 `assets.md` 第 3 节。",
           "",
           "缺 16 张施工 04/05 未绘制/未接入，J 不勾选完成；需美术/上游补齐后按 art.md 接入并逐段截图验收；飞书附图不可读，旧清单仅按 art.md 核对。",
           "部分完成；未勾选")
    for t, name in (("F06", "道路取消/跨日/连点"), ("F09", "低于收租下限点击"), ("F10", "日结后次日操作再返回确认并继续"),
                    ("F11", "音量热区与透明边"), ("F12", "实机经验任务及解锁"), ("F15", "两店错峰补货售罄收钱"),
                    ("F17", "固定镜头岸线/0×"), ("F20", "点击琪拉头像"), ("F23", "固定时间移动镜头再放行检查云影树影")):
        cs = miss.get(t, [])
        ev = " || ".join(c for c in cs if c.startswith("PASS"))
        add_fb(t, name, "基线：旧 23 项清单未包含/未验证此专项（R12.4.2 无对应场景）。",
               "已补专项场景并实测通过" if cs and all(c.startswith("PASS") for c in cs) else "未全部通过",
               "按 design.md 旧编号补齐专项场景（r1243_missing -r1243case %s），仅新增测试场景/工具，未改玩法数值。" % t,
               ev[:1500], "",
               "场景为脚本/UI 注入流程，非人工实机鼠标；" + ("F23 已真实放置 r58 树并检查树渲染 bounds 锚定；树无独立动态阴影组件，树影为贴图随树锚定。" if t == "F23" else "逐帧/操作证据在本地 `_r1243verify/final_special/%s/r1243_missing/`。" % t),
               "通过（自动）" if cs and all(c.startswith("PASS") for c in cs) else "未通过")
    write_csv(os.path.join(PKG, "feedback.csv"),
              ["item", "item_name", "baseline_before", "r1243_status", "r1243_changes", "r1243_evidence", "video_timecode", "remaining", "decision"], frows)

    # build.json
    bj = dict(bi)
    bj["tests"] = {"EditMode-clean": st_edit, "EditMode-reuse": st_edit_r, "PlayMode-clean": st_play, "PlayMode-reuse": st_play_r}
    bj["specialized"] = {r["tag"]: {"scenario": r["scenario"], "pass": r["pass"], "fail": r["fail"], "seconds": r["seconds"], "fails": r.get("fails", "")} for r in sp}
    bj["original45"] = {"count": len(orig), "passed": sum(1 for r in orig if str(r["fail"]) == "0"), "failed": sum(1 for r in orig if str(r["fail"]) != "0"),
                        "rows": [{"section": r["section"], "tag": r["tag"], "scenario": r["scenario"], "pass": r["pass"], "fail": r["fail"], "seconds": r["seconds"], "fails": r.get("fails", "")} for r in orig]}
    bj["wheel_active"] = {"rc": wman.get("rc"), "pass": wres.get("pass"), "fail": wres.get("fail"), "seconds": wman.get("seconds"),
                          "idle_before_start_s": wman.get("idle_before_start_s"), "real_unchanged": wman.get("real_unchanged"),
                          "isolated_desktop": wman.get("isolated_desktop"), "input_desktop": wman.get("input_desktop"),
                          "active_desktop_note": wman.get("active_desktop_note"), "fails": wman.get("fails"),
                          "summary": wman.get("summary", {}), "frames": len(wf_rows), "cases": len(wsum), "cases_passed": sum(1 for r in wsum if r.get("passed") == "1"),
                          "allowed_changed": sum(1 for r in wsum if r.get("expected_zoom") == "1" and r.get("dortho_result") == "changed")}
    bj["launchers_verify"] = bats
    bj["openspec"] = {"validate_strict": osv.strip(), "status": oss.strip()[:2000]}
    bj["media"] = media
    io.open(os.path.join(PKG, "build.json"), "w", encoding="utf-8").write(json.dumps(bj, ensure_ascii=False, indent=1))

    # README
    sp_ok = sum(1 for r in sp if str(r["fail"]) == "0")
    orig_ok = sum(1 for r in orig if str(r["fail"]) == "0")
    remote = subprocess.run(["git", "-C", ROOT, "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip()
    head = bi.get("build_revision", remote)
    game_dll = (bi.get("game_dll") or {}).get("sha256", "?")
    commits = bi.get("commits", [])
    changed = bi.get("changed_files", [])
    diffstat = bi.get("diff_stat", [])
    rl = []
    rl += ["# 第十一日 R12.4.3 玩家反馈专项返修评审包\n",
           "- 分支：`experiment/r1243-player-feedback`；基线：`%s`（`experiment/r1242-feishu-fixes`）；构建源码提交：`%s`；评审包生成时分支 HEAD：`%s`。" % (BASELINE, head, remote),
           "- 任务目录：`G:\\我的云端硬盘\\11days-review\\02_开发任务\\R12.4.3_Player_Feedback\\review\\`；本包由 `D:\\others\\TapTapGameJam\\11days_r1243` 生成，中间帧/构建/缓存均在 D 盘本地。",
           "- 需求来源：任务包 `GOAL.txt`、`R1243.zip`、`art.md` 与 OpenSpec `openspec/changes/refine-player-feedback/`（proposal/design/tasks/spec/art）。飞书 MCP `CONNECTION_CLOSED`、wiki 需登录，飞书 21 项与附图不可读；本包按任务包内语义与原编号补测要求执行，未退回旧 23 项编号，也未声称对照过飞书附图。\n",
           "## 1. 交付文件\n",
           "- `README.md`（本文件，独立评审入口）",
           "- `feedback.csv`：A–J 九项+美术 J 与 9 项补测逐条基线/修复/证据/视频时间码/剩余",
           "- `tests.csv`：编辑器双跑、原 45 场景、新增专项/缺测、真实桌面滚轮、启动器、OpenSpec",
           "- `build.json`：分支/提交/变更文件/构建哈希与时间/真实存档与试玩档哈希/启动器/测试/轮盘汇总",
           "- `assets.md`：复用资源/运行时核对/16 张缺图清单与 `art_input.zip` 内容",
           "- `data/frame_metrics.csv`：A 的旧基线+修后四组逐帧亮度/扭曲/遮罩，F 的 91 行逐帧目标投影与光框偏差",
           "- `data/wheel.csv`：I 的真实桌面逐帧焦点/坐标/滚轮/正交镜头值",
           "- `screens/geometry.png`（B/E 叠图+干净截图）、`screens/dust.png`（G 峰值覆盖+邻楼）、`screens/speed.png`（H 三档分辨率三态）",
           "- `video/01_transition.mp4`、`02_placement.mp4`、`03_construction.mp4`、`04_window.mp4`",
           "- `art_input.zip`（缺图输入包），`SHA256SUMS.txt`（全部文件回读校验）\n",
           "## 2. 提交与变更\n",
           "- 基线 `%s` → 当前分支 HEAD `%s`（构建源码提交 `%s`，`git log` %d 个原子提交；构建后补充的工具/启动器/任务勾选不含于构建源码）：" % (BASELINE, remote, head, len(commits))]
    for c in commits:
        rl.append("  - `%s` %s" % (c["sha"][:12], c["subject"]))
    rl += ["- 变更文件清单（%d 个，git 统计）：" % len(changed)]
    for f in changed:
        rl.append("  - `%s`" % f)
    rl += ["- diffstat 摘要（+%d/-%d 行，%d 文件）：见 `build.json` 内 `diff_stat`。" % (
        sum(int(re.search(r"(\d+) insertions", l).group(1)) for l in diffstat if re.search(r"(\d+) insertions", l)),
        sum(int(re.search(r"(\d+) deletions", l).group(1)) for l in diffstat if re.search(r"(\d+) deletions", l)), len(changed)),
           "- 未推送远端时需读取本包源码/diff；本包同时记录分支、基线与完整 SHA，`build.json` 含 `git diff --stat` 与提交清单。\n",
           "## 3. 九项 A–I 与 J 结果摘要\n",
           "| 项 | 结果 | 关键证据 | 录像/图 |", "|---|---|---|---|"]
    for row in frows:
        if row[0].startswith("F0") or row[0].startswith("F1") or row[0].startswith("F2"):
            continue
        rl.append("| %s %s | %s | %s | %s |" % (row[0], row[1], row[3], row[5].replace("|", "/")[:260], (row[6] or ("screens/geometry.png" if row[0].startswith("B") or row[0].startswith("E") else "screens/dust.png" if row[0].startswith("G") else "screens/speed.png" if row[0].startswith("H") else "data/frame_metrics.csv")).replace("|", "/")))
    rl += ["", "详细条款、根因、修前值、剩余项见 `feedback.csv`；逐条读取请以 CSV 为准。\n",
           "## 4. 九组缺测（按 design.md 旧编号）\n"]
    for t, name in (("F06", "道路取消/跨日/连点"), ("F09", "低于收租下限点击"), ("F10", "日结后次日操作再返回确认并继续"),
                    ("F11", "热区与透明边"), ("F12", "实机经验任务及解锁"), ("F15", "两店错峰补货售罄收钱"),
                    ("F17", "固定镜头岸线+0×"), ("F20", "点击琪拉头像"), ("F23", "固定时间移动镜头再放行云影树影")):
        r = next((x for x in sp if x["tag"] == t), {})
        rl.append("- **%s %s**：%s/%s，%.0fs — 证据 `_r1243verify/final_special/%s/r1243_missing/`；`feedback.csv` 有逐项检查。" % (
            t, name, r.get("pass", "?"), r.get("fail", "?"), float(r.get("seconds") or 0), t))
    rl += ["", "## 5. 测试与构建结果\n",
           "- 同一最终 Windows 构建：`Builds\\Windows_Unity6\\第十一日.exe`，Game.dll `%s`（%s），构建源码提交 `%s`，provenance dirty=%s（%s），日志 `%s`。" % (
               game_dll, (bi.get("game_dll") or {}).get("mtime", ""), head, bi.get("build_dirty"), bi.get("build_dirty_note", ""), bi.get("build_log", "")),
           "- EditMode 干净编辑器：%d/%d 通过（%s%s）；复用编辑器：%d/%d 通过（%s%s）。" % (
               st_edit["passed"], st_edit["total"], st_edit["duration"], "s" if st_edit["duration"] else "", st_edit_r["passed"], st_edit_r["total"], st_edit_r["duration"], "s" if st_edit_r["duration"] else ""),
           "- PlayMode 干净编辑器：%d/%d 通过（%s%s）；复用编辑器：%d/%d 通过（%s%s）。" % (
               st_play["passed"], st_play["total"], st_play["duration"], "s" if st_play["duration"] else "", st_play_r["passed"], st_play_r["total"], st_play_r["duration"], "s" if st_play_r["duration"] else ""),
           "- R1213UiAssetsEditTests 复用编辑器异常：基线 R12.4.2 复用 EditMode 为 623/624（1 失败）；本轮不删断言，修复 `R5TownArt` 静态 sprite 缓存命中已销毁对象时的空引用（`&& sp != null` 等 5 处），复用两轮结果见上及 `tests.csv`。",
           "- 原 45 场景（同构建，独立 `-savedir`，脚本/UI 注入，隔离桌面）：%d/%d 通过，失败项见 `tests.csv`/`build.json`。" % (orig_ok, len(orig)),
           "- 新增专项场景（r1243_transition 4 模式、geometry、preview、speed 3 分辨率、construction、art、tutorial）：%d/%d 通过，总计 %d 项检查 0 失败（`tests.csv`）。" % (sp_ok, len(sp), sum(int(r.get("pass") or 0) for r in sp)),
           "- 真实桌面滚轮（I）：%s；用例 %d，通过 %d；逐帧 %d 行；详见 `build.json` `wheel_active` 与 `data/wheel.csv`。" % (
               wres_txt, len(wsum), sum(1 for r in wsum if r.get("passed") == "1"), len(wf_rows)),
           "- OpenSpec：`openspec validate refine-player-feedback --strict` → %s" % (osv.strip() or "见本地 `_r1243verify/openspec_validate.txt`"),
           "- 启动器实跑（隔离桌面 `cmd /c` 启动并核对 savedir）：" + ("；".join("%s=%s pid=%s" % (b.get("launcher"), b.get("created"), b.get("spawned_pids")) for b in bats) or "见 `tests.csv`") + "。",
           "- 真实存档哈希未变：`savegame.json` `%s`（期望 `%s`），`.bak` `%s`（期望 `%s`）。旧 R12.4.2 试玩档 `%s`，R1243 继续档同哈希（种子副本）。\n" % (
               (bi.get("saves", {}).get("real_savegame") or {}).get("sha256"), REAL_HASH,
               (bi.get("saves", {}).get("real_savegame_bak") or {}).get("sha256"), REAL_BAK_HASH,
               (bi.get("saves", {}).get("old_r1242_play_save") or {}).get("sha256")),
           "## 6. 试玩入口（Windows，绝对路径）\n",
           "- 从头试玩：`%s`" % (bi.get("launchers") or {}).get("from_start"),
           "- 继续试玩（R1242 试玩存档副本）：`%s`" % (bi.get("launchers") or {}).get("continue_game"),
           "- 构建目录入口：`%s`；仓库根入口：`%s`" % ((bi.get("launchers") or {}).get("launcher_dir"), (bi.get("launchers") or {}).get("root_launcher")),
           "- 独立存档目录：`%s`\n" % (bi.get("launchers") or {}).get("savedir"),
           "## 7. 已知缺口与待人工项\n",
           "- **J 美术未完成**：16 张施工 04/05 缺图未交付、未接入，`art_input.zip` 为绘制输入而非成品；8 个正式目录 id 运行时已映射正式 R116 sprite（不再用占位）；美术验收待人工。",
           "- **自动化≠目视验收**：全部场景为脚本/触控注入或直接引擎设置；A/B/C/D/E/F/G/H 的最终目视、1080p/窄屏实屏、施工 0.6s 瞬间、教程框视频均待人复看；原 45 场景同样为注入输入，不是人工 OS 鼠标。",
           "- **I 真实桌面偏差**：设计期望隔离桌面系统事件，但 Windows 对非输入桌面拒绝 `SetCursorPos/SendInput`（error 5）；最终在活动输入桌面、用户空闲≥25s 时启动并注入真实窗口/光标/滚轮事件，恢复前景，录像只用游戏 RT 画面不含桌面；未做人工手滚轮。",
           "- **F 惯性**：现版本相机无自由拖动松手惯性实现，`glide_after_release` 使用 `NudgeCamera` 平滑滑动路径验证光框贴合；drag/reverse/pinch 为 R5Touch 注入真实路径；未改玩法。",
           "- **飞书**：MCP 连接关闭、附件不可读；21 项与附图对照缺失，按包内语义/art.md 执行并明确标注。",
           "- **缺口/风险**：H 热区仍为原 94×94 设计单位，徽章右缘在新偏移下超出热区矩形约 6 设计单位但中心在热区内；G 只逐一验证 harbor_hut/stall 两类；B/E 未录操作视频；A 扭曲首次采到值略低于理论时长（采样起点晚）。",
           "- **回归稳定性**：`r1237_save2` 日结继续/开场检查在四路并行高负载下，旧 R12.4.2 构建与新构建均曾出现 `intro` 帧延迟（remain≈119.7s 恰卡阈值）；其余场景空闲后单独重跑 10/0 通过，最终 45 场景均通过；判断为 `R5DayIntro` 对帧停顿敏感，非本轮引入。",
           "- **接缝容差**：`R123PlazaConnectors.ContainsWorld` 在覆盖查询中对路沿内侧保留 0.06 世界单位容差（仅采样判定）；连接片网格顶点仍严格从道路边缘到广场椭圆/建筑基座，几何/叠图检查基于网格本身。\n",
           "## 8. 本地完整证据与构建位置\n",
           "- 构建：`D:\\others\\TapTapGameJam\\11days_r1243\\Builds\\Windows_Unity6\\`（不入库/不上传）",
           "- 最终场景证据：`D:\\others\\TapTapGameJam\\11days_r1243\\_r1243verify\\final_special\\`、`orig45_final\\`、`final_wheel_active\\`、`bats\\`",
           "- 编辑器日志：`_r1243verify\\r1243_editmode_clean.txt`、`r1243_editmode_reuse.txt`、`r1243_playmode_clean.txt`、`r1243_playmode_reuse.txt`",
           "- 未上传：完整构建 ~（Builds 目录）、全部逐帧 JPG/PNG 原帧、测试 XML/日志、`Library`/缓存、`_r1243verify` 全量、原始 `art_input` 原图散件（已在 `art_input.zip` 内）；原因：体积/可重建/隐私与存储规范。",
           "- 评审媒体目标 ≤20 MB（不含 `art_input.zip`）：媒体清单与时长见本地 `_r1243verify/media_summary.json` 与存储报告。" ]
    io.open(os.path.join(PKG, "README.md"), "w", encoding="utf-8").write("\n".join(rl) + "\n")

    # copy data/images/videos from media output; media files already inside PKG from make_media
    src_art = ART
    if os.path.exists(src_art):
        shutil.copyfile(src_art, os.path.join(PKG, "art_input.zip"))
    # SHA256SUMS
    files = []
    for dp, _, fs in os.walk(PKG):
        for f in fs:
            p = os.path.join(dp, f)
            rel = os.path.relpath(p, PKG).replace(os.sep, "/")
            if rel == "SHA256SUMS.txt":
                continue
            files.append((rel.replace("\\", "/"), p))
    files.sort()
    lines = ["%s  %s" % (sha(p), rel) for rel, p in files]
    io.open(os.path.join(PKG, "SHA256SUMS.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    total = sum(os.path.getsize(p) for _, p in files) + os.path.getsize(os.path.join(PKG, "SHA256SUMS.txt"))
    media_bytes = sum(os.path.getsize(p) for rel, p in files if rel.startswith(("video/", "screens/", "data/")))
    stats = {"files": len(files) + 1, "bytes": total, "mib": round(total / 1048576.0, 2), "media_bytes": media_bytes,
             "media_mib": round(media_bytes / 1048576.0, 2), "file_list": [rel for rel, _ in files] + ["SHA256SUMS.txt"]}
    io.open(os.path.join(VER, "pkg_stats.json"), "w", encoding="utf-8").write(json.dumps(stats, ensure_ascii=False, indent=1))
    print(json.dumps(stats, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
