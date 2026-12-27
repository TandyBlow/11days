# -*- coding: utf-8 -*-
"""Synthetic stress fixture covering all 9 collapse sequence keys (2 dirs each for clock/tailor, 4 courtyard keys)."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "Assets/Resources/Day10R7/snapshots/debug_Town100.json"
OUT = ROOT / "Assets/Resources/Day10R7/testsnaps/test_r1212_seqmix.json"


def hash_u(x, k):
    m = 0xFFFFFFFF
    h = (x ^ ((k * 0x9E3779B1) & m)) & m
    h = (h ^ (h >> 16)) & m
    h = (h * 0x7FEB352D) & m
    h = (h ^ (h >> 15)) & m
    h = (h * 0x846CA68B) & m
    h = (h ^ (h >> 16)) & m
    return h


def variant_b(uid):
    return hash_u((uid * 2654435761 + 97) & 0xFFFFFFFF, 2) & 1


def main():
    base = json.load(open(BASE, encoding="utf-8-sig"))
    # choose uids for courtyard variants
    uids = {"A_SE": None, "A_SW": None, "B_SE": None, "B_SW": None}
    for uid in range(1, 500):
        vb = variant_b(uid)
        for rot, d in ((0, "SE"), (1, "SW")):
            key = ("B_" if vb else "A_") + d
            if uids[key] is None:
                uids[key] = uid
    entries = []

    def add(style, base_id, uid, rot, w, h, cn, kind):
        i = len(entries)
        entries.append({
            "id": "seq_%02d_%s" % (i, style), "uid": uid, "kind": kind,
            "defId": style, "baseId": base_id, "styleId": style, "name": cn,
            "x": 4 + 10 * (i % 8), "y": 18 + 10 * (i // 8), "w": w, "h": h,
            "rot": rot, "isTrue": False, "family": "",
            "pop": 2 if kind == "residence" else 0, "capacity": 4 if kind == "residence" else 0,
        })
    for rot in (0, 1):
        add("r60_clock_shop", "pottery_shop", 200 + rot, rot, 6, 4, "钟表店", "shop")
        add("r60_clock_shop", "pottery_shop", 210 + rot, rot, 6, 4, "钟表店", "shop")
        add("r60_tailor", "grocery", 220 + rot, rot, 4, 4, "裁缝店", "shop")
        add("r60_tailor", "grocery", 230 + rot, rot, 4, 4, "裁缝店", "shop")
    for d, rot in (("SE", 0), ("SW", 1)):
        add("pottery_shop", "pottery_shop", 240 + rot, rot, 6, 4, "陶器店", "shop")
        add("pottery_shop", "pottery_shop", 250 + rot, rot, 6, 4, "陶器店", "shop")
    key_rot = {"A_SE": 0, "A_SW": 1, "B_SE": 0, "B_SW": 1}
    for key in ("A_SE", "A_SW", "B_SE", "B_SW"):
        for extra in (0, 50):
            kuid = uids[key] + extra
            if extra and variant_b(kuid) != (1 if key.startswith("B") else 0):
                for bump in range(1, 500):
                    if variant_b(kuid + bump) == (1 if key.startswith("B") else 0):
                        kuid += bump
                        break
            add("courtyard_house", "courtyard_house", kuid, key_rot[key], 8, 8, "庭院住宅", "residence")

    snap = {
        "schema": "day10-snapshot-1", "id": "test_r1212_seqmix",
        "title": "R12.1.2 九序列压力夹具", "note": "人工压力测试夹具：覆盖全部 9 个倒塌序列键。",
        "source": "seqmix_stress", "seed": 121212,
        "width": 100, "height": 130, "grid": base["grid"], "terrain": base["terrain"],
        "fountain": {"id": "fountain", "x": 92, "y": 122, "w": 4, "h": 4},
        "plazaKeepOut": {"cells": []}, "hasHeartOfSea": False, "populationTotal": 80, "playthrough": 1,
        "buildings": entries,
    }
    OUT.write_text(json.dumps(snap, ensure_ascii=False, indent=1), encoding="utf-8")
    print("wrote", OUT.relative_to(ROOT), "buildings", len(entries), "courtyard uids", uids)


if __name__ == "__main__":
    main()
