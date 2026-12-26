# -*- coding: utf-8 -*-
"""R12.0.1 Phase 2 entry: street combos."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import combos2  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=14)
    ap.add_argument("--smoke", action="store_true")
    a = ap.parse_args()
    if a.smoke:
        rows = combos2.catalog_audit()
        farm = combos2.rebate_farming_check()
        print("catalog", len(rows), "farming", json.dumps(farm, ensure_ascii=False))
        return
    res = combos2.run_phase2(workers=a.workers)
    print(json.dumps({"n_valid": res["n_valid"], "farming": res["farming"]}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
