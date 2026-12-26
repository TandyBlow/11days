# -*- coding: utf-8 -*-
"""R12.0.1 Phase 8 entry: adversarial strategies and automated search."""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from r1201lib import adversarial  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=18)
    ap.add_argument("--search-n", type=int, default=adversarial.SEARCH_N)
    a = ap.parse_args()
    res = adversarial.run_phase8(workers=a.workers, search_n=a.search_n)
    print(json.dumps(res, ensure_ascii=False))


if __name__ == "__main__":
    main()
