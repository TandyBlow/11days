# -*- coding: utf-8 -*-
"""R11.6.1: Day10 resource mapping before/after (runtime reports + static compatibility audit)."""
import csv
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(HERE, "out")
BEFORE = os.path.join(ROOT, "_r116", "runs", "day10_battle_full9", "r7_battle_report.json")
AFTER = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "_r1161", "runs", "day10_battle_full9", "r7_battle_report.json")

CHANGES = {
    "fish_shop": "StateMapAlias fish_shop->r56_fish_shop（ResolveSkin 回退）",
    "flower_shop": "StateMapAlias flower_shop->r56_flower_shop（ResolveSkin 回退）",
}


def load(p):
    r = json.load(open(p, encoding="utf-8-sig"))
    a1 = r.get("art01") or {}
    a3 = r.get("art03") or {}
    return r, a1, a3


def main():
    rb, a1b, a3b = load(BEFORE)
    ra, a1a, a3a = load(AFTER)
    compat = list(csv.DictReader(open(os.path.join(ROOT, "Tools", "r116", "out", "R116_day10_compatibility.csv"), encoding="utf-8-sig")))
    miss_b = a1b.get("runtimeMissingKeys") or []
    miss_a = a1a.get("runtimeMissingKeys") or []
    rows = []
    for c in compat:
        rid = c["id"]
        mb = [k for k in miss_b if k.startswith(rid + ":")]
        ma = [k for k in miss_a if k.startswith(rid + ":")]
        base = c.get("base_id", "")
        change = CHANGES.get(rid, "")
        if rid == "r53_courtyard_house":
            change = "ruin 状态由 Art03 倒塌序列终帧负责（跳过静态 ruin 查询）"
        still = []
        if ma:
            still.append("runtime:" + ",".join(ma))
        if c.get("needs_remake") == "yes":
            still.append("art:" + (c.get("missing_resources") or "")[:80])
        rows.append({
            "id": rid, "base_id": base, "name": c.get("name", ""), "cat": c.get("category", ""),
            "state_map_own_key": c.get("state_map_own_key", ""), "resolve_path": c.get("resolve_path", ""),
            "before_runtime_missing": ",".join(mb), "after_runtime_missing": ",".join(ma),
            "r1161_change": change or "无改动",
            "art01_bound_before": a1b.get("bound"), "art01_unbound_before": a1b.get("unbound"),
            "art01_bound_after": a1a.get("bound"), "art01_unbound_after": a1a.get("unbound"),
            "remaining_missing": " | ".join(still),
            "status": "仍需美术重制" if (c.get("needs_remake") == "yes") else ("运行键已修复" if mb and not ma else "正常"),
            "note": c.get("classification", ""),
        })
    rows.append({
        "id": "r53_courtyard_house", "base_id": "courtyard_house", "name": "庭院住宅", "cat": "residence",
        "state_map_own_key": "r53_courtyard_house", "resolve_path": "stateMap",
        "before_runtime_missing": ",".join(k for k in miss_b if k.startswith("r53_courtyard_house:")),
        "after_runtime_missing": ",".join(k for k in miss_a if k.startswith("r53_courtyard_house:")),
        "r1161_change": "ruin 状态由 Art03 倒塌序列终帧负责（R7BattleWorld 跳过静态 ruin 查询）",
        "art01_bound_before": a1b.get("bound"), "art01_unbound_before": a1b.get("unbound"),
        "art01_bound_after": a1a.get("bound"), "art01_unbound_after": a1a.get("unbound"),
        "remaining_missing": "", "status": "运行键已修复", "note": "3D 倒塌序列建筑（Art03）",
    })
    rows.append({
        "id": "stilt_house", "base_id": "stilt_house", "name": "高脚屋", "cat": "residence",
        "state_map_own_key": "no", "resolve_path": "none->fallback_dot",
        "before_runtime_missing": "stilt_house:bind:SE（R10 七镇中放置 stilt_house 的城镇）",
        "after_runtime_missing": "stilt_house:bind:SE（R10 七镇复跑同）",
        "r1161_change": "无改动（沿用旧原画 Sprite_Resident_02_01.png，不在 27 个新 id 内）",
        "art01_bound_before": a1b.get("bound"), "art01_unbound_before": a1b.get("unbound"),
        "art01_bound_after": a1a.get("bound"), "art01_unbound_after": a1a.get("unbound"),
        "remaining_missing": "art:缺 Art01 损伤/临界/废墟（fallback 圆点废墟）与 Art03 倒塌序列；旧遮罩 base_ta_resident_02 SE(warn/open/empty)",
        "status": "仍需美术重制", "note": "蓝顶高窄住宅；旧原画保留，补第十日素材",
    })
    path = os.path.join(OUT, "R1161_day10_mapping.csv")
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    print("rows", len(rows), "before bound/unbound", a1b.get("bound"), a1b.get("unbound"),
          "missing", miss_b, "| after", a1a.get("bound"), a1a.get("unbound"), "missing", miss_a)
    print("art03 before", a3b.get("loadedTextures"), a3b.get("totalLoads"), "after", a3a.get("loadedTextures"), a3a.get("totalLoads"))


if __name__ == "__main__":
    main()
