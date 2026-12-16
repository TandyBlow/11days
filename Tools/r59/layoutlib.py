# -*- coding: utf-8 -*-
"""R59 布局工具：R58 分区判定 + R53–R60 尺寸 + R59 16 款住宅尺寸/朝向 + 构建/审计/分类计数。"""
import json
from collections import Counter

import config as C
import sizes_r58 as S58
from zoning import get_zoning

# R60 商铺与摊位
R60_SRC_RIGHT = {
    "r60_seafood_restaurant": True, "r60_ice_cream": False, "r60_wine_bar": True,
    "r60_dessert_house": True, "r60_tailor": True, "r60_barber": True,
    "r60_herbalist": True, "r60_clock_shop": True, "r60_pottery": True,
    "r60_carpenter": True, "r60_instrument_shop": True, "r60_shell_souvenir": False,
    "r60_lemonade_cart": True, "r60_flower_cart": False,
    "r60_fish_stall": True, "r60_vegetable_stall": True,
}
R60_SHOP_SIZES = {
    "r60_seafood_restaurant": (6, 6), "r60_ice_cream": (3, 3), "r60_wine_bar": (5, 5),
    "r60_dessert_house": (4, 4), "r60_tailor": (4, 4), "r60_barber": (3, 3),
    "r60_herbalist": (5, 5), "r60_clock_shop": (4, 4), "r60_pottery": (5, 5),
    "r60_carpenter": (6, 6), "r60_instrument_shop": (4, 4), "r60_shell_souvenir": (4, 4),
    "r60_lemonade_cart": (2, 2), "r60_flower_cart": (2, 2),
    "r60_fish_stall": (2, 2), "r60_vegetable_stall": (2, 2),
}
R60_SHOP_TAGS = [k for k in R60_SRC_RIGHT if "cart" not in k and "stall" not in k]
R60_STALL_TAGS = ["r60_lemonade_cart", "r60_flower_cart", "r60_fish_stall", "r60_vegetable_stall"]
R60_TAGS = set(R60_SRC_RIGHT)
R56_SRC_RIGHT = {"r56_flower_shop": True, "r56_cafe": False, "r56_fish_shop": False,
                 "r56_fruit_shop": True, "r56_grocery": True, "r56_bookstore": True}
R56_SHOPS = list(R56_SRC_RIGHT)
R59_SRC_RIGHT = {a["tag"]: a["entrance"] == "right" for a in C.ASSETS.values()}
R59_TAGS = list(R59_SRC_RIGHT)
R59_SWAP = {a["tag"] for a in C.ASSETS.values() if a["cells"][0] != a["cells"][1]}
HOUSES = ["r54_blue_house_6x6", "r54_green_house_6x6", "r54_garden_house_8x8",
          "r54_bakery_6x6", "r53_warp04_6x6", "r53_warp04_8x8"]

SIZES = dict(S58.SIZES)
SIZES.update(R60_SHOP_SIZES)
for _a in C.ASSETS.values():
    SIZES[_a["tag"]] = _a["cells"]


def effective_name(name):
    return S58.effective_name(name)


def size_of(name, state=0):
    if name in SIZES:
        w, h = SIZES[name]
        if name in R59_SWAP and (state & 1) == 1:
            return h, w
        return w, h
    alt = S58.COMPAT_ID.get(name)
    if alt and alt in SIZES:
        return SIZES[alt]
    raise KeyError(name)


def item(name, x, y, rot=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": 3, "timer": 10.0,
            "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": rot}


def state_r56(name, want_right, variant=0):
    o = 0 if want_right == R56_SRC_RIGHT[name] else 1
    return o + 2 * (variant % 3)


def state_r60(name, want_right):
    return 0 if want_right == R60_SRC_RIGHT[name] else 1


def state_r59(name, want_right):
    return 0 if want_right == R59_SRC_RIGHT[name] else 1


def best_r59_state(name, x, y, road_cells):
    scores = {}
    for o in (0, 1):
        w, h = size_of(name, o)
        want_right = ((o == 0) == R59_SRC_RIGHT[name])
        if want_right:
            s = sum(1 for dx in range(w) if (x + dx, y - 1) in road_cells)
        else:
            s = sum(1 for dy in range(h) if (x - 1, y + dy) in road_cells)
        scores[o] = s
    if scores[0] == scores[1]:
        return 0
    return 0 if scores[0] > scores[1] else 1


