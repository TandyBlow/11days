# -*- coding: utf-8 -*-
"""R12.0.1 Phase 6 entry: attack scaling T0-T8."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import attack_scale  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=10)
    a = ap.parse_args()
    res = attack_scale.run_phase6(workers=a.workers)
    print(json.dumps(res, ensure_ascii=False))


if __name__ == "__main__":
    main()
