# -*- coding: utf-8 -*-
"""R12.0.1 Phase 1 entry: dynamic district needs."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import districts  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=14)
    ap.add_argument("--stability-only", action="store_true")
    a = ap.parse_args()
    if a.stability_only:
        rows, summ = districts.stability_table()
        print(json.dumps(summ, ensure_ascii=False, indent=1))
        return
    res = districts.run_phase1(workers=a.workers)
    print(json.dumps({k: v for k, v in res.items() if k != "agg"}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
