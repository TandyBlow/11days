// WaterlinePlayerBuild.cs
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WaterlinePlayerBuild
{
    [MenuItem("Tools/十一日/构建水线测试 Player")]
    public static void Build()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Windows_Waterline_R2"));
        Directory.CreateDirectory(outDir);
        var options = new BuildPlayerOptions
        {
            scenes = new[]
            {
                "Assets/Scenes/MainMenu_Waterline.unity",
                "Assets/Scenes/SampleScene.unity"
            },
            locationPathName = Path.Combine(outDir, "11days_waterline.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log($"[WaterlineBuild] result={s.result} size={s.totalSize} errors={s.totalErrors} " +
                  $"output={options.locationPathName}");
        if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        File.WriteAllText(Path.Combine(outDir, "waterline_test_build.txt"),
            "waterline test build; -wlSaveDir required\n");
        EditorApplication.Exit(0);
    }
}
