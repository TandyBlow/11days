# -*- coding: utf-8 -*-
"""R12.0.1 Phase 3 entry: redevelopment value."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import redev2  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=12)
    ap.add_argument("--smoke", action="store_true")
    a = ap.parse_args()
    if a.smoke:
        st = redev2.natural_states()[2]
        r = redev2.run_state_job(st)
        print(json.dumps({"valid": r.get("valid"), "rows": len(r.get("rows", [])), "error": r.get("error")},
                         ensure_ascii=False))
        return
    res = redev2.run_phase3(workers=a.workers)
    print(json.dumps({"n_rows": res["n_rows"], "natural_value": res["natural_value"]}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
