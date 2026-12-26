# -*- coding: utf-8 -*-
"""R12.0.1 Phase 5 entry: memory system K0-K8, retention, exploits."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import memory  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=10)
    ap.add_argument("--smoke", action="store_true")
    a = ap.parse_args()
    if a.smoke:
        r = memory.run_memory_job({"k": "K8", "strategy": "balanced", "seed": 1101})
        print(json.dumps({k: r.get(k) for k in ("valid", "error", "memory_events_total", "count_build",
                                                "count_combo", "count_need", "count_operation", "count_service",
                                                "count_district", "retained_permanent", "retained_building_bound")},
                         ensure_ascii=False))
        if not r.get("valid"):
            print(r.get("trace"))
        return
    res = memory.run_phase5(workers=a.workers)
    print(json.dumps({"n_valid": res["n_valid"]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
