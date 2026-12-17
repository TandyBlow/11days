using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds R7 standalone Windows players (release + debug) with day-10 launchers.
public static class R7BuildTool
{
    public const string ReleaseDir = "Builds/Windows_R7";
    public const string DebugDir = "Builds/Windows_R7_Debug";
    public const string ExeName = "第十一日.exe";
    public const string DebugExeName = "第十一日_debug.exe";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu_Waterline.unity",
        "Assets/Scenes/Prologue.unity",
        "Assets/Scenes/SampleScene.unity"
    };
    static readonly string[][] Fixtures =
    {
        new[] { "01_自然经营全流程", "formal_natural_full9" },
        new[] { "02_自然经营", "formal_natural_management" },
        new[] { "03_住宅密集", "formal_residential_dense" },
        new[] { "04_外围住宅", "formal_peripheral_residential" },
        new[] { "05_商业优先", "formal_commerce_first" },
        new[] { "06_装饰美化", "formal_decoration_beautify" },
        new[] { "07_Town60", "debug_Town60" },
        new[] { "08_Town100", "debug_Town100" },
    };

    [MenuItem("Tools/R7/Build Windows Release")]
    public static void BuildRelease() { BuildWindows(false, true); }

    [MenuItem("Tools/R7/Build Windows Debug")]
    public static void BuildDebug() { BuildWindows(true, true); }

    public static void BuildReleaseBatch() { BuildWindows(false, false); }
    public static void BuildDebugBatch() { BuildWindows(true, false); }

    static void BuildWindows(bool debug, bool fromMenu)
    {
        int code = 0;
        try
        {
            string dir = debug ? DebugDir : ReleaseDir;
            Directory.CreateDirectory(dir);
            string exeName = debug ? DebugExeName : ExeName;
            var opts = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.GetFullPath(Path.Combine(dir, exeName)),
                target = BuildTarget.StandaloneWindows64,
                options = debug ? (BuildOptions.Development | BuildOptions.AllowDebugging) : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[R7Build] windows debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R7Build] windows build failed"); }
            else WriteLaunchers(dir, exeName);
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R7Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void WriteBat(string dir, string name, string exe, string args)
    {
        string line = "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + exe + "\"" + (string.IsNullOrEmpty(args) ? "" : " " + args) + "\r\n";
        File.WriteAllText(Path.Combine(dir, name), line, new UTF8Encoding(false));
    }

    static void WriteLaunchers(string dir, string exe)
    {
        WriteBat(dir, "启动R7正式游戏.bat", exe, "");
        WriteBat(dir, "启动R7旧战斗回退.bat", exe, "-legacyDay10");
        foreach (string[] f in Fixtures)
            WriteBat(dir, "快速进入第十日_" + f[0] + ".bat", exe, "-r7Town " + f[1]);
        WriteBat(dir, "启动R7调试审计.bat", exe, "-r7Town formal_natural_full9 -r7debug");
        Debug.Log("[R7Build] launchers written to " + dir);
    }
}
