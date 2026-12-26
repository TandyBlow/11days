# -*- coding: utf-8 -*-
"""R12.1: merge independent art measurements into Assets/Resources/R115/visual_fit.json (idempotent from backup)."""
import copy
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
VF = ROOT / "Assets/Resources/R115/visual_fit.json"
BAK = ROOT / "_r121_staging/backup/visual_fit_before_r121.json"
MEAS = HERE / "out/R121_art_measurement.json"
APPLY = "--apply" in sys.argv

BASIS = "R12.1 独立测量：PNG alpha>=128 下轮廓两条 ±0.5 斜率边拟合 + LSD 结构线；等比缩放贴合零越界（Tools/r121/measure_art.py）"
SLOT_KEYS = [
    ("rawW", "rawW", "rawW1"), ("rawH", "rawH", "rawH1"),
    ("rawU0", "rawU0", "rawU01"), ("rawV0", "rawV0", "rawV01"), ("rawU1", "rawU1", "rawU11"), ("rawV1", "rawV1", "rawV11"),
    ("werr", "werr", "werr1"), ("derr", "derr", "derr1"), ("centerErr", "centerErr", "centerErr1"),
    ("overflow", "overflow", "overflow1"), ("iou", "iou", "iou1"), ("iouMin", "iouMin", "iouMin1"),
    ("fixedW", "fixedW", "fixedW1"), ("fixedD", "fixedD", "fixedD1"),
    ("scale", "scale", "scale1"), ("dx", "dx", "dx1"), ("dy", "dy", "dy1"),
    ("groundPoly", "groundPoly0", "groundPoly1"),
]


def load_meas():
    data = json.load(open(MEAS, encoding="utf-8"))
    return {r["sprite"]: r for r in data["rows"]}


def apply_slot(e, rec, slot):
    sfx = "" if slot == 0 else "1"
    quad = rec["quad"]
    us = quad[0::2]
    vs = quad[1::2]
    vals = {
        "rawW": rec["raw_W"], "rawH": rec["raw_D"],
        "rawU0": round(min(us), 4), "rawV0": round(min(vs), 4), "rawU1": round(max(us), 4), "rawV1": round(max(vs), 4),
        "werr": round(rec["post_werr_pct"] / 100.0, 4), "derr": round(rec["post_derr_pct"] / 100.0, 4),
        "centerErr": round(rec["post_center_err"], 4), "overflow": round(rec["post_overflow"], 4),
        "iou": round(rec["post_iou"], 4), "iouMin": rec["iou_min"],
        "fixedW": round(rec["post_W"], 3), "fixedD": round(rec["post_D"], 3),
        "scale": rec["fit_s"], "dx": rec["fit_dx"], "dy": rec["fit_dy"],
        "groundPoly": [round(v, 4) for v in quad],
    }
    for k, k0, k1 in SLOT_KEYS:
        e[k0 if slot == 0 else k1] = vals[k]


def set_fit_status(e, recs):
    all_identity = all(r["fit_status"] == "identity_passed" for r in recs)
    e["status"] = "passed" if all_identity else "fixed_and_passed"
    e["needsRedraw"] = False
    e["basis"] = BASIS
    e["confidence"] = "high"


def refresh_raw_bounds(e):
    flat = e.get("groundPoly0") or []
    us = flat[0::2]
    vs = flat[1::2]
    if us and vs:
        e["groundW"] = round(max(us) - min(us), 4)
        e["groundD"] = round(max(vs) - min(vs), 4)
        e["groundCenterU"] = round((max(us) + min(us)) * 0.5, 4)
        e["groundCenterV"] = round((max(vs) + min(vs)) * 0.5, 4)


def update_entry(e, recs_by_slot, note, single=False):
    # recs_by_slot: {0: rec, 1: rec}
    for slot in (0, 1):
        r = recs_by_slot.get(slot if not single else 0)
        apply_slot(e, r, slot)
    set_fit_status(e, list(recs_by_slot.values()))
    e["note"] = note
    refresh_raw_bounds(e)


def make_variant(base_entry, vid, recs_by_slot, note):
    e = copy.deepcopy(base_entry)
    e["id"] = vid
    update_entry(e, recs_by_slot, note)
    return e


