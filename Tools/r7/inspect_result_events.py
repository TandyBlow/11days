# -*- coding: utf-8 -*-
"""Print one sample event per type (and count) from a day10-result-1 replay JSON."""
import json
import sys
from collections import Counter, OrderedDict


def main():
    path = sys.argv[1]
    data = json.load(open(path, encoding="utf-8"))
    evs = data.get("events") or []
    counts = Counter(e.get("type") for e in evs)
    samples = OrderedDict()
    for e in evs:
        t = e.get("type")
        if t not in samples:
            samples[t] = e
    print("events:", len(evs), dict(counts))
    for t, e in samples.items():
        print("\n--", t)
        print(json.dumps(e, ensure_ascii=False))
    s = data.get("summary") or {}
    print("\nsummary keys:", list(s.keys()))
    for k in ("outcome", "ending", "r6LegacyEnding", "endingScheme", "durationSeconds", "fountainDurability", "fountainTier", "populationTotal", "strandedResidents", "dissipated", "rescued", "attacksLanded", "kiraCasts", "perWave", "endingEval"):
        if k in s:
            print(k, "=", json.dumps(s[k], ensure_ascii=False)[:400])
    d = data.get("diagnostics") or {}
    print("\nlayout:", json.dumps(d.get("layout"), ensure_ascii=False))
    print("population:", json.dumps(d.get("population"), ensure_ascii=False))


if __name__ == "__main__":
    main()
