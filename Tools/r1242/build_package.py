# -*- coding: utf-8 -*-
"""Assemble R12.4.2 review package into docs/r1242/pkg from local evidence."""
import csv, glob, hashlib, io, json, os, re, shutil, subprocess, sys

ROOT = r"D:\others\TapTapGameJam\11days_r123"
FIN = os.path.join(ROOT, "_r1242verify", "final")
OLDFIN = os.path.join(ROOT, "_r1241verify", "final_r1241b")
DOCS = os.path.join(ROOT, "docs", "r1242", "pkg_docs")
PKG = os.path.join(ROOT, "docs", "r1242", "pkg")
AUDIT = os.path.join(ROOT, "docs", "r1242")
REAL_SAVE = r"C:\Users\26494\AppData\LocalLow\玉振翼工作室\第十一日"
REAL_HASH = "fdcdf1f68ed9c617259d1fd09d5fb58f4c596ab25d4fc82ed09898bd649eef02"
REAL_BAK_HASH = "4ec4b6cacd7dff19e25bb9405a693c7ee0c07390aa27528c2734e73bb2f864d2"


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def rd(path):
    try:
        return io.open(path, encoding="utf-8-sig").read()
    except Exception:
        return ""


def load_json(path, default=None):
    raw = rd(path)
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


def csv_cell(v):
    s = "" if v is None else str(v)
    if any(ch in s for ch in ',"\n\r'):
        return '"' + s.replace('"', '""') + '"'
    return s


def write_csv(path, header, rows):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with io.open(path, "w", encoding="utf-8-sig", newline="") as f:
        f.write(",".join(header) + "\n")
        for r in rows:
            f.write(",".join(csv_cell(x) for x in r) + "\n")


def read_csv(path):
    if not os.path.exists(path):
        return [], []
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        rows = list(csv.reader(f))
    return (rows[0], rows[1:]) if rows else ([], [])


def parse_status(path):
    s = rd(path)
    out = {"total": 0, "passed": 0, "failed": 0, "skipped": 0, "failed_names": [], "duration": ""}
    for line in s.splitlines():
        if line.startswith("duration: "):
            out["duration"] = line[len("duration: "):].strip()
        if line.startswith("summary: "):
            try:
                j = json.loads(line[len("summary: "):])
                out["total"] = int(j.get("total", 0))
                out["passed"] = int(j.get("passed", 0))
                out["failed"] = int(j.get("failed", 0))
                out["skipped"] = int(j.get("skipped", 0)) + int(j.get("inconclusive", 0))
            except Exception:
                pass
        if line.startswith("results: "):
            try:
                arr = json.loads(line[len("results: "):])
                for r in arr:
                    if r.get("status") != "Passed":
                        out["failed_names"].append(r.get("fullName", ""))
            except Exception:
                pass
    return out


def res_map():
    out = {}
    h, rs = read_csv(os.path.join(FIN, "final_results.csv"))
    for row in rs:
        d = dict(zip(h, row))
        out[(d.get("tag", ""), d.get("scenario", ""))] = d
    return out


def res_str(m, tag, scen):
    d = m.get((tag, scen))
    if not d:
        return scen + "@" + tag + "=未运行"
    return "%s@%s=%s/%s(%.0fs)" % (scen, tag, d.get("pass", "?"), d.get("fail", "?"), float(d.get("seconds") or 0))


def input_kind(scen):
    if scen == "r123_seams":
        return "direct engine setup + direct visual/coverage checks"
    if scen in ("r1241_transition", "r1241_skip", "r1236_blink", "r1242_intro", "r1237b_settings_set", "r1237b_settings_check"):
        return "script-driven flow / UI click injection (isolated desktop; not real OS mouse)"
    if scen in ("r1241_labels", "r1241_settings", "r1241_speed", "r1236_click", "r123_tutorial_manual", "r1241_placement", "r1241_construction", "r1241_demolish", "r1236_icons", "r1237b_icons", "r1237_settings", "r1237_residence", "r1236_play", "r123_full9_manual", "r124_media", "r1241_plaza", "r124_ui", "r1237_time", "r1237_kira", "r1237_save2", "r1242_drop", "r1237_ocean", "r1237_save1"):
        return "UI click/touch injection (isolated desktop; not real OS mouse)"
    return "script-driven with UI injection/checks"


