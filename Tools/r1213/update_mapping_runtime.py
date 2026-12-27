# -*- coding: utf-8 -*-
"""Update R1213_day10_asset_mapping.csv with installed SHA-256 and actual runtime resolution results."""
import csv
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CSV = ROOT / "_r1213/out/R1213_day10_asset_mapping.csv"
DAY10 = ROOT / "_r1213/run/day10/r1213_day10.json"
HOUSES = ROOT / "_r1213/run/houses/r1213_houses.json"
R73 = ROOT / "_r1213/audit/r73/R1213_r73_audit.json"


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def main():
    d = json.loads(DAY10.read_text(encoding="utf-8-sig"))
    by_req = {}
    for r in d["matrix"]:
        by_req.setdefault(r["req_id"], []).append(r)
    rows = list(csv.DictReader(CSV.open(encoding="utf-8-sig")))
    fields = list(rows[0].keys())
    for extra in ("new_files_sha256", "runtime_state_results"):
        if extra not in fields:
            fields.append(extra)
    ok_req = 0
    for row in rows:
        req = row["req_id"]
        new_files = row["new_file"].split(";")
        shas = []
        for nf in new_files:
            p = ROOT / nf
            shas.append(sha(p) if p.exists() else "missing")
        row["new_files_sha256"] = ";".join(shas)
        rr = by_req.get(req, [])
        parts = []
        all_ok = len(rr) > 0
        for r in rr:
            parts.append("%s#%s#%s=%s" % (r["rid"], r["dir"], r["state"], "OK:" + Path(r["resource"]).name if r.get("pass") else "FAIL"))
            if not r.get("pass"):
                all_ok = False
        row["runtime_resolve_result"] = ";".join(parts)
        row["runtime_state_results"] = "verified_%d_of_%d" % (sum(1 for r in rr if r.get("pass")), len(rr))
        if all_ok:
            ok_req += 1
        row["integration_status"] = "installed+runtime_verified" if all_ok else "installed+runtime_failed"
    with CSV.open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        w.writerows(rows)
    print("updated", CSV, "req_ok", ok_req, "/", len(rows), "runtime_rows", len(d["matrix"]))

    # R73 mapping rows: original source zip paths -> installed overlay files + audit coverage + runtime door result
    if HOUSES.exists() and R73.exists():
        hj = json.loads(HOUSES.read_text(encoding="utf-8-sig"))
        audit = json.loads(R73.read_text(encoding="utf-8-sig"))
        cases = hj["houses"]["cases"]
        by_key = {}
        for c in cases:
            by_key.setdefault(c["house_key"], []).append(c)
        out = ROOT / "_r1213/out/R1213_r73_house_mapping.csv"
        with out.open("w", newline="", encoding="utf-8-sig") as f:
            w = csv.writer(f)
            w.writerow(["house_key", "idx", "states", "installed_files", "installed_sha256", "old_open_coverage", "new_open_coverage", "runtime_door_cases", "runtime_pass", "notes"])
            for kr in audit["keys"]:
                key = kr["key"]
                idx = kr["idx"]
                files = [ROOT / ("Assets/StreamingAssets/Day10R7/R73/houses/%02d/%s.png" % (idx, st)) for st in ("warn", "hit1", "leak1", "hit2", "leak2", "open")]
                shas = [sha(p) if p.exists() else "missing" for p in files]
                cases_k = by_key.get(key, [])
                notes = "warp04 door moved from roof (0.369167,0.37) to courtyard gate (0.725,0.178333); color_terrace SW socket order canonical" if key == "base_r53_warp04" else ""
                w.writerow([key, idx, "warn;hit1;leak1;hit2;leak2;open", ";".join(str(p.relative_to(ROOT)).replace("\\", "/") for p in files),
                            ";".join(shas), kr.get("old_open_coverage"), kr.get("new_open_coverage"),
                            len(cases_k), sum(1 for c in cases_k if c.get("pass")), notes])
        print("updated", out)


if __name__ == "__main__":
    main()
