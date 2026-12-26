# -*- coding: utf-8 -*-
"""R12.0.1 Phase 0 entry: R12.0 audit + corrected B0/B1 baselines."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import audit  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=12)
    ap.add_argument("--static-only", action="store_true")
    a = ap.parse_args()
    if a.static_only:
        res = audit.static_audit()
        res["coverage"] = audit.coverage_audit()
        print(json.dumps({"runs": res["total_valid_nine_day_runs"], "dups": res["duplicates"],
                          "leakage": res["leakage"]}, ensure_ascii=False, indent=1))
        return
    res = audit.run_phase0(workers=a.workers)
    print(json.dumps(res.get("baseline_compare", {}), ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
