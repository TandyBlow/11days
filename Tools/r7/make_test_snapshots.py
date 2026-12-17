# -*- coding: utf-8 -*-
"""Build synthetic test-only snapshots for edge cases and ending verification.

These are NOT gameplay samples and never enter the day-9 town exports or formal
statistics. They derive from formal fixtures (same real layout) with explicit edits:
pop/road/decoration/heart removal or addition, marked in note/source.
"""
import argparse
import copy
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
SNAP_DIR = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "snapshots")


def load(name):
    return json.load(open(os.path.join(SNAP_DIR, name + ".json"), encoding="utf-8"))


def mark(d, tid, base, note):
    d["id"] = tid
    d["title"] = "测试用 · " + tid
    d["note"] = note
    d["source"] = "synthetic_test_fixture:" + tid + " (derived from " + base + ", not a gameplay sample)"


def decode_land(d):
    w, h = d["width"], d["height"]
    cells = [0] * (w * h)
    p = 0
    for pair in d.get("terrain", {}).get("rle", []):
        code, n = int(pair[0]), int(pair[1])
        for k in range(min(n, w * h - p)):
            cells[p] = code
            p += 1
    return cells


def occupied_rects(d, pad=0):
    rects = []
    for b in d["buildings"]:
        rects.append((b["x"] - pad, b["y"] - pad, b["w"] + 2 * pad, b["h"] + 2 * pad))
    f = d["fountain"]
    rects.append((f["x"] - pad, f["y"] - pad, f["w"] + 2 * pad, f["h"] + 2 * pad))
    return rects


def overlap(a, b):
    return not (a[0] + a[2] <= b[0] or b[0] + b[2] <= a[0] or a[1] + a[3] <= b[1] or b[1] + b[3] <= a[1])


def find_free_rect(d, w, h, prefer_r=10):
    land = decode_land(d)
    W, H = d["width"], d["height"]
    occ = occupied_rects(d, pad=1)
    f = d["fountain"]
    cx, cy = f["x"] + f["w"] // 2, f["y"] + f["h"] // 2
    best = None
    bestd = 1e9
    for y in range(1, H - h - 1):
        for x in range(1, W - w - 1):
            r = (x, y, w, h)
            if any(overlap(r, o) for o in occ):
                continue
            ok = True
            for yy in range(y, y + h):
                for xx in range(x, x + w):
                    if land[yy * W + xx] != 0:
                        ok = False
                        break
                if not ok:
                    break
            if not ok:
                continue
            dist = abs(x + w / 2 - cx) + abs(y + h / 2 - cy)
            if dist < bestd:
                bestd = dist
                best = r
    return best


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(ROOT, "_r7verify", "test_snapshots"))
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    out = {}

    # 1. zero population: residences removed
    d = load("formal_natural_full9")
    d["buildings"] = [b for b in d["buildings"] if b.get("kind") != "residence"]
    d["populationTotal"] = 0
    mark(d, "test_empty_zero_pop", "formal_natural_full9", "测试样本：移除全部住宅，人口 0（非正式游戏样本）")
    out["test_empty_zero_pop"] = d

    # 2. no roads: residences exist but cannot reach fountain
    d = load("formal_natural_full9")
    d["buildings"] = [b for b in d["buildings"] if b.get("kind") != "road"]
    mark(d, "test_blocked_no_road", "formal_natural_full9", "测试样本：移除全部道路，住宅入口无法连通喷泉（非正式游戏样本）")
    out["test_blocked_no_road"] = d

    # 3. zero defense: no decorations and no shops (houses/roads/farms only)
    d = load("formal_natural_full9")
    d["buildings"] = [b for b in d["buildings"] if b.get("kind") not in ("decoration", "shop")]
    mark(d, "test_zero_defense", "formal_natural_full9", "测试样本：移除装饰与商店，仅住宅/道路/农田（非正式游戏样本）")
    out["test_zero_defense"] = d

    # 4. entry blocked: remove only the two roads touching harbor_hut (28,47); garden_cabin stays reachable
    d = load("formal_natural_full9")
    d["buildings"] = [b for b in d["buildings"] if not (b.get("kind") == "road" and b.get("uid") in (2, 8))]
    mark(d, "test_entry_blocked", "formal_natural_full9", "测试样本：移除港口小屋两侧相邻道路（uid 2/8），入口不可达；另一住宅仍连通（非正式游戏样本）")
    out["test_entry_blocked"] = d

    # 5. NG+ with Heart of the Sea for true-ending path verification
    d = load("formal_natural_management")
    d["playthrough"] = 2
    d["hasHeartOfSea"] = True
    rect = find_free_rect(d, 8, 8)
    if rect is not None:
        uid = max(b.get("uid", 0) for b in d["buildings"]) + 10
        d["buildings"].append({
            "id": "heart_of_sea", "uid": uid, "kind": "other", "defId": "heart_of_sea",
            "baseId": "heart_of_sea", "styleId": "heart_of_sea", "name": "海洋之心",
            "x": rect[0], "y": rect[1], "w": 8, "h": 8, "rot": 0, "isTrue": False,
        })
        mark(d, "test_ngplus_heart_management", "formal_natural_management", "测试样本：二周目 + 海洋之心（自然经营布局；非正式游戏样本）")
        out["test_ngplus_heart_management"] = d

    for name, d in out.items():
        json.dump(d, open(os.path.join(a.out, name + ".json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("wrote", name, "buildings", len(d["buildings"]), "pop", d.get("populationTotal"), "heart", d.get("hasHeartOfSea"))
    print("out", a.out)


if __name__ == "__main__":
    main()
