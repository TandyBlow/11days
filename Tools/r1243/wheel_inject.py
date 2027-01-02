# -*- coding: utf-8 -*-
"""Runs on an isolated Win32 desktop; injects real wheel/mouse events into the game window."""
import ctypes, ctypes.wintypes as wt, json, os, sys, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
try:
    user32.SetProcessDPIAware()
except Exception:
    pass

ULONG_PTR = ctypes.c_size_t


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


INPUT_MOUSE = 0
MOUSEEVENTF_WHEEL = 0x0800
MOUSEEVENTF_MOVE = 0x0001
MOUSEEVENTF_ABSOLUTE = 0x8000
SW_RESTORE = 9
SW_SHOW = 5
SWP_NOSIZE = 0x0001
SWP_NOMOVE = 0x0002
HWND_TOPMOST = -1
HWND_NOTOPMOST = -2
GWL_EXSTYLE = -20
WS_EX_TOPMOST = 0x00000008

user32.GetClientRect.argtypes = [wt.HWND, ctypes.POINTER(wt.RECT)]
user32.ClientToScreen.argtypes = [wt.HWND, ctypes.POINTER(wt.POINT)]
user32.GetWindowRect.argtypes = [wt.HWND, ctypes.POINTER(wt.RECT)]
user32.SetForegroundWindow.argtypes = [wt.HWND]
user32.GetForegroundWindow.restype = wt.HWND
user32.ShowWindow.argtypes = [wt.HWND, ctypes.c_int]
user32.MoveWindow.argtypes = [wt.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wt.BOOL]
user32.SetCursorPos.argtypes = [ctypes.c_int, ctypes.c_int]
user32.CreateWindowExW.restype = wt.HWND
user32.CreateWindowExW.argtypes = [wt.DWORD, wt.LPCWSTR, wt.LPCWSTR, wt.DWORD, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wt.HWND, wt.HMENU, wt.HINSTANCE, ctypes.c_void_p]
user32.GetWindowThreadProcessId.argtypes = [wt.HWND, ctypes.POINTER(wt.DWORD)]
user32.AttachThreadInput.argtypes = [wt.DWORD, wt.DWORD, wt.BOOL]
user32.SendInput.argtypes = [wt.UINT, ctypes.POINTER(INPUT), ctypes.c_int]
user32.SendInput.restype = wt.UINT
kernel32.GetCurrentThreadId.restype = wt.DWORD


