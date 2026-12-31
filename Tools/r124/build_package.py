# -*- coding: utf-8 -*-
"""Assemble R12.4 review package from local evidence into docs/r124/pkg."""
import glob, hashlib, io, json, os, shutil, subprocess, sys, xml.etree.ElementTree as ET

ROOT = r"D:\others\TapTapGameJam\11days_r123"
V = os.path.join(ROOT, "_r124verify")
PKG = os.path.join(ROOT, "docs", "r124", "pkg")
DOCS = os.path.join(ROOT, "docs", "r124", "pkg_docs")
ROUTES = ["residence_first", "planting_first", "delayed_claim", "full9_balanced"]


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


def load_json(path):
    raw = rd(path)
    if not raw:
        return None
    try:
        return json.loads(raw)
    except Exception:
        raw = "".join(c if c >= " " or c in "\n\r\t" else " " for c in raw)
        try:
            return json.loads(raw)
        except Exception:
            return None


def load_result(path):
    return load_json(os.path.join(path, "result_%s.json" % os.path.basename(path))) if os.path.isdir(path) else None


def find_result(path):
    fs = glob.glob(os.path.join(path, "result_*.json"))
    return load_json(fs[0]) if fs else None


def fmt_num(v):
    if isinstance(v, float):
        return ("%.4f" % v).rstrip("0").rstrip(".")
    return v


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


def csv_read(path):
    import csv
    if not os.path.exists(path):
        return [], []
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        rows = list(csv.reader(f))
    return (rows[0], rows[1:]) if rows else ([], [])


def check_rows(res):
    out = []
    for c in (res or {}).get("checks", []):
        ok = c.startswith("PASS")
        body = c[5:] if c[:5] in ("PASS ", "FAIL ") else c
        out.append((("PASS" if ok else "FAIL"), body))
    return out


def route_dirs():
    return {r: os.path.join(V, "routes", r, "r123_full9_manual") for r in ROUTES}


