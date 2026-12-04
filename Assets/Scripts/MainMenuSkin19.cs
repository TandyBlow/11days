// MainMenuSkin19.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Round 20: apply the same washi paper skin to the main menu buttons.</summary>
public class MainMenuSkin19 : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "MainMenu") return;
            new GameObject("[MainMenuSkin19]").AddComponent<MainMenuSkin19>();
        };
        if (SceneManager.GetActiveScene().name == "MainMenu")
            new GameObject("[MainMenuSkin19]").AddComponent<MainMenuSkin19>();
    }

    private IEnumerator Start()
    {
        // MainMenuExtras builds its three buttons in Start; wait one frame past it.
        yield return new WaitForSecondsRealtime(0.35f);
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas != null) WashiSkin19.ApplyMenu(canvas);
    }
}
