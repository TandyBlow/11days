# -*- coding: utf-8 -*-
"""Run a command while holding the shared R6 Unity mutex."""
import ctypes
import subprocess
import sys
import time

MUTEX_NAME = "Local\\11days_R6_Unity_20261217"


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    k32 = ctypes.windll.kernel32
    k32.CreateMutexW.restype = ctypes.c_void_p
    k32.CreateMutexW.argtypes = [ctypes.c_void_p, ctypes.c_bool, ctypes.c_wchar_p]
    k32.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_uint]
    k32.ReleaseMutex.argtypes = [ctypes.c_void_p]
    k32.CloseHandle.argtypes = [ctypes.c_void_p]
    h = k32.CreateMutexW(None, False, MUTEX_NAME)
    if not h:
        print("CreateMutex failed")
        return 1
    t0 = time.time()
    r = k32.WaitForSingleObject(h, 0xFFFFFFFF)
    if r not in (0, 0x80):
        print("Wait failed", r)
        return 1
    waited = time.time() - t0
    if waited > 1.0:
        print("mutex acquired after %.1fs" % waited, flush=True)
    try:
        proc = subprocess.run(sys.argv[1:])
        return proc.returncode
    finally:
        k32.ReleaseMutex(h)
        k32.CloseHandle(h)


if __name__ == "__main__":
    sys.exit(main())
