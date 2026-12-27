import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213" / "ext_day10"


def load(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


for name in ("MANIFEST.json", "metrics.json", "doorQA.json"):
    d = load(EXT / name)
    print("===", name, type(d).__name__, len(d))
    if isinstance(d, list):
        print("sample0:", json.dumps(d[0], ensure_ascii=False)[:1200])
        print("keys union:", sorted({k for x in d if isinstance(x, dict) for k in x.keys()}))
        for x in d[:5]:
            print(" ", json.dumps(x, ensure_ascii=False)[:400])
    elif isinstance(d, dict):
        print(json.dumps(d, ensure_ascii=False)[:2000])

ext = load(EXT / "R73/houses.json")
cur = load(ROOT / "Assets/StreamingAssets/Day10R7/R73/houses.json")
ek = list(ext["houses"].keys()); ck = list(cur["houses"].keys())
print("=== R73 ext keys", len(ek), "cur", len(ck))
print("new:", [k for k in ek if k not in ck])
for k in ek:
    if k in ck:
        e = ext["houses"][k]; c = cur["houses"][k]
        diff = [f for f in ("idx", "body", "states", "door", "doorW", "doors", "flow", "flowScale") if e.get(f) != c.get(f)]
        if diff:
            print("changed", k, diff)
for k in ek:
    if k not in ck:
        print("NEW", k, json.dumps(ext["houses"][k], ensure_ascii=False))
