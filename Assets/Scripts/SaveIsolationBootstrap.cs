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
        if (!IsTestInvocation(args)) return;

        SaveManager.RequireIsolation();
        if (SaveManager.IsIsolated) return;

        // -savedir 复用同一隔离目录（跨进程存档/读档验证），仍禁止指向真实存档
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (!string.Equals(args[i], "-savedir", StringComparison.OrdinalIgnoreCase)) continue;
            string full = Path.GetFullPath(args[i + 1]);
            if (string.Equals(full, Path.GetFullPath(SaveManager.RealRoot), StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("[SaveIsolation] -savedir 不能指向真实存档目录。");
                if (!Application.isEditor) Application.Quit(1);
                return;
            }
            if (SaveManager.BeginIsolation(full, true)) return;
        }

        string root = Path.Combine(Application.temporaryCachePath, "SaveIsolation",
            "session_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        if (SaveManager.BeginIsolation(root, true)) return;

        Debug.LogError("[SaveIsolation] 隔离初始化失败，终止本次运行。");
        if (!Application.isEditor) Application.Quit(1);
    }

    /// <summary>任何会进入游戏场景的调试/取证入口都必须命中这里，否则会碰到玩家存档。</summary>
    public static bool IsTestInvocation(string[] args)
    {
        if (Application.isEditor || Application.isBatchMode) return true;
        if (Has(args, "-autoplay") || Has(args, "-shot") || Has(args, "-savedir") ||
            Has(args, "-loadsave") || Has(args, "-shotmenu") || Has(args, "-buildmenu") ||
            Has(args, "-townshot") || Has(args, "-fbtest") || Has(args, "-fbR6scenario")) return true;
        foreach (string arg in args)
            if (arg.StartsWith("-r41", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r42", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r40", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r44", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r53", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r54", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r55", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r56", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r3", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r4", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r5", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r57", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r58", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r59", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-r60", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-fbR6", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool Has(string[] args, string key)
    {
        foreach (string arg in args)
            if (string.Equals(arg, key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
