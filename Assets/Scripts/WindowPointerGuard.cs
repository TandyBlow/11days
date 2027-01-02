// WindowPointerGuard.cs
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

// 窗口滚轮守卫：仅前台获焦且指针位于游戏客户区时放行
public static class WindowPointerGuard
{
    public static bool LastFocused { get; private set; }
    public static bool LastInside { get; private set; }
    public static int LastCursorX { get; private set; }
    public static int LastCursorY { get; private set; }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int left, top, right, bottom; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
    private static IntPtr cachedHwnd;
    private static uint ownPid;
#endif

    public static bool Sample(out bool focused, out bool inside, out int cursorX, out int cursorY)
    {
        focused = false; inside = false; cursorX = 0; cursorY = 0;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            if (ownPid == 0) ownPid = (uint)Process.GetCurrentProcess().Id;
            POINT p;
            if (!GetCursorPos(out p)) return false;
            cursorX = p.x; cursorY = p.y;
            if (cachedHwnd == IntPtr.Zero)
            {
                try
                {
                    Process pr = Process.GetCurrentProcess();
                    pr.Refresh();
                    cachedHwnd = pr.MainWindowHandle;
                }
                catch { }
            }
            IntPtr fg = GetForegroundWindow();
            uint fgPid;
            GetWindowThreadProcessId(fg, out fgPid);
            focused = Application.isFocused && fg != IntPtr.Zero && fgPid == ownPid;
            IntPtr hwnd = fgPid == ownPid ? fg : cachedHwnd;
            if (hwnd != IntPtr.Zero && GetClientRect(hwnd, out RECT rc))
            {
                POINT tl = new POINT { x = 0, y = 0 };
                ClientToScreen(hwnd, ref tl);
                inside = p.x >= tl.x && p.y >= tl.y && p.x < tl.x + rc.right && p.y < tl.y + rc.bottom;
                if (focused && inside)
                {
                    IntPtr hit = GetAncestor(WindowFromPoint(p), 2);
                    if (hit != IntPtr.Zero && hit != fg) inside = false;
                }
            }
            LastFocused = focused;
            LastInside = inside;
            LastCursorX = cursorX;
            LastCursorY = cursorY;
            return focused && inside;
        }
        catch { }
#else
        Vector3 mp = Input.mousePosition;
        cursorX = Mathf.RoundToInt(mp.x); cursorY = Mathf.RoundToInt(mp.y);
        focused = Application.isFocused;
        inside = focused && mp.x >= 0f && mp.y >= 0f && mp.x < Screen.width && mp.y < Screen.height;
        LastFocused = focused; LastInside = inside;
        return inside;
#endif
        return false;
    }

    public static bool WheelAllowed()
    {
        bool focused, inside; int x, y;
        Sample(out focused, out inside, out x, out y);
        return focused && inside;
    }
}
