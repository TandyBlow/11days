// WaterlinePlayerBuild.cs
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WaterlinePlayerBuild
{
    public const string TestCompanySuffix = "_WLTest";

    [MenuItem("Tools/十一日/构建水线 R3 Player")]
    public static void Build()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Windows_Waterline_R3"));
        Directory.CreateDirectory(outDir);
        string origCompany = PlayerSettings.companyName;
        string origProduct = PlayerSettings.productName;
        bool ok = false;
        try
        {
            // 测试构建用独立 company，偏好设置落到另一注册表路径
            PlayerSettings.companyName = origCompany + TestCompanySuffix;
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
            ok = s.result == BuildResult.Succeeded;
            if (ok)
                File.WriteAllText(Path.Combine(outDir, "waterline_test_build.txt"),
                    "waterline test build; -wlSaveDir required for test modes\n" +
                    "company=" + PlayerSettings.companyName + "\nproduct=" + origProduct + "\n");
        }
        finally
        {
            PlayerSettings.companyName = origCompany;
            PlayerSettings.productName = origProduct;
            AssetDatabase.SaveAssets();
            Debug.Log($"[WaterlineBuild] settings restored company={PlayerSettings.companyName} product={PlayerSettings.productName}");
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
