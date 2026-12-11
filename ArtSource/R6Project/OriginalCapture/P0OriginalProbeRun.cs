// Original-project probe runner: open the demo scene and enter Play Mode.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P0OriginalProbeRun
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/scenes/demo_Island.unity");
        EditorApplication.isPlaying = true;
        Debug.Log("[P0OriginalProbeRun] playing");
    }
}
