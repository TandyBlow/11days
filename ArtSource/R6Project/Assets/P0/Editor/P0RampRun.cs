// Ramp probe runner.
using UnityEditor;
using UnityEditor.SceneManagement;

public static class P0RampRun
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity");
        EditorApplication.isPlaying = true;
        UnityEngine.Debug.Log("[P0RampRun] playing");
    }
}