class Injector:
    def __init__(self, out, pid, exe, fast=False):
        self.out = out
        self.pid = pid
        self.exe = exe
        self.fast = fast
        self.logf = open(os.path.join(out, "wheel_inject.log"), "a", encoding="utf-8")
        self.cmd_path = os.path.join(out, "wheel_cmd.txt")
        self.stop_path = os.path.join(out, "wheel_stop.txt")
        self.hwnd = None

    def log(self, s):
        try:
            self.logf.write(s + "\n"); self.logf.flush()
        except Exception:
            pass

    def find_hwnd(self):
        res = []
        @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
        def cb(h, lp):
            if not user32.IsWindowVisible(h):
                return True
            p = wt.DWORD()
            user32.GetWindowThreadProcessId(h, ctypes.byref(p))
            if p.value != self.pid:
                return True
            cls = ctypes.create_unicode_buffer(64)
            user32.GetClassNameW(h, cls, 64)
            if cls.value.startswith("UnityWndClass"):
                res.append(h)
            return True
        user32.EnumWindows(cb, 0)
        return res[0] if res else None

    def focus(self, h):
        fg = user32.GetForegroundWindow()
        if fg != h:
            cur_tid = kernel32.GetCurrentThreadId()
            fg_tid = user32.GetWindowThreadProcessId(fg, None) if fg else 0
            if fg_tid:
                user32.AttachThreadInput(cur_tid, fg_tid, True)
            user32.ShowWindow(h, SW_SHOW)
            user32.BringWindowToTop(h)
            user32.SetForegroundWindow(h)
            if fg_tid:
                user32.AttachThreadInput(cur_tid, fg_tid, False)
            time.sleep(0.25)
            if user32.GetForegroundWindow() != h:
                user32.keybd_event(0x12, 0, 0, 0)
                user32.keybd_event(0x12, 0, 2, 0)
                user32.SetForegroundWindow(h)
                time.sleep(0.25)
        return user32.GetForegroundWindow() == h

    def nap(self, x):
        time.sleep(x * (0.55 if self.fast else 1.0))

    def client_rect(self):
        rc = wt.RECT()
        user32.GetClientRect(self.hwnd, ctypes.byref(rc))
        pt = wt.POINT(0, 0)
        user32.ClientToScreen(self.hwnd, ctypes.byref(pt))
        wr = wt.RECT()
        user32.GetWindowRect(self.hwnd, ctypes.byref(wr))
        return pt.x, pt.y, rc.right, rc.bottom, wr

    def set_case(self, name, wait=0.65):
        with open(self.cmd_path, "w", encoding="utf-8") as f:
            f.write(name + "\n")
        self.log("case " + name + " t=" + time.strftime("%H:%M:%S"))
        self.nap(wait)

    def move(self, x, y):
        r = user32.SetCursorPos(int(x), int(y))
        self.nap(0.08)
        return r

    def wheel(self, notches):
        n = 6 if self.fast else 12
        each = int(round(120.0 * notches / n))
        if each == 0:
            each = 120 if notches > 0 else -120
            n = abs(notches)
        for _ in range(abs(n)):
            inp = INPUT()
            inp.type = INPUT_MOUSE
            inp.u.mi.dx = 0
            inp.u.mi.dy = 0
            inp.u.mi.mouseData = ctypes.c_uint(each if notches >= 0 else -abs(each)).value
            inp.u.mi.dwFlags = MOUSEEVENTF_WHEEL
            inp.u.mi.time = 0
            inp.u.mi.dwExtraInfo = 0
            user32.SendInput(1, ctypes.byref(inp), ctypes.sizeof(INPUT))
            self.nap(0.06)
        self.log("wheel notches=" + str(notches) + " each=" + str(each))

    def run(self):
        t0 = time.time()
        while time.time() - t0 < 20:
            self.hwnd = self.find_hwnd()
            if self.hwnd:
                break
            self.nap(0.2)
        if not self.hwnd:
            self.log("no window pid=" + str(self.pid))
            return
        # move game window to leave outside margins on every side
        user32.ShowWindow(self.hwnd, SW_RESTORE)
        user32.MoveWindow(self.hwnd, 90, 70, 1280, 720, True)
        self.nap(0.2)
        self.focus(self.hwnd)
        self.log("window pid=" + str(self.pid) + " focused=" + str(user32.GetForegroundWindow() == self.hwnd))
        # wait for scenario ready marker
        ready = os.path.join(self.out, "wheel_ready.txt")
        tw = time.time()
        while not os.path.exists(ready) and time.time() - tw < 20.0:
            time.sleep(0.1)
        self.log("ready_wait=" + str(round(time.time() - tw, 2)) + " exists=" + str(os.path.exists(ready)))
        self.nap(0.15)
        self.focus(self.hwnd)
        cx0, cy0, cw, ch, wr = self.client_rect()
        self.log("client=" + str((cx0, cy0, cw, ch)) + " win=" + str((wr.left, wr.top, wr.right, wr.bottom)))
        mx, my = cx0 + cw // 2, cy0 + ch // 2
        self.set_case("boot", 0.1)
        self.focus(self.hwnd)
        # inside center
        self.set_case("inside_center", 0.45)
        self.move(mx, my)
        self.wheel(3)
        self.nap(0.9)
        # four inside edges
        edges = [("edge_left", cx0 + 3, my), ("edge_right", cx0 + cw - 3, my),
                 ("edge_top", mx, cy0 + 3), ("edge_bottom", mx, cy0 + ch - 3)]
        for name, x, y in edges:
            self.set_case(name, 0.35)
            self.focus(self.hwnd)
            self.move(x, y)
            self.wheel(-2)
            self.nap(0.7)
        # outside four sides
        outs = [("outside_left", cx0 - 30, my), ("outside_right", cx0 + cw + 30, my),
                ("outside_top", mx, cy0 - 24), ("outside_bottom", mx, cy0 + ch + 30)]
        for name, x, y in outs:
            x = max(2, min(user32.GetSystemMetrics(0) - 3, x))
            y = max(2, min(user32.GetSystemMetrics(1) - 3, y))
            self.set_case(name, 0.35)
            self.focus(self.hwnd)
            self.move(x, y)
            self.wheel(3)
            self.nap(0.8)
        # title bar
        self.set_case("titlebar", 0.35)
        self.focus(self.hwnd)
        self.move(mx, wr.top + 12)
        self.wheel(3)
        self.nap(0.8)
        # unfocused with cursor inside: dummy window takes focus on isolated desktop
        dummy = user32.CreateWindowExW(0, "STATIC", "r1243-focus", 0x90000000, 120, 120, 260, 140, None, None, None, None)
        self.set_case("unfocused_inside", 0.35)
        self.move(mx, my)
        if dummy:
            user32.ShowWindow(dummy, SW_SHOW)
            user32.SetForegroundWindow(dummy)
            self.nap(0.35)
        self.log("dummy=" + str(bool(dummy)) + " fg_is_game=" + str(user32.GetForegroundWindow() == self.hwnd))
        self.wheel(3)
        self.nap(0.8)
        if dummy:
            user32.DestroyWindow(dummy)
        # refocus and zoom inside
        self.set_case("refocus_inside", 0.4)
        self.focus(self.hwnd)
        self.move(mx, my)
        self.wheel(3)
        self.nap(0.9)
        # cross monitor / far corner
        mon = user32.GetSystemMetrics(80)
        vx = user32.GetSystemMetrics(76); vy = user32.GetSystemMetrics(77)
        vw = user32.GetSystemMetrics(78); vh = user32.GetSystemMetrics(79)
        self.set_case("cross_screen", 0.35)
        self.focus(self.hwnd)
        if mon > 1:
            self.move(vx + vw - 40, vy + vh // 2)
        else:
            self.move(vx + vw - 10, vy + vh - 10)
        self.wheel(3)
        self.nap(0.8)
        self.log("monitors=" + str(mon) + " vscr=" + str((vx, vy, vw, vh)))
        # resize window (scale change), zoom inside
        self.set_case("resize_inside", 0.5)
        user32.MoveWindow(self.hwnd, 90, 70, 1000, 600, True)
        self.nap(0.5)
        self.focus(self.hwnd)
        cx1, cy1, cw1, ch1, wr1 = self.client_rect()
        self.move(cx1 + cw1 // 2, cy1 + ch1 // 2)
        self.wheel(2)
        self.nap(0.8)
        # restore window
        user32.MoveWindow(self.hwnd, 90, 70, 1280, 720, True)
        self.nap(0.5)
        self.focus(self.hwnd)
        cx2, cy2, cw2, ch2, wr2 = self.client_rect()
        self.log("resized client=" + str((cx1, cy1, cw1, ch1)) + " restored=" + str((cx2, cy2, cw2, ch2)))
        # over UI top-right (speed/settings cluster)
        self.set_case("over_ui", 0.35)
        self.focus(self.hwnd)
        self.move(cx2 + cw2 - 70, cy2 + 48)
        self.nap(0.25)
        self.wheel(2)
        self.nap(0.8)
        # final inside zoom out
        self.set_case("final_inside", 0.4)
        self.focus(self.hwnd)
        self.move(cx2 + cw2 // 2, cy2 + ch2 // 2)
        self.wheel(-3)
        self.nap(0.9)
        self.set_case("done", 0.2)
        with open(self.stop_path, "w", encoding="utf-8") as f:
            f.write("stop\n")
        self.log("stopped")


def main():
    out = sys.argv[1]
    pid = int(sys.argv[2])
    exe = sys.argv[3]
    try:
        Injector(out, pid, exe, '--fast' in sys.argv).run()
    except Exception as ex:
        import traceback
        try:
            with open(os.path.join(out, "wheel_inject.log"), "a", encoding="utf-8") as f:
                f.write("ERROR " + repr(ex) + "\n" + traceback.format_exc())
        except Exception:
            pass


if __name__ == "__main__":
    main()
