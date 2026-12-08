using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class P1Build
{
    public static void Build()
    {
        Directory.CreateDirectory("Builds/P1");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/P1/P1.unity" },
            locationPathName = "Builds/P1/P1.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        Debug.Log("[P1Build] " + report.summary.result + " " + report.summary.totalTime);
    }
}
