// P0 video runner: open the migrated scene and enter Play Mode; the runtime probe writes frames.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class P0Video
{
    public static void Run()
    {
        string scene = Environment.GetEnvironmentVariable("P0_SCENE");
        if (string.IsNullOrEmpty(scene)) scene = "Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity";
        EditorSceneManager.OpenScene(scene);
        EditorApplication.isPlaying = true;
        UnityEngine.Debug.Log("[P0Video] playing scene=" + scene);
    }
}
