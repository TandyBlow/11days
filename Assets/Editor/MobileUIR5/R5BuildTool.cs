using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds R5 standalone players (Windows release/debug, Android ARM64).
public static class R5BuildTool
{
    public const string ReleaseDir = "Builds/Windows_MobileUI_R5";
    public const string DebugDir = "Builds/Windows_MobileUI_R5_Debug";
    public const string AndroidDir = "Builds/Android_MobileUI_R5";
    public const string ExeName = "第十一日.exe";
    public const string DebugExeName = "第十一日_debug.exe";
    public const string ApkName = "第十一日_R5.apk";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu_Waterline.unity",
        "Assets/Scenes/Prologue.unity",
        "Assets/Scenes/SampleScene.unity"
    };

    [MenuItem("Tools/R5/Build Windows Release")]
    public static void BuildRelease() { BuildWindows(false, true); }

    [MenuItem("Tools/R5/Build Windows Debug")]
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
            Debug.Log($"[R5Build] windows debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R5Build] windows build failed"); }
            else WriteLaunchers();
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R5Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void WriteLaunchers()
    {
        string dir = ReleaseDir;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "正常游玩.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + ExeName + "\"\r\n");
        File.WriteAllText(Path.Combine(dir, "自由建造.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild\r\n");
        string debugExe = "..\\Windows_MobileUI_R5_Debug\\" + DebugExeName;
        File.WriteAllText(Path.Combine(dir, "UI调试入口.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n" +
            "if not exist \"" + debugExe + "\" (\r\n" +
            "  echo Debug player missing: build with -executeMethod R5BuildTool.BuildDebugBatch\r\n  pause\r\n  exit /b 1\r\n)\r\n" +
            "start \"\" \"" + debugExe + "\" -r5debug -savedir \"%~dp0debug_save\"\r\n");
        File.WriteAllText(Path.Combine(dir, "快速验收.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n" +
            "if not exist \"verify_out\" mkdir \"verify_out\"\r\n" +
            "\"" + ExeName + "\" -r5scenario r5_ref -r5out \"%~dp0verify_out\\r5_ref\" -savedir \"%~dp0verify_out\\save_r5_ref\" -logFile \"%~dp0verify_out\\r5_ref.log\"\r\n" +
            "echo exit=%errorlevel%\r\npause\r\n");
        Debug.Log("[R5Build] launchers written to " + dir);
    }

    [MenuItem("Tools/R5/Build Android APK")]
    public static void BuildAndroid() { BuildAndroidInternal(true); }
    public static void BuildAndroidBatch() { BuildAndroidInternal(false); }

    static void BuildAndroidInternal(bool fromMenu)
    {
        int code = 0;
        try
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("[R5Build] Android build support not installed");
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
                Debug.Log("[R5Build] switch android=" + switched);
                var opts = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = Path.GetFullPath(Path.Combine(AndroidDir, ApkName)),
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(opts);
                var s = report.summary;
                Debug.Log($"[R5Build] android result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
                if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R5Build] android build failed"); }
                else
                {
                    File.WriteAllText(Path.Combine(AndroidDir, "安装说明.txt"),
                        "第十一日 R5 Android ARM64 横屏 APK\r\nadb install -r " + ApkName + "\r\n");
                }
            }
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R5Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }
}
