# -*- coding: utf-8 -*-
"""Dismiss a non-secure screensaver with a 1px relative mouse move on the current input desktop (test setup)."""
import ctypes, ctypes.wintypes as wt, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
ULONG_PTR = ctypes.c_size_t
DESKTOP_READOBJECTS = 0x0001
DESKTOP_WRITEOBJECTS = 0x0080
DESKTOP_SWITCHDESKTOP = 0x0100


class MOUSEINPUT(ctypes.Structure):
    _fields_ = [("dx", wt.LONG), ("dy", wt.LONG), ("mouseData", wt.DWORD), ("dwFlags", wt.DWORD),
                ("time", wt.DWORD), ("dwExtraInfo", ULONG_PTR)]


class KEYBDINPUT(ctypes.Structure):
    _fields_ = [("wVk", wt.WORD), ("wScan", wt.WORD), ("dwFlags", wt.DWORD), ("time", wt.DWORD), ("dwExtraInfo", ULONG_PTR)]


class HARDWAREINPUT(ctypes.Structure):
    _fields_ = [("uMsg", wt.DWORD), ("wParamL", wt.WORD), ("wParamH", wt.WORD)]


class _INPUTUNION(ctypes.Union):
    _fields_ = [("mi", MOUSEINPUT), ("ki", KEYBDINPUT), ("hi", HARDWAREINPUT)]


class INPUT(ctypes.Structure):
    _fields_ = [("type", wt.DWORD), ("u", _INPUTUNION)]


user32.OpenInputDesktop.restype = wt.HANDLE
user32.GetUserObjectInformationW.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_void_p, wt.DWORD, ctypes.POINTER(wt.DWORD)]
user32.SetThreadDesktop.argtypes = [wt.HANDLE]
user32.SendInput.argtypes = [wt.UINT, ctypes.POINTER(INPUT), ctypes.c_int]
user32.SendInput.restype = wt.UINT


def desktop_name():
    h = user32.OpenInputDesktop(0, False, DESKTOP_READOBJECTS)
    if not h:
        return "?"
    buf = ctypes.create_unicode_buffer(128)
    need = wt.DWORD()
    user32.GetUserObjectInformationW(h, 2, buf, 256, ctypes.byref(need))
    user32.CloseDesktop(h)
    return buf.value


def main():
    try:
        user32.SetProcessDPIAware()
    except Exception:
        pass
    before = desktop_name()
    print("before", repr(before))
    if before.startswith("Default"):
        print("already_default")
        return
    h = user32.OpenInputDesktop(0, False, DESKTOP_READOBJECTS | DESKTOP_WRITEOBJECTS | DESKTOP_SWITCHDESKTOP)
    if not h:
        print("open_input_desktop_failed", ctypes.GetLastError())
        return
    ok = user32.SetThreadDesktop(h)
    print("set_thread_desktop", bool(ok), ctypes.GetLastError())
    for i in range(3):
        inp = INPUT()
        inp.type = 0
        inp.u.mi.dx = 1 if i % 2 == 0 else -1
        inp.u.mi.dy = 0
        inp.u.mi.mouseData = 0
        inp.u.mi.dwFlags = 0x0001
        inp.u.mi.time = 0
        inp.u.mi.dwExtraInfo = 0
        n = user32.SendInput(1, ctypes.byref(inp), ctypes.sizeof(INPUT))
        print("send", i, n, ctypes.GetLastError())
        time.sleep(0.15)
    time.sleep(0.8)
    print("after", repr(desktop_name()))


if __name__ == "__main__":
    main()
