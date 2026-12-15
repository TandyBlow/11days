"""Estimate how much of each road tile stays visible under the real sprite/order model."""
import json, os, sys
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r54"))
import gen_smoke as g

SPR = {}
SPRITE_FILES = {
    "r54_bakery_6x6": "Assets/Resources/R54/Sprites/r54_bakery_6x6.png",
    "r54_blue_house_6x6": "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png",
    "r54_green_house_6x6": "Assets/Resources/R54/Sprites/r54_green_house_6x6.png",
    "r54_garden_house_8x8": "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png",
    "r53_warp04_6x6": "Assets/Resources/R53/Sprites/r53_warp04_6x6.png",
    "r53_warp04_8x8": "Assets/Resources/R53/Sprites/r53_warp04_8x8.png",
    "r55_flowerbed_hydrangea_2x2": "Assets/Resources/R55/Sprites/r55_flowerbed_hydrangea_2x2.png",
    "r55_flowerbed_tulip_2x2": "Assets/Resources/R55/Sprites/r55_flowerbed_tulip_2x2.png",
    "r55_flowerbed_daisy_2x2": "Assets/Resources/R55/Sprites/r55_flowerbed_daisy_2x2.png",
    "r55_bush_a_1x1": "Assets/Resources/R55/Sprites/r55_bush_a_1x1.png",
    "r55_bush_b_1x1": "Assets/Resources/R55/Sprites/r55_bush_b_1x1.png",
    "r55_bush_c_1x1": "Assets/Resources/R55/Sprites/r55_bush_c_1x1.png",
    "r55_bench_2x1": "Assets/Resources/R55/Sprites/r55_bench_2x1.png",
    "r55_lamp_1x1": "Assets/Resources/R55/Sprites/r55_lamp_1x1.png",
    "r55_tree_pine_2x2": "Assets/Resources/R55/TreeSprites/r55_tree_pine_2x2.png",
    "r55_tree_orange_2x2": "Assets/Resources/R55/TreeSprites/r55_tree_orange_2x2.png",
}
for r in range(4):
    SPRITE_FILES[f"r55_tree_broadleaf_2x2_{r}"] = f"Assets/Resources/R55/TreeSprites/r55_tree_broadleaf_2x2_{r}.png"
    SPRITE_FILES[f"r55_tree_broadleaf_large_3x3_{r}"] = f"Assets/Resources/R55/TreeSprites/r55_tree_broadleaf_large_3x3_{r}.png"
SPRITE_FILES["r55_tree_broadleaf_2x2"] = SPRITE_FILES["r55_tree_broadleaf_2x2_0"]
SPRITE_FILES["r55_tree_broadleaf_large_3x3"] = SPRITE_FILES["r55_tree_broadleaf_large_3x3_0"]
ROAD_ALPHAS = {}

def load_alpha(path):
    if path not in SPR:
        im = np.array(Image.open(os.path.join(ROOT, path)).convert("RGBA"))
        # pad to 1200 canvas if smaller (trees may be cropped canvas)
        h, w = im.shape[:2]
        if (h, w) != (1200, 1200):
            canvas = np.zeros((1200, 1200, 4), np.uint8)
            oy = (1200 - h) // 2
            ox = (1200 - w) // 2
            canvas[oy:oy + h, ox:ox + w] = im
            im = canvas
        SPR[path] = im[..., 3].astype(np.float32) / 255.0
    return SPR[path]

def road_alpha(variant, mask):
    key = (mask, variant)
    if key not in ROAD_ALPHAS:
        p = os.path.join(ROOT, f"Assets/Resources/R54/Road/road_{mask:02d}_{variant}.png")
        ROAD_ALPHAS[key] = np.array(Image.open(p).convert("RGBA"))[..., 3].astype(np.float32) / 255.0
    return ROAD_ALPHAS[key]