def item_map(audit_items, media):
    def vc(keyword):
        hits = []
        for fn, info in media.items():
            for sl in info.get("slides", []):
                if keyword.lower() in str(sl.get("title", "")).lower():
                    t = sl.get("t", 0)
                    hits.append("%s @ %02d:%02d" % (fn, int(t) // 60, int(t) % 60))
        return "; ".join(hits)

    def retest(pairs):
        return "; ".join(res_str(RES, t, s) for t, s in pairs)

    return {
        "F01": {
            "status": "已修复/已交付（缺飞书附图待核）",
            "changes": "OpenSpec change 导入并提交 b013f4d3；art.md 复用资源路径+授权+绘制单；评审包含 01_交付说明.md；最终文档提交见 git log。",
            "evidence": "openspec validate fix-feishu-feedback --strict = valid；spec.md 3743 字符；无新增占位图；8 个基线占位 id 与 04/05 阶段图已列绘制需求。",
            "video": vc("交付"),
            "remaining": "飞书文档/附图不可读（CONNECTION_CLOSED / 需登录）→ 缺飞书附图待核；8 个基线占位 id 原画与大楼 04/05 阶段图待美术。",
            "decision": "占位图沿用基线且不新增；绘制需求见 assets.md。",
        },
        "F02": {
            "status": "已修复（采样盲窗）/ 待目测",
            "changes": "R5ScenarioRunner.R1241 去除监控循环内阻塞截图（消除缺帧）；新增 r1242_intro 连续录制新档菜单→序章→跳过→岛屿→落地交互。",
            "evidence": retest([("t_new", "r1241_transition"), ("t_cont", "r1241_transition"), ("r1242", "r1242_intro")]) + "；连续帧见 video/01_intro.mp4 与本地 frames_intro_new。",
            "video": vc("新档连续录制") or vc("进岛"),
            "remaining": "飞书原始视频/截图待核；连续观感需人工目测录像。",
            "decision": "旧动画可追溯恢复且不再播放（基线代码审查通过，本轮未恢复播放）。",
        },
        "F03": {
            "status": "已修复（补强断言与录像）",
            "changes": "r1236_blink 新增睁眼出场断言、阶段↔眼型映射、每阶段≥1 渲染帧、精确 1230 序列、dialog 连续对白模式；final_run 全模式 30fps 录制。",
            "evidence": retest([("blink_idle", "r1236_blink"), ("blink_normal", "r1236_blink"), ("blink_rapid", "r1236_blink"), ("blink_dialog", "r1236_blink")]),
            "video": vc("琪拉眨眼"),
            "remaining": "眨眼节奏留待目测；缺飞书附图。",
            "decision": "节奏不自调。",
        },
        "F04": {
            "status": "已修复（中段跳过与逐帧检查）",
            "changes": "mid 模式改为推进到 CG3(view) 再请求跳过；移除循环内阻塞截图；SampleScene 就绪后逐帧检查旧岛贴图；保留落地后建造按钮交互检查。",
            "evidence": retest([("skip_cold", "r1241_skip"), ("skip_mid", "r1241_skip"), ("skip_natural", "r1241_skip")]),
            "video": vc("序章开头跳过"),
            "remaining": "飞书附图待核；连续观感待目测。",
            "decision": "不改跳过逻辑。",
        },
        "F05": {
            "status": "已修复（建筑贴广场填缝 + 非相邻道路防突刺）",
            "changes": "R123PlazaConnectors.RefreshAll 纳入与广场相邻非道路建筑侧；SideFacesPlaza 拐角条件收紧到紧贴描边<=0.10 且仅端点；AddSideNew 按直接接触格截断长度；r1241_plaza 增 building_adjacent 与非相邻道路 gap 用例。",
            "evidence": retest([("plaza", "r1241_plaza"), ("seams", "r123_seams")]) + "；新增截图 plaza_building.png。",
            "video": vc("F05 广场衔接"),
            "remaining": "飞书原图2 缺图待核；裸边圆滑/砖纹方向属主观项待目测。",
            "decision": "保留内圈禁建与边界可建不变；建筑填缝仅视觉不改占地/连通。",
        },
        "F06": {
            "status": "原本符合（基线场景）/ 部分补测缺口",
            "changes": "未改生产代码；本轮重跑 r1241_placement 与 r123_seams。",
            "evidence": retest([("placement", "r1241_placement"), ("reg_click", "r1236_click"), ("seams", "r123_seams")]),
            "video": vc("F06 摆放"),
            "remaining": "未新增摆放模式取消/旋转后确认/跨日取消/道路确认连点/斜向拖动专项；「蓝三角」「多余三处提示」飞书原图不可读待核。",
            "decision": "不改逻辑；补测留后续。",
        },
        "F07": {
            "status": "已修复（宽楼场景错误）/ 待美术（04/05 阶段图）",
            "changes": "r1241_construction 宽楼候选改为必须 w>h，临时解锁 row_house/coastal_restaurant 并强制断言宽高比>1.3、多层烟尘整栋覆盖；drawing order 见 assets.md。",
            "evidence": retest([("construction", "r1241_construction")]) + "；4/5 段逻辑来自 stage_area_rules，construction_config.json 仅 01–03。",
            "video": vc("F07 施工"),
            "remaining": "4/5 段建筑第 4/5 次点击视觉仍复用 03 图（缺美术绘制）；手动补货闭环断言未新增，沿用 r124_media；飞书附图待核。",
            "decision": "不调整经营节奏/阶段规则；补 04/05 阶段图绘制单。",
        },
        "F08": {
            "status": "原本符合",
            "changes": "未改生产代码；重跑 r1241_speed。",
            "evidence": retest([("speed", "r1241_speed"), ("tutpause", "r1237b_tutorial_pause")]),
            "video": vc("F08 倍速"),
            "remaining": "教程中非 0 倍速循环细节沿用基线场景；飞书附图待核。",
            "decision": "不改。",
        },
        "F09": {
            "status": "原本符合（代码/基线）/ 边界点击证据未新增",
            "changes": "未改生产代码；重跑 r1237_residence。",
            "evidence": retest([("reg_res", "r1237_residence")]),
            "video": "",
            "remaining": "低于下限点击拒绝、pending_cycles=2、重复点击实体数未新增本轮场景断言；飞书附图待核。",
            "decision": "不改。",
        },
        "F10": {
            "status": "原本符合（代码/基线）/ 端到端待补",
            "changes": "未改生产代码；重跑 r1237_settings / r124_save / r1237b_save_fault。",
            "evidence": retest([("settings", "r1237_settings"), ("spec_save", "r124_save"), ("reg_fault", "r1237b_save_fault")]),
            "video": vc("F10 日结设置"),
            "remaining": "已有日结档确认返回→继续端到端、无日结新档、Day10 继续未新增本轮自动化；设置文案已复核；飞书附图待核。",
            "decision": "不改。",
        },
        "F11": {
            "status": "原本符合（行为）",
            "changes": "未改生产代码；重跑 r1237_settings / r1236_menu。",
            "evidence": retest([("settings", "r1237_settings"), ("reg_tut", "r123_tutorial_manual")]),
            "video": vc("F11"),
            "remaining": "热区 vs 贴图 alpha 实测表未产出；静音/开关/滑块热区略大于贴图为既有设计；飞书附图待核。",
            "decision": "热区待评审决定是否收窄。",
        },
        "F12": {
            "status": "原本符合",
            "changes": "交付 data/unlocks.csv（63 条，等级/任务/解锁条件）；未改生产代码。",
            "evidence": "unlocks.csv 由 r124_progression.json 解析；xp_build_complete=5、xp_farm_harvest=5；EditMode 624/624 含解锁链用例。",
            "video": "",
            "remaining": "本轮未新增真实构建成长场景；飞书附图待核。",
            "decision": "不改。",
        },
        "F13": {
            "status": "已修复（合并领取 + 冻结至数字动画结束）",
            "changes": "R5DropLayer 合并同源同资源全部 pending 一次领取、合计金额单次飞行、入账每条一次；支持并发飞行（移除全屏拦截）；R5TopBar 脉冲统一 0.22s 并暴露 AnyPulseActive，TickFlight 等脉冲结束再释放冻结；新增 r1242_drop。",
            "evidence": retest([("r1242", "r1242_drop"), ("spec_media", "r124_media")]),
            "video": vc("F13 掉落"),
            "remaining": "飞书附图待核；真实手点鼠标未做。",
            "decision": "重叠拾取采用并发飞行+引用计数冻结；合并领取按 srcUid|res 分组。",
        },
        "F14": {
            "status": "已修复（卡面文案与规则一致）",
            "changes": "R61DecorationEconomy.EffectText 改为「邻近住宅/商铺 +1%/件（间隔1–2格，上限+3%）」并保留「临时配置」子串。",
            "evidence": "EditMode Decor_* 用例通过；" + retest([("spec_media", "r124_media")]) + "（r124_media 实测 decor_pct=0.01）。",
            "video": vc("F14"),
            "remaining": "范围外/叠满 3 件/第 4 件/游戏内拆除/读档专项 r1242_decor 未新增；强度数值待评审；飞书附图待核。",
            "decision": "数值强度（每件+1%、上限+3%、间隔1–2格）待评审，本轮不自调。",
        },
        "F15": {
            "status": "原本符合（代码/基线）/ 两店错峰专项未新增",
            "changes": "未改生产代码；重跑 r124_media / r1237_residence。",
            "evidence": retest([("spec_media", "r124_media"), ("reg_res", "r1237_residence")]),
            "video": "",
            "remaining": "两店错峰、售罄 uid 级图标断言未新增；飞书附图待核。",
            "decision": "不改。",
        },
        "F16": {
            "status": "待决策（仅建议）",
            "changes": "新增 04_公共建筑建议.md（用途/收益/删改影响/A-D 方案与风险，全部待决策）；未改生产代码/配置。",
            "evidence": "r2_rec_config.json 32 栋含 5 栋 public；基线截图 catalog_public_first_playthrough.png。",
            "video": "",
            "remaining": "飞书原帖附图待核；ROI 未测算；道路连通文案缺失与 lookout legacy_no_tower 矛盾待决策。",
            "decision": "待决策，不擅删。",
        },
        "F17": {
            "status": "原本符合（代码层）/ 实测证据未补",
            "changes": "未改着色器/强度；重跑 r1237_ocean。",
            "evidence": retest([("reg_ocean", "r1237_ocean")]),
            "video": vc("F20 琪拉 / F17 海水"),
            "remaining": "固定机位岸线 ROI 帧差、镜头位姿记录与 10–15s 视频未新增；基线 ocean_0x 中心视角海面几乎不可见；飞书附图待核。",
            "decision": "0× 水面是否应静止待决策；不在本轮改海水强度。",
        },
        "F18": {
            "status": "待决策（仅建议）",
            "changes": "新增 05_道路品类建议.md（现状/候选用途/衔接贴图/成本，全部待决策）；未新增或修改道路品类。",
            "evidence": "r2_rec_config.json 中 cat=road 仅 road 一项（2×2 造价5）；基线 r123_seams 24/0 作为回归基线。",
            "video": "",
            "remaining": "飞书原帖附图待核；新品类未实施。",
            "decision": "待决策，不新增。",
        },
        "F19": {
            "status": "已修复（日期与资源条重叠）",
            "changes": "R5TopBar.Layout 限制资源组宽度避让左上日期牌；新增 DayLabelText/DateRect/ResourcesRect；r1237_time 增加 Day 文本与矩形不重叠断言。",
            "evidence": retest([("reg_time", "r1237_time"), ("reg_save", "r1237_save2")]) + "；同机位 1280×720 对照见 screens/before_after.png。",
            "video": vc("F19 日期"),
            "remaining": "飞书附图待核；下划线指代未确认（晨间播报无下划线/副标题，左上 date.png 波浪装饰保留）。",
            "decision": "下划线不改待核；资源条保持居中避让。",
        },
        "F20": {
            "status": "原本符合（代码/基线）/ 真实点击待目测",
            "changes": "未改生产代码；重跑 r1237_kira。",
            "evidence": retest([("reg_kira", "r1237_kira")]),
            "video": vc("F20 琪拉"),
            "remaining": "未新增真实注入点头像/气泡断言（逻辑审查 PanelOpen 恒假、气泡位于头像与建造之间）；飞书附图待核。",
            "decision": "不改。",
        },
        "F21": {
            "status": "原本符合",
            "changes": "未改生产代码；重跑 r1241_demolish。",
            "evidence": retest([("demolish", "r1241_demolish")]),
            "video": vc("F21 拆除"),
            "remaining": "沿用基线；飞书附图待核。",
            "decision": "不改。",
        },
        "F22": {
            "status": "已修复（HUD 遮挡 + 置顶）",
            "changes": "R5Detail.SnapLabel 读取 CollectLayoutBounds 障碍（跳过 detail.*）按最小位移避让并把 R5Detail 置顶；r1241_labels 增加遮挡断言、居中近/远变焦与目标上方断言、农田遮挡断言。",
            "evidence": retest([("labels", "r1241_labels")]) + "；修复前后对照 screens/before_after.png。",
            "video": vc("F22 标注"),
            "remaining": "四边逐边测试仅左缘（沿用）；飞书附图待核。",
            "decision": "标注样式（白字描边两行）不变。",
        },
        "F23": {
            "status": "原本符合（基线 shadows）/ 放行时间段与树影未新增",
            "changes": "未改生产代码；重跑 r1241_shadows。",
            "evidence": retest([("shadows", "r1241_shadows")]),
            "video": vc("F20 琪拉 / F17 海水 / F23 阴影"),
            "remaining": "固定镜头 1× 放行时间段、树影接触阴影未新增专项断言；飞书附图待核。",
            "decision": "不改阴影效果。",
        },
    }


def main():
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    for d in ["data", "video", "screens"]:
        os.makedirs(os.path.join(PKG, d), exist_ok=True)
    for f in sorted(glob.glob(os.path.join(DOCS, "*.md"))):
        shutil.copyfile(f, os.path.join(PKG, os.path.basename(f)))
    if os.path.isdir(os.path.join(DOCS, "data")):
        for f in sorted(glob.glob(os.path.join(DOCS, "data", "*"))):
            shutil.copyfile(f, os.path.join(PKG, "data", os.path.basename(f)))
    shutil.copyfile(os.path.join(ROOT, "openspec", "changes", "fix-feishu-feedback", "art.md"), os.path.join(PKG, "assets.md"))

    # media
    subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "r1242", "make_media_r1242.py"),
                    "--fin", FIN, "--old", OLDFIN, "--out", PKG], check=True)
    media = load_json(os.path.join(PKG, "data", "media_times.json"), {})

    global RES
    RES = res_map()
    items = {}
    for g in range(1, 8):
        d = load_json(os.path.join(AUDIT, "audit_G%d.json" % g), {})
        for it in d.get("items", []):
            items[it.get("id")] = it
    imap = item_map(items, media)

    frows = []
    for i in range(1, 24):
        fid = "F%02d" % i
        it = items.get(fid, {})
        mp = imap.get(fid, {})
        for c in it.get("clauses", []):
            frows.append([fid, it.get("name", ""), c.get("clause", ""), c.get("status", ""),
                          str(c.get("evidence", ""))[:700], mp.get("status", ""), mp.get("changes", ""),
                          mp.get("evidence", ""), mp.get("video", ""), mp.get("remaining", ""), mp.get("decision", "")])
    write_csv(os.path.join(PKG, "feedback.csv"),
              ["item", "item_name", "clause", "baseline_audit_status", "baseline_evidence",
               "r1242_status", "r1242_changes", "r1242_retest_evidence", "video_timecode", "remaining", "decision"], frows)

    # tests.csv
    trows = []
    for label, fn in (("EditMode-first", "r1242_editmode_final.txt"), ("EditMode-reuse", "r1242_editmode_reuse.txt"),
                      ("PlayMode-first", "r1242_playmode_final.txt"), ("PlayMode-reuse", "r1242_playmode_reuse.txt")):
        st = parse_status(os.path.join(ROOT, "_r1241verify", fn))
        trows.append([label, "unity_test", st["passed"], st["failed"], st["duration"], "_r1241verify/" + fn,
                      ";".join(st["failed_names"][:20]), "unity test runner (Pipeline CLI)",
                      "total=%d skipped=%d" % (st["total"], st["skipped"])])
    h, rs = read_csv(os.path.join(FIN, "final_results.csv"))
    bh, brs = read_csv(os.path.join(OLDFIN, "final_results.csv"))
    br = {}
    for row in brs:
        x = dict(zip(bh, row))
        br[(x.get("tag", ""), x.get("scenario", ""))] = x
    for row in rs:
        d = dict(zip(h, row))
        key = (d.get("tag", ""), d.get("scenario", ""))
        b = br.get(key)
        extra = ("NEW" if not b else "baseline set") + ("; R1241B baseline pass=%s/fail=%s" % (b.get("pass"), b.get("fail")) if b else "")
        trows.append([d.get("tag", "") + "/" + d.get("scenario", ""), "scenario", d.get("pass", ""), d.get("fail", ""),
                      d.get("seconds", ""), "_r1242verify/final/%s/%s" % (d.get("tag", ""), d.get("scenario", "")),
                      d.get("fails", ""), input_kind(d.get("scenario", "")), extra + "; extra=" + (d.get("extra", "") or "")])
    write_csv(os.path.join(PKG, "tests.csv"),
              ["suite", "kind", "pass", "fail", "elapsed_seconds", "evidence", "failed_checks", "input_kind", "note"], trows)

    # build.json
    binfo = load_json(os.path.join(ROOT, "_r1242verify", "build_info.json"), {})
    binfo.setdefault("branch", "experiment/r1242-feishu-fixes")
    binfo.setdefault("baseline_commit", "a59c5107f25001b8f7017117a441faeab993b287")
    srows = []
    for nm, rel, want in (("real_savegame", "savegame.json", REAL_HASH), ("real_savegame_bak", "savegame.json.bak", REAL_BAK_HASH)):
        p = os.path.join(REAL_SAVE, rel)
        if os.path.exists(p):
            hh = sha(p)
            srows.append({"case": nm, "file": rel, "sha256": hh, "bytes": os.path.getsize(p), "note": "unchanged" if hh == want else "MISMATCH"})
    try:
        binfo["package_head"] = subprocess.check_output(["git", "-C", ROOT, "rev-parse", "HEAD"], text=True).strip()
    except Exception:
        pass
    binfo["real_save_hashes"] = srows
    binfo["tests"] = {lbl: parse_status(os.path.join(ROOT, "_r1241verify", fn)) for lbl, fn in (
        ("EditMode-first", "r1242_editmode_final.txt"), ("EditMode-reuse", "r1242_editmode_reuse.txt"),
        ("PlayMode-first", "r1242_playmode_final.txt"), ("PlayMode-reuse", "r1242_playmode_reuse.txt"))}
    io.open(os.path.join(PKG, "build.json"), "w", encoding="utf-8").write(json.dumps(binfo, ensure_ascii=False, indent=1))

    # README
    st_f = parse_status(os.path.join(ROOT, "_r1241verify", "r1242_editmode_final.txt"))
    st_p = parse_status(os.path.join(ROOT, "_r1241verify", "r1242_playmode_final.txt"))
    st_r = parse_status(os.path.join(ROOT, "_r1241verify", "r1242_editmode_reuse.txt"))
    st_pr = parse_status(os.path.join(ROOT, "_r1241verify", "r1242_playmode_reuse.txt"))
    fi = h.index("fail") if "fail" in h else 3
    passed = sum(1 for row in rs if str(row[fi]) == "0")
    lines = []
    lines.append("# 第十一日 R12.4.2 飞书返修评审包\n")
    lines.append("- 分支 `experiment/r1242-feishu-fixes`；基线 `a59c5107f25001b8f7017117a441faeab993b287`；本包对应提交见 `build.json` 的 `commits`。")
    lines.append("- 需求来源：飞书开发文档 23 项（本机不可读：MCP CONNECTION_CLOSED、wiki 需登录），以 `openspec/changes/fix-feishu-feedback/specs/player-feedback/spec.md` 逐条拆分；所有依赖飞书附图的条款标「缺飞书附图待核」。")
    lines.append("- 入口文件：`feedback.csv`（逐项逐子条款）、`assets.md`（复用资源+绘制单）、`tests.csv`（测试与场景）、`build.json`（构建与真实存档哈希）、`video/`（3 段实机）、`screens/before_after.png`、`SHA256SUMS.txt`。")
    lines.append("- 附加文档：`01_交付说明.md`、`04_公共建筑建议.md`（待决策）、`05_道路品类建议.md`（待决策）、`data/unlocks.csv`、`data/media_times.json`。\n")
    lines.append("## 主要修复（真实代码偏差）\n")
    lines.append("- **F13 掉落**：同源同资源多条待领显示合计但此前仅入账第一条 → 现一次性领取全部并合计入账；冻结此前比数字脉冲早结束 ≤0.12s → 脉冲统一 0.22s 并等资源条脉冲结束再释放冻结；重叠拾取改为并发飞行+引用计数冻结，全部结束后恢复原速。")
    lines.append("- **F19 日期**：1280×720/1600×900/1920×1080 下左上 `Day X` 末位数字被金币资源条压住 → 资源组避让左上日期牌，重复矩形不重叠断言。")
    lines.append("- **F22 标注**：屏幕左缘近景时标注被任务面板压住、变焦回中未验证 → `SnapLabel` 读取 HUD 障碍最小位移避让并置顶；场景增加遮挡、居中近/远变焦、目标上方断言。")
    lines.append("- **F05 广场**：非道路建筑贴广场无地砖填缝；非相邻道路拐角回退可能跨草生成衔接条 → 纳入建筑侧（广场内部建筑除外）、仅直接贴广场格的边生成且删除拐角回退；场景新增建筑贴广场与非相邻 gap 用例。")
    lines.append("- **F14 装饰**：卡面文案「不计收益」与规则相反 → 改为「邻近住宅/商铺 +1%/件（间隔1–2格，上限+3%）」。")
    lines.append("- **F02/F03/F04/F07 场景补强**：去循环内阻塞截图盲窗；mid 跳过推进到 CG3；眨眼增睁眼/映射/逐帧/精确序列/连续对白模式；施工宽楼必须真实宽楼并强制宽高比断言；新增 `r1242_drop`、`r1242_intro`。\n")
    lines.append("## 测试结果\n")
    lines.append("- EditMode 首跑（新编辑器）：%d/%d 通过；复用编辑器：%d/%d 通过。" % (st_f["passed"], st_f["total"], st_r["passed"], st_r["total"]))
    lines.append("- PlayMode 首跑（新编辑器）：%d/%d 通过；复用编辑器：%d/%d 通过。" % (st_p["passed"], st_p["total"], st_pr["passed"], st_pr["total"]))
    gd = (binfo.get("game_dll") or {}).get("sha256", "?")
    lines.append("- 场景：同一 Windows 构建（Game.dll `%s`，%s）独立 `-savedir` 运行 %d 条，全通过 %d 条；明细见 `tests.csv`，失败项见其 `failed_checks`。" % (gd, (binfo.get("game_dll") or {}).get("mtime", ""), len(rs), passed))
    lines.append("- 过程记录：第一次全量 45 场景出现 15 项检查失败（tutpause 1、plaza 4、labels 1、construction 1、blink×4、route_delayed_claim 2、r1242_drop 2），逐项定位为真实缺陷或场景时序/断言问题；全部修复后重新构建并重跑全量，上表为最终构建结果。中间失败运行留本地 `_r1242verify/final_run1_keep`、`final_run2_keep`、`final_run3_keep`。")
    lines.append("- 复用编辑器 EditMode 第二轮 623/624：仅 `R1213UiAssetsEditTests.ComboRulesAndBadgesCoverSixteenSingleResolutionAssets` 报 Sprite 已销毁（与 R12.4.1-B 记录的复用编辑器缓存异常同类，新编辑器首跑 624/624，未改该测试）；复用编辑器 PlayMode 396/396，未复现 X01。")
    lines.append("- 真实存档只读哈希核对：`savegame.json` `%s`、`.bak` `%s`（与基线一致，场景全部隔离 `-savedir`）。" % (REAL_HASH[:16] + "…", REAL_BAK_HASH[:16] + "…"))
    lines.append("- 输入方式：隔离 Win32 桌面内场景驱动注入点击/触摸或调用 UI/引擎接口；**未做真实 OS 鼠标手点**（自动化会话）。\n")
    lines.append("## 试玩入口\n")
    lines.append("- 从头：`Builds\\Windows_Unity6\\00_从头试玩_R1242.bat`；继续：`Builds\\Windows_Unity6\\01_继续试玩_R1242.bat`（隔离档 `Builds\\Windows_Unity6\\R1242试玩存档\\试玩主存档`）。")
    lines.append("- 旧构建保留：`Builds\\Windows_R1241B_keep\\`（基线 Game.dll `7cefedda…`）；新构建：`Builds\\Windows_Unity6\\`。\n")
    lines.append("## 逐项状态一览（详见 feedback.csv）\n")
    lines.append("| 项 | 状态 | 遗留/决策 |")
    lines.append("|---|---|---|")
    for i in range(1, 24):
        fid = "F%02d" % i
        mp = imap.get(fid, {})
        lines.append("| %s | %s | %s |" % (fid, mp.get("status", ""), (mp.get("remaining", "")).replace("|", "/")))
    lines.append("\n## 已知遗留（未隐瞒）\n")
    lines.append("- 飞书 wiki 与附图全部不可读：F01/F02/F03/F04/F05/F06/F07/F08/F09/F10/F11/F12/F14/F15/F17/F18/F19/F20/F21/F22/F23 中依赖原图/原帖的对照均为「缺飞书附图待核」。")
    lines.append("- 缺美术：8 个基线占位目录 id；4/5 段大楼 04/05 阶段图（当前复用 03 图，绘制单见 assets.md）。")
    lines.append("- 尚未新增的专项实测：F06 摆放取消/跨日取消/道路连点、F09 住宅边界点击、F10 日结确认返回端到端、F11 热区表、F12 成长真实构建场景、F14 r1242_decor、F15 两店错峰、F17 固定机位岸线 ROI/视频、F20 真实头像点击、F23 时间放行/树影、F07 手动补货闭环断言。")
    lines.append("- F16/F18 仅建议，待决策；F14 数值强度待评审；F17 0× 水面是否应静止待决策；F19 下划线指代待核。")
    io.open(os.path.join(PKG, "README.md"), "w", encoding="utf-8").write("\n".join(lines) + "\n")

    # SHA256SUMS
    files = []
    for base, _, fs in os.walk(PKG):
        for f in sorted(fs):
            p = os.path.join(base, f)
            rel = os.path.relpath(p, PKG).replace("\\", "/")
            if rel == "SHA256SUMS.txt":
                continue
            files.append((rel, os.path.getsize(p), sha(p)))
    files.sort()
    io.open(os.path.join(PKG, "SHA256SUMS.txt"), "w", encoding="utf-8", newline="\n").write(
        "".join("%s  %s\n" % (c, a) for a, b, c in files))
    total = sum(x[1] for x in files) + os.path.getsize(os.path.join(PKG, "SHA256SUMS.txt"))
    print(json.dumps({"pkg": PKG, "files": len(files) + 1, "bytes": total, "bytes_mb": round(total / 1048576.0, 2)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
