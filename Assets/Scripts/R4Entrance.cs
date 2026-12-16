using UnityEngine;
using UnityEngine.SceneManagement;

// Separate free-build/review entry: only with -freebuild, loads SampleScene directly.
public static class R4Entrance
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AfterSceneLoad()
    {
        if (!FreeBuildMode.Wanted) return;
        if (SceneManager.GetActiveScene().name == "SampleScene") return;
        SceneManager.LoadScene("SampleScene");
    }
}
