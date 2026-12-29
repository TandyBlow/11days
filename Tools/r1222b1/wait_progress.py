# -*- coding: utf-8 -*-
"""Foreground progress watcher for collect_real chain (prints on change, exits on done/timeout)."""
import argparse
import ctypes
import glob
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

NAMES = ["B_plan_01", "B_plan_02", "C_plan_01", "C_plan_02", "parity_full9"]


class MEM(ctypes.Structure):
    _fields_ = [("dwLength", ctypes.c_ulong), ("dwMemoryLoad", ctypes.c_ulong),
                ("ullTotalPhys", ctypes.c_ulonglong), ("ullAvailPhys", ctypes.c_ulonglong),
                ("ullTotalPageFile", ctypes.c_ulonglong), ("ullAvailPageFile", ctypes.c_ulonglong),
                ("ullTotalVirtual", ctypes.c_ulonglong), ("ullAvailVirtual", ctypes.c_ulonglong),
                ("ullAvailExtendedVirtual", ctypes.c_ulonglong)]


def mem_free_gb():
    m = MEM()
    m.dwLength = ctypes.sizeof(MEM)
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
    return round(m.ullAvailPhys / (1024.0 ** 3), 2)


def state():
    out = {}
    for n in NAMES:
        base = os.path.join(L.RAW, "real", n)
        od = os.path.join(base, "out")
        snaps = sorted(glob.glob(os.path.join(od, "r1222b1", "snapshot_*.json")))
        last = os.path.basename(snaps[-1]) if snaps else ""
        logp = os.path.join(od, "player.log")
        tail = ""
        if os.path.exists(logp):
            try:
                with open(logp, "rb") as f:
                    f.seek(max(0, os.path.getsize(logp) - 400))
                    lines = f.read().decode("utf-8", "replace").splitlines()
                tail = next((x for x in reversed(lines) if "[R5Full9]" in x), lines[-1] if lines else "")
            except OSError:
                pass
        out[n] = {"done": os.path.exists(os.path.join(base, "collect_manifest.json")), "snaps": len(snaps),
                  "last": last, "tail": tail[-120:]}
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--seconds", type=int, default=560)
    a = ap.parse_args()
    t0 = time.time()
    prev = None
    while True:
        st = state()
        key = {n: (v["done"], v["snaps"], v["last"]) for n, v in st.items()}
        active = [n for n in NAMES if not st[n]["done"]]
        if key != prev or time.time() - t0 > 0 and prev is None:
            cur = next((n for n in NAMES if not st[n]["done"] and (st[n]["snaps"] > 0 or os.path.exists(os.path.join(L.RAW, "real", n, "out")))), "")
            print("%s mem=%.2fGB disk=%.1fGB | %s" % (time.strftime("%H:%M:%S"), mem_free_gb(),
                                                      shutil.disk_usage(L.WT).free / 1024 ** 3,
                                                      " ".join("%s:%s" % (n, st[n]["snaps"]) for n in NAMES)), flush=True)
            if cur:
                print("   %s last=%s | %s" % (cur, st[cur]["last"], st[cur]["tail"]), flush=True)
            prev = key
        if not active:
            print("ALL DONE", flush=True)
            break
        if time.time() - t0 >= a.seconds:
            print("WAIT TIMEOUT (still running)", flush=True)
            break
        time.sleep(5)


if __name__ == "__main__":
    main()
