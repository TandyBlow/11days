// P0 perf runner: open the scene and enter Play Mode; the runtime probe writes perf.json and exits.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class P0Perf
{
    public static void Run()
    {
        string scene = Environment.GetEnvironmentVariable("P0_SCENE");
        if (string.IsNullOrEmpty(scene)) scene = "Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity";
        EditorSceneManager.OpenScene(scene);
        EditorApplication.isPlaying = true;
        UnityEngine.Debug.Log("[P0Perf] playing scene=" + scene);
    }
}