def sprite_for(b):
    name = b["buildingName"]
    if name.startswith("r55_tree_broadleaf_2x2"):
        v = (((b["gridX"] * 73856093) ^ (b["gridY"] * 19349663)) & 0x7fffffff) % 4
        return f"r55_tree_broadleaf_2x2_{v}"
    if name.startswith("r55_tree_broadleaf_large"):
        v = (((b["gridX"] * 73856093) ^ (b["gridY"] * 19349663)) & 0x7fffffff) % 4
        return f"r55_tree_broadleaf_large_3x3_{v}"
    return name

def analyze(path, road_name="Road_01", verbose=False):
    bs = json.load(open(path, encoding="utf-8"))["buildings"]
    roads = [b for b in bs if b["buildingName"] == road_name]
    others = []
    for b in bs:
        if b["buildingName"] == road_name:
            continue
        sp = sprite_for(b)
        if sp not in SPRITE_FILES or not os.path.exists(os.path.join(ROOT, SPRITE_FILES[sp])):
            continue
        root = g.corner_world(b["gridX"], b["gridY"])
        order = -int((root[1] - 0.1) * 100)
        others.append((b, sp, root, order))
    total_vis = 0.0
    tile_vis = []
    blockers = {}
    for r in roads:
        x, y = r["gridX"], r["gridY"]
        root = g.corner_world(x, y)
        order = -int((root[1] - 0.072) * 100)
        mask = 0
        rx, ry = x, y
        # neighbor road cells
        occ = set()
        for o in roads:
            for dx in range(2):
                for dy in range(2):
                    occ.add((o["gridX"] + dx, o["gridY"] + dy))
        if (rx + 2, ry + 1) in occ: mask |= 1
        if (rx + 1, ry + 2) in occ: mask |= 2
        if (rx - 1, ry + 1) in occ: mask |= 4
        if (rx + 1, ry - 1) in occ: mask |= 8
        variant = (((rx * 73856093) ^ (ry * 19349663)) & 0x7fffffff) % 3
        ra = road_alpha(variant, mask)
        xs = np.linspace(root[0] - 0.34, root[0] + 0.34, 28)
        ys = np.linspace(root[1] - 0.06, root[1] + 0.34, 20)
        tot = 0
        vis = 0
        for wx in xs:
            for wy in ys:
                u = (wx - (root[0] - 0.355)) / 0.71
                v = (wy - (root[1] - 0.072)) / 0.427
                px = int(np.clip(u * 710, 0, 709))
                py = int(np.clip((1 - v) * 427, 0, 426))
                if ra[py, px] < 0.25:
                    continue
                tot += 1
                covered = False
                for b, sp, hroot, horder in others:
                    if horder <= order:
                        continue
                    cxp = 600 + (wx - hroot[0]) * 500
                    cyp = 1150 - (wy - hroot[1]) * 500
                    if cxp < 0 or cxp >= 1200 or cyp < 0 or cyp >= 1200:
                        continue
                    a = load_alpha(SPRITE_FILES[sp])[int(cyp), int(cxp)]
                    if a > 0.5:
                        covered = True
                        blockers[b["buildingName"]] = blockers.get(b["buildingName"], 0) + 1
                        break
                if not covered:
                    vis += 1
        frac = vis / max(1, tot)
        tile_vis.append((x, y, mask, round(frac, 2)))
        total_vis += frac
    n = max(1, len(roads))
    print(f"{os.path.basename(path):24s} roads={len(roads):3d} meanVisible={total_vis / n:.2f} good(>0.6)={sum(1 for t in tile_vis if t[3] > 0.6):3d} blockers={sorted(blockers.items(), key=lambda kv: -kv[1])[:6]}")
    if verbose:
        for t in tile_vis:
            print("  ", t)
    return tile_vis

if __name__ == "__main__":
    if len(sys.argv) > 1:
        analyze(sys.argv[1], verbose=True)
    else:
        for p in ["_simshots/r55/layouts/plaza_combo.json", "_simshots/r54/stage2/layouts/town_20.json",
                  "_simshots/r54/stage2/layouts/hero_street.json",
                  "_simshots/r55/layouts/coast_promenade.json", "_simshots/r55/layouts/residential_garden.json",
                  "_simshots/r55/layouts/town_20.json", "_simshots/r55/layouts/town_40.json"]:
            analyze(os.path.join(ROOT, p))
