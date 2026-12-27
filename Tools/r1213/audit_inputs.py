import csv, hashlib, json, os, sys
from collections import Counter, defaultdict
from PIL import Image
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
UNP = os.path.join(ROOT, "_r1213", "unpacked")
OUT = os.path.join(ROOT, "_r1213", "work")
os.makedirs(OUT, exist_ok=True)
RULES = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r12_rules.json")


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def stats(p):
    im = Image.open(p)
    arr = np.array(im.convert("RGBA"))
    a = arr[..., 3]
    ys, xs = np.nonzero(a > 0)
    bbox = [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1] if len(xs) else None
    margins = None if bbox is None else [bbox[0], bbox[1], im.width - bbox[2], im.height - bbox[3]]
    return im.width, im.height, im.mode, int(a.min()), int(a.max()), round(float((a > 0).mean()), 4), bbox, margins


rows = []
# Combo maps and assets
rules = json.load(open(RULES, encoding="utf-8"))
rule_by = {c["id"]: c for c in rules["combos"]}
combo_map = list(csv.DictReader(open(os.path.join(UNP, "combo", "map.csv"), encoding="utf-8-sig")))
hashes = defaultdict(list)
for m in combo_map:
    cid = m["id"]
    rc = rule_by.get(cid)
    for size in ("256", "96"):
        p = os.path.join(UNP, "combo", size, cid + ".png")
        exists = os.path.exists(p)
        row = {"group": "combo", "id": cid, "kind": "badge_" + size, "path": os.path.relpath(p, ROOT).replace("\\", "/"), "exists": exists}
        if exists:
            w, h, mode, amin, amax, cov, bbox, margins = stats(p)
            hsh = sha(p)
            hashes[hsh].append(row["path"])
            row.update({"width": w, "height": h, "mode": mode, "alpha_min": amin, "alpha_max": amax, "alpha_coverage": cov,
                        "bbox": json.dumps(bbox), "margins_ltrb": json.dumps(margins), "sha256": hsh})
            problems = []
            if w != int(size) or h != int(size): problems.append("size_mismatch")
            if mode != "RGBA": problems.append("not_rgba")
            if amin != 0 or amax != 255 or cov < 0.25: problems.append("alpha_issue")
            row["verdict"] = "ok" if not problems else "fail"
            row["notes"] = ";".join(problems)
        else:
            row["verdict"] = "missing"; row["notes"] = "file missing"
        if rc is None:
            row["map_vs_rules"] = "id_not_in_rules"
        else:
            gap = []
            if m["name"] != rc["name"]: gap.append("name:" + m["name"] + "!=" + rc["name"])
            if m["members"].split("|") != rc["members"]: gap.append("members_mismatch")
            row["map_csv_name"] = m["name"]; row["map_csv_members"] = m["members"]
            row["rules_name"] = rc["name"]; row["rules_members"] = "|".join(rc["members"])
            row["members_same_set"] = "yes" if set(m["members"].split("|")) == set(rc["members"]) else "no"
            row["map_vs_rules"] = "same" if not gap else ";".join(gap)
        rows.append(row)
for cid, rc in rule_by.items():
    if cid not in {m["id"] for m in combo_map}:
        rows.append({"group": "combo", "id": cid, "kind": "map_entry", "verdict": "missing", "notes": "rules id absent from map.csv"})

# status icons
kt_map = list(csv.DictReader(open(os.path.join(UNP, "kira_town", "map.csv"), encoding="utf-8-sig")))
expected_icons = ["road_off", "stock_empty", "stock_full", "low_visits", "revenue_up", "revenue_down", "ready", "combo", "work"]
for ico in expected_icons:
    for size in ("128", "48"):
        p = os.path.join(UNP, "kira_town", size, ico + ".png")
        exists = os.path.exists(p)
        row = {"group": "status_icon", "id": ico, "kind": "icon_" + size, "path": os.path.relpath(p, ROOT).replace("\\", "/"), "exists": exists}
        if exists:
            w, h, mode, amin, amax, cov, bbox, margins = stats(p)
            hsh = sha(p); hashes[hsh].append(row["path"])
            row.update({"width": w, "height": h, "mode": mode, "alpha_min": amin, "alpha_max": amax, "alpha_coverage": cov,
                        "bbox": json.dumps(bbox), "margins_ltrb": json.dumps(margins), "sha256": hsh})
            problems = []
            if w != int(size) or h != int(size): problems.append("size_mismatch")
            if mode != "RGBA": problems.append("not_rgba")
            if amin != 0 or amax != 255 or cov < 0.15: problems.append("alpha_issue")
            row["verdict"] = "ok" if not problems else "fail"
            row["notes"] = ";".join(problems)
        else:
            row["verdict"] = "missing"; row["notes"] = "file missing"
        row["suggested_use_in_map"] = next((x["建议用途"] for x in kt_map if x["id"] == ico), "")
        rows.append(row)

# Kira poses
for pose in ["Joy", "Think", "Map", "Sleepy"]:
    p = os.path.join(UNP, "kira_town", "Kira", pose + ".png")
    row = {"group": "kira_pose", "id": pose, "kind": "pose", "path": os.path.relpath(p, ROOT).replace("\\", "/"), "exists": os.path.exists(p)}
    if os.path.exists(p):
        w, h, mode, amin, amax, cov, bbox, margins = stats(p)
        hsh = sha(p); hashes[hsh].append(row["path"])
        row.update({"width": w, "height": h, "mode": mode, "alpha_min": amin, "alpha_max": amax, "alpha_coverage": cov,
                    "bbox": json.dumps(bbox), "margins_ltrb": json.dumps(margins), "sha256": hsh})
        problems = []
        if (w, h) != (640, 640): problems.append("size_mismatch")
        if mode != "RGBA": problems.append("not_rgba")
        if amin != 0 or amax != 255 or cov < 0.2: problems.append("alpha_issue")
        if margins is None or margins[3] > 4: problems.append("not_bottom_aligned")
        row["verdict"] = "ok" if not problems else "fail"
        row["notes"] = ";".join(problems)
    else:
        row["verdict"] = "missing"; row["notes"] = "file missing"
    rows.append(row)

