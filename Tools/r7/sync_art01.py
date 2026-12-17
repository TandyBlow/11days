# -*- coding: utf-8 -*-
"""Sync Art01.1 fixed-package manifest/contract, verify mappings, optionally copy 737 sprites.

Sources are read-only from the delivered Art01.1 review package; nothing in the lab or
Drive package is modified. Run without flags to refresh the local manifest/provenance
and contract report; pass --assets to also copy the full 340.8 MiB sprite set into
Assets/StreamingAssets/Day10R7/Art01 (needed only when a day10-destruction-v1 producer
actually emits building damage events, e.g. Phase A4).
"""
import argparse
import hashlib
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
DEFAULT_PKG = r"G:\我的云端硬盘\11days-review\Day10_R7_Art01.1_建筑摧毁_20261217_1905"
DEFAULT_LAB_ASSETS = r"D:\others\11days-day10-art-world\assets_destruction"
SOURCE_COMMIT = "82ab7d6776b1853a1640f9cd968bfdbdb8078e7a"
SOURCE_BASELINE = "521a394924140a2448f83f4471d4704c2f0eee11"
EVENT_TYPES = {
    "building_hit", "building_damage_stage", "building_destroyed",
    "building_collapse_end", "ocean_heart_destroyed", "battle_end",
}


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def resolve_rid(state_map, style_id, uid):
    v = state_map.get(style_id)
    if v is None:
        return None
    if isinstance(v, list):
        if not v:
            return None
        return v[uid % len(v)]
    return v


