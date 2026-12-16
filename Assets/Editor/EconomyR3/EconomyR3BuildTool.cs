using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the R3 standalone player (release + development) and writes the launcher bats.
public static class EconomyR3BuildTool
{
    public const string ReleaseDir = "Builds/Windows_EconomyR3";
    public const string DebugDir = "Builds/Windows_EconomyR3_Debug";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu_Waterline.unity",
        "Assets/Scenes/Prologue.unity",
        "Assets/Scenes/SampleScene.unity"
    };

    [MenuItem("Tools/Economy R3/Build Release Player")]
    public static void BuildRelease() { Build(false, true); }

    [MenuItem("Tools/Economy R3/Build Debug Player")]
    public static void BuildDebug() { Build(true, true); }

    public static void BuildReleaseBatch() { Build(false, false); }
    public static void BuildDebugBatch() { Build(true, false); }

    static void Build(bool debug, bool fromMenu)
    {
        int code = 0;
        try
        {
            if (!debug)
            {
                EconomyR3Tools.GenerateRealMap();
                EconomyR3Tools.GeneratePlaceholderArt();
                EconomyR3Tools.GeneratePlaceholderPrefabs();
                EconomyR3Tools.GenerateBuildingData();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            string dir = debug ? DebugDir : ReleaseDir;
            Directory.CreateDirectory(dir);
            string exeName = debug ? "11days_economy_r3_debug.exe" : "11days_economy_r3.exe";
            var opts = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.GetFullPath(Path.Combine(dir, exeName)),
                target = BuildTarget.StandaloneWindows64,
                options = debug ? (BuildOptions.Development | BuildOptions.AllowDebugging) : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[R3Build] debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R3Build] build failed"); }
            else if (!debug) WriteLaunchers(dir);
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R3Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void WriteLaunchers(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "启动经营R3.bat"),
            "@echo off\r\ncd /d \"%~dp0\"\r\nstart \"\" \"11days_economy_r3.exe\"\r\n");
        File.WriteAllText(Path.Combine(dir, "快速验证R3.bat"),
            "@echo off\r\ncd /d \"%~dp0\"\r\nif not exist \"verify_out\" mkdir \"verify_out\"\r\n" +
            "\"11days_economy_r3.exe\" -r3scenario behavior -r3out \"%~dp0verify_out\\behavior\" -r3shotdir \"%~dp0verify_out\\behavior\\shots\" -savedir \"%~dp0verify_out\\save_behavior\" -logFile \"%~dp0verify_out\\behavior.log\"\r\n" +
            "echo exit=%errorlevel%\r\npause\r\n");
        File.WriteAllText(Path.Combine(dir, "调试R3.bat"),
            "@echo off\r\ncd /d \"%~dp0\"\r\n" +
            "if not exist \"..\\Windows_EconomyR3_Debug\\11days_economy_r3_debug.exe\" (\r\n" +
            "  echo Debug player missing: build with -executeMethod EconomyR3BuildTool.BuildDebugBatch\r\n  pause\r\n  exit /b 1\r\n)\r\n" +
            "start \"\" \"..\\Windows_EconomyR3_Debug\\11days_economy_r3_debug.exe\" -savedir \"%~dp0debug_save\"\r\n");
        string fxDir = Path.Combine(dir, "fixtures");
        Directory.CreateDirectory(fxDir);
        string src = Path.GetFullPath("Tools/EconomyR3/fixtures/realmap");
        if (Directory.Exists(src))
            foreach (string f in Directory.GetFiles(src, "*.json")) File.Copy(f, Path.Combine(fxDir, Path.GetFileName(f)), true);
        Debug.Log("[R3Build] launchers + fixtures written to " + dir);
    }
}
