# -*- coding: utf-8 -*-
"""Real OS mouse/keyboard driver for the R57 build; refuses to act unless the game window is foreground."""
import ctypes, ctypes.wintypes as wt, time
import mouse_lib as ml

u = ml.user32


class ForegroundLost(RuntimeError):
    pass


class RealDriver:
    def __init__(self, hwnd):
        self.hwnd = hwnd
        self.cursor = [0, 0]

    def ensure_fg(self):
        fg = u.GetForegroundWindow()
        if fg != self.hwnd:
            raise ForegroundLost(f"foreground={fg} != game={self.hwnd}")
        p = wt.POINT(0, 0)
        u.ClientToScreen(self.hwnd, ctypes.byref(p))
        self.origin = (p.x, p.y)

    def to_screen(self, x, y):
        return self.origin[0] + int(x), self.origin[1] + int(y)

    def move(self, x, y, dur=0.25, steps=None):
        self.ensure_fg()
        if steps is None:
            steps = max(4, int(dur / 0.016))
        x0, y0 = self.cursor
        for i in range(1, steps + 1):
            nx = int(round(x0 + (x - x0) * i / steps))
            ny = int(round(y0 + (y - y0) * i / steps))
            self.cursor = [nx, ny]
            sx, sy = self.to_screen(nx, ny)
            u.SetCursorPos(sx, sy)
            time.sleep(dur / steps)

    def down(self, button="left"):
        self.ensure_fg()
        u.mouse_event(0x0002 if button == "left" else 0x0008, 0, 0, 0, 0)

    def up(self, button="left"):
        u.mouse_event(0x0004 if button == "left" else 0x0010, 0, 0, 0, 0)

    def click(self, x, y, button="left", hold=0.07, pre=0.16):
        self.move(x, y, dur=pre)
        time.sleep(0.08)
        self.down(button)
        time.sleep(hold)
        self.up(button)
        time.sleep(0.14)

    def drag(self, x0, y0, x1, y1, dur=0.9, hold=0.12):
        self.move(x0, y0, dur=0.2)
        time.sleep(0.1)
        self.down()
        time.sleep(hold)
        steps = max(10, int(dur / 0.016))
        for i in range(1, steps + 1):
            nx = int(round(x0 + (x1 - x0) * i / steps))
            ny = int(round(y0 + (y1 - y0) * i / steps))
            self.cursor = [nx, ny]
            sx, sy = self.to_screen(nx, ny)
            u.SetCursorPos(sx, sy)
            time.sleep(dur / steps)
        time.sleep(hold)
        self.up()
        time.sleep(0.18)

    def wheel(self, delta, x=None, y=None):
        if x is not None:
            self.move(x, y, dur=0.12)
        self.ensure_fg()
        u.mouse_event(0x0800, 0, 0, int(delta), 0)
        time.sleep(0.18)

    def key(self, vk, hold=0.06):
        self.ensure_fg()
        u.keybd_event(vk, 0, 0, 0)
        time.sleep(hold)
        u.keybd_event(vk, 0, 0x0002, 0)
        time.sleep(0.12)