def main():
    rows = load_meas()
    src = BAK if BAK.exists() else VF
    vf = json.load(open(src, encoding="utf-8"))
    by = {e["id"]: e for e in vf["entries"]}

    def R(sprite):
        return rows[sprite]

    # multi-orientation resources fully replaced
    for rid, o0, o1, note in [
        ("r60_clock_shop", "r60_clock_shop_o0", "r60_clock_shop_o1", "R12.1 Blender 水彩新稿：双朝向，墙体/屋脊方向 <=0.1°；零越界"),
        ("r60_instrument_shop", "r60_instrument_shop_o0", "r60_instrument_shop_o1", "R12.1 Blender 水彩新稿：双朝向，墙体/屋脊方向 <=0.1°；零越界"),
        ("r60_seafood_restaurant", "r60_seafood_restaurant_o0", "r60_seafood_restaurant_o1", "R12.1 Blender 水彩新稿：双朝向，墙体/屋脊方向 <=0.1°；零越界"),
        ("r59_white_stone_cottage", "r59_white_stone_cottage_o0", "r59_white_stone_cottage_o1", "R12.1 水彩重绘：双朝向，方向 <=1.7°；按朝向拟合零越界"),
        ("r60_fish_stall", "r60_fish_stall_o0", "r60_fish_stall_o1", "R12.1 水彩重绘：开放摊位，双朝向，2×2 内贴合零越界（IoU 阈值 0.75）"),
    ]:
        update_entry(by[rid], {0: R(o0), 1: R(o1)}, note)

    # single-orientation resources
    for rid, sprite, note in [
        ("villa", "villa_o0", "R12.1 水彩重绘：单朝向，墙体 <=1.2°；等比 0.977 贴合零越界"),
        ("courtyard_house", "courtyard_house_o0", "R12.1 水彩重绘：单朝向，墙体 <=1.5°；等比 0.979 贴合零越界"),
        ("harbor_hut", "harbor_hut_o0", "R12.1 水彩重绘：单朝向，墙体 <=1.1°；等比 1.004 贴合零越界"),
        ("coastal_restaurant", "coastal_restaurant_o0", "R12.1 水彩重绘：单朝向，墙体 <=1.2°；等比 0.990 贴合零越界"),
    ]:
        update_entry(by[rid], {0: R(sprite)}, note, single=True)

    # shared R56 entries: base entry keeps old variants, variants array carries refit per replaced variant
    variants = []
    f0 = make_variant(by["flower_shop"], "flower_shop_v0", {0: R("flower_shop_v0_o0"), 1: R("flower_shop_v0_o1")},
                      "R12.1 水彩重绘 v0：双朝向，墙体/屋顶 <=1.0°；等比贴合零越界")
    f1 = make_variant(by["flower_shop"], "flower_shop_v1", {0: R("flower_shop_v1_o0"), 1: R("flower_shop_v1_o1")},
                      "R12.1 水彩重绘 v1（蓝紫）：双朝向，墙体/屋顶 <=1.2°；等比贴合零越界")
    f2 = make_variant(by["flower_shop"], "flower_shop_v2", {0: R("flower_shop_v2_o0"), 1: R("flower_shop_v2_o1")},
                      "R12.1 水彩重绘 v2（暖红）：双朝向，墙体/屋顶 <=0.9°；等比贴合零越界")
    # base flower_shop mirrors v0 as catalog/default fallback
    for k, v in f0.items():
        by["flower_shop"][k] = copy.deepcopy(v)
    by["flower_shop"]["id"] = "flower_shop"
    by["flower_shop"]["note"] = "R12.1 三套外观均重绘，按变体分别拟合零越界（见 variants）；默认回退 v0"
    variants += [f0, f1, f2]
    variants.append(make_variant(by["fish_shop"], "fish_shop_v0", {0: R("fish_shop_v0_o0"), 1: R("fish_shop_v0_o1")},
                                 "R12.1 水彩重绘 v0：双朝向，墙体 <=1.4°；等比贴合零越界；v1/v2 保留旧图恒等"))
    by["fish_shop"]["note"] = "R12.1：v0 重绘按变体拟合；v1/v2 保留旧图恒等通过"
    variants.append(make_variant(by["cafe"], "cafe_v2", {0: R("cafe_v2_o0"), 1: R("cafe_v2_o1")},
                                 "R12.1 水彩重绘 v2：双朝向，墙体/屋顶 <=1.3°；等比贴合零越界；v0/v1 保留旧图恒等"))
    by["cafe"]["note"] = "R12.1：v2 重绘按变体拟合；v0/v1 保留旧图恒等通过"

    vf["variants"] = variants
    if APPLY:
        BAK.parent.mkdir(parents=True, exist_ok=True)
        if not BAK.exists():
            BAK.write_bytes(VF.read_bytes())
        with open(VF, "w", encoding="utf-8") as f:
            json.dump(vf, f, ensure_ascii=False, indent=1)
            f.write("\n")
    print("mode", "APPLY" if APPLY else "dry", "entries", len(vf["entries"]), "variants", len(variants))
    for e in vf["entries"]:
        if e["id"] in ("villa", "courtyard_house", "flower_shop", "r60_fish_stall", "r60_clock_shop", "r60_instrument_shop",
                       "r60_seafood_restaurant", "cafe", "r59_white_stone_cottage", "fish_shop", "harbor_hut", "coastal_restaurant"):
            print(" ", e["id"], e["status"], "s", e["scale"], e["scale1"], "dx", e["dx"], e["dx1"], "dy", e["dy"], e["dy1"],
                  "W", e["groundW"], "D", e["groundD"])
    for e in variants:
        print("  V", e["id"], e["status"], "s", e["scale"], e["scale1"], "iou", e["iou"], e["iou1"], "ov", e["overflow"], e["overflow1"])


if __name__ == "__main__":
    main()
