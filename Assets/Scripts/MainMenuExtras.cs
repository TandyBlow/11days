// MainMenuExtras.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>主菜单补充项：玩法说明、设置、退出与版本号。</summary>
public class MainMenuExtras : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "MainMenu") return;
            var go = new GameObject("[MainMenuExtras]");
            go.AddComponent<MainMenuExtras>();
        };

        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            var go = new GameObject("[MainMenuExtras]");
            go.AddComponent<MainMenuExtras>();
        }
    }

    private void Start()
    {
        var canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        UiKit.CreateButton(canvas.transform, "玩法", new Vector2(220f, 76f), new Vector2(-250f, -474f), () =>
        {
            OverlayPanels.ShowHelp(canvas);
        }, 30f);
        UiKit.CreateButton(canvas.transform, "设置", new Vector2(220f, 76f), new Vector2(0f, -474f), () =>
        {
            OverlayPanels.ShowSettings(canvas);
        }, 30f);
        UiKit.CreateButton(canvas.transform, "退出", new Vector2(220f, 76f), new Vector2(250f, -474f), Quit, 30f);

        UiKit.CreateText(canvas.transform, "Version", "v1.1 · 玉振翼工作室", 22f, new Vector2(-780f, -506f),
            new Vector2(360f, 30f), new Color(0.96f, 0.95f, 0.92f, 0.75f), TMPro.TextAlignmentOptions.Left);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (OverlayPanels.SettingsVisible) { OverlayPanels.HideSettings(); return; }
        if (OverlayPanels.HelpVisible) OverlayPanels.HideHelp();
    }

    private void Quit()
    {
        AudioManager.PlaySfx("ui_click", 0.8f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