# Kira eye frames
man = json.load(open(os.path.join(UNP, "kira_eyes", "manifest.json"), encoding="utf-8"))
frames = man["frames"]
pose_names = ["Joy", "Think", "Map", "Sleepy"]
pairs = {(f["pose"], f["day"]): f for f in frames}
eyeproj = os.path.join(UNP, "kira_eyes")
for pose in pose_names:
    for day in range(1, 10):
        f = pairs.get((pose, day))
        row = {"group": "eye_map", "id": pose + "_D%02d" % day, "kind": "manifest_frame", "path": ""}
        if f is None:
            row.update({"verdict": "missing", "notes": "manifest frame absent"}); rows.append(row); continue
        fp = os.path.join(eyeproj, f["path"])
        base = os.path.join(eyeproj, "Base", pose + ".png")
        part = os.path.join(eyeproj, f["part"]) if f.get("part") else None
        row["path"] = os.path.relpath(fp, ROOT).replace("\\", "/")
        ok = os.path.exists(fp) and os.path.exists(base) and (part is None or os.path.exists(part))
        problems = []
        if not ok:
            problems.append("file_missing")
        else:
            full = np.array(Image.open(fp).convert("RGBA"))
            b = np.array(Image.open(base).convert("RGBA"))
            w, h = b.shape[1], b.shape[0]
            if full.shape[:2] != (h, w): problems.append("size_mismatch")
            recon = b.copy()
            if part:
                pt = np.array(Image.open(part).convert("RGBA"))
                if pt.shape[:2] != (man["height"], man["width"]):
                    problems.append("patch_size_mismatch")
                else:
                    x0, y0 = man["left"], man["top"]
                    reg = recon[y0:y0 + man["height"], x0:x0 + man["width"]]
                    mask = pt[..., 3] > 0
                    reg[mask] = pt[mask]
                    recon[y0:y0 + man["height"], x0:x0 + man["width"]] = reg
            diff = int(np.abs(full.astype(int) - recon.astype(int)).max()) if full.shape == recon.shape else -1
            exact = bool((full == recon).all()) if full.shape == recon.shape else False
            if not exact: problems.append("reconstruct_mismatch")
            if f["pixels"] != int((full != b).any(axis=2).sum() if full.shape == b.shape else -1):
                problems.append("pixels_count_mismatch")
            row.update({
                "width": int(full.shape[1]), "height": int(full.shape[0]), "alpha_min": int(full[..., 3].min()), "alpha_max": int(full[..., 3].max()),
                "sha256": sha(fp), "full_vs_base_changed_px": int((full != b).any(axis=2).sum()), "manifest_pixels": f["pixels"],
                "reconstruct_exact": "yes" if exact else "no", "reconstruct_max_abs_diff": diff,
                "patch_present": "yes" if part else "no", "path_part": f.get("part") or "",
            })
        row["verdict"] = "ok" if not problems else "fail"
        row["notes"] = ";".join(problems)
        rows.append(row)

# duplicate hashes
for row in rows:
    h = row.get("sha256")
    if h and len(hashes[h]) > 1:
        row["duplicate_of"] = ";".join(x for x in hashes[h] if x != row["path"])
    else:
        row["duplicate_of"] = ""

# write CSV with fixed columns
cols = ["group", "id", "kind", "path", "exists", "verdict", "notes", "width", "height", "mode", "alpha_min", "alpha_max",
        "alpha_coverage", "bbox", "margins_ltrb", "sha256", "duplicate_of", "map_vs_rules", "members_same_set", "map_csv_name",
        "rules_name", "rules_members", "map_csv_members", "suggested_use_in_map", "patch_present", "path_part",
        "full_vs_base_changed_px", "manifest_pixels", "reconstruct_exact", "reconstruct_max_abs_diff"]
with open(os.path.join(OUT, "R1213_asset_audit.csv"), "w", newline="", encoding="utf-8-sig") as f:
    w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
    w.writeheader()
    for r in rows: w.writerow(r)

summary = {
    "rows": len(rows),
    "verdicts": dict(Counter(r.get("verdict") for r in rows)),
    "combo_badge": {"expected": 32, "ok": sum(1 for r in rows if r["group"] == "combo" and r.get("kind", "").startswith("badge_") and r["verdict"] == "ok")},
    "status_icons": {"expected": 18, "ok": sum(1 for r in rows if r["group"] == "status_icon" and r["verdict"] == "ok")},
    "kira_poses": {"expected": 4, "ok": sum(1 for r in rows if r["group"] == "kira_pose" and r["verdict"] == "ok")},
    "eye_frames": {"expected": 36, "ok": sum(1 for r in rows if r["group"] == "eye_map" and r["verdict"] == "ok")},
    "combo_map_vs_rules": [{"id": r["id"], "map_vs_rules": r.get("map_vs_rules")} for r in rows if r["group"] == "combo" and r.get("kind") == "badge_256"],
    "duplicates": {k: v for k, v in hashes.items() if len(v) > 1},
}
json.dump(summary, open(os.path.join(OUT, "R1213_asset_audit_summary.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=2)
print(json.dumps(summary, ensure_ascii=False, indent=2))
