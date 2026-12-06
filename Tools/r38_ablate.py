# -*- coding: utf-8 -*-
"""R38 A 基线消融：关闭 ControlNet / IP-Adapter 后重跑同一 A 图。
用法：python Tools/r38_ablate.py A_no_CN [A_no_IP A_plain] | measure
"""
from __future__ import annotations

import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r38_spike_hut as hut

ABLATIONS = {"A_no_CN": (0.0, 0.55), "A_no_IP": (0.55, 0.0), "A_plain": (0.0, 0.0)}


def wait_idle(timeout=2400):
    t0 = time.time()
    while time.time() - t0 < timeout:
        q = hut.get_json("/queue")
        if not q.get("queue_running") and not q.get("queue_pending"):
            return True
        print("busy, wait 60s", flush=True)
        time.sleep(60)
    return False


def run(names):
    hut.check_nodes()
    st = hut.stage()
    for name in names:
        cn, ip = ABLATIONS[name]
        wf = hut.build("A", st)
        wf["6c"]["inputs"]["strength"] = cn
        wf["10"]["inputs"]["weight"] = ip
        wait_idle()
        t0 = time.time()
        hut.run_wf(wf, name)
        print("WALL", name, round(time.time() - t0, 1), flush=True)


def measure():
    import calibrate_r38
    import verify_iso
    rows = {}
    for name in ["A"] + list(ABLATIONS) + ["inpaint_deck", "cheyenne"]:
        p = os.path.join(hut.SPIKE, "hut_%s_measure.png" % name)
        if not os.path.exists(p):
            continue
        rows[name] = {"verify_iso": verify_iso.analyze(p), "calibrate": calibrate_r38.calibrate(p)}
    out = os.path.join(hut.SPIKE, "ablation_measurements.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    print(json.dumps(rows, ensure_ascii=False, indent=1), flush=True)
    print("saved", out, flush=True)


def main():
    args = sys.argv[1:] or list(ABLATIONS)
    if args == ["measure"]:
        measure()
        return
    run(args)


if __name__ == "__main__":
    main()
