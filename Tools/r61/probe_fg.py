# -*- coding: utf-8 -*-
"""前台诊断：启动后打印前景窗口、尝试 SetForegroundWindow 与截图可用性。"""
import ctypes
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import mouse_r61 as m

SIM = Path(__file__).resolve().parents[2] / "_simshots/r61/probe"


def main():
    SIM.mkdir(parents=True, exist_ok=True)
    save = SIM / "save_fg"
    save.mkdir(parents=True, exist_ok=True)
    u = m.user32
    proc, hwnd = m.launch(args=["-r59", "-r59cam", "2.4907,0.2398", "-r59ortho", "1.2"],
                          log_name=str(SIM / "probe_fg.log"), extra_flags=("-freebuild", "-r61"),
                          width=1536, height=864)
    print("hwnd", hwnd, "fg", u.GetForegroundWindow(), "title", m.find_windows())
    time.sleep(3.0)
    print("after3 fg", u.GetForegroundWindow(), "windows", m.find_windows())
    if hwnd:
        u.ShowWindow(hwnd, 9)
        u.keybd_event(0x12, 0, 0, 0)
        u.keybd_event(0x12, 0, 2, 0)
        r = u.SetForegroundWindow(hwnd)
        time.sleep(0.5)
        print("SetForegroundWindow", r, "fg now", u.GetForegroundWindow(), "is game", u.GetForegroundWindow() == hwnd)
        print("client", m.client_size(hwnd))
        sys.path.append(str(Path(__file__).resolve().parents[2] / "Tools/r57"))
        import win_cap as wc
        im = wc.capture_window_rect(hwnd)
        print("capture", None if im is None else im.size)
        if im is not None:
            im.save(SIM / "p0_fg.png")
    time.sleep(1.0)
    m.close_r61()


if __name__ == "__main__":
    main()