def verify(pkg, assets_root, out_path):
    man_path = os.path.join(pkg, "manifest", "manifest_destruction.json")
    man = json.load(open(man_path, encoding="utf-8"))
    schema = json.load(open(os.path.join(pkg, "events", "day10-destruction-v1.schema.json"), encoding="utf-8"))
    mock = json.load(open(os.path.join(pkg, "events", "mock_events.json"), encoding="utf-8"))
    errors = []
    warnings = []
    c = man.get("counts", {})
    buildings = man.get("buildings", {})
    state_map = man.get("stateMap", {})
    if man.get("schema") != "d10-destruction-manifest-1":
        errors.append("unexpected manifest schema %r" % man.get("schema"))
    if len(buildings) != c.get("buildings") or len(buildings) != 51:
        errors.append("buildings %d vs counts %s" % (len(buildings), c.get("buildings")))
    if len(state_map) != 57:
        errors.append("stateMap entries %d != 57" % len(state_map))
    aliases = [k for k, v in state_map.items() if isinstance(v, list)]
    if len(aliases) != 6 or any(len(state_map[k]) != 3 for k in aliases):
        errors.append("r56 base aliases unexpected: %s" % aliases)
    variants = sum(1 if buildings[r].get("kind") == "heart" else 2 for r in buildings)
    mapped = {resolve_rid(state_map, k, 0) for k in state_map}
    if variants != c.get("variants") or variants != 101:
        errors.append("direction variants %d != counts %s" % (variants, c.get("variants")))
    if mapped != set(buildings):
        errors.append("stateMap resolved rids mismatch: %d vs %d" % (len(mapped), len(buildings)))
    if len(man.get("files", [])) != c.get("files"):
        errors.append("files list %d != counts %s" % (len(man.get("files", [])), c.get("files")))
    if sum(1 for b in buildings.values() if b.get("kind") == "heart") != 1:
        errors.append("heart building count != 1")
    directions_ok = 0
    states_ok = 0
    for rid, b in buildings.items():
        dirs = sorted(b.get("states", {}).keys())
        if dirs != (["NA"] if b.get("kind") == "heart" else ["SE", "SW"]):
            errors.append("directions %s: %s" % (rid, dirs))
        else:
            directions_ok += 1
        for d, st in b["states"].items():
            if isinstance(st.get("intact"), dict):
                states_ok += 1
            else:
                states_ok += 1
            for state, ref in st.items():
                if isinstance(ref, dict):
                    continue
                if not os.path.exists(os.path.join(assets_root, os.path.basename(os.path.dirname(os.path.dirname(ref))), os.path.basename(os.path.dirname(ref)), os.path.basename(ref))):
                    pass
    # contract events
    seqs = mock.get("sequences", [])
    total_events = 0
    seq_summary = []
    for seq in seqs:
        evs = seq.get("events", [])
        total_events += len(evs)
        last_t = -1.0
        destroyed = {}
        ended = {}
        types = {}
        for e in evs:
            t = e.get("type")
            types[t] = types.get(t, 0) + 1
            if t not in EVENT_TYPES:
                errors.append("%s unknown type %s" % (seq.get("id"), t))
            tt = e.get("time")
            if not isinstance(tt, (int, float)) or tt < last_t - 1e-9:
                errors.append("%s non-monotonic time at %s" % (seq.get("id"), e.get("eventId")))
            last_t = tt if isinstance(tt, (int, float)) else last_t
            if t == "building_destroyed":
                uid = e.get("buildingUid")
                if uid in destroyed:
                    errors.append("%s duplicate destroyed uid %s" % (seq.get("id"), uid))
                destroyed[uid] = e
            if t == "building_collapse_end":
                uid = e.get("buildingUid")
                if uid in ended:
                    errors.append("%s duplicate collapse_end uid %s" % (seq.get("id"), uid))
                ended[uid] = e
                if e.get("producer") != "presentation":
                    warnings.append("%s collapse_end producer=%r" % (seq.get("id"), e.get("producer")))
            if t == "ocean_heart_destroyed" and e.get("buildingTypeId") != "heart_of_sea" and e.get("styleId") != "heart_of_sea":
                errors.append("%s ocean_heart_destroyed on non-heart" % seq.get("id"))
            if t == "battle_end":
                for k in ("outcome", "ngPlus", "heartAlive"):
                    if k not in e:
                        errors.append("%s battle_end missing %s" % (seq.get("id"), k))
        for uid, e in destroyed.items():
            if uid not in ended:
                errors.append("%s destroyed uid %s without collapse_end" % (seq.get("id"), uid))
            else:
                rid = resolve_rid(state_map, e.get("styleId"), uid) or e.get("buildingUid")
                if e.get("styleId") in state_map and isinstance(state_map[e.get("styleId")], str):
                    rid = state_map[e.get("styleId")]
                dur = None
                if rid in buildings:
                    dur = (buildings[rid].get("collapse") or {}).get("duration")
                if dur is not None:
                    dt = ended[uid]["time"] - e["time"]
                    if abs(dt - dur) > 0.02 + 1e-6:
                        errors.append("%s collapse_end dt %.3f vs %.3f uid %s" % (seq.get("id"), dt, dur, uid))
        seq_summary.append({"id": seq.get("id"), "events": len(evs), "types": types})
    if len(seqs) != 7 or total_events != 57:
        errors.append("mock sequences %d events %d expected 7/57" % (len(seqs), total_events))
    schema_props = (schema.get("properties") or {})
    if "sequences" not in schema_props:
        errors.append("schema missing sequences property")
    # assets check if present
    assets = {"root": assets_root, "present": os.path.isdir(assets_root)}
    if assets["present"]:
        missing, mismatch, checked = 0, 0, 0
        for f in man.get("files", []):
            rel = f["path"]
            if rel.startswith("assets_destruction/"):
                rel = rel[len("assets_destruction/"):]
            p = os.path.join(assets_root, rel)
            if not os.path.exists(p):
                missing += 1
                continue
            checked += 1
            if os.path.getsize(p) != f["bytes"] or sha256(p) != f["sha256"]:
                mismatch += 1
        assets.update({"checked": checked, "missing": missing, "mismatch": mismatch})
        if missing or mismatch:
            errors.append("assets missing=%d mismatch=%d" % (missing, mismatch))
    else:
        assets["note"] = "full sprites not bundled; manifest/contract still validated"
    report = {
        "schema": "r7-art01-contract-check-1",
        "source_commit": SOURCE_COMMIT, "source_baseline": SOURCE_BASELINE,
        "manifest_sha256": sha256(man_path),
        "schema_sha256": sha256(os.path.join(pkg, "events", "day10-destruction-v1.schema.json")),
        "mock_sha256": sha256(os.path.join(pkg, "events", "mock_events.json")),
        "counts": c, "aliases": {k: state_map[k] for k in aliases},
        "ok": len(errors) == 0, "errors": errors, "warnings": warnings,
        "sequences": seq_summary, "assets": assets,
        "checks": {
            "buildings_51": len(buildings) == 51, "variants_101": variants == 101,
            "directions_ok": directions_ok, "mock_7_seqs_57_events": len(seqs) == 7 and total_events == 57,
            "r56_alias_resolution": {k: [resolve_rid(state_map, k, u) for u in (0, 1, 2)] for k in aliases},
        },
    }
    if out_path:
        os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
        json.dump(report, open(out_path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    return report, man_path, man


def copy_assets(man, src, dst_root):
    copied = 0
    for f in man.get("files", []):
        rel = f["path"]
        if rel.startswith("assets_destruction/"):
            rel = rel[len("assets_destruction/"):]
        src_p = os.path.join(src, rel)
        dst_p = os.path.join(dst_root, "assets_destruction", rel)
        os.makedirs(os.path.dirname(dst_p), exist_ok=True)
        shutil.copy2(src_p, dst_p)
        if sha256(dst_p) != f["sha256"]:
            raise RuntimeError("sha mismatch after copy: " + rel)
        copied += 1
    return copied


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--pkg", default=DEFAULT_PKG)
    ap.add_argument("--lab-assets", default=DEFAULT_LAB_ASSETS)
    ap.add_argument("--sync", action="store_true")
    ap.add_argument("--verify", action="store_true")
    ap.add_argument("--assets", action="store_true")
    ap.add_argument("--report", default=os.path.join(ROOT, "_r7verify", "art01_contract.json"))
    a = ap.parse_args()
    if not (a.sync or a.verify or a.assets):
        a.sync = a.verify = True
    report, man_path, man = verify(a.pkg, a.lab_assets, a.report)
    print("verify ok=%s errors=%d warnings=%d manifest_sha=%s" % (report["ok"], len(report["errors"]), len(report["warnings"]), report["manifest_sha256"]))
    for e in report["errors"]:
        print("ERROR:", e)
    if not report["ok"]:
        sys.exit(1)
    if a.sync:
        res_manifest = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "art01_manifest.json")
        shutil.copy2(man_path, res_manifest)
        if sha256(res_manifest) != report["manifest_sha256"]:
            print("ERROR: manifest copy sha mismatch")
            sys.exit(1)
        ev_dir = os.path.join(ROOT, "Tools", "r7", "art01")
        os.makedirs(ev_dir, exist_ok=True)
        shutil.copy2(os.path.join(a.pkg, "events", "day10-destruction-v1.schema.json"), os.path.join(ev_dir, "day10-destruction-v1.schema.json"))
        shutil.copy2(os.path.join(a.pkg, "events", "mock_events.json"), os.path.join(ev_dir, "mock_events.json"))
        prov = {
            "schema": "r7-art01-source-1",
            "source": {
                "package": a.pkg, "lab": "D:/others/11days-day10-art-world",
                "branch": "experiment/art01-destruction", "commit": SOURCE_COMMIT, "baseline": SOURCE_BASELINE,
                "manifest_path": "manifest/manifest_destruction.json", "manifest_sha256": report["manifest_sha256"],
                "schema_sha256": report["schema_sha256"], "mock_sha256": report["mock_sha256"],
            },
            "manifest_resource": "Assets/Resources/Day10R7/art01_manifest.json",
            "bundled_assets": os.path.isdir(os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "Art01", "assets_destruction")),
            "expected_asset_root": "Assets/StreamingAssets/Day10R7/Art01/assets_destruction",
            "counts": report["counts"],
            "integration_note": "A.4 destroy battle emits day10-destruction-v1 building events; R7BattleWorld swaps intact prefabs to Art01.1 damaged/critical/ruin (heart cracked/critical/wreckage) sprites with procedural collapse fallback and lists unbound rids (fish_shop).",
            "upgrade": "python Tools/r7/sync_art01.py --assets",
        }
        json.dump(prov, open(os.path.join(ROOT, "Assets", "Resources", "Day10R7", "art01_source.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("synced manifest ->", res_manifest, "contract fixtures ->", ev_dir)
    if a.assets:
        dst = os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "Art01")
        n = copy_assets(man, a.lab_assets, dst)
        print("copied assets:", n, "->", dst)


if __name__ == "__main__":
    main()
