# -*- coding: utf-8 -*-
"""Assemble R12.4.1 review package into docs/r1241/pkg."""
import csv, glob, hashlib, io, json, os, re, shutil, subprocess, sys, xml.etree.ElementTree as ET

ROOT = r"D:\others\TapTapGameJam\11days_r123"
FIN = os.path.join(ROOT, "_r1241verify", "final")
PKG = os.path.join(ROOT, "docs", "r1241", "pkg")
DOCS = os.path.join(ROOT, "docs", "r1241", "pkg_docs")
REAL_SAVE = r"C:\Users\26494\AppData\LocalLow\玉振翼工作室\第十一日"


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


def scen(tag, scenario):
    return os.path.join(FIN, tag, scenario)


def find_result(tag, scenario):
    d = scen(tag, scenario)
    fs = glob.glob(os.path.join(d, "result_*.json"))
    return load_json(fs[0]) if fs else None


def marks_of(tag, scenario, sub):
    j = load_json(os.path.join(scen(tag, scenario), sub, "r123_record.json"))
    return j, {m["name"]: m for m in (j or {}).get("marks", [])}


def parse_nunit(path):
    out = {"total": 0, "passed": 0, "failed": 0, "skipped": 0, "failed_names": []}
    if not os.path.exists(path):
        return out
    s = rd(path)
    m = re.search(r'<test-run[^>]*total="(\d+)"[^>]*passed="(\d+)"[^>]*failed="(\d+)"[^>]*skipped="(\d+)"', s)
    if m:
        out["total"], out["passed"], out["failed"], out["skipped"] = [int(x) for x in m.groups()]
    try:
        root = ET.fromstring(s)
        for tc in root.iter("test-case"):
            if tc.attrib.get("result") == "Failed":
                out["failed_names"].append(tc.attrib.get("fullname") or tc.attrib.get("name") or "")
    except Exception:
        for nm in re.findall(r"<test-case[^>]*result=\"Failed\"[^>]*fullname=\"([^\"]+)\"", s):
            out["failed_names"].append(nm)
    return out


def parse_playmode_json(path):
    out = {"total": 0, "passed": 0, "failed": 0, "skipped": 0, "failed_names": []}
    if not os.path.exists(path):
        return out
    raw = rd(path)
    if raw.lstrip().startswith("<?xml") or "<test-run" in raw[:2000]:
        try:
            root = ET.fromstring(raw)
            out["total"] = int(root.attrib.get("total", "0"))
            out["passed"] = int(root.attrib.get("passed", "0"))
            out["failed"] = int(root.attrib.get("failed", "0"))
            out["skipped"] = int(root.attrib.get("skipped", "0")) + int(root.attrib.get("inconclusive", "0"))
            for tc in root.iter("test-case"):
                if tc.attrib.get("result") == "Failed":
                    out["failed_names"].append(tc.attrib.get("fullname") or tc.attrib.get("name") or "")
            return out
        except Exception:
            pass
    j = raw.rfind("results: ")
    if j >= 0:
        try:
            arr = json.loads(raw[j + 9:].splitlines()[0])
            for x in arr:
                st = x.get("status")
                if st == "Passed":
                    out["passed"] += 1
                elif st == "Failed":
                    out["failed"] += 1
                else:
                    out["skipped"] += 1
            out["total"] = len(arr)
        except Exception:
            pass
    return out


