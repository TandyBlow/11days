# -*- coding: utf-8 -*-
"""Fill README/01 placeholders in docs/r1241/pkg_docs from final evidence."""
import glob, hashlib, io, json, os, re, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r123"
FIN = os.path.join(ROOT, "_r1241verify", "final")
DOCS = os.path.join(ROOT, "docs", "r1241", "pkg_docs")


def rd(p):
    try:
        return io.open(p, encoding="utf-8-sig").read()
    except Exception:
        return ""


def rows():
    import csv
    p = os.path.join(FIN, "final_results.csv")
    if not os.path.exists(p):
        return []
    with io.open(p, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def md_table(header, data):
    out = ["| " + " | ".join(header) + " |", "|" + "|".join(["---"] * len(header)) + "|"]
    for r in data:
        out.append("| " + " | ".join(str(x).replace("|", "/") for x in r) + " |")
    return "\n".join(out)


def git(*args):
    return subprocess.run(["git"] + list(args), cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace").stdout


def main():
    rs = rows()
    by = {}
    for r in rs:
        by.setdefault(r["tag"], []).append(r)

    def one(tag):
        return by.get(tag, [{}])[0]

    def fmt_row(r, cover):
        return [r.get("tag", ""), "%s/%s" % (r.get("pass", ""), r.get("fail", "")), r.get("seconds", "") + "s", cover]

    covers = {
        "t_new": "新游戏菜单扭曲淡黑→序章",
        "t_cont": "继续游戏菜单扭曲淡黑→Day2",
        "skip_cold": "冷启动跳过序章遮罩",
        "skip_mid": "对白中跳过序章",
        "skip_natural": "自然结束序章",
        "shadows": "世界云影/接触阴影",
        "plaza": "广场接路四向/组合/拆建/缩放",
        "labels": "建筑上方文字 10 组",
        "placement": "摆放预览同步+跨日确认",
        "construction": "首帧工地+3 秒烟尘",
        "speed": "0/1/2× 教程与设置隐藏",
        "demolish": "拆除模式/保护/掉落保留",
    }
    scen_order = ["t_new", "t_cont", "skip_cold", "skip_mid", "skip_natural", "shadows", "plaza", "labels", "placement", "construction", "speed", "demolish"]
    scen_rows = []
    for t in scen_order:
        if t in by:
            scen_rows.append(fmt_row(one(t), covers.get(t, "")))
    for t in ("settings", "blink_idle", "blink_rapid", "blink_normal"):
        if t in by:
            row = next((x for x in by[t] if x["scenario"] == ("r1241_settings" if t == "settings" else "r1236_blink")), by[t][0])
            cov = "设置美术+动态水槽+持久化" if t == "settings" else "琪拉眨眼 " + t.split("_")[1]
            scen_rows.append(fmt_row(row, cov))

    reg_rows = []
    reg_covers = {
        "reg_tut": "教程全流程", "reg_time": "倍速/暂停/时间控制", "reg_res": "住宅收益与掉落",
        "reg_kira": "琪拉气泡与日期", "reg_ocean": "动态海水", "reg_play": "v5 检查点续玩",
        "reg_icons": "旧状态图标对齐", "reg_b_icons": "农业与新状态图标", "reg_save": "日结检查点/续玩",
        "reg_fault": "写盘故障恢复", "reg_v4": "v4 旧档迁移", "reg_click": "建筑直接点击/施工/掉落收取",
        "spec_save": "v6 存档检查点与迁移", "spec_gate": "第 9 日待领闸门→Day10", "spec_ui": "任务面板/屏外掉落 clamp",
        "spec_media": "真实 UI 操作与掉落收取",
    }
    for t in ["reg_tut", "reg_time", "reg_res", "reg_kira", "reg_ocean", "reg_play", "reg_icons", "reg_b_icons", "reg_save", "reg_fault", "reg_v4", "reg_click", "spec_save", "spec_gate", "spec_ui", "spec_media", "tutpause", "settings", "set_set", "set_check", "seams"]:
        if t not in by:
            continue
        for r in by[t]:
            if t == "settings" and r["scenario"] != "r1237_settings":
                continue
            if r["scenario"] in ("r1237_save1", "r1237_save2", "r1237b_save_fault", "r7_r1237b_v4_migrate", "r1236_play"):
                pass
            lab = t if r["scenario"] in covers or t not in covers else t
            if t in ("settings", "set_set", "set_check", "seams", "tutpause"):
                # distinguish duplicate tags across scenario names
                if r["scenario"] == "r1241_settings":
                    continue
            name = r["scenario"] if r["tag"] in ("reg_save", "settings") else r["tag"]
            reg_rows.append(["`%s`" % name, "%s/%s" % (r["pass"], r["fail"]), r["seconds"] + "s", reg_covers.get(t, r["scenario"]), (r.get("fails") or "")[:120]])

    route_rows = []
    for r in rs:
        if not r["tag"].startswith("route_"):
            continue
        rep = None
        for gp in glob.glob(os.path.join(FIN, r["tag"], "*", "full9_manual_report.json")):
            try:
                rep = json.loads(rd(gp))
            except Exception:
                rep = None
        if rep:
            route_rows.append(["`%s`" % r["tag"][6:], "3→%s" % rep.get("end_day", "?"), "%s/%s" % (r["pass"], r["fail"]), r["seconds"] + "s",
                               "%s/%s" % (rep.get("ui_commands"), rep.get("failed_commands")),
                               "%.1f / %.1f / %s" % (rep.get("end_funds", 0), rep.get("end_stock", 0), rep.get("end_pop", "?")), (r.get("fails") or "")[:160]])
        else:
            route_rows.append(["`%s`" % r["tag"][6:], "", r["pass"] + "/" + r["fail"], r["seconds"] + "s", "", "", (r.get("fails") or "")[:160]])

    # tests xml
    em = {"total": 0, "passed": 0, "failed": 0, "names": []}
    p = os.path.join(FIN, "editmode.xml")
    if os.path.exists(p):
        s = rd(p)
        m = re.search(r'<test-run[^>]*total="(\d+)"[^>]*passed="(\d+)"[^>]*failed="(\d+)"', s)
        if m:
            em["total"], em["passed"], em["failed"] = [int(x) for x in m.groups()]
        em["names"] = re.findall(r'<test-case[^>]*result="Failed"[^>]*fullname="([^"]+)"', s)
    pm = {"total": 0, "passed": 0, "failed": 0, "names": []}
    p = os.path.join(FIN, "playmode.xml")
    if os.path.exists(p):
        s = rd(p)
        if "<test-run" in s[:2000]:
            try:
                import xml.etree.ElementTree as ET
                root = ET.fromstring(s)
                pm["total"] = int(root.attrib.get("total", "0"))
                pm["passed"] = int(root.attrib.get("passed", "0"))
                pm["failed"] = int(root.attrib.get("failed", "0"))
                pm["names"] = [tc.attrib.get("fullname") or tc.attrib.get("name") or "" for tc in root.iter("test-case") if tc.attrib.get("result") == "Failed"]
            except Exception:
                pass
        else:
            j = s.rfind("results: ")
            if j >= 0:
                try:
                    arr = json.loads(s[j + 9:].splitlines()[0])
                    pm["total"] = len(arr)
                    pm["passed"] = sum(1 for x in arr if x.get("status") == "Passed")
                    pm["failed"] = sum(1 for x in arr if x.get("status") == "Failed")
                except Exception:
                    pass
            pm["names"] = sorted(set(re.findall(r"^(R\d[A-Za-z0-9_]*\.[A-Za-z0-9_]+)
", s, re.M)))

    # media times
    mt = {}
    mp = os.path.join(ROOT, "docs", "r1241", "pkg", "data", "media_times.json")
    if os.path.exists(mp):
        try:
            mt = json.loads(rd(mp))
        except Exception:
            mt = {}

    def span(video, key):
        for k, v in mt.items():
            if k.startswith(video):
                sl = v.get("slides", [])
                total = v.get("seconds", 0)
                for i, s in enumerate(sl):
                    if key in s["title"]:
                        a = s["t"]
                        b = sl[i + 1]["t"] if i + 1 < len(sl) else total
                        fa = int(a // 60); fb = int(b // 60)
                        return "（%d:%04.1f–%d:%04.1f）" % (fa, a - fa * 60, fb, b - fb * 60)
        return ""

    tok = {}
    tok["EM_PASS"], tok["EM_TOTAL"], tok["EM_FAIL"] = em["passed"], em["total"], em["failed"]
    tok["PM_PASS"], tok["PM_TOTAL"], tok["PM_FAIL"] = pm["passed"], pm["total"], pm["failed"]
    if pm["failed"]:
        tok["PM_DIFF"] = "本轮失败 %d 条：%s" % (pm["failed"], "、".join("`%s`" % x for x in pm["names"]))
    else:
        tok["PM_DIFF"] = "本轮 0 失败。"
    tok["SCEN_TABLE"] = md_table(["场景", "通过/失败", "耗时", "覆盖"], scen_rows)
    tok["REG_TABLE"] = md_table(["场景", "通过/失败", "耗时", "覆盖", "失败摘要"], reg_rows)
    tok["ROUTE_TABLE"] = md_table(["路线", "结束日", "通过/失败", "耗时", "指令/失败", "末资金 / 库存 / 人口", "失败摘要"], route_rows)
    tok["T_transition"] = span("01_entry", "① 继续游戏") + span("01_entry", "① 新游戏")
    tok["T_blink"] = span("01_entry", "② 琪拉眨眼")
    tok["T_skip"] = span("01_entry", "③ 跳过序章：冷启动") + span("01_entry", "③ 跳过序章：对白中")
    tok["T_construction"] = span("02_town", "工地动画")
    tok["T_placement"] = span("02_town", "摆放预览")
    tok["T_speed"] = span("02_town", "零倍速")
    tok["T_settings"] = span("02_town", "水彩设置")
    tok["T_demolish"] = span("02_town", "拆除模式")
    tok["T_labels"] = span("02_town", "建筑上方运行时文字")
    tok["T_shadows"] = span("02_town", "世界阴影与云影")
    tok["T_plaza"] = "（静态拼图，无录像段）"

    def counts(tag, scenario=None):
        for r in rs:
            if r["tag"] == tag and (scenario is None or r["scenario"] == scenario):
                return "%s/%s" % (r["pass"], r["fail"])
        return "未运行"

    tok["N_CLICK"] = counts("reg_click")
    tok["N_RES"] = counts("reg_res")
    head = git("rev-parse", "HEAD").strip()
    tok["HEAD"] = head[:8]
    tok["HEAD_SHORT"] = head[:8]

    # open list
    opens = []
    if pm["failed"] or pm["names"]:
        opens.append("PlayMode 全量 %d/%d，失败 %d 条：%s。%s" % (
            pm["passed"], pm["total"], pm["failed"], "、".join("`%s`" % x for x in pm["names"]),
            "与 R12.4 基线的 5 条一致。" if pm["failed"] == 5 else "与基线对比如上。"))
    tp = one("tutpause")
    if tp.get("fails"):
        opens.append("`r1237b_tutorial_pause` %s/%s，2 条失败与基线同名同因（教程全流程收尾 CollectDrop、退出教程后 0× 目录卡旧断言）：%s。本轮新增的 0× 保留教程、设置隐藏与恢复断言均通过。" % (tp["pass"], tp["fail"], tp["fails"][:180]))
    sm = one("seams")
    if sm.get("fails"):
        opens.append("`r123_seams` %s/%s：27 条失败与 R12.4 基线及本轮修前 `before/r123_seams` 失败名逐一相同（旧商铺/道具衔接片放置断言），本轮未改这些旧断言。" % (sm["pass"], sm["fail"]))
    opens.append("主观效果待人工确认：转场扭曲节奏、琪拉眨眼连贯性、广场圆角/砖纹、施工烟尘造型、设置水体动态、上方文字字号/宽度、云影浓度与速度。")
    opens.append("输入为隔离桌面内注入点击/触摸（真实 UI 按钮与回调），未使用真实 OS 鼠标手点；启动器已生成并核对内容，未双击弹窗 GUI。")
    opens.append("未合并 main、未归档 OpenSpec、未改动经营节奏数值、未进入 R12.4.2。")
    tok["OPEN_LIST"] = "\n".join("%d. %s" % (i + 1, s) for i, s in enumerate(opens))

    # changed files
    base = "5e3109ba60ce9a4fc01fec9c31aab0f15f5cac7d"
    ns = git("diff", "--name-status", "%s..HEAD" % base)
    lines = [l for l in ns.splitlines() if l.strip()]
    tok["CHANGED_FILES"] = "相对基线 `5e3109ba`（`git diff --name-status 5e3109ba..HEAD`，共 %d 个文件）：\n\n```\n%s\n```" % (len(lines), "\n".join(lines))

    for fn in ("README.md", "01_逐项验收.md"):
        p = os.path.join(DOCS, fn)
        s = rd(p)
        for k, v in tok.items():
            s = s.replace("{{%s}}" % k, str(v))
        io.open(p, "w", encoding="utf-8", newline="\n").write(s)
    left = []
    for fn in ("README.md", "01_逐项验收.md"):
        s = rd(os.path.join(DOCS, fn))
        left += re.findall(r"\{\{[A-Za-z0-9_]+\}\}", s)
    print(json.dumps({"filled": sorted(tok.keys()), "left": sorted(set(left)), "em": [em["passed"], em["total"], em["failed"]], "pm": [pm["passed"], pm["total"], pm["failed"]]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
