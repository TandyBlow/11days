# -*- coding: utf-8 -*-
"""Window capture via PrintWindow (works when desktop screen grab is unavailable)."""
import ctypes, ctypes.wintypes as wt
from PIL import Image

user32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32


class BMI(ctypes.Structure):
    _fields_ = [("biSize", wt.DWORD), ("biWidth", wt.LONG), ("biHeight", wt.LONG), ("biPlanes", wt.WORD),
                ("biBitCount", wt.WORD), ("biCompression", wt.DWORD), ("biSizeImage", wt.DWORD),
                ("biXPelsPerMeter", wt.LONG), ("biYPelsPerMeter", wt.LONG), ("biClrUsed", wt.DWORD),
                ("biClrImportant", wt.DWORD)]


def client_origin(hwnd):
    p = wt.POINT(0, 0)
    user32.ClientToScreen(hwnd, ctypes.byref(p))
    return p.x, p.y


def capture_client(hwnd):
    l, t, r, b = wt.RECT(), wt.RECT(), wt.RECT(), wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r if False else b))
    user32.GetWindowRect(hwnd, ctypes.byref(l))
    cw, ch = b.right - b.left, b.bottom - b.top
    if cw <= 0 or ch <= 0:
        return None
    w, h = cw, ch
    hdc = user32.GetWindowDC(hwnd)
    mdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, w, h)
    gdi32.SelectObject(mdc, bmp)
    ok = user32.PrintWindow(hwnd, mdc, 2)
    bi = BMI()
    bi.biSize = ctypes.sizeof(BMI)
    bi.biWidth = w
    bi.biHeight = -h
    bi.biPlanes = 1
    bi.biBitCount = 32
    bi.biCompression = 0
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(mdc, bmp, 0, h, buf, ctypes.byref(bi), 0)
    im = Image.frombuffer("RGBA", (w, h), buf, "raw", "BGRA", 0, 1).convert("RGB")
    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(mdc)
    user32.ReleaseDC(hwnd, hdc)
    return im if ok else None


def capture_window_rect(hwnd):
    """Whole window rect capture cropped to client area via window-relative offset."""
    l, t, r, b = wt.RECT(), wt.RECT(), wt.RECT(), wt.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(l))
    user32.GetClientRect(hwnd, ctypes.byref(r))
    cx, cy = client_origin(hwnd)
    ox, oy = cx - l.left, cy - l.top
    w, h = l.right - l.left, l.bottom - l.top
    hdc = user32.GetWindowDC(hwnd)
    mdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, w, h)
    gdi32.SelectObject(mdc, bmp)
    ok = user32.PrintWindow(hwnd, mdc, 2)
    bi = BMI()
    bi.biSize = ctypes.sizeof(BMI)
    bi.biWidth = w
    bi.biHeight = -h
    bi.biPlanes = 1
    bi.biBitCount = 32
    bi.biCompression = 0
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(mdc, bmp, 0, h, buf, ctypes.byref(bi), 0)
    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(mdc)
    user32.ReleaseDC(hwnd, hdc)
    if not ok:
        return None
    im = Image.frombuffer("RGBA", (w, h), buf, "raw", "BGRA", 0, 1).convert("RGB")
    if 0 <= ox <= w and 0 <= oy <= h and ox + r.right <= w and oy + r.bottom <= h:
        return im.crop((ox, oy, ox + r.right, oy + r.bottom))
    return im