def main():
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    for d in ["data", "images", "video"]:
        os.makedirs(os.path.join(PKG, d), exist_ok=True)
    data = os.path.join(PKG, "data")

    # docs
    for f in sorted(glob.glob(os.path.join(DOCS, "*.md"))):
        shutil.copyfile(f, os.path.join(PKG, os.path.basename(f)))

    # ---- tests.csv
    trows = []
    em = parse_nunit(os.path.join(FIN, "editmode.xml"))
    if em["total"]:
        trows.append(["EditMode", "unity_test", em["passed"], em["failed"], "", "_r1241verify/final/editmode.xml", ";".join(em["failed_names"][:20])])
    pm = parse_playmode_json(os.path.join(FIN, "playmode.xml"))
    if pm["total"]:
        trows.append(["PlayMode", "unity_test", pm["passed"], pm["failed"], "", "_r1241verify/final/playmode.xml", ";".join(pm["failed_names"][:20])])
    fr_rows = []
    res_path = os.path.join(FIN, "final_results.csv")
    h, rs = read_csv(res_path)
    for row in rs:
        d = dict(zip(h, row))
        trows.append([d.get("tag", ""), d.get("scenario", ""), d.get("pass", ""), d.get("fail", ""), d.get("seconds", ""),
                      "_r1241verify/final/%s/%s" % (d.get("tag", ""), d.get("scenario", "")), d.get("fails", "")])
        fr_rows.append([d.get("tag", ""), d.get("scenario", ""), d.get("pass", ""), d.get("fail", ""), d.get("seconds", ""), d.get("extra", ""), d.get("fails", "")])
    write_csv(os.path.join(data, "tests.csv"), ["suite", "kind", "pass", "fail", "elapsed_seconds", "evidence", "failed_checks"], trows)
    write_csv(os.path.join(FIN, "final_results_export.csv"), ["tag", "scenario", "pass", "fail", "seconds", "extra", "fails"], fr_rows)

    # ---- frames.csv
    frows = []

    def add(group, case, event, value, evidence):
        frows.append([group, case, event, value, evidence])

    for mode, tag in (("new", "t_new"), ("continue", "t_cont")):
        j, mk = marks_of(tag, "r1241_transition", "frames_transition")
        if not j:
            sub = "frames_transition_" + mode
            j, mk = marks_of(tag, "r1241_transition", sub)
            ev = "_r1241verify/final/%s/r1241_transition/%s/r123_record.json" % (tag, sub)
        else:
            ev = "_r1241verify/final/%s/r1241_transition/frames_transition/r123_record.json" % tag
        if j:
            add("transition", mode, "frames", "%s total, %.3fs, actual_fps=%.1f" % (j.get("frames"), j.get("seconds", 0), j.get("actual_fps", 0)), ev)
            for nm in ("menu_idle", "clicked", "distort_mid", "scene_switch", "target_ready", "reveal", "done"):
                if nm in mk:
                    add("transition", mode, nm, "frame=%d t=%.2fs" % (mk[nm]["frame"], mk[nm]["rel_s"]), ev)
    for mode in ("cold", "mid", "natural"):
        tag = "skip_" + mode
        j, mk = marks_of(tag, "r1241_skip", "frames_skip_" + mode)
        ev = "_r1241verify/final/%s/r1241_skip/frames_skip_%s/r123_record.json" % (tag, mode)
        if j:
            add("skip", mode, "frames", "%s total, %.3fs, actual_fps=%.1f" % (j.get("frames"), j.get("seconds", 0), j.get("actual_fps", 0)), ev)
            for nm in ("monitor_start", "skip_request", "sample_scene", "sample_covered", "sample_reveal", "tutorial_start", "done"):
                if nm in mk:
                    add("skip", mode, nm, "frame=%d t=%.2fs" % (mk[nm]["frame"], mk[nm]["rel_s"]), ev)
        ch, cr = read_csv(os.path.join(scen(tag, "r1241_skip"), "skip_frames_%s.csv" % mode))
        if cr:
            idx = {k: i for i, k in enumerate(ch)}
            veil_frames = [r for r in cr if r[idx["veil_active"]] == "1"]
            covered = [r for r in cr if r[idx["veil_active"]] == "1" and float(r[idx["veil_progress"]]) >= 0.999]
            first_scene = next((r for r in cr if r[idx["scene"]] == "SampleScene"), None)
            first_ready = next((r for r in cr if r[idx["sample_ready"]] == "1"), None)
            first_tut = next((r for r in cr if r[idx["obj"]] != ""), None)
            ev2 = "_r1241verify/final/%s/r1241_skip/skip_frames_%s.csv" % (tag, mode)
            if veil_frames:
                add("skip", mode, "veil_full_window", "frame %s..%s (t=%s..%s), n=%d" % (covered[0][idx["frame"]] if covered else "-", covered[-1][idx["frame"]] if covered else "-",
                                                                              covered[0][idx["time"]] if covered else "-", covered[-1][idx["time"]] if covered else "-", len(covered)), ev2)
            if first_scene:
                add("skip", mode, "first_scene_frame", "frame=%s t=%s scene=%s island_sprite=%s island_applied=%s veil=%s" % (
                    first_scene[idx["frame"]], first_scene[idx["time"]], first_scene[idx["scene"]], first_scene[idx["island_sprite"]], first_scene[idx["island_applied"]], first_scene[idx["veil_progress"]]), ev2)
            if first_ready:
                add("skip", mode, "first_sample_ready", "frame=%s t=%s" % (first_ready[idx["frame"]], first_ready[idx["time"]]), ev2)
            if first_tut:
                add("skip", mode, "tutorial_first_frame", "frame=%s t=%s obj=%s" % (first_tut[idx["frame"]], first_tut[idx["time"]], first_tut[idx["obj"]][:40]), ev2)
    for mode, tag in (("idle", "blink_idle"), ("rapid", "blink_rapid"), ("normal", "blink_normal")):
        p = os.path.join(scen(tag, "r1236_blink"), "blink_frames_%s.csv" % mode)
        hdr, rr = read_csv(p)
        if rr:
            idx = {k: i for i, k in enumerate(hdr)}
            first = next((r for r in rr if r[idx["blink_stage"]] != "0"), None)
            seq = ""
            last_stage = "0"
            stage_frames = {}
            for r in rr:
                st = r[idx["blink_stage"]]
                if st != "0":
                    stage_frames[st] = stage_frames.get(st, 0) + 1
                if st != last_stage and st != "0":
                    seq += st
                last_stage = st
            ev = "_r1241verify/final/%s/r1236_blink/blink_frames_%s.csv" % (tag, mode)
            if first:
                add("blink", mode, "first_blink_start", "frame=%s t=%s stage=%s line=%s cg=%s clicks=%s" % (
                    first[idx["frame"]], first[idx["time"]], first[idx["blink_stage"]], first[idx["line"]], first[idx["cg"]], first[idx["clicks"]]), ev)
            add("blink", mode, "stage_sequence", "%s frames_per_stage=%s rows=%d" % (seq, json.dumps(stage_frames), len(rr)), ev)
            res = find_result(tag, "r1236_blink")
            for c in (res or {}).get("checks", []):
                if "first=" in c or "frame order" in c or "dialogue does not reset" in c:
                    add("blink", mode, "check", c[:200], ev)
    hdr, rr = read_csv(os.path.join(scen("construction", "r1241_construction"), "construction_timings.csv"))
    for r in rr:
        d = dict(zip(hdr, r))
        add("construction", d.get("case", ""), "timing", "building=%s plays=%s swap_sim=%s end_sim=%s swap_wall=%s end_wall=%s cover_at_swap=%s dust_layers=%s xp=%s->%s" % (
            d.get("building"), d.get("plays"), d.get("swap_sim"), d.get("end_sim"), d.get("swap_wall"), d.get("end_wall"), d.get("cover_at_swap"), d.get("dust_layers"), d.get("xp_before"), d.get("xp_after")),
            "_r1241verify/final/construction/r1241_construction/construction_timings.csv")
    hdr, rr = read_csv(os.path.join(scen("construction", "r1241_construction"), "construction_frames.csv"))
    if rr:
        idx = {k: i for i, k in enumerate(hdr)}
        first_dust = next((r for r in rr if r[idx["dust_layers"]] != "0" and float(r[idx["dust_layers"]]) > 0), None)
        swap = next((r for r in rr if r[idx["swap_done"]] == "1"), None)
        if first_dust:
            add("construction", "frames", "first_site_frame", "frame=%s sim=%s t=%s phase=%s dust_layers=%s" % (first_dust[idx["frame"]], first_dust[idx["t_sim"]], first_dust[idx["t_real"]], first_dust[idx["phase"]], first_dust[idx["dust_layers"]]), "_r1241verify/final/construction/r1241_construction/construction_frames.csv")
        if swap:
            add("construction", "frames", "swap_frame", "frame=%s sim=%s elapsed=%s remaining=%s cover_alpha=%s" % (swap[idx["frame"]], swap[idx["t_sim"]], swap[idx["elapsed"]], swap[idx["remaining"]], swap[idx["cover_alpha"]]), "_r1241verify/final/construction/r1241_construction/construction_frames.csv")
    hdr, rr = read_csv(os.path.join(scen("placement", "r1241_placement"), "placement_crossday.csv"))
    for r in rr:
        d = dict(zip(hdr, r))
        add("placement", "crossday:" + d.get("phase", ""), "result", "confirm=%s placed=%s funds=%s->%s retry=%s toast=%s" % (
            d.get("confirm_clicked"), d.get("placed"), d.get("funds_before"), d.get("funds_after"), d.get("retry_ok", ""), d.get("toast", "")),
            "_r1241verify/final/placement/r1241_placement/placement_crossday.csv")
    hdr, rr = read_csv(os.path.join(scen("placement", "r1241_placement"), "placement_frames.csv"))
    if rr:
        idx = {k: i for i, k in enumerate(hdr)}
        md = max(abs(float(r[idx["dx"]])) for r in rr if r[idx["dx"]] not in ("", None))
        mdy = max(abs(float(r[idx["dy"]])) for r in rr if r[idx["dy"]] not in ("", None))
        cell_bad = sum(1 for r in rr if r[idx["center_cell"]] != r[idx["preview_cell"]])
        lbl_bad = sum(1 for r in rr if r[idx["label_visible"]] != "0" or r[idx["reason_visible"]] != "0")
        add("placement", "frames", "max_ghost_error_px", "dx=%.2f dy=%.2f rows=%d cell_mismatch=%d label_or_reason_visible=%d" % (md, mdy, len(rr), cell_bad, lbl_bad),
            "_r1241verify/final/placement/r1241_placement/placement_frames.csv")
    for tag, scenario, fname, group in (
        ("plaza", "r1241_plaza", "plaza_cases.csv", "plaza"),
        ("labels", "r1241_labels", "label_cases.csv", "labels"),
        ("demolish", "r1241_demolish", "demolish_cases.csv", "demolish"),
        ("speed", "r1241_speed", "speed_cases.csv", "speed"),
        ("settings", "r1241_settings", "settings_cases.csv", "settings"),
        ("shadows", "r1241_shadows", "shadow_samples.csv", "shadows"),
    ):
        p = os.path.join(scen(tag, scenario), fname)
        hdr, rr = read_csv(p)
        for r in rr[:24]:
            d = dict(zip(hdr, r))
            case = d.get(hdr[0], "") if hdr else ""
            add(group, case, "row", " | ".join("%s=%s" % (k, d[k]) for k in hdr[1:6] if k in d), "_r1241verify/final/%s/%s/%s" % (tag, scenario, fname))
    write_csv(os.path.join(data, "frames.csv"), ["group", "case", "event_or_metric", "value", "evidence"], frows)

    # ---- save_hashes.csv
    srows = []
    for nm, rel in (("real_savegame", "savegame.json"), ("real_savegame_bak", "savegame.json.bak")):
        p = os.path.join(REAL_SAVE, rel)
        if os.path.exists(p):
            st = os.stat(p)
            srows.append([nm, rel, sha(p), st.st_size, "unchanged" if nm in ("real_savegame", "real_savegame_bak") else ""])
    for b, ds, fs in os.walk(os.path.join(FIN)):
        if os.sep + "saves" + os.sep not in b + os.sep:
            continue
        for f in sorted(fs):
            if f.startswith("savegame") and f.endswith(".json"):
                p = os.path.join(b, f)
                srows.append(["scenario_" + os.path.relpath(p, FIN).replace(os.sep, "/"), os.path.basename(p), sha(p), os.path.getsize(p), "isolated -savedir"])
    write_csv(os.path.join(data, "save_hashes.csv"), ["case", "file", "sha256", "bytes", "note"], srows)

    # media
    subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "r1241", "make_media.py"), "--fin", FIN, "--out", PKG], check=True)

    # SHA256SUMS excluding itself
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
    print(json.dumps({"pkg": PKG, "files": len(files) + 1, "bytes": total, "editmode": [em["passed"], em["failed"]], "playmode": [pm["passed"], pm["failed"]]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
