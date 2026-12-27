# -*- coding: utf-8 -*-
"""Align Art01 world door sockets with R73 canonical door order and mirror convention."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
R73 = ROOT / "Assets/StreamingAssets/Day10R7/R73/houses.json"
WORLD = ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json"
OUT = ROOT / "_r1213/out"
KEYS = ["base_r53_warp04", "base_ta_resident_03", "base_ta_resident_04", "r59_white_stone_cottage",
        "base_r54_green_house", "r59_flower_vine_cabin", "r59_color_terrace", "base_ta_resident_02"]


def main():
    houses = json.loads(R73.read_text(encoding="utf-8-sig"))["houses"]
    world = json.loads(WORLD.read_text(encoding="utf-8-sig"))
    rows = []
    for key in KEYS:
        h = houses[key]
        sockets = world["houses"][key]["sockets"]
        canonical = h["doors"]
        for d, s in sockets.items():
            flip = d == "SW"
            want = []
            for dx, dy, dw in canonical:
                x = round(1.0 - dx, 6) if flip else dx
                want.append([x, dy, dw])
            got = s.get("doors") or []
            same_set = sorted((round(a, 5), round(b, 5)) for a, b, _ in got) == sorted((round(a, 5), round(b, 5)) for a, b, _ in want)
            reordered = False
            if same_set and len(got) > 1:
                if any(abs(a - b[0]) > 1e-5 or abs(c - b[1]) > 1e-5 for a, c, b in zip((g[0] for g in got), (g[1] for g in got), want)):
                    s["doors"] = want
                    s["door"] = want[0][:2]
                    s["doorW"] = want[0][2]
                    reordered = True
            rows.append({"key": key, "dir": d, "canonical": canonical, "before": got, "after": s.get("doors"),
                         "same_set": same_set, "reordered": reordered, "ok": same_set})
    WORLD.write_text(json.dumps(world, ensure_ascii=False, indent=1), encoding="utf-8")
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "R1213_r73_socket_alignment.json").write_text(json.dumps(rows, ensure_ascii=False, indent=2), encoding="utf-8")
    for r in rows:
        print(r["key"], r["dir"], "ok=" + str(r["ok"]), "reordered=" + str(r["reordered"]), r["after"])


if __name__ == "__main__":
    main()
