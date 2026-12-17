using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds R6 standalone players (Windows release/debug, Android ARM64).
public static class R6BuildTool
{
    public const string ReleaseDir = "Builds/Windows_R6";
    public const string DebugDir = "Builds/Windows_R6_Debug";
    public const string AndroidDir = "Builds/Android_R6";
    public const string ExeName = "第十一日.exe";
    public const string DebugExeName = "第十一日_debug.exe";
    public const string ApkName = "第十一日_R6.apk";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu_Waterline.unity",
        "Assets/Scenes/Prologue.unity",
        "Assets/Scenes/SampleScene.unity"
    };

    [MenuItem("Tools/R6/Build Windows Release")]
    public static void BuildRelease() { BuildWindows(false, true); }

    [MenuItem("Tools/R6/Build Windows Debug")]
    public static void BuildDebug() { BuildWindows(true, true); }

    public static void BuildReleaseBatch() { BuildWindows(false, false); }
    public static void BuildDebugBatch() { BuildWindows(true, false); }

    // 教程/喷泉修正试用构建：与 R6 发行版同场景列表，带 F6 网格审计叠加
    public const string FixDir = "Builds/Windows_R6Fix";
    public static void BuildFixBatch() { BuildWindowsFix(false); }

    static void BuildWindowsFix(bool debug)
    {
        int code = 0;
        try
        {
            Directory.CreateDirectory(FixDir);
            var opts = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.GetFullPath(Path.Combine(FixDir, ExeName)),
                target = BuildTarget.StandaloneWindows64,
                options = debug ? (BuildOptions.Development | BuildOptions.AllowDebugging) : BuildOptions.None,
                extraScriptingDefines = new[] { "TOWN_AUDIT_OVERLAY" }
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[R6Build] windows fix debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R6Build] windows fix build failed"); }
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R6Build] " + e);
        }
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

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
            Debug.Log($"[R6Build] windows debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R6Build] windows build failed"); }
            else if (!debug) WriteLaunchers();
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R6Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void WriteLaunchers()
    {
        string dir = ReleaseDir;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "启动R6正式游戏.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + ExeName + "\"\r\n");
        File.WriteAllText(Path.Combine(dir, "启动R6自由建造.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild\r\n");
        Debug.Log("[R6Build] launchers written to " + dir);
    }

    [MenuItem("Tools/R6/Build Android APK")]
    public static void BuildAndroid() { BuildAndroidInternal(true); }
    public static void BuildAndroidBatch() { BuildAndroidInternal(false); }

    static void BuildAndroidInternal(bool fromMenu)
    {
        int code = 0;
        try
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("[R6Build] Android build support not installed");
                code = 2;
            }
            else
            {
                Directory.CreateDirectory(AndroidDir);
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToPortrait = false;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                Debug.Log("[R6Build] switch android=" + switched);
                var opts = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = Path.GetFullPath(Path.Combine(AndroidDir, ApkName)),
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(opts);
                var s = report.summary;
                Debug.Log($"[R6Build] android result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
                if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R6Build] android build failed"); }
                else
                {
                    File.WriteAllText(Path.Combine(AndroidDir, "安装说明.txt"),
                        "第十一日 R6 Android ARM64 横屏 APK\r\nadb install -r " + ApkName + "\r\n");
                }
            }
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R6Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }
}
