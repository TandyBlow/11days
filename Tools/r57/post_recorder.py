# -*- coding: utf-8 -*-
"""Recording for the R57 build: PrintWindow frames + injected-input cursor overlay + caption."""
import threading, time
from pathlib import Path
from PIL import ImageDraw, ImageFont
import win_cap as wc

FONT_PATH = "C:/Windows/Fonts/msyhbd.ttc"
_ARROW = [(0, 0), (0, 17), (4, 13), (7, 20), (10, 18), (7, 11), (13, 11)]


def _font(size):
    try:
        return ImageFont.truetype(FONT_PATH, size)
    except Exception:
        return ImageFont.load_default()


class PostRecorder:
    def __init__(self, hwnd, driver, out_dir, fps=10, prefix="f"):
        self.hwnd = hwnd
        self.driver = driver
        self.frames = Path(out_dir) / "frames"
        self.frames.mkdir(parents=True, exist_ok=True)
        for old in self.frames.glob(f"{prefix}_*.jpg"):
            old.unlink()
        self.fps = fps
        self.prefix = prefix
        self.caption = ""
        self._lock = threading.Lock()
        self._stop = threading.Event()
        self._n = 0
        self._t0 = 0.0
        self._thread = None
        self._font = _font(24)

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

    def _draw(self, im):
        dr = ImageDraw.Draw(im, "RGBA")
        cx, cy = self.driver.cursor
        pts = [(cx + x * 1.25, cy + y * 1.25) for x, y in _ARROW]
        dr.polygon(pts, fill=(255, 255, 255, 255), outline=(20, 24, 30, 255))
        dr.line(pts + [pts[0]], fill=(20, 24, 30, 255), width=2)
        with self._lock:
            cap = self.caption
        if cap:
            tw = dr.textlength(cap, font=self._font)
            x0 = max(16, (im.width - tw - 44) // 2)
            y0 = 96
            dr.rounded_rectangle([x0, y0, x0 + tw + 44, y0 + 46], radius=23,
                                 fill=(18, 34, 54, 225), outline=(110, 196, 228, 230), width=2)
            dr.text((x0 + 22, y0 + 7), cap, font=self._font, fill=(238, 248, 255, 255))

    def _loop(self):
        interval = 1.0 / self.fps
        nxt = time.time()
        while not self._stop.is_set():
            try:
                im = wc.capture_window_rect(self.hwnd)
            except Exception:
                im = None
            if im is None or im.size[0] < 100 or im.size[1] < 100:
                time.sleep(0.05)
                continue
            try:
                self._draw(im)
                im.save(self.frames / f"{self.prefix}_{self._n:05d}.jpg", quality=84)
                self._n += 1
            except Exception:
                time.sleep(0.05)
                continue
            nxt += interval
            delay = nxt - time.time()
            if delay > 0:
                time.sleep(delay)
            else:
                nxt = time.time()
