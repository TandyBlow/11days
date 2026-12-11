// Ramp probe runner on the source demo scene.
using UnityEditor;
using UnityEditor.SceneManagement;

public static class P0RampDemoRun
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/ThirdParty/BoatAttack/scenes/demo_Island.unity");
        EditorApplication.isPlaying = true;
        UnityEngine.Debug.Log("[P0RampDemoRun] playing");
    }
}
