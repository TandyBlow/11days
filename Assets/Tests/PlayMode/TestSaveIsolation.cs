using System;
using System.IO;
using UnityEngine;

/// <summary>整个 PlayMode 测试会话的存档隔离；退出 Play Mode 时仍指向临时目录。</summary>
public static class TestSaveIsolation
{
    private static int refCount;
    private static string originalOverride;
    private static string sessionRoot;
    private static bool subscribed;

    public static void Enter()
    {
        if (refCount++ > 0) return;
        originalOverride = SaveManager.DirectoryOverride;
        sessionRoot = Path.Combine(Application.temporaryCachePath, "TestSaveSession", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sessionRoot);
        SaveManager.TestSessionRoot = sessionRoot;
        if (!subscribed)
        {
            Application.quitting += OnQuitting;
            subscribed = true;
        }
    }

    public static string NewCaseDir()
    {
        string dir = Path.Combine(sessionRoot, "case_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        SaveManager.DirectoryOverride = dir;
        return dir;
    }

    public static void EndCase(string dir)
    {
        SaveManager.DirectoryOverride = originalOverride;
        if (string.IsNullOrEmpty(dir) || !dir.StartsWith(sessionRoot, StringComparison.OrdinalIgnoreCase)) return;
        try { Directory.Delete(dir, true); }
        catch (Exception e) { Debug.LogWarning("测试存档清理失败: " + e.Message); }
    }

    public static void Exit()
    {
        if (refCount == 0 || --refCount > 0) return;
        SaveManager.DirectoryOverride = originalOverride;
        // TestSessionRoot 保留到 Play Mode 退出，保证 OnApplicationQuit 也不写真实存档
    }

    private static void OnQuitting()
    {
        SaveManager.DirectoryOverride = null;
        if (string.IsNullOrEmpty(SaveManager.TestSessionRoot))
            SaveManager.TestSessionRoot = sessionRoot;
    }
}
