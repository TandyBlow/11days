# -*- coding: utf-8 -*-
"""Watch a player.log for marker lines until a stop marker or timeout."""
import argparse
import ctypes
import os
import sys
import time


class MEM(ctypes.Structure):
    _fields_ = [("dwLength", ctypes.c_ulong), ("dwMemoryLoad", ctypes.c_ulong),
                ("ullTotalPhys", ctypes.c_ulonglong), ("ullAvailPhys", ctypes.c_ulonglong),
                ("ullTotalPageFile", ctypes.c_ulonglong), ("ullAvailPageFile", ctypes.c_ulonglong),
                ("ullTotalVirtual", ctypes.c_ulonglong), ("ullAvailVirtual", ctypes.c_ulonglong),
                ("ullAvailExtendedVirtual", ctypes.c_ulonglong)]


def mem_gb():
    m = MEM()
    m.dwLength = ctypes.sizeof(MEM)
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
    return round(m.ullAvailPhys / (1024.0 ** 3), 2)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("log")
    ap.add_argument("--grep", default="FAILED|place retry|action exception|R5Full9] day=")
    ap.add_argument("--stop", default="")
    ap.add_argument("--seconds", type=int, default=560)
    a = ap.parse_args()
    pats = [p for p in a.grep.split("|") if p]
    t0 = time.time()
    pos = 0
    while True:
        if os.path.exists(a.log):
            with open(a.log, "rb") as f:
                f.seek(pos)
                data = f.read()
            pos += len(data)
            for line in data.decode("utf-8", "replace").splitlines():
                if any(p in line for p in pats):
                    print(line[:400], flush=True)
                    if a.stop and a.stop in line:
                        print("STOP MARKER", flush=True)
                        return
        if time.time() - t0 >= a.seconds:
            print("WATCH TIMEOUT mem=%.2f" % mem_gb(), flush=True)
            return
        time.sleep(2)


if __name__ == "__main__":
    main()
