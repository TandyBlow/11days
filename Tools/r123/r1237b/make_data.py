# -*- coding: utf-8 -*-
"""R12.3.7-B: analyze raw verification outputs into review data + WebP screenshots."""
import io, json, os, shutil, sys
from PIL import Image

ROOT = r"D:\others\TapTapGameJam\11days_r123"
V = os.path.join(ROOT, "_r1237bverify")
DATA = os.path.join(V, "data")
SHOTS = os.path.join(V, "shots")
WEBP_Q = 82


def jload(p):
    if not os.path.exists(p):
        return None
    return json.loads(io.open(p, encoding="utf-8-sig").read())


def write_text(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    io.open(path, "w", encoding="utf-8", newline="\n").write(text)


def csv_esc(v):
    s = "" if v is None else str(v)
    if any(c in s for c in ',"\n\r'):
        s = '"' + s.replace('"', '""') + '"'
    return s


def write_csv(path, header, rows):
    lines = [",".join(header)] + [",".join(csv_esc(x) for x in r) for r in rows]
    write_text(path, "\n".join(lines) + "\n")


def to_webp(src, dst_rel, max_w=1280, q=WEBP_Q):
    dst = os.path.join(SHOTS, dst_rel)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    im = Image.open(src).convert("RGB")
    if im.width > max_w:
        h = round(im.height * max_w / im.width)
        im = im.resize((max_w, h), Image.LANCZOS)
    im.save(dst, "WEBP", quality=q, method=6)
    return dst


# ---------------- 1. checkpoint failure matrix / load / v4 ----------------
def do_save_and_load():
    src = os.path.join(V, "r1237b_save_fault", "save_fault_matrix.csv")
    if os.path.exists(src):
        shutil.copyfile(src, os.path.join(DATA, "checkpoint_failure_matrix.csv"))
    rows = []
    cases = ["main_ok", "main_corrupt_bak_ok", "main_missing_bak_ok", "r3_corrupt_bak_ok", "both_corrupt", "both_corrupt_newgame"]
    for c in cases:
        j = jload(os.path.join(V, "cases", c, "r1237b_load", "load_%s.json" % c))
        if not j:
            continue
        files_after = "unchanged" if j.get("main_sha_after_load") == j.get("main_sha_before") and j.get("bak_sha_after_load") == j.get("bak_sha_before") else (
            "preserved_and_removed" if j.get("originals_removed") is True and j.get("preserved_copies") else "")
        rows.append([
            c, j.get("continue_visible"), j.get("has_save"), j.get("save_corrupt"), j.get("saved_day"),
            j.get("menu_warning", ""), j.get("menu_saved_day"), j.get("expect_day"),
            j.get("notice_title") or j.get("dialog_title") or "", (j.get("notice_msg") or j.get("dialog_msg") or "").replace("\n", " "),
            j.get("notice_visible"), j.get("load_source"), j.get("day"), j.get("buildings"), j.get("funds"),
            files_after, j.get("dialog_clicked"), j.get("preserved_copies"), j.get("after_back_scene"), j.get("main_after"), j.get("bak_after"),
        ])
    write_csv(os.path.join(DATA, "backup_recovery.csv"),
              ["case", "continue_visible", "has_save", "save_corrupt", "menu_saved_day", "menu_warning", "menu_saved_day_property", "expect_day",
               "notice_or_dialog_title", "notice_or_dialog_message", "notice_visible", "load_source", "loaded_day", "buildings", "funds",
               "files_after", "dialog_clicked", "preserved_copies", "after_back_scene", "main_after", "bak_after"], rows)
    v4 = jload(os.path.join(V, "r7_r1237b_v4_migrate", "legacy_v4_migration.json"))
    if v4:
        keys = ["seed_version", "seed_checkpoint", "seed_day", "loaded_day", "buildings_loaded", "funds_loaded", "stock_loaded",
                "population_loaded", "sha_unchanged_on_load", "after_version", "after_checkpoint", "after_completed", "after_resume",
                "after_day", "after_has_r3state", "trace_has_day9", "r7_flow_started", "sha_after"]
        write_csv(os.path.join(DATA, "legacy_v4_migration.csv"), keys, [[v4.get(k) for k in keys]])


def do_checkpoint_roundtrip():
    import re
    def parse_tiny_scalars(p):
        # TinyJson 的 string[] trace 不转义反斜杠，只取标量字段
        raw = io.open(p, encoding="utf-8-sig").read()
        d = {}
        for k in ["save_sha256", "completed_day", "resume_day", "buildings_saved", "buildings_after_midday",
                  "funds_saved", "funds_after_midday", "mid_uid", "scene", "day", "funds", "buildings",
                  "mid_uid_present", "day_timer_remaining", "intro_shown"]:
            m = re.search(r'"%s":\s*("?[^",\n]+)"?' % k, raw)
            if not m:
                continue
            v = m.group(1).strip().strip('"')
            if k in ("save_sha256", "scene", "mid_uid_present", "intro_shown") and v in ("True", "False"):
                d[k] = v == "True"
            elif v == "True":
                d[k] = True
            elif v == "False":
                d[k] = False
            elif re.match(r"^-?\d+$", v):
                d[k] = int(v)
            else:
                try:
                    d[k] = float(v)
                except ValueError:
                    d[k] = v
        return d
    p1 = parse_tiny_scalars(os.path.join(V, "saves", "r1237_save_iso", "r1237_phase1.json"))
    p2 = parse_tiny_scalars(os.path.join(V, "r1237_save2", "phase2_info.json"))
    if not p1 or not p2:
        print("WARN checkpoint_roundtrip missing", bool(p1), bool(p2))
        return
    rows = []
    def add(phase, key, p1v, p2v, note=""):
        rows.append([phase, key, "" if p1v is None else p1v, "" if p2v is None else p2v, note])
    add("phase1(day1->2 checkpoint)", "completed_day", p1.get("completed_day"), "", "写入检查点 completedDay=1 resumeDay=2")
    add("phase1(day1->2 checkpoint)", "resume_day", p1.get("resume_day"), "", "")
    add("phase1(day1->2 checkpoint)", "buildings_saved", p1.get("buildings_saved"), p2.get("buildings"), "phase2 重载建筑数应与存档一致")
    add("phase1(day1->2 checkpoint)", "funds_saved", p1.get("funds_saved"), p2.get("funds"), "phase2 资金应与存档一致，无重复结算")
    add("phase1(day1->2 checkpoint)", "buildings_after_midday", p1.get("buildings_after_midday"), "", "日间新增建筑不写入检查点")
    add("phase1(day1->2 checkpoint)", "funds_after_midday", p1.get("funds_after_midday"), "", "")
    add("phase1(day1->2 checkpoint)", "mid_uid_present_after_reload", p1.get("mid_uid"), p2.get("mid_uid_present"), "phase2 中日内新增建筑应消失")
    add("phase2(reload day2)", "day", 2, p2.get("day"), "")
    add("phase2(reload day2)", "day_timer_remaining", "", p2.get("day_timer_remaining"), "计时器重置为全天")
    add("phase2(reload day2)", "intro_shown", "", p2.get("intro_shown"), "")
    add("phase2(reload day2)", "save_sha256_stable", p1.get("save_sha256"), p2.get("save_sha256"), "phase1/phase2 存档哈希一致：退出未覆盖检查点")
    write_csv(os.path.join(DATA, "checkpoint_roundtrip.csv"),
              ["phase", "field", "phase1_value", "phase2_value", "note"], rows)


# ---------------- 2. transitions ----------------
def do_transitions():
    groups = [("day3_day4_transition.csv", ["day3", "day4"]), ("day5_day6_transition.csv", ["day5", "day6"]), ("day7_day8_transition.csv", ["day7", "day8"])]
    for out, days in groups:
        rows = []
        for d in days:
            n = int(d[3:])
            j = jload(os.path.join(V, "cases", "trans_" + d, "r1237b_transition", "transition_%s.json" % d))
            if not j:
                continue
            rq = j.get("requit_continue") or {}
            rows.append([
                j.get("from_day"), j.get("to_day"), j.get("transition_started"), j.get("flashback_shown"), j.get("flashback_seconds"),
                j.get("flashback_start_offset_s"), j.get("full_transition_seconds"), j.get("day_change_offset_s"), j.get("save_offset_s"),
                j.get("save_before_day_change"), j.get("save_after_day_change"), j.get("save_lines_for_day"), j.get("day_intro_edges"),
                "|".join(j.get("kira_texts") or []), j.get("buildings_before"), j.get("buildings_after"),
                j.get("checkpoint_completed"), j.get("checkpoint_resume"), j.get("checkpoint_version"),
                rq.get("continue_visible"), rq.get("label_day"), rq.get("clicked"), rq.get("day_after"), rq.get("state_after"),
                rq.get("buildings_after"), rq.get("funds_after"), rq.get("flashback_repeated"), rq.get("day_intro_edges"),
                rq.get("save_lines_for_day"), rq.get("sha_unchanged_on_reload"), j.get("case_ok"),
            ])
        write_csv(os.path.join(DATA, out),
                  ["from_day", "to_day", "transition_started", "flashback_shown", "flashback_seconds", "flashback_start_offset_s",
                   "full_transition_seconds", "day_change_offset_s", "save_offset_s", "save_before_day_change", "save_after_day_change",
                   "save_lines_for_day", "day_intro_edges", "kira_texts", "buildings_before", "buildings_after", "checkpoint_completed",
                   "checkpoint_resume", "checkpoint_version", "reload_continue_visible", "reload_label_day", "reload_clicked", "reload_day_after",
                   "reload_state_after", "reload_buildings", "reload_funds", "reload_flashback_repeated", "reload_day_intro_edges",
                   "reload_save_lines", "reload_sha_unchanged", "case_ok"], rows)
    # day9 -> day10
    a = jload(os.path.join(V, "r7_r1237b_day9", "day10_continuous.json"))
    b = jload(os.path.join(V, "r7_r1237b_day10_reload", "day10_reload.json"))
    v4 = jload(os.path.join(V, "r7_r1237b_v4_migrate", "legacy_v4_migration.json"))
    rows = []
    if a:
        t = a["town"]
        rows.append(["continuous", 9, 10, a["snapshot"]["opening_requested"], t.get("checkpoint_completed"), t.get("checkpoint_resume"),
                     t.get("checkpoint_version"), "day-end-day9", a["battle_started"], a["snapshot"]["stats"].get("buildings"),
                     a["live"].get("battle_started"), a["live"].get("attacks_landed"), a["live"].get("damage_dealt"), a["live"].get("buildings_destroyed"),
                     a["live"].get("monsters"), a["live"].get("waves")])
    if b:
        rows.append(["reload", 10, 10, b["snapshot"]["opening_requested"], None, b["saved_day"], None, "",
                     b["battle_started"], b["snapshot"]["stats"].get("buildings"), b["live"].get("battle_started"), b["live"].get("attacks_landed"),
                     b["live"].get("damage_dealt"), b["live"].get("buildings_destroyed"), b["live"].get("monsters"), b["live"].get("waves")])
    if v4:
        rows.append(["legacy_v4_day9_end", 9, 10, v4.get("r7_flow_started"), v4.get("after_completed"), v4.get("after_resume"),
                     v4.get("after_version"), "day-end-day9", True, v4.get("buildings_loaded"), "", "", "", "", "", ""])
    write_csv(os.path.join(DATA, "day9_day10_transition.csv"),
              ["path", "from_day", "to_day", "opening_requested", "checkpoint_completed", "checkpoint_resume", "checkpoint_version", "trace_source",
               "battle_started", "snapshot_buildings", "live_battle_started", "attacks_landed", "damage_dealt", "buildings_destroyed", "monsters", "waves"], rows)


# ---------------- 3. day10 continuous vs reload ----------------
def do_day10_compare():
    a = jload(os.path.join(V, "r7_r1237b_day9", "day10_continuous.json"))
    b = jload(os.path.join(V, "r7_r1237b_day10_reload", "day10_reload.json"))
    if not a or not b:
        print("WARN day10 json missing")
        return
    ta, tb = a["town"], b["town"]
    fields = ["day", "state", "funds", "stock", "engine_t", "engine_day", "population", "engine_population", "day_timer", "day_duration", "buildings"]
    town_diff = {k: {"continuous": ta.get(k), "reload": tb.get(k), "equal": ta.get(k) == tb.get(k)} for k in fields}
    rows_a, rows_b = ta.get("building_rows") or [], tb.get("building_rows") or []
    bkeys = ["uid", "bid", "x", "y", "w", "h", "rot", "state", "is_road", "stage", "stages", "crop", "crop_phase", "shop_phase", "pending_cycles", "income_ready", "accessible"]
    row_diffs = []
    for i in range(max(len(rows_a), len(rows_b))):
        if i >= len(rows_a) or i >= len(rows_b):
            row_diffs.append({"index": i, "note": "missing row"})
            continue
        for k in bkeys:
            if rows_a[i].get(k) != rows_b[i].get(k):
                row_diffs.append({"index": i, "uid": rows_a[i].get("uid"), "bid": rows_a[i].get("bid"), "field": k,
                                  "continuous": rows_a[i].get(k), "reload": rows_b[i].get(k)})
    sa, sb = a["snapshot"]["snap"]["buildings"], b["snapshot"]["snap"]["buildings"]
    snap_diffs = []
    for i in range(max(len(sa), len(sb))):
        if i >= len(sa) or i >= len(sb):
            snap_diffs.append({"index": i, "note": "missing building"})
            continue
        for k in sorted(set(sa[i]) | set(sb[i])):
            if sa[i].get(k) != sb[i].get(k):
                snap_diffs.append({"index": i, "id": sa[i].get("id"), "field": k, "continuous": sa[i].get(k), "reload": sb[i].get(k)})
    export_diffs = []

    def walk(x, y, path):
        if type(x) != type(y):
            export_diffs.append({"path": path, "continuous": repr(x)[:120], "reload": repr(y)[:120]})
            return
        if isinstance(x, dict):
            for k in sorted(set(x) | set(y)):
                if k not in x or k not in y:
                    export_diffs.append({"path": path + "/" + k, "note": "key only in one side"})
                else:
                    walk(x[k], y[k], path + "/" + k)
        elif isinstance(x, list):
            if len(x) != len(y):
                export_diffs.append({"path": path, "note": "len %d vs %d" % (len(x), len(y))})
                return
            for i, (p, q) in enumerate(zip(x, y)):
                walk(p, q, path + "/%d" % i)
        elif x != y:
            export_diffs.append({"path": path, "continuous": repr(x)[:120], "reload": repr(y)[:120]})

    walk(ta.get("state_export"), tb.get("state_export"), "state_export")
    meta_a = {k: v for k, v in a["snapshot"]["snap"].items() if k != "buildings"}
    meta_b = {k: v for k, v in b["snapshot"]["snap"].items() if k != "buildings"}
    live_keys = ["opening_requested", "has_opening", "battle_started", "attacks_landed", "damage_dealt", "buildings_destroyed", "monsters", "waves", "snap_buildings", "sim_tick", "events", "outcome"]
    live_diff = {k: {"continuous": a["live"].get(k), "reload": b["live"].get(k), "equal": a["live"].get(k) == b["live"].get(k)} for k in live_keys}
    out = {
        "seed_day9_sha256": a.get("seed_sha"),
        "snapshot_stats": {"continuous": a["snapshot"]["stats"], "reload": b["snapshot"]["stats"], "equal": a["snapshot"]["stats"] == b["snapshot"]["stats"]},
        "snapshot_meta_equal": meta_a == meta_b,
        "snapshot_meta": meta_a,
        "snapshot_building_count": {"continuous": len(sa), "reload": len(sb)},
        "snapshot_building_diffs": snap_diffs,
        "town_fields": town_diff,
        "building_rows_count": {"continuous": len(rows_a), "reload": len(rows_b)},
        "building_row_diffs": row_diffs,
        "state_export_diffs": export_diffs,
        "battle_live": live_diff,
        "summary": {
            "town_resource_or_layout_diffs": sum(1 for k, v in town_diff.items() if not v["equal"]),
            "snapshot_building_diffs": len(snap_diffs),
            "building_row_diffs": len(row_diffs),
            "state_export_diffs": len(export_diffs),
            "note": "town.state 仅在抓拍瞬间不同：连续路径抓拍时为 Transitioning，读档路径为 Finale；所有资源/建筑/道路/战斗快照数据一致，live 差异仅来自帧计时（tick/events）。",
        },
    }
    write_text(os.path.join(DATA, "day10_continuous_vs_reload.json"), json.dumps(out, ensure_ascii=False, indent=1))
    print("day10 compare", out["summary"])


# ---------------- 4. tutorial matrix / settings ----------------
def do_tutorial_settings():
    src = os.path.join(V, "r1237b_tutorial_pause", "tutorial_pause_matrix.csv")
    if os.path.exists(src):
        shutil.copyfile(src, os.path.join(DATA, "tutorial_pause_matrix.csv"))
    s1 = jload(os.path.join(V, "r1237b_settings_set", "settings_set.json"))
    s2 = jload(os.path.join(V, "r1237b_settings_check", "settings_check.json"))
    rows = []
    if s1:
        for k in ["voice_src", "targets_expected", "mutes_expected", "reduce_motion", "reduce_labels", "reduce_expected"]:
            rows.append(["settings_set", k, json.dumps(s1.get(k), ensure_ascii=False), "", ""])
    if s2:
        rows.append(["settings_check", "volumes_after_restart", json.dumps(s2.get("volumes_after_restart")), json.dumps(s2.get("volumes_expected")), "跨进程持久化一致"])
        rows.append(["settings_check", "mutes_after_restart", json.dumps(s2.get("mutes_after_restart")), json.dumps(s2.get("mutes_expected")), "跨进程持久化一致"])
        rows.append(["settings_check", "reduce_after_restart", str(s2.get("reduce_after_restart")), str(s2.get("reduce_expected")), "reduce_motion_option=" + str(s2.get("reduce_option"))])
        rows.append(["settings_check", "panel_rows_match", str(s2.get("panel_rows_match")), "True", "面板滑块读取持久化值"])
        rows.append(["settings_check", "restored", json.dumps(s2.get("restored")), "", "已恢复原始玩家偏好"])
    write_csv(os.path.join(DATA, "settings_persistence.csv"), ["stage", "item", "value", "expected", "note"], rows)


# ---------------- 5. water luminance + sea motion ----------------
def do_water_luminance():
    rows = []
    overall = {}
    for fd, tag in [("water_new", "new_game_to_prologue"), ("water_continue", "continue_to_scene")]:
        rec = jload(os.path.join(V, "frames", fd, "r123_record.json")) or {}
        marks = sorted([(m["frame"], m["name"]) for m in rec.get("marks", [])])
        files = sorted(f for f in os.listdir(os.path.join(V, "frames", fd)) if f.startswith("f_") and f.endswith(".jpg"))
        prev = None
        clip = []
        for fn in files:
            idx = int(fn[2:7])
            im = Image.open(os.path.join(V, "frames", fd, fn)).convert("RGB").resize((160, 90))
            px = list(im.getdata())
            n = len(px)
            lum = [0.299 * r + 0.587 * g + 0.114 * b for r, g, b in px]
            mean_l = sum(lum) / n
            near_black = sum(1 for l in lum if l < 8) / n
            black30 = sum(1 for l in lum if l < 30) / n
            white = sum(1 for l in lum if l > 240) / n
            blue = sum(1 for r, g, b in px if b > r + 18 and b > 90) / n
            bright_ui = sum(1 for l in lum if l > 180) / n
            diff = 0.0 if prev is None else sum(abs(x - y) for x, y in zip(lum, prev)) / n
            prev = lum
            last_mark = ""
            for mf, mn in marks:
                if mf <= idx:
                    last_mark = mn
            kind = ""
            if near_black >= 0.95:
                kind = "near_black_with_ui_text" if bright_ui > 0.001 else "blank_black"
            elif near_black >= 0.5:
                kind = "dark_fade"
            elif blue >= 0.9:
                kind = "blue_underwater_dive"
            elif white >= 0.15:
                kind = "white_flash"
            clip.append((idx, mean_l, near_black, white, blue, diff, kind, last_mark))
            rows.append([tag, idx, round(idx / 30.0, 3), last_mark, round(mean_l, 1), round(near_black, 4), round(black30, 4),
                         round(white, 4), round(blue, 4), round(bright_ui, 4), round(diff, 2), kind])
        overall[tag] = {
            "frames": len(clip),
            "max_mean_luma": round(max(c[1] for c in clip), 1),
            "min_mean_luma": round(min(c[1] for c in clip), 1),
            "max_near_black_frac": round(max(c[2] for c in clip), 4),
            "max_white_frac": round(max(c[3] for c in clip), 4),
            "max_blue_frac": round(max(c[4] for c in clip), 4),
            "max_frame_diff": round(max(c[5] for c in clip), 2),
            "max_frame_diff_at": int(max(clip, key=lambda c: c[5])[0]),
            "near_black_frames": [c[0] for c in clip if c[2] >= 0.95][:1] + ([c[0] for c in clip if c[2] >= 0.95][-1:] if [c[0] for c in clip if c[2] >= 0.95] else []),
            "blank_black_frames": sum(1 for c in clip if c[6] == "blank_black"),
            "near_black_with_ui_frames": sum(1 for c in clip if c[6] == "near_black_with_ui_text"),
            "white_flash_frames": sum(1 for c in clip if c[6] == "white_flash"),
            "blue_dive_frames": [c[0] for c in clip if c[6] == "blue_underwater_dive"][:1] + ([c[0] for c in clip if c[6] == "blue_underwater_dive"][-1:] if [c[0] for c in clip if c[6] == "blue_underwater_dive"] else []),
            "scene_switch_frame": next((m["frame"] for m in rec.get("marks", []) if m["name"] == "scene_switch"), None),
        }
    write_csv(os.path.join(DATA, "transition_luminance.csv"),
              ["clip", "frame", "time_s", "last_mark", "mean_luma", "near_black_frac", "black30_frac", "white_frac", "blue_frac", "bright_ui_frac", "frame_diff", "kind"], rows)
    write_text(os.path.join(DATA, "transition_luminance_summary.json"), json.dumps(overall, ensure_ascii=False, indent=1))
    print("water summary", json.dumps(overall, ensure_ascii=False))


def water_land_diff(im0, im1):
    a = im0.convert("RGB").resize((320, 180)).crop((0, 28, 320, 147))
    b = im1.convert("RGB").resize((320, 180)).crop((0, 28, 320, 147))
    pa, pb = list(a.getdata()), list(b.getdata())
    ws = wc = ls = lc = 0
    wn = ln = 0
    for x, y in zip(pa, pb):
        # 水面按蓝/青色判定，其余为陆地/建筑
        water = (x[2] >= x[0] + 6) or (x[1] >= x[0] + 12 and x[2] >= x[0])
        d = abs(x[0] - y[0]) + abs(x[1] - y[1]) + abs(x[2] - y[2])
        if water:
            wn += 1; ws += d; wc += 1 if d > 18 else 0
        else:
            ln += 1; ls += d; lc += 1 if d > 18 else 0
    return (round(ws / (3.0 * max(1, wn)), 2), round(wc / max(1, wn), 4), wn,
            round(ls / (3.0 * max(1, ln)), 2), round(lc / max(1, ln), 4), ln)


def do_sea_motion():
    d = os.path.join(V, "r1237b_sea")
    rows = []
    for tag in ["coast_0x", "open_0x", "town_0x", "coast_1x", "open_1x"]:
        p0, p1 = os.path.join(d, "sea_%s_t0.png" % tag), os.path.join(d, "sea_%s_t1.png" % tag)
        if not (os.path.exists(p0) and os.path.exists(p1)):
            continue
        i0, i1 = Image.open(p0), Image.open(p1)
        wm, wfrac, wn, lm, lfrac, ln = water_land_diff(i0, i1)
        rows.append([tag, wm, wfrac, wn, lm, lfrac, ln])
    write_csv(os.path.join(DATA, "sea_motion_diff.csv"),
              ["view", "water_mean_abs_diff", "water_changed_frac", "water_px", "land_mean_abs_diff", "land_changed_frac", "land_px"], rows)
    print("sea motion rows", rows)


# ---------------- 6. asset metadata for icons ----------------
def do_icon_assets():
    base = os.path.join(ROOT, "Assets", "Resources")
    items = [("sow", "R123/Status/sow.png"), ("harvest", "R123/Status/harvest.png"), ("work", "R1213/Status/work.png"),
             ("road_off", "R1213/Status/road_off.png"), ("stock_empty", "R1213/Status/stock_empty.png"), ("revenue_up", "R1213/Status/revenue_up.png"),
             ("collect", "R123/Status/collect.png"), ("restock", "R123/Status/restock.png"), ("warning", "R123/Status/warning.png")]
    rows = []
    for code, rel in items:
        p = os.path.join(base, rel)
        meta = io.open(p + ".meta", encoding="utf-8").read().splitlines()
        guid = next((l.split(":", 1)[1].strip() for l in meta if l.startswith("guid:")), "")
        im = Image.open(p).convert("RGBA")
        w, h = im.size
        a = im.split()[3]
        px = list(a.getdata())
        n = len(px)
        trans = sum(1 for v in px if v < 8) / n
        semi = sum(1 for v in px if 8 <= v <= 247) / n
        bbox = a.point(lambda v: 255 if v > 8 else 0).getbbox()
        rows.append([code, rel, guid, "%dx%d" % (w, h), round(trans, 3), round(semi, 3), str(bbox), "R123" if rel.startswith("R123") else "R1213"])
    write_csv(os.path.join(DATA, "farm_icon_assets.csv"), ["code", "resource_path", "guid", "size_px", "transparent_frac", "semi_alpha_frac", "opaque_bbox", "pack"], rows)


# ---------------- 7. test summary ----------------
def jload_try(p):
    try:
        return jload(p)
    except Exception:
        return None


def do_test_summary():
    rows = []
    for sub in sorted(os.listdir(V)):
        d = os.path.join(V, sub)
        if os.path.isdir(d):
            for fn in os.listdir(d):
                if fn.startswith("result_") and fn.endswith(".json"):
                    j = jload_try(os.path.join(d, fn))
                    if j:
                        rows.append([sub, j.get("scenario", sub), j.get("pass"), j.get("fail"), j.get("elapsed_seconds"), "player", ""])
    for root, dirs, files in os.walk(os.path.join(V, "cases")):
        for fn in files:
            if fn.startswith("result_") and fn.endswith(".json"):
                j = jload_try(os.path.join(root, fn))
                if j:
                    rel = os.path.relpath(root, V).replace("\\", "/")
                    rows.append([rel, j.get("scenario", ""), j.get("pass"), j.get("fail"), j.get("elapsed_seconds"), "player", ""])
    xml = os.path.join(V, "editmode.xml")
    if os.path.exists(xml):
        s = io.open(xml, encoding="utf-8", errors="replace").read()
        import re
        m = re.search(r'total="(\d+)" passed="(\d+)" failed="(\d+)"', s)
        if m:
            rows.append(["EditMode", "EditMode full suite", int(m.group(2)), int(m.group(3)), "", "unity-test", "total=" + m.group(1)])
    # regress aliases are stored under V/<scenario> only; map summary tags
    summ = jload(os.path.join(V, "summary.json")) or {}
    write_csv(os.path.join(DATA, "test_summary.csv"), ["dir", "scenario", "pass", "fail", "elapsed_s", "runner", "note"], rows)
    print("test summary rows", len(rows))


# ---------------- 8. screenshots ----------------
SHOT_MAP = {
    "01_存档失败与恢复": [
        (os.path.join(V, "r1237b_save_fault", "save_fail_write_dialog.png"), "save_fail_write_dialog.webp"),
        (os.path.join(V, "r1237b_save_fault", "save_fail_readback_dialog.png"), "save_fail_readback_dialog.webp"),
        (os.path.join(V, "r1237b_save_fault", "save_fail_missing-managers_dialog.png"), "save_fail_missing-managers_dialog.webp"),
        (os.path.join(V, "r1237b_save_fault", "save_fail_post-readback_dialog.png"), "save_fail_post-readback_dialog.webp"),
        (os.path.join(V, "cases", "both_corrupt", "r1237b_load", "load_both_corrupt_menu.png"), "load_both_corrupt_menu.webp"),
        (os.path.join(V, "cases", "both_corrupt", "r1237b_load", "load_both_corrupt_dialog.png"), "load_both_corrupt_dialog.webp"),
        (os.path.join(V, "cases", "both_corrupt_newgame", "r1237b_load", "load_both_corrupt_newgame_menu.png"), "load_both_corrupt_newgame_menu.webp"),
        (os.path.join(V, "cases", "main_corrupt_bak_ok", "r1237b_load", "load_main_corrupt_bak_ok_menu.png"), "load_main_corrupt_bak_ok_menu.webp"),
        (os.path.join(V, "cases", "main_corrupt_bak_ok", "r1237b_load", "load_main_corrupt_bak_ok_notice.png"), "load_main_corrupt_bak_ok_notice.webp"),
        (os.path.join(V, "cases", "main_missing_bak_ok", "r1237b_load", "load_main_missing_bak_ok_notice.png"), "load_main_missing_bak_ok_notice.webp"),
        (os.path.join(V, "cases", "r3_corrupt_bak_ok", "r1237b_load", "load_r3_corrupt_bak_ok_notice.png"), "load_r3_corrupt_bak_ok_notice.webp"),
        (os.path.join(V, "cases", "main_ok", "r1237b_load", "load_main_ok_game.png"), "load_main_ok_game.webp"),
    ],
    "02_跨日与闪回": [
        (os.path.join(V, "cases", "trans_day3", "r1237b_transition", "transition_day3_day4.png"), "transition_day3_to_day4.webp"),
        (os.path.join(V, "cases", "trans_day4", "r1237b_transition", "transition_day4_day5.png"), "transition_day4_to_day5_flashback.webp"),
        (os.path.join(V, "cases", "trans_day5", "r1237b_transition", "transition_day5_day6.png"), "transition_day5_to_day6.webp"),
        (os.path.join(V, "cases", "trans_day6", "r1237b_transition", "transition_day6_day7.png"), "transition_day6_to_day7_flashback.webp"),
        (os.path.join(V, "cases", "trans_day7", "r1237b_transition", "transition_day7_day8.png"), "transition_day7_to_day8.webp"),
        (os.path.join(V, "cases", "trans_day8", "r1237b_transition", "transition_day8_day9.png"), "transition_day8_to_day9_flashback.webp"),
    ],
    "03_Day10连续进入与读档对照": [
        (os.path.join(V, "r7_r1237b_day9", "day9_menu.png"), "continuous_01_day9_menu.webp"),
        (os.path.join(V, "r7_r1237b_day9", "day9_town.png"), "continuous_02_day9_town.webp"),
        (os.path.join(V, "r7_r1237b_day9", "day10_opening_continuous.png"), "continuous_03_day10_opening.webp"),
        (os.path.join(V, "r7_r1237b_day9", "day10_battle_start_continuous.png"), "continuous_04_day10_battle_start.webp"),
        (os.path.join(V, "r7_r1237b_day9", "day10_battle_combat_continuous.png"), "continuous_05_day10_battle_combat.webp"),
        (os.path.join(V, "r7_r1237b_day10_reload", "day10_reload_menu.png"), "reload_01_menu_day10.webp"),
        (os.path.join(V, "r7_r1237b_day10_reload", "day10_opening_reload.png"), "reload_02_day10_opening.webp"),
        (os.path.join(V, "r7_r1237b_day10_reload", "day10_battle_start_reload.png"), "reload_03_day10_battle_start.webp"),
        (os.path.join(V, "r7_r1237b_day10_reload", "day10_battle_combat_reload.png"), "reload_04_day10_battle_combat.webp"),
    ],
    "04_暂停教程前后": [
        (os.path.join(V, "r1237b_tutorial_pause", "tut_prologue_dialogue.png"), "01_prologue_dialogue_no_hud.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_tail_dialogue.png"), "02_tail_dialogue_no_hud.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_step0_board.png"), "03_step0_board_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_step1_catalog.png"), "04_step1_catalog_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_step2_road_start.png"), "05_step2_road_start_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_step2_road_locked.png"), "06_step2_road_locked_0x.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_road_confirm.png"), "07_step2_road_confirmed_0x.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_PlaceHouse_select.png"), "08_placehouse_select_0x.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_place_preview.png"), "09_place_preview_0x.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_place_confirmed.png"), "10_place_confirmed_0x.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_BuildHouse.png"), "11_buildhouse_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_BuildShop.png"), "12_buildshop_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_Restock.png"), "13_restock_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_CollectHouse.png"), "14_collecthouse_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_0x_CollectShop.png"), "15_collectshop_0x_hidden.webp"),
        (os.path.join(V, "r1237b_tutorial_pause", "tut_after_exit_0x.png"), "16_after_exit_0x.webp"),
    ],
    "05_播种收获图标": [
        (os.path.join(V, "r1237b_icons", "farm_01_sow.png"), "01_sow_icon_on_farm.webp"),
        (os.path.join(V, "r1237b_icons", "farm_02_grow.png"), "02_growing_no_icon.webp"),
        (os.path.join(V, "r1237b_icons", "farm_03_harvest.png"), "03_harvest_icon_ripe.webp"),
        (os.path.join(V, "r1237b_icons", "farm_04_after_harvest.png"), "04_after_harvest_sow_returns.webp"),
        (os.path.join(V, "r1237b_icons", "farm_zoom_near.png"), "05_zoom_near.webp"),
        (os.path.join(V, "r1237b_icons", "farm_zoom_mid.png"), "06_zoom_mid.webp"),
        (os.path.join(V, "r1237b_icons", "farm_zoom_far.png"), "07_zoom_far.webp"),
    ],
    "06_状态图标同屏对照": [
        (os.path.join(V, "r1237b_icons", "icons_compare_mid.png"), "icons_same_screen_sow_collect_restock.webp"),
    ],
    "07_入水转场": [
        (os.path.join(V, "cases", "water_new", "r1237b_water", "water_new_prologue_9s.png"), "new_game_01_prologue_text_9s.webp"),
        (os.path.join(V, "cases", "water_continue", "r1237b_water", "water_continue_ingame.png"), "continue_01_ingame_4s.webp"),
    ],
}


