# -*- coding: utf-8 -*-
"""持有 Windows 命名互斥量 Local\\11days_R6_Unity_20261217，供 Unity/Player 采集与性能测量前后使用。"""
import ctypes
import time
from ctypes import wintypes

MUTEX_NAME = r"Local\11days_R6_Unity_20261217"
_k32 = ctypes.WinDLL("kernel32", use_last_error=True)
_k32.CreateMutexW.restype = wintypes.HANDLE
_k32.CreateMutexW.argtypes = [wintypes.LPVOID, wintypes.BOOL, wintypes.LPCWSTR]
_k32.WaitForSingleObject.restype = wintypes.DWORD
_k32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
_k32.ReleaseMutex.argtypes = [wintypes.HANDLE]
_k32.CloseHandle.argtypes = [wintypes.HANDLE]
ERROR_ALREADY_EXISTS = 183
WAIT_OBJECT_0 = 0
WAIT_ABANDONED = 0x80
WAIT_TIMEOUT = 0x102


class NamedMutex:
    def __init__(self, name=MUTEX_NAME, timeout_s=7200, quiet=False):
        self.name = name
        self.timeout_s = timeout_s
        self.quiet = quiet
        self.handle = None

    def __enter__(self):
        h = _k32.CreateMutexW(None, True, self.name)
        if not h:
            raise OSError("CreateMutexW failed: %d" % ctypes.get_last_error())
        err = ctypes.get_last_error()
        if err == ERROR_ALREADY_EXISTS:
            t0 = time.time()
            if not self.quiet:
                print("[mutex] waiting for", self.name, flush=True)
            while True:
                left = self.timeout_s - (time.time() - t0)
                if left <= 0:
                    _k32.CloseHandle(h)
                    raise TimeoutError("mutex timeout: " + self.name)
                r = _k32.WaitForSingleObject(h, max(1, int(left * 1000)))
                if r in (WAIT_OBJECT_0, WAIT_ABANDONED):
                    break
                if r == WAIT_TIMEOUT:
                    continue
                _k32.CloseHandle(h)
                raise OSError("WaitForSingleObject failed: %d" % ctypes.get_last_error())
        self.handle = h
        if not self.quiet:
            print("[mutex] acquired", self.name, flush=True)
        return self

    def __exit__(self, *exc):
        if self.handle:
            _k32.ReleaseMutex(self.handle)
            _k32.CloseHandle(self.handle)
            self.handle = None
            if not self.quiet:
                print("[mutex] released", self.name, flush=True)
        return False


if __name__ == "__main__":
    with NamedMutex():
        print("holding; Ctrl+C to release")
        try:
            while True:
                time.sleep(1)
        except KeyboardInterrupt:
            pass
