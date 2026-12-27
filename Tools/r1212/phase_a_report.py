# -*- coding: utf-8 -*-
"""Assemble Phase A baseline inventory/alias/missing deliverables and before/after counts."""
import csv, json, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out"
B = OUT / "inventory_before"
A = OUT / "inventory_after"

KNOWN_WRONG = {
    ("stilt_house", "r59_shell_cottage"), ("row_house", "r59_color_terrace"),
    ("fish_shop", "r56_fish_shop"), ("flower_shop", "r56_flower_shop"),
    ("pottery_shop", "r60_clock_shop"), ("pottery_shop", "r60_instrument_shop"),
}


def read(p):
    return list(csv.DictReader(open(p, encoding="utf-8-sig")))


def write(p, rows, cols=None):
    if not rows:
        p.write_text("", encoding="utf-8-sig")
        return
    if cols is None:
        cols = list(rows[0].keys())
    with open(p, "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        w.writerows(rows)


def combine(cat, snap):
    keys = ["record_type", "scope", "category", "snapshot", "base_id", "style_id", "uid", "rot", "is_true", "type", "kind",
            "resolved_rid", "dir", "seq", "seq_variant", "management_sprite", "management_guid", "prefab", "data_width",
            "data_height", "x", "y", "w", "h", "art_source", "normal_match", "fallback", "has_damaged", "has_critical",
            "has_ruin", "has_ruin_smolder", "world_key", "world_warn", "world_open", "world_empty", "r73_key", "notes"]
    rows = []
    for r in cat:
        x = {k: r.get(k, "") for k in keys}
        x.update(record_type="catalog", scope="catalog:" + r.get("category", ""))
        rows.append(x)
    for r in snap:
        x = {k: r.get(k, "") for k in keys}
        x.update(record_type="snapshot", scope="snapshot:" + r.get("snapshot", ""))
        rows.append(x)
    return rows, keys


def main():
    bc, bs = read(B / "R1212_catalog_inventory.csv"), read(B / "R1212_snapshot_inventory.csv")
    ac, asn = read(A / "R1212_catalog_inventory.csv"), read(A / "R1212_snapshot_inventory.csv")
    rows, cols = combine(bc, bs)
    write(OUT / "R1212_runtime_asset_inventory.csv", rows, cols)
    write(OUT / "R1212_runtime_asset_inventory_after.csv", *combine(ac, asn))

    ba = read(B / "R1212_original_aliases.csv")
    for r in ba:
        pair = (r["base_id"], r["resolved_rid"])
        if pair in KNOWN_WRONG or (r["base_id"] == "stilt_house"):
            r["alias_class"] = "legacy_wrong_alias"
        elif r["base_id"] in ("fish_shop", "flower_shop") and r["resolved_rid"].startswith("r56_"):
            r["alias_class"] = "r56_variant_single_binding"
        elif r["scope"] == "catalog":
            r["alias_class"] = "stable_skin_for_base"
        else:
            r["alias_class"] = "stable_skin_or_uid_variant"
    write(OUT / "R1212_original_aliases.csv", ba, list(ba[0].keys()) if ba else None)
    shutil.copy2(B / "R1212_missing_before.csv", OUT / "R1212_missing_before.csv")
    shutil.copy2(A / "R1212_missing_before.csv", OUT / "R1212_missing_after.csv")

    def count(rows, key, val):
        return sum(1 for r in rows if r.get(key) == val)

    cat_bad = [r for r in bc if r.get("normal_match") == "0"]
    cat_bad_a = [r for r in ac if r.get("normal_match") == "0"]
    snap_bad = [r for r in bs if r.get("normal_match") == "0"]
    snap_bad_a = [r for r in asn if r.get("normal_match") == "0"]
    pairs_b = sorted(set((r["base_id"], r["resolved_rid"]) for r in bs if r.get("normal_match") == "0" and r["base_id"] != "heart_of_sea"))
    pairs_a = sorted(set((r["base_id"], r["resolved_rid"]) for r in asn if r.get("normal_match") == "0" and r["base_id"] != "heart_of_sea"))
    missing_b = read(OUT / "R1212_missing_before.csv")
    missing_a = read(OUT / "R1212_missing_after.csv")
    summary = {
        "schema": "r1212-phase-a-1",
        "baseline": {
            "catalog_rows": len(bc), "catalog_resolved_rids": len(set(r["resolved_rid"] for r in bc)),
            "snapshot_rows": len(bs), "snapshot_attackable_total": len(bs),
            "wrong_image_rows_catalog": len(cat_bad), "wrong_image_rows_snapshot": len(snap_bad),
            "wrong_image_pairs_snapshot": len(pairs_b),
            "wrong_image_bases_snapshot": len(set(r["base_id"] for r in snap_bad)),
            "fallback_rows": count(bs, "fallback", "1"), "fallback_rows_catalog": 0,
            "missing_state_rows_catalog": len(missing_b),
            "missing_state_reasons": sorted(set(r["reason"] for r in missing_b)),
            "missing_by_state": {s: sum(1 for r in missing_b if r["state"] == s) for s in sorted(set(r["state"] for r in missing_b))},
            "normal_mismatch_pairs": ["%s->%s" % p for p in pairs_b],
        },
        "after": {
            "catalog_rows": len(ac), "catalog_resolved_rids": len(set(r["resolved_rid"] for r in ac)),
            "snapshot_rows": len(asn), "snapshot_attackable_total": len(asn),
            "wrong_image_rows_catalog": len(cat_bad_a), "wrong_image_rows_snapshot": len(snap_bad_a),
            "wrong_image_pairs_snapshot": len(pairs_a),
            "fallback_rows": count(asn, "fallback", "1"),
            "missing_state_rows_catalog": len(missing_a),
            "missing_by_state": {s: sum(1 for r in missing_a if r["state"] == s) for s in sorted(set(r["state"] for r in missing_a))},
            "missing_by_base": {s: sum(1 for r in missing_a if r["base_id"] == s) for s in sorted(set(r["base_id"] for r in missing_a))},
            "diagnostic_mismatch_pairs": ["%s->%s" % p for p in pairs_a],
            "diagnostic_mismatch_note": "remaining snapshot rows are debug-only R56 styleId strings without management sprite plus ocean heart special art",
        },
        "manifest": json.load(open(ROOT / "Assets/Resources/Day10R7/art01_manifest.json", encoding="utf-8"))["counts"],
    }
    (OUT / "R1212_inventory_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    print("inventory rows", len(rows), "aliases", len(ba), "missing_before", len(missing_b), "missing_after", len(missing_a))
    print(json.dumps(summary["baseline"], ensure_ascii=False)[:600])
    print(json.dumps(summary["after"], ensure_ascii=False)[:600])


if __name__ == "__main__":
    main()
