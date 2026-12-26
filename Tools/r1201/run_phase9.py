# -*- coding: utf-8 -*-
"""R12.0.1 Phase 9 entry: joint experiments B0-B10."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import joint  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=18)
    ap.add_argument("--skip-econ", action="store_true")
    ap.add_argument("--skip-battle", action="store_true")
    a = ap.parse_args()
    res = joint.run_phase9(workers=a.workers, skip_econ=a.skip_econ, skip_battle=a.skip_battle)
    print(json.dumps(res, ensure_ascii=False))


if __name__ == "__main__":
    main()
