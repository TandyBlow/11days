using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 编辑器/批处理/自动试玩/截图/演出验证一律重定向到独立存档目录。
/// 失败时置 IsolationFailed，游戏入口应终止，绝不落到玩家真实存档。
/// </summary>
public static class SaveIsolationBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        string[] args = Environment.GetCommandLineArgs();
        bool testMode = Application.isEditor || Application.isBatchMode ||
                        Has(args, "-autoplay") || Has(args, "-shot") || Has(args, "-savedir") ||
                        Has(args, "-r41density") || Has(args, "-r40showcase");
        if (!testMode) return;

        SaveManager.RequireIsolation();
        if (SaveManager.IsIsolated) return;

        string root = Path.Combine(Application.temporaryCachePath, "SaveIsolation",
            "session_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        if (SaveManager.BeginIsolation(root, true)) return;

        Debug.LogError("[SaveIsolation] 隔离初始化失败，终止本次运行。");
        if (!Application.isEditor) Application.Quit(1);
    }

    private static bool Has(string[] args, string key)
    {
        foreach (string arg in args)
            if (string.Equals(arg, key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
