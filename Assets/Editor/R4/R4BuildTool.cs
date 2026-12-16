using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the R4 integration standalone player; never regenerates R3 data assets.
public static class R4BuildTool
{
    public const string ReleaseDir = "Builds/Windows_Integration_R4";
    public const string DebugDir = "Builds/Windows_Integration_R4_Debug";
    public const string ExeName = "第十一日.exe";
    public const string DebugExeName = "第十一日_debug.exe";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu_Waterline.unity",
        "Assets/Scenes/Prologue.unity",
        "Assets/Scenes/SampleScene.unity"
    };

    [MenuItem("Tools/R4/Build Release Player")]
    public static void BuildRelease() { Build(false, true); }

    [MenuItem("Tools/R4/Build Debug Player")]
    public static void BuildDebug() { Build(true, true); }

    public static void BuildReleaseBatch() { Build(false, false); }
    public static void BuildDebugBatch() { Build(true, false); }

    static void Build(bool debug, bool fromMenu)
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
            Debug.Log($"[R4Build] debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R4Build] build failed"); }
            else if (!debug) WriteLaunchers(dir);
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R4Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void WriteLaunchers(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "启动完整游戏R4.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + ExeName + "\"\r\n");
        File.WriteAllText(Path.Combine(dir, "启动自由建造R4.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r56\r\n");
        string debugExe = "..\\Windows_Integration_R4_Debug\\" + DebugExeName;
        File.WriteAllText(Path.Combine(dir, "启动调试R4.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n" +
            "if not exist \"" + debugExe + "\" (\r\n" +
            "  echo Debug player missing: build with -executeMethod R4BuildTool.BuildDebugBatch\r\n  pause\r\n  exit /b 1\r\n)\r\n" +
            "start \"\" \"" + debugExe + "\" -savedir \"%~dp0debug_save\"\r\n");
        File.WriteAllText(Path.Combine(dir, "快速流程验证R4.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n" +
            "if not exist \"verify_out\" mkdir \"verify_out\"\r\n" +
            "\"" + ExeName + "\" -r3scenario r4_smoke -r3out \"%~dp0verify_out\\r4_smoke\" -r3shotdir \"%~dp0verify_out\\r4_smoke\\shots\" -savedir \"%~dp0verify_out\\save_r4_smoke\" -logFile \"%~dp0verify_out\\r4_smoke.log\"\r\n" +
            "echo exit=%errorlevel%\r\npause\r\n");
        Debug.Log("[R4Build] launchers written to " + dir);
    }
}
