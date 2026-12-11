// P0 player build: standalone Windows player for the performance baseline.
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class P0BuildPlayer
{
    public static void Run()
    {
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity" },
            locationPathName = "Builds/P0/BoatAttack.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[P0BuildPlayer] result=" + report.summary.result +
                  " size=" + report.summary.totalSize +
                  " errors=" + report.summary.totalErrors);
    }
}