def main():
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    for d in ["data", "images", "video"]:
        os.makedirs(os.path.join(PKG, d), exist_ok=True)
    os.makedirs(DOCS, exist_ok=True)
    data = os.path.join(PKG, "data")
    rd_dir = route_dirs()
    reports = {r: load_json(os.path.join(rd_dir[r], "full9_manual_report.json")) for r in ROUTES}
    route_results = {r: find_result(rd_dir[r]) for r in ROUTES}

    # unlocks.csv
    up = os.path.join(ROOT, "docs", "r124", "unlocks.csv")
    if os.path.exists(up):
        shutil.copyfile(up, os.path.join(data, "unlocks.csv"))

    # playthrough.csv: first events per route + summary metrics
    pt_rows = []
    for r in ROUTES:
        rep = reports.get(r)
        if not rep:
            pt_rows.append([r, "MISSING", "", "", "", "", "", "", "", "", "", "", "", ""])
            continue
        fe = rep.get("first_events", {}) or {}
        acts = rep.get("actions") or []
        first_act = fmt_num(acts[0].get("real_start_s", "")) if acts else ""
        last_end = fmt_num(acts[-1].get("real_end_s", "")) if acts else ""
        status = "PASS" if not (route_results.get(r) or {}).get("fail") else "FAIL"
        for ev in ["first_build_complete", "first_rent_collect", "first_harvest", "first_sellout_collect", "first_level_up", "first_new_unlock"]:
            v = fe.get(ev)
            if v:
                pt_rows.append([r, rep.get("claim_mode"), ev, v.get("day"), v.get("sim_t"), v.get("real_s"), v.get("res", ""), fmt_num(v.get("amount", "")), v.get("src_bid", ""), v.get("id", ""), fmt_num(v.get("value", "")), status, first_act, last_end])
            else:
                pt_rows.append([r, rep.get("claim_mode"), ev, "", "", "", "", "", "", "", "", "not_reached", first_act, last_end])
        pt_rows.append([r, rep.get("claim_mode"), "end_state", rep.get("end_day"), "", rep.get("elapsed_s"), "", rep.get("end_funds"), rep.get("end_stock"), rep.get("end_pop"), "commands=%s failed=%s" % (rep.get("ui_commands"), rep.get("failed_commands")), status, first_act, last_end])
    write_csv(os.path.join(data, "playthrough.csv"),
              ["route", "claim_mode", "event", "day", "sim_t", "real_s", "res", "amount_or_funds", "src_bid_or_stock", "id_or_pop", "value_or_commands", "status", "first_action_real_s", "last_action_end_s"], pt_rows)

    # transactions.csv: merge route transactions
    tx_rows = []
    for r in ROUTES:
        p = os.path.join(rd_dir[r], "transactions.csv")
        h, rs = csv_read(p)
        for row in rs:
            tx_rows.append([r] + row)
    if tx_rows:
        write_csv(os.path.join(data, "transactions.csv"), ["route"] + h, tx_rows)

    # decoration.csv: config rule + EditMode cases + media check
    prog = load_json(os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r124_progression.json")) or {}
    dec = prog.get("decoration", {}) if isinstance(prog, dict) else {}
    dec_rows = []
    for k in ("per", "cap", "dist_min", "dist_max"):
        if k in dec:
            dec_rows.append(["config", "decoration." + k, dec[k], "Assets/Resources/EconomyR3/r124_progression.json", "PASS"])
    em_xml = os.path.join(V, "editmode.xml")
    if os.path.exists(em_xml):
        try:
            root = ET.parse(em_xml).getroot()
            for tc in root.iter("test-case"):
                full = tc.attrib.get("fullname", "") or tc.attrib.get("name", "")
                if "R124EngineEditTests" not in full:
                    continue
                if not any(k in full for k in ("Decor", "Near", "Neighbor", "Bonus")):
                    continue
                res = tc.attrib.get("result", "")
                dec_rows.append(["editmode", tc.attrib.get("name", ""), "pass", full, "PASS" if res == "Passed" else "FAIL"])
        except Exception as ex:
            dec_rows.append(["editmode", "parse_error", str(ex), em_xml, "INFO"])
    media = os.path.join(V, "r124_media")
    mres = find_result(media)
    if mres:
        for ok, body in check_rows(mres):
            if "decoration" in body or "bonus" in body:
                dec_rows.append(["device_r124_media", body.split(" | ")[0], body.split(" | ", 1)[1] if " | " in body else "", media, ok])
    write_csv(os.path.join(data, "decoration.csv"), ["source", "case", "value_or_result", "evidence", "status"], dec_rows)

    # save_cases.csv
    sc = os.path.join(V, "r124_save", "r124_save_cases.csv")
    h, rs = csv_read(sc)
    save_rows = []
    for row in rs:
        d = dict(zip(h, row))
        save_rows.append([d.get("case", ""), d.get("ok", ""), d.get("version_expected", ""), d.get("day", ""), d.get("detail", ""), d.get("note", ""), "r124_save"])
    for scen in ["r1237_save1", "r1237_save2", "r1237b_save_fault", "r7_r1237b_v4_migrate", "r1236_play"]:
        p = os.path.join(V, scen)
        res = find_result(p)
        if not res:
            continue
        for ok, body in check_rows(res):
            if scen.startswith("r1237_save") or "save" in body.lower() or "checkpoint" in body.lower() or "旧" in body or "legacy" in body.lower() or scen in ("r1236_play", "r7_r1237b_v4_migrate", "r1237b_save_fault"):
                save_rows.append([scen + ":" + body.split(" | ")[0], ok, "", "", body.split(" | ", 1)[1] if " | " in body else "", "", scen])
    write_csv(os.path.join(data, "save_cases.csv"), ["case", "ok", "version_expected", "day", "detail", "note", "source"], save_rows)

    # tests.csv
    trows = []
    if os.path.exists(em_xml):
        try:
            root = ET.parse(em_xml).getroot()
            tot = int(root.attrib.get("total", "0")); pas = int(root.attrib.get("passed", "0")); fal = int(root.attrib.get("failed", "0"))
            trows.append(["EditMode", "all", pas, fal, "", "Logs/cli/r124_edit_final.xml" if os.path.exists(os.path.join(ROOT, "Logs", "cli", "r124_edit_final.xml")) else em_xml])
        except Exception:
            pass
    pm = os.path.join(V, "playmode.xml")
    if os.path.exists(pm):
        raw = rd(pm)
        try:
            line = raw[raw.rfind("results: ") + 9:].splitlines()[0]
            arr = json.loads(line)
            pas = sum(1 for x in arr if x.get("status") == "Passed")
            fal = sum(1 for x in arr if x.get("status") == "Failed")
            trows.append(["PlayMode", "all", pas, fal, "", pm])
        except Exception:
            pass
    scen_list = [("r124_gate", "r124_gate"), ("r124_save", "r124_save"), ("r124_ui", "r124_ui"), ("r124_media", "r124_media"),
                 ("r123_tutorial_manual", "r123_tutorial_manual"), ("r1237_time", "r1237_time"), ("r1237_residence", "r1237_residence"),
                 ("r1236_click", "r1236_click"), ("r1237_kira", "r1237_kira"), ("r1237_ocean", "r1237_ocean"),
                 ("r1236_blink", "r1236_blink"), ("r1237_save1", "r1237_save1"), ("r1237_save2", "r1237_save2"),
                 ("r1236_icons", "r1236_icons"), ("r1237b_icons", "r1237b_icons"),
                 ("r1237b_save_fault", "r1237b_save_fault"), ("r1236_play", "r1236_play"),
                 ("r7_r1237b_v4_migrate", "r7_r1237b_v4_migrate")]
    for name, rel in scen_list:
        res = find_result(os.path.join(V, rel))
        if res:
            trows.append([name, "player_scenario", res.get("pass"), res.get("fail"), res.get("elapsed_seconds"), os.path.join(V, rel)])
    for r in ROUTES:
        res = route_results.get(r)
        if res:
            trows.append(["full9_" + r, "player_scenario", res.get("pass"), res.get("fail"), res.get("elapsed_seconds"), rd_dir[r]])
    write_csv(os.path.join(data, "tests.csv"), ["suite", "kind", "pass", "fail", "elapsed_seconds", "evidence"], trows)

    # media
    subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "r124", "make_media.py"), "--verify", V, "--out", PKG], check=True)

    # docs
    for f in sorted(glob.glob(os.path.join(DOCS, "*.md"))):
        shutil.copyfile(f, os.path.join(PKG, os.path.basename(f)))

    # SHA256SUMS (excluding itself)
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
    total = sum(x[1] for x in files)
    print(json.dumps({"pkg": PKG, "files": len(files) + 1, "bytes": total + os.path.getsize(os.path.join(PKG, "SHA256SUMS.txt")),
                      "missing_routes": [r for r in ROUTES if not reports.get(r)]}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
