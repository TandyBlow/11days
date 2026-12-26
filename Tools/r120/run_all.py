# -*- coding: utf-8 -*-
"""R12.0 reproducible entry points.

Quick smoke:
  python Tools/r120/run_all.py --quick
Full run (resumable; checkpoints under _r120/full/checkpoints):
  python Tools/r120/run_all.py --full --workers 4
"""
import argparse
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
PY = sys.executable


def run(cmd, env=None):
    print(">>", " ".join(cmd), flush=True)
    r = subprocess.run(cmd, cwd=ROOT, env=env)
    if r.returncode != 0:
        raise SystemExit("command failed: %s" % " ".join(cmd))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--quick", action="store_true")
    ap.add_argument("--full", action="store_true")
    ap.add_argument("--workers", type=int, default=4)
    ap.add_argument("--skip-report", action="store_true")
    a = ap.parse_args()
    t0 = time.time()
    env = dict(os.environ)
    env["PYTHONPATH"] = HERE + os.pathsep + env.get("PYTHONPATH", "")
    if a.quick:
        run([PY, os.path.join(HERE, "tests", "test_r120.py")], env)
        run([PY, os.path.join(HERE, "run_experiments.py"), "--quick", "--workers", str(a.workers)], env)
        run([PY, os.path.join(HERE, "run_metrics.py"), "--out", os.path.join(ROOT, "_r120", "quick"),
             "--only", "baseline,exploits", "--workers", str(a.workers)], env)
        print("QUICK DONE", round(time.time() - t0, 1), "s")
        return
    if a.full:
        run([PY, os.path.join(HERE, "tests", "test_r120.py")], env)
        run([PY, os.path.join(HERE, "run_experiments.py"), "--workers", str(a.workers),
             "--out", os.path.join(ROOT, "_r120", "full")], env)
        run([PY, os.path.join(HERE, "run_extras.py"), "--workers", str(a.workers),
             "--out", os.path.join(ROOT, "_r120", "full"), "--only",
             "m3_overrides,designs,search_extra,m2_roads,validation_holdout"], env)
        run([PY, os.path.join(HERE, "run_metrics.py"), "--workers", str(a.workers),
             "--out", os.path.join(ROOT, "_r120", "full")], env)
        run([PY, os.path.join(HERE, "combo_cases.py")], env)
        if not a.skip_report:
            run([PY, os.path.join(HERE, "report.py")], env)
            run([PY, os.path.join(HERE, "make_reports.py")], env)
            run([PY, os.path.join(HERE, "make_docs.py")], env)
        print("FULL DONE", round(time.time() - t0, 1), "s")
        return
    ap.print_help()


if __name__ == "__main__":
    main()
