# -*- coding: utf-8 -*-
"""Window-message input driver for the R56 build when the OS input desktop is locked."""
import time, ctypes, ctypes.wintypes as wt
import mouse_lib as ml

u = ml.user32
WM_MOUSEMOVE = 0x0200
WM_LBUTTONDOWN = 0x0201
WM_LBUTTONUP = 0x0202
WM_RBUTTONDOWN = 0x0204
WM_RBUTTONUP = 0x0205
WM_MOUSEWHEEL = 0x020A
WM_KEYDOWN = 0x0100
WM_KEYUP = 0x0101


class Driver:
    def __init__(self, hwnd):
        self.hwnd = hwnd
        self.cursor = [0, 0]

    def _lp(self, x, y):
        return ((int(y) & 0xFFFF) << 16) | (int(x) & 0xFFFF)

    def move(self, x, y, dur=0.25, steps=None):
        if steps is None:
            steps = max(4, int(dur / 0.016))
        x0, y0 = self.cursor
        for i in range(1, steps + 1):
            nx = int(round(x0 + (x - x0) * i / steps))
            ny = int(round(y0 + (y - y0) * i / steps))
            self.cursor = [nx, ny]
            u.PostMessageW(self.hwnd, WM_MOUSEMOVE, 0, self._lp(nx, ny))
            time.sleep(dur / steps)

    def down(self, button="left"):
        x, y = self.cursor
        if button == "left":
            u.PostMessageW(self.hwnd, WM_LBUTTONDOWN, 1, self._lp(x, y))
        else:
            u.PostMessageW(self.hwnd, WM_RBUTTONDOWN, 2, self._lp(x, y))

    def up(self, button="left"):
        x, y = self.cursor
        if button == "left":
            u.PostMessageW(self.hwnd, WM_LBUTTONUP, 0, self._lp(x, y))
        else:
            u.PostMessageW(self.hwnd, WM_RBUTTONUP, 0, self._lp(x, y))

    def click(self, x, y, button="left", hold=0.07, pre=0.14):
        self.move(x, y, dur=pre)
        time.sleep(0.05)
        self.down(button)
        time.sleep(hold)
        self.up(button)
        time.sleep(0.12)

    def drag(self, x0, y0, x1, y1, dur=0.7, hold=0.12):
        self.move(x0, y0, dur=0.22)
        time.sleep(0.1)
        self.down()
        time.sleep(hold)
        steps = max(8, int(dur / 0.016))
        for i in range(1, steps + 1):
            nx = int(round(x0 + (x1 - x0) * i / steps))
            ny = int(round(y0 + (y1 - y0) * i / steps))
            self.cursor = [nx, ny]
            u.PostMessageW(self.hwnd, WM_MOUSEMOVE, 1, self._lp(nx, ny))
            time.sleep(dur / steps)
        time.sleep(hold)
        self.up()
        time.sleep(0.15)

    def wheel(self, delta, x=None, y=None):
        if x is not None:
            self.move(x, y, dur=0.1)
        # lParam screen coords; use client origin + cursor
        p = wt.POINT(0, 0)
        u.ClientToScreen(self.hwnd, ctypes.byref(p))
        ox, oy = p.x, p.y
        sx, sy = ox + self.cursor[0], oy + self.cursor[1]
        u.PostMessageW(self.hwnd, WM_MOUSEWHEEL, ((int(delta) & 0xFFFF) << 16), self._lp(sx, sy))
        time.sleep(0.18)

    def key(self, vk, hold=0.07):
        scan = u.MapVirtualKeyW(vk, 0)
        u.PostMessageW(self.hwnd, WM_KEYDOWN, vk, 1 | (scan << 16))
        time.sleep(hold)
        u.PostMessageW(self.hwnd, WM_KEYUP, vk, 1 | (scan << 16) | 0xC0000000)
        time.sleep(0.12)


def close_all(timeout=8.0):
    ml.close_running()
    t0 = time.time()
    while time.time() - t0 < timeout:
        if not ml.find_game_window()[1]:
            return True
        for h, pid, _ in ml.find_game_window()[1]:
            ml.user32.PostMessageW(h, 0x0010, 0, 0)
        time.sleep(0.4)
    return False


def launch(width=1536, height=864, log_name="player.log", args=()):
    close_all()
    proc = ml.launch(width, height, args=args, log_name=log_name)
    hwnd = ml.wait_window(45)
    t0 = time.time()
    while time.time() - t0 < 10:
        cw, ch = ml.client_size(hwnd)
        if cw == width and ch == height:
            break
        time.sleep(0.3)
    return proc, hwnd
