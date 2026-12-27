import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


am = load(ROOT / "Assets/Resources/Day10R7/art01_manifest.json")
wm = load(ROOT / "Assets/Resources/Day10R7/art01_world_manifest.json")
print("stateMap base_r53_warp04 =>", am["stateMap"].get("base_r53_warp04"))
for k in ("base_r54_green_house", "base_ta_resident_02", "r59_color_terrace", "r59_flower_vine_cabin", "r59_white_stone_cottage", "r53_courtyard_house"):
    print("stateMap", k, "=>", am["stateMap"].get(k))
print("world manifest keys", list(wm.keys()))
hs = wm.get("houses", {})
print("world houses count", len(hs), "keys", list(hs.keys()))
for k in ("base_r53_warp04", "base_r54_green_house", "base_ta_resident_02", "r59_color_terrace", "r59_flower_vine_cabin", "r59_white_stone_cottage", "base_ta_resident_03", "base_ta_resident_04"):
    print("WORLD", k, json.dumps(hs.get(k), ensure_ascii=False)[:1600])
print("world dirs sample", [p.name for p in (ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world").iterdir()])
house_dir = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house"
for p in sorted(house_dir.glob("*base_r53_warp04*")):
    print("FILE", p.name, p.stat().st_size)
# inspect building manifest entries for stateMap targets
for rid in ("r53_courtyard_house", "base_r53_warp04", "base_r54_green_house", "base_ta_resident_02"):
    b = am["buildings"].get(rid)
    print("BUILDING", rid, "exists", b is not None, json.dumps({k: b.get(k) for k in ("size", "source", "states")}, ensure_ascii=False)[:800] if b else "")
