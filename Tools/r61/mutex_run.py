# -*- coding: utf-8 -*-
"""Run a command while holding the shared Unity named mutex Local\\11days_R6_Unity_20261217."""
import ctypes
import subprocess
import sys
import time

k32 = ctypes.windll.kernel32
MUTEX_NAME = "Local\\11days_R6_Unity_20261217"
WAIT_OBJECT_0 = 0x00000000
INFINITE = 0xFFFFFFFF
ABANDONED = 0x00000080


def main():
    if len(sys.argv) < 2:
        print("usage: mutex_run.py <cmd> [args...]")
        return 2
    h = k32.CreateMutexW(None, False, MUTEX_NAME)
    if not h:
        print("[mutex] CreateMutex failed", k32.GetLastError())
        return 3
    t0 = time.time()
    print("[mutex] waiting for " + MUTEX_NAME, flush=True)
    r = k32.WaitForSingleObject(h, INFINITE)
    if r not in (WAIT_OBJECT_0, ABANDONED):
        print("[mutex] acquire failed", r)
        k32.CloseHandle(h)
        return 4
    print("[mutex] acquired after %.1fs" % (time.time() - t0), flush=True)
    code = 0
    try:
        code = subprocess.call(sys.argv[1:])
    finally:
        k32.ReleaseMutex(h)
        k32.CloseHandle(h)
        print("[mutex] released exit=%s" % code, flush=True)
    return code


if __name__ == "__main__":
    sys.exit(main())
