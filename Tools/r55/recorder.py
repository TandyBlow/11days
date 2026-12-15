# -*- coding: utf-8 -*-
"""R55 real-mouse interaction recorder: window capture + cursor + Chinese caption."""
import ctypes, ctypes.wintypes as wt, sys, threading, time
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageGrab

sys.path.insert(0, str(Path(__file__).resolve().parent))
import mouse_lib as ml

OUT = ml.OUT
FRAMES = OUT / "video" / "frames"
FONT_PATH = "C:/Windows/Fonts/msyhbd.ttc"
_CURSOR = [(0, 0), (0, 17), (4, 13), (7, 20), (10, 18), (7, 11), (13, 11)]


def _font(size):
    try:
        return ImageFont.truetype(FONT_PATH, size)
    except Exception:
        return ImageFont.load_default()


class Recorder:
    def __init__(self, hwnd, fps=12, cursor=True, caption=True, subdir="video"):
        global FRAMES
        FRAMES = OUT / subdir / "frames"
        self.hwnd = hwnd
        self.fps = fps
        self.cursor = cursor
        self.use_caption = caption
        self.caption = ""
        self._stop = threading.Event()
        self._lock = threading.Lock()
        self._n = 0
        self._t0 = 0.0
        self._thread = None
        self._font = _font(24)
        FRAMES.mkdir(parents=True, exist_ok=True)
        for old in FRAMES.glob("f_*.jpg"):
            old.unlink()
        self.rect = ml.window_rect(hwnd)

    def set_caption(self, text):
        with self._lock:
            self.caption = text

    def start(self):
        self._t0 = time.time()
        self._thread = threading.Thread(target=self._loop, daemon=True)
        self._thread.start()

    def stop(self):
        self._stop.set()
        if self._thread:
            self._thread.join()
        return self._n, time.time() - self._t0

    def _loop(self):
        l, t, r, b = self.rect
        interval = 1.0 / self.fps
        nxt = time.time()
        while not self._stop.is_set():
            try:
                im = ImageGrab.grab(bbox=(l, t, r, b))
            except Exception:
                time.sleep(0.1)
                continue
            dr = ImageDraw.Draw(im, "RGBA")
            with self._lock:
                cap = self.caption
            if self.cursor:
                p = wt.POINT()
                ml.user32.GetCursorPos(ctypes.byref(p))
                cx, cy = p.x - l, p.y - t
                pts = [(cx + x * 1.25, cy + y * 1.25) for x, y in _CURSOR]
                dr.polygon(pts, fill=(255, 255, 255, 255), outline=(20, 24, 30, 255))
                dr.line(pts + [pts[0]], fill=(20, 24, 30, 255), width=2)
            if self.use_caption and cap:
                tw = dr.textlength(cap, font=self._font)
                x0 = max(20, (im.width - tw - 44) // 2)
                y0 = 52
                dr.rounded_rectangle([x0, y0, x0 + tw + 44, y0 + 46], radius=23,
                                     fill=(18, 34, 54, 215), outline=(110, 196, 228, 230), width=2)
                dr.text((x0 + 22, y0 + 7), cap, font=self._font, fill=(238, 248, 255, 255))
            im.save(FRAMES / f"f_{self._n:05d}.jpg", quality=88)
            self._n += 1
            nxt += interval
            delay = nxt - time.time()
            if delay > 0:
                time.sleep(delay)
            else:
                nxt = time.time()

    def screen(self, ix, iy):
        return ml.client_to_screen(self.hwnd, int(round(ix)) - 9, int(round(iy)) - 38)

    def move(self, ix, iy, dur=0.45, steps=None):
        sx, sy = self.screen(ix, iy)
        p = wt.POINT()
        ml.user32.GetCursorPos(ctypes.byref(p))
        px, py = p.x, p.y
        if steps is None:
            steps = max(6, int(dur / 0.016))
        dt = dur / steps
        for i in range(1, steps + 1):
            ml.user32.SetCursorPos(int(round(px + (sx - px) * i / steps)),
                                   int(round(py + (sy - py) * i / steps)))
            time.sleep(dt)

    def down(self, button="left"):
        ml.user32.mouse_event(0x0002 if button == "left" else 0x0008, 0, 0, 0, 0)

    def up(self, button="left"):
        ml.user32.mouse_event(0x0004 if button == "left" else 0x0010, 0, 0, 0, 0)

    def click(self, ix, iy, button="left", hold=0.07, pre=0.12):
        self.move(ix, iy, dur=pre)
        time.sleep(0.06)
        self.down(button)
        time.sleep(hold)
        self.up(button)
        time.sleep(0.10)

    def drag(self, ix0, iy0, ix1, iy1, dur=0.9, hold=0.08):
        self.move(ix0, iy0, dur=0.3)
        time.sleep(0.10)
        self.down()
        time.sleep(hold)
        sx0, sy0 = self.screen(ix0, iy0)
        sx1, sy1 = self.screen(ix1, iy1)
        steps = max(6, int(dur / 0.016))
        for i in range(1, steps + 1):
            ml.user32.SetCursorPos(int(round(sx0 + (sx1 - sx0) * i / steps)),
                                   int(round(sy0 + (sy1 - sy0) * i / steps)))
            time.sleep(dur / steps)
        time.sleep(hold)
        self.up()
        time.sleep(0.12)

    def wheel(self, delta):
        ml.user32.mouse_event(0x0800, 0, 0, int(delta), 0)
        time.sleep(0.15)

    def key(self, vk, hold=0.06):
        ml.key(vk, hold=hold)

    def shot(self, name):
        ml.grab(self.hwnd, str(OUT / name))
