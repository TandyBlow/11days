// Original-project probe runner 2.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P0OrigProbe2Run
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/scenes/demo_Island.unity");
        EditorApplication.isPlaying = true;
        Debug.Log("[P0OrigProbe2Run] playing");
    }
}