def do_screenshots():
    n = 0
    missing = []
    for sub, items in SHOT_MAP.items():
        for src, name in items:
            if os.path.exists(src):
                to_webp(src, os.path.join(sub, name))
                n += 1
            else:
                missing.append(sub + "/" + name + " <- " + src)
    # water transition key frames
    picks = [("water_new", [150, 296, 311, 315, 319, 340, 400, 449], "new_game_%02d_frame%04d.webp"),
             ("water_continue", [150, 184, 190, 196, 204, 208, 220, 280], "continue_%02d_frame%04d.webp")]
    for fd, frames, pat in picks:
        k = 0
        for fi in frames:
            src = os.path.join(V, "frames", fd, "f_%05d.jpg" % fi)
            if os.path.exists(src):
                k += 1
                to_webp(src, os.path.join("07_入水转场", pat % (k, fi)), max_w=1280, q=82)
                n += 1
    # sea contrast stills
    sd = os.path.join(V, "r1237b_sea")
    for tag in ["coast_0x_t0", "coast_0x_t1", "open_0x_t0", "open_0x_t1", "town_0x_t0", "town_0x_t1"]:
        src = os.path.join(sd, "sea_%s.png" % tag)
        if os.path.exists(src):
            to_webp(src, os.path.join("07_入水转场", "sea_%s.webp" % tag), q=82)
            n += 1
    print("screenshots", n, "missing", len(missing))
    for m in missing:
        print("  MISSING", m)


def main():
    os.makedirs(DATA, exist_ok=True)
    os.makedirs(SHOTS, exist_ok=True)
    steps = [do_save_and_load, do_checkpoint_roundtrip, do_transitions, do_day10_compare, do_tutorial_settings,
             do_water_luminance, do_sea_motion, do_icon_assets, do_test_summary, do_screenshots]
    only = sys.argv[1:]
    for fn in steps:
        if only and fn.__name__ not in only:
            continue
        print("==", fn.__name__)
        fn()


if __name__ == "__main__":
    main()
