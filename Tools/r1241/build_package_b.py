# -*- coding: utf-8 -*-
"""Assemble R12.4.1-B review package into docs/r1241b/pkg."""
import csv, glob, hashlib, io, json, os, re, shutil, subprocess, sys, xml.etree.ElementTree as ET

ROOT = r"D:\others\TapTapGameJam\11days_r123"
FIN = os.path.join(ROOT, "_r1241verify", "final_r1241b")
OLDFIN = os.path.join(ROOT, "_r1241verify", "final")
PKG = os.path.join(ROOT, "docs", "r1241b", "pkg")
DOCS = os.path.join(ROOT, "docs", "r1241b", "pkg_docs")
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


def parse_status(path):
    s = rd(path)
    out = {"total": 0, "passed": 0, "failed": 0, "skipped": 0, "failed_names": [], "results": {}}
    for line in s.splitlines():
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
                out["results"] = {r.get("fullName"): r.get("status") for r in arr}
                for r in arr:
                    if r.get("status") != "Passed":
                        out["failed_names"].append(r.get("fullName", ""))
            except Exception:
                pass
    return out


def parse_baseline_xml(path):
    out = {"total": 0, "passed": 0, "failed": 0, "names": []}
    if not os.path.exists(path):
        return out
    root = ET.parse(path).getroot()
    out["total"] = int(root.attrib.get("total", 0))
    out["passed"] = int(root.attrib.get("passed", 0))
    out["failed"] = int(root.attrib.get("failed", 0))
    for tc in root.iter("test-case"):
        out["names"].append(tc.attrib.get("fullname") or tc.attrib.get("name") or "")
    return out


def main():
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    for d in ["data", "images", "video"]:
        os.makedirs(os.path.join(PKG, d), exist_ok=True)
    data = os.path.join(PKG, "data")
    for f in sorted(glob.glob(os.path.join(DOCS, "*.md"))):
        shutil.copyfile(f, os.path.join(PKG, os.path.basename(f)))
    shutil.copyfile(os.path.join(ROOT, "docs", "r1241b", "data", "failure_map.csv"), os.path.join(data, "failure_map.csv"))
    p_csv = os.path.join(FIN, "seams", "r123_seams", "seams_placements.csv")
    if os.path.exists(p_csv):
        shutil.copyfile(p_csv, os.path.join(data, "placements.csv"))

    trows = []
    diff = {}
    for label, curf, basef in (("EditMode", "r1241b_editmode2.txt", "editmode.xml"),
                               ("PlayMode", "r1241b_playmode2.txt", "playmode.xml")):
        cur = parse_status(os.path.join(ROOT, "_r1241verify", curf))
        base = parse_baseline_xml(os.path.join(OLDFIN, basef))
        cur_names = set(cur["results"].keys())
        base_names = set(base["names"])
        added = sorted(cur_names - base_names)
        removed = sorted(base_names - cur_names)
        diff[label] = {"baseline": [base["passed"], base["failed"], base["total"]],
                       "current": [cur["passed"], cur["failed"], cur["total"]],
                       "added": added, "removed": removed}
        trows.append([label, "unity_test", cur["passed"], cur["failed"], "", "_r1241verify/" + curf,
                      ";".join(cur["failed_names"][:20]), "unity test runner",
                      "baseline=%d/%d total=%d; added=%d; removed=%d" % (base["passed"], base["total"] - base["failed"], base["total"], len(added), len(removed))])
    io.open(os.path.join(ROOT, "_r1241verify", "final_r1241b_test_diff.json"), "w", encoding="utf-8").write(
        json.dumps(diff, ensure_ascii=False, indent=1))

    old_res = {}
    h, rs = read_csv(os.path.join(OLDFIN, "final_results.csv"))
    for row in rs:
        d = dict(zip(h, row))
        old_res[(d.get("tag", ""), d.get("scenario", ""))] = d
    def input_kind(tag, scen):
        if scen == "r123_seams":
            return "direct engine setup (MigrateLegacyProgression + Place) + direct visual/coverage checks"
        if scen == "r1237b_tutorial_pause":
            return "UI injection (tutorial drops/builds/restores) + direct probes"
        if scen in ("r1241_transition", "r1241_skip", "r1236_blink", "r1237b_settings_set", "r1237b_settings_check"):
            return "script-driven flow / UI click injection"
        if scen in ("r1241_labels", "r1241_settings", "r1241_speed", "r1236_click", "r123_tutorial_manual", "r1241_placement", "r1241_construction", "r1241_demolish", "r1236_icons", "r1237b_icons", "r1237_settings", "r1237_residence", "r1236_play", "r123_full9_manual", "r124_media"):
            return "UI click/touch injection (isolated desktop; not real OS mouse)"
        return "script-driven with UI injection/checks"

    h, rs = read_csv(os.path.join(FIN, "final_results.csv"))
    for row in rs:
        d = dict(zip(h, row))
        ob = old_res.get((d.get("tag", ""), d.get("scenario", "")))
        trows.append([d.get("tag", ""), d.get("scenario", ""), d.get("pass", ""), d.get("fail", ""), d.get("seconds", ""),
                      "_r1241verify/final_r1241b/%s/%s" % (d.get("tag", ""), d.get("scenario", "")), d.get("fails", ""),
                      input_kind(d.get("tag", ""), d.get("scenario", "")),
                      "baseline=%s/%s" % (ob.get("pass", "?") if ob else "?", ob.get("fail", "?") if ob else "?")])
    write_csv(os.path.join(data, "tests.csv"),
              ["suite", "kind", "pass", "fail", "elapsed_seconds", "evidence", "failed_checks", "input_kind", "note"], trows)

    # save hashes
    srows = []
    for nm, rel, want in (("real_savegame", "savegame.json", REAL_HASH), ("real_savegame_bak", "savegame.json.bak", REAL_BAK_HASH)):
        p = os.path.join(REAL_SAVE, rel)
        if os.path.exists(p):
            h = sha(p)
            srows.append([nm, rel, h, os.path.getsize(p), "unchanged" if h == want else "MISMATCH"])
    for b, ds, fs in os.walk(os.path.join(FIN)):
        if os.sep + "saves" + os.sep not in b + os.sep:
            continue
        for f in sorted(fs):
            if f.startswith("savegame") and f.endswith(".json"):
                p = os.path.join(b, f)
                srows.append(["scenario_" + os.path.relpath(p, FIN).replace(os.sep, "/"), os.path.basename(f), sha(p), os.path.getsize(p), "isolated -savedir"])
    write_csv(os.path.join(data, "save_hashes.csv"), ["case", "file", "sha256", "bytes", "note"], srows)

    subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "r1241", "make_media_b.py"),
                    "--fin", FIN, "--old", OLDFIN, "--out", PKG], check=True)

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
    print(json.dumps({"pkg": PKG, "files": len(files) + 1, "bytes": total, "diff": diff}, ensure_ascii=False))


if __name__ == "__main__":
    main()
