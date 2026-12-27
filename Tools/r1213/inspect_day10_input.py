import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213" / "ext_day10"


def load(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


for name in ("MANIFEST.json", "metrics.json", "doorQA.json", "R73/houses.json"):
    p = EXT / name
    print("===", name, p.stat().st_size)
    d = load(p)
    if isinstance(d, dict):
        print("keys:", list(d.keys())[:30])
        for k, v in list(d.items())[:12]:
            if isinstance(v, list):
                print(" ", k, "list", len(v), "sample", json.dumps(v[:1], ensure_ascii=False)[:500])
            elif isinstance(v, dict):
                print(" ", k, "dict", len(v), "keys", list(v.keys())[:12])
                if k.lower() in ("houses", "entries", "files", "items"):
                    first = next(iter(v.items()), None)
                    if first:
                        print("   sample", first[0], json.dumps(first[1], ensure_ascii=False)[:800])
            else:
                print(" ", k, str(v)[:300])

m = load(ROOT / "Assets/Resources/Day10R7/art01_manifest.json")
print("=== project art01_manifest", list(m.keys()))
print("buildings", len(m.get("buildings", {})), "files", len(m.get("files", [])), "counts", m.get("counts"))
for rid in ("apartment", "bakery", "cafe", "coastal_restaurant", "fish_shop", "garden_cabin", "pottery_shop", "r59_color_terrace", "r60_flower_cart", "r60_vegetable_stall", "row_house", "stall", "stilt_house", "stone_house", "r56_cafe_v1", "r56_fish_shop_v1", "r56_fish_shop_v2"):
    b = m.get("buildings", {}).get(rid)
    if b:
        print(rid, "size", b.get("size"), "states", {d: sorted(s.keys()) for d, s in (b.get("states") or {}).items()})
        if rid in ("bakery", "stall"):
            print("  full", json.dumps(b, ensure_ascii=False)[:1200])
    else:
        print(rid, "MISSING building")

sm = m.get("stateMap", {})
print("stateMap samples", {k: sm[k] for k in list(sm)[:10]})

r73 = load(ROOT / "Assets/StreamingAssets/Day10R7/R73/houses.json")
print("=== project R73 keys", len(r73.get("houses", {})))
for k, v in r73.get("houses", {}).items():
    print(k, "idx", v.get("idx"), "door", v.get("door"), "doors", len(v.get("doors", [])), "states", sorted(v.get("states", {}).keys()))
