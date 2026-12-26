# -*- coding: utf-8 -*-
"""R12.0.1 Phase 7 entry: memory battle effects F0-F10."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import memory_battle  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=10)
    a = ap.parse_args()
    res = memory_battle.run_phase7(workers=a.workers)
    print(json.dumps(res, ensure_ascii=False))


if __name__ == "__main__":
    main()