class Builder:
    def __init__(self, z=None):
        self.z = z or get_zoning()
        self.items = []
        self.occ = {}

    def free(self, x, y, w, h):
        if x < 0 or y < 0 or x + w > C.GRID_W or y + h > C.GRID_H:
            return False
        for dx in range(w):
            for dy in range(h):
                if (x + dx, y + dy) in self.occ or not self.z.cell_ok(x + dx, y + dy):
                    return False
        return True

    def add(self, name, x, y, rot=0):
        w, h = size_of(name, rot)
        if not self.free(x, y, w, h):
            return False
        self.items.append(item(name, x, y, rot))
        for dx in range(w):
            for dy in range(h):
                self.occ[(x + dx, y + dy)] = f"{name}@{x},{y}"
        return True

    def add_road(self, x, y):
        return self.add("Road_01", x, y)

    def load_items(self, items):
        self.items = [dict(it) for it in items]
        self.occ = {}
        for it in self.items:
            w, h = size_of(it["buildingName"], it.get("rotation", 0))
            for dx in range(w):
                for dy in range(h):
                    self.occ[(it["gridX"] + dx, it["gridY"] + dy)] = f"{it['buildingName']}@{it['gridX']},{it['gridY']}"

    def road_cells(self):
        s = set()
        for it in self.items:
            if it["buildingName"] == "Road_01":
                w, h = size_of("Road_01")
                for dx in range(w):
                    for dy in range(h):
                        s.add((it["gridX"] + dx, it["gridY"] + dy))
        return s


def audit(data, z=None):
    z = z or get_zoning()
    seen = {}
    vio = []
    for idx, it in enumerate(data["buildings"]):
        nm = it["buildingName"]
        try:
            w, h = size_of(nm, it.get("rotation", 0))
        except KeyError:
            vio.append({"index": idx, "name": nm, "gridX": it["gridX"], "gridY": it["gridY"], "reason": "未知条目", "bad": 1})
            continue
        bad = []
        for dx in range(w):
            for dy in range(h):
                x, y = it["gridX"] + dx, it["gridY"] + dy
                if x < 0 or y < 0 or x >= C.GRID_W or y >= C.GRID_H:
                    bad.append((x, y, "越界"))
                elif not z.cell_ok(x, y):
                    bad.append((x, y, "非可建/分区拒绝"))
                elif (x, y) in seen:
                    bad.append((x, y, "重叠:" + seen[(x, y)]))
                else:
                    seen[(x, y)] = f"{nm}@{it['gridX']},{it['gridY']}"
        if bad:
            hist = Counter(b[2].split(":")[0] for b in bad)
            vio.append({"index": idx, "name": nm, "gridX": it["gridX"], "gridY": it["gridY"],
                        "size": [w, h], "reason": hist.most_common(1)[0][0], "bad": len(bad)})
    return {"total": len(data["buildings"]), "violations": vio, "violationCount": len(vio),
            "badCellCount": sum(v["bad"] for v in vio)}


def classify(name):
    if name == "Road_01" or name.startswith("r55_boardwalk"):
        return "roads"
    if name in R60_STALL_TAGS:
        return "stalls"
    if name.startswith("r59_") or name in HOUSES:
        return "houses"
    if name in R60_TAGS or name in R56_SRC_RIGHT or name.startswith("r57r2_"):
        return "shops"
    if name.startswith("r54_") or name.startswith("r53_"):
        if "_tree" in name:
            return "trees"
        return "houses"
    if name.startswith("r58_tree") or "_tree_" in name or name.startswith("r55_tree"):
        return "trees"
    return "props"


def counts(data):
    c = Counter(classify(it["buildingName"]) for it in data["buildings"])
    for k in ("shops", "stalls", "houses", "trees", "props", "roads"):
        c.setdefault(k, 0)
    c["buildings"] = c["shops"] + c["stalls"] + c["houses"]
    c["entries"] = len(data["buildings"])
    return dict(c)


def save_layout(path, items):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({"version": 1, "buildings": items}, ensure_ascii=False, indent=1), encoding="utf-8")


def load_layout(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def cells_world_center(x0, y0, x1, y1):
    cx = (x0 + x1) * 0.5
    cy = (y0 + y1) * 0.5
    wx, wy = C.cell_corner_world(cx, cy)
    return round(wx, 4), round(wy, 4)


def cell_to_screen(gx, gy, camx, camy, ortho, w=1536, h=864):
    wx, wy = C.cell_corner_world(gx, gy)
    s = h / (2.0 * ortho)
    return int(round(w / 2 + (wx - camx) * s)), int(round(h / 2 - (wy - camy) * s))
