using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class P1Scene
{
    [MenuItem("P1/Create Empty Scene")]
    public static void Create()
    {
        Directory.CreateDirectory("Assets/P1");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, "Assets/P1/P1.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/P1/P1.unity", true) };
    }
}
