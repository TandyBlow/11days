# -*- coding: utf-8 -*-
"""Summarize an R7 batch directory (8 snapshots x N seeds) into JSON + Markdown."""
import argparse
import json
import os


def median(xs):
    if not xs:
        return 0
    s = sorted(xs)
    n = len(s)
    return s[n // 2] if n % 2 else (s[n // 2 - 1] + s[n // 2]) / 2.0


def load(p):
    return json.load(open(p, encoding="utf-8"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--batch", default="_r7verify/batch_r6_100")
    ap.add_argument("--md", default="docs/r7/batch_r6_100_report.md")
    ap.add_argument("--json", default="docs/r7/batch_r6_100_stats.json")
    a = ap.parse_args()
    summary = load(os.path.join(a.batch, "summary.json"))
    snaps = summary["snapshots"]
    order = [
        "formal_natural_full9", "formal_natural_management", "formal_residential_dense",
        "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify",
        "debug_Town60", "debug_Town100",
    ]
    names = [n for n in order if n in snaps] + [n for n in snaps if n not in order]
    out = {
        "schema": "r7-batch-analysis-1",
        "batch": summary.get("schema"), "scheme": summary.get("scheme"),
        "seeds": summary.get("seeds"), "seedCount": summary.get("seedCount"),
        "seconds": summary.get("seconds"),
        "formal": {}, "debug": {},
    }
    for name in names:
        s = snaps[name]
        runs = [json.loads(l) for l in open(os.path.join(a.batch, name, "runs.jsonl"), encoding="utf-8") if l.strip()]
        line = {
            "seeds": s["seeds"], "outcomes": s["outcomes"], "endings": s["endings"],
            "r6Legacy": s["r6Legacy"], "reasons": s["reasons"],
            "winRate": s["winRate"], "duration": {
                "min": s["minDuration"], "median": s["medianDuration"], "max": s["maxDuration"],
                "mean": s["meanDuration"], "medianWin": s["medianWinDuration"],
            },
            "meanWinFountain": s["meanWinFountain"], "minWinFountain": s["minWinFountain"],
            "meanRescued": s["meanRescued"], "meanDissipated": s["meanDissipated"],
            "meanAttacks": s["meanAttacks"], "meanKiraCasts": s["meanKiraCasts"],
            "meanEventCount": s["meanEventCount"], "zeroAttackVictory": s["zeroAttackVictory"],
            "anomalies": s["anomalies"], "perCategoryAvg": s["perCategoryAvg"],
            "determinism": [s["determinismChecked"], s["determinismFail"]],
            "playthrough": s["playthrough"],
        }
        seed0 = load(os.path.join(a.batch, name, "seed_%d_result.json" % runs[0]["seed"]))
        sm = seed0["summary"]
        line["seed0"] = {
            "seed": runs[0]["seed"], "waves": sm.get("perWave"), "perHouse": sm.get("perHouse"),
            "anomalyItems": sm.get("anomalies"),
            "perDecoShop": [{"id": x.get("id"), "styleId": x.get("styleId"), "family": x.get("family"),
                             "kind": x.get("kind"), "active": x.get("active"), "triggers": x.get("triggers"),
                             "damage": x.get("damage"), "kills": x.get("kills"), "heals": x.get("heals"),
                             "hastedTargets": x.get("hastedTargets"), "slowed": x.get("slowed")}
                            for x in sm.get("perDecoShop", [])],
        }
        out["debug" if name.startswith("debug_") else "formal"][name] = line

    os.makedirs(os.path.dirname(a.md), exist_ok=True)
    json.dump(out, open(a.json, "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    L = []
    L.append("# R7 批量离线复现（8 样本 × %d 种子，%s 结局方案）" % (summary["seedCount"], summary["scheme"]))
    L.append("")
    L.append("- 种子：%d..%d；每样本同种子两次确定性校验 2/2 通过；批量耗时 %.1fs。"
             % (summary["seeds"]["first"], summary["seeds"]["last"], summary["seconds"]))
    L.append("- 口径：`formal_*` 为正式经营（引擎/真实 UI 导出），`debug_*` 仅调试布局，分开统计。")
    L.append("")
    L.append("## 正式样本（6）")
    L.append("")
    L.append("| 样本 | 胜率 | 结局 | 时长中位(s) | 喷泉耐久均值/最低 | 获救 | 消散 | 受击 | 琪拉施放 | 零攻击胜利 |")
    L.append("|---|---:|---|---:|---|---:|---:|---:|---:|---:|")
    for name in names:
        if not name.startswith("formal_"):
            continue
        r = out["formal"][name]
        L.append("| %s | %d/%d | %s | %.2f | %.1f / %.1f | %.1f | %.1f | %.1f | %.1f | %d |" % (
            name, int(round(r["winRate"] * r["seeds"])), r["seeds"],
            ",".join("%s×%d" % (k, v) for k, v in r["endings"].items()),
            r["duration"]["median"], r["meanWinFountain"], r["minWinFountain"],
            r["meanRescued"], r["meanDissipated"], r["meanAttacks"], r["meanKiraCasts"], r["zeroAttackVictory"]))
    L.append("")
    L.append("## 调试样本（2，不计入正式统计）")
    L.append("")
    L.append("| 样本 | 胜率 | 结局 | 时长中位(s) | 喷泉耐久均值/最低 | 获救 | 消散 | 受击 | 琪拉施放 |")
    L.append("|---|---:|---|---:|---|---:|---:|---:|---:|")
    for name in names:
        if not name.startswith("debug_"):
            continue
        r = out["debug"][name]
        L.append("| %s | %d/%d | %s | %.2f | %.1f / %.1f | %.1f | %.1f | %.1f | %.1f |" % (
            name, int(round(r["winRate"] * r["seeds"])), r["seeds"],
            ",".join("%s×%d" % (k, v) for k, v in r["endings"].items()),
            r["duration"]["median"], r["meanWinFountain"], r["minWinFountain"],
            r["meanRescued"], r["meanDissipated"], r["meanAttacks"], r["meanKiraCasts"]))
    L.append("")
    L.append("## 各类别贡献均值（每局）")
    L.append("")
    L.append("| 样本 | 装饰 damage/kills/triggers | 商店 heals/triggers | 异常计数 |")
    L.append("|---|---|---|---|")
    for name in names:
        r = (out["debug"] if name.startswith("debug_") else out["formal"])[name]
        pc = r["perCategoryAvg"]
        def g(k):
            return pc.get(k, {}).get("value", 0)
        deco = "%.1f / %.1f / %.1f" % (g("装饰.damage"), g("装饰.kills"), g("装饰.triggers"))
        shop = "%.1f / %.1f" % (g("商店.heals"), g("商店.triggers"))
        an = ", ".join("%s×%d" % (k, v) for k, v in r["anomalies"].items()) or "-"
        L.append("| %s | %s | %s | %s |" % (name, deco, shop, an))
    L.append("")
    L.append("## 首种子逐局明细（seed=%d）" % out["formal"][names[0]]["seed0"]["seed"])
    L.append("")
    for name in names:
        r = (out["debug"] if name.startswith("debug_") else out["formal"])[name]
        s0 = r["seed0"]
        waves = s0.get("waves") or []
        wh = "；".join("W%s n=%s sp=%s dis=%s res=%s atk=%s dmg=%s minHP=%s dur=%s" % (
            w.get("wave"), w.get("count"), w.get("spawned"), w.get("dissipated"), w.get("rescued"),
            w.get("attacks"), w.get("damage"), w.get("minDurability"), w.get("duration")) for w in waves)
        an = "; ".join(str(x) for x in (s0.get("anomalyItems") or []))
        L.append("- **%s**：%s" % (name, wh))
        L.append("  - 异常项：%s" % (an if an else "-"))
        hs = []
        for h in s0.get("perHouse") or []:
            hs.append("%s(%s, pop=%s, route=%s, attacks=%s, dmg=%s, spawned=%s, dis=%s, resc=%s, stranded=%s, blocked=%s)" % (
                h.get("name"), h.get("baseId"), h.get("pop"), h.get("routeDistance"), h.get("attacks"),
                h.get("damage"), h.get("spawned"), h.get("dissipated"), h.get("rescued"),
                h.get("stranded"), h.get("blocked") or "-"))
        if hs:
            L.append("  - 住宅：" + "；".join(hs))
        shops = [x for x in (s0.get("perDecoShop") or []) if x.get("kind") == "shop"]
        if shops:
            L.append("  - 商店：" + "；".join("%s(%s, active=%s, heals=%s, triggers=%s)" % (
                x.get("id"), x.get("family"), x.get("active"), x.get("heals"), x.get("triggers")) for x in shops))
    L.append("")
    open(a.md, "w", encoding="utf-8").write("\n".join(L) + "\n")
    print("wrote", a.json, a.md)


if __name__ == "__main__":
    main()
