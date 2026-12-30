// PauseMenu.cs
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>游戏内暂停：音量滑块直接放在暂停面板，玩法说明共用同一份内容。</summary>
public class PauseMenu : MonoBehaviour
{
    private static PauseMenu instance;
    private Canvas canvas;
    private GameObject panelRoot;
    private bool paused;
    private bool confirmQuit;
    private TextMeshProUGUI quitLabel;
    private TextMeshProUGUI infoLabel;
    private RectTransform pauseButtonRect;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[PauseMenu]");
            go.AddComponent<PauseMenu>();
        };

        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[PauseMenu]");
            go.AddComponent<PauseMenu>();
        }
    }

    private void Start()
    {
        instance = this;
        UIManager ui = UIManager.Instance;
        canvas = ui != null && ui.MainCanvas != null ? ui.MainCanvas : FindObjectOfType<Canvas>();
        if (canvas == null) return;
        BuildPauseButton(ui != null ? ui.InGameUIParent : canvas.transform);
    }

    private void BuildPauseButton(Transform parent)
    {
        var rt = UiKit.CreateRect("PauseButton", parent);
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-36f, -22f);
        rt.sizeDelta = new Vector2(94f, 94f);
        var img = UiKit.AddImage(rt, TownSkin.Pill, Color.white, true);
        img.type = Image.Type.Sliced;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        rt.gameObject.AddComponent<UiSound>();
        btn.onClick.AddListener(TogglePause);

        var label = UiKit.CreateText(rt, "Icon", "II", 34f, new Vector2(0f, 2f), new Vector2(80f, 60f),
            TownSkin.Text, TextAlignmentOptions.Center);
        label.font = TownSkin.HeadingFont;
        label.enableWordWrapping = false;
        pauseButtonRect = rt;
    }

    private void Update()
    {
        if (pauseButtonRect != null && GameManager.Instance != null)
        {
            bool show = GameManager.Instance.CurrentState != GameState.Finale && !PrologueBridge.TailActive;
            // 正式流程由 R5 顶部栏的统一暂停按钮负责，避免重复按钮和更小的热区
            if (MobileUIR5.R5MobileUI.Instance != null && MobileUIR5.R5MobileUI.Instance.Active) show = false;
            if (pauseButtonRect.gameObject.activeSelf != show) pauseButtonRect.gameObject.SetActive(show);
        }

        if (!PrologueBridge.TailActive && Input.GetKeyDown(KeyCode.Escape))
        {
            if (OverlayPanels.SettingsVisible) { OverlayPanels.HideSettings(); return; }
            if (OverlayPanels.HelpVisible) { OverlayPanels.HideHelp(); return; }
            if (BuildManager.Instance != null && BuildManager.Instance.InteractionActive) return;
            TogglePause();
        }
    }

    public void TogglePause()
    {
        if (paused) Resume();
        else Pause();
    }

    private void Pause()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Transitioning) return;
        paused = true;
        confirmQuit = false;
        Time.timeScale = 0f;
        BuildPanel();
        panelRoot.SetActive(true);
    }

    private void Resume()
    {
        paused = false;
        Time.timeScale = 1f;
        if (panelRoot != null) panelRoot.SetActive(false);
        OverlayPanels.HideSettings();
        if (OverlayPanels.HelpVisible) OverlayPanels.HideHelp();
    }

    private void RestoreAfterOverlay()
    {
        if (paused && panelRoot != null) panelRoot.SetActive(true);
    }

    public void ClearPausedState()
    {
        paused = false;
        confirmQuit = false;
        Time.timeScale = 1f;
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    private void BuildPanel()
    {
        if (panelRoot != null)
        {
            ResetQuitConfirm();
            UpdateInfo();
            return;
        }

        var root = UiKit.CreateRect("PauseOverlay", canvas.transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        UiKit.AddImage(root, null, new Color(0.06f, 0.05f, 0.04f, 0.6f), true);
        root.SetAsLastSibling();
        panelRoot = root.gameObject;

        var panel = UiKit.CreatePanel(root, "PausePanel", new Vector2(780f, 940f));
        panel.gameObject.AddComponent<UiPopIn>();
        UiKit.CreateText(panel, "Title", "暂停", 54f, new Vector2(0f, 410f), new Vector2(400f, 72f));
        infoLabel = UiKit.CreateText(panel, "Info", "", 28f, new Vector2(0f, 356f), new Vector2(620f, 44f),
            new Color(0.42f, 0.36f, 0.3f));
        UpdateInfo();

        UiKit.CreateSlider(panel, "总音量", AudioManager.MasterVolume, new Vector2(0f, 230f), v =>
        {
            AudioManager.Instance?.SetVolumes(v, AudioManager.MusicVolume, AudioManager.SfxVolume, AudioManager.VoiceVolume);
        }, 580f);
        UiKit.CreateSlider(panel, "音乐", AudioManager.MusicVolume, new Vector2(0f, 142f), v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, v, AudioManager.SfxVolume, AudioManager.VoiceVolume);
        }, 580f);
        UiKit.CreateSlider(panel, "音效", AudioManager.SfxVolume, new Vector2(0f, 54f), v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, AudioManager.MusicVolume, v, AudioManager.VoiceVolume);
        }, 580f);
        UiKit.CreateSlider(panel, "语音", AudioManager.VoiceVolume, new Vector2(0f, -34f), v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, AudioManager.MusicVolume, AudioManager.SfxVolume, v);
        }, 580f);

        UiKit.CreateButton(panel, "继续游戏", new Vector2(440f, 84f), new Vector2(0f, -156f), Resume, 34f);
        UiKit.CreateButton(panel, "玩法说明", new Vector2(440f, 84f), new Vector2(0f, -248f), () =>
        {
            OverlayPanels.ShowHelp(canvas, RestoreAfterOverlay);
            if (OverlayPanels.HelpVisible) panelRoot.SetActive(false);
        }, 34f);
        var quit = UiKit.CreateButton(panel, "回到主菜单", new Vector2(440f, 84f), new Vector2(0f, -340f), ConfirmQuit, 32f);
        quitLabel = quit.GetComponentInChildren<TextMeshProUGUI>();

        UiKit.CreateText(panel, "Hint", "换日和退出时会自动保存进度", 24f, new Vector2(0f, -410f),
            new Vector2(560f, 36f), new Color(0.5f, 0.44f, 0.37f));
        WashiSkin19.ApplyPanel(panel);
    }

    private void ResetQuitConfirm()
    {
        if (!confirmQuit) return;
        confirmQuit = false;
        if (quitLabel != null) quitLabel.text = "回到主菜单";
    }

    private void UpdateInfo()
    {
        if (infoLabel == null || GameManager.Instance == null) return;
        GameManager gm = GameManager.Instance;
        infoLabel.text = gm.IsFreeBuild
            ? $"自由建造 · {BuildManager.Instance?.GetPlacedBuildingsSaveData().Count ?? 0} 栋建筑"
            : $"第 {gm.day} 日 · 现金 {gm.money} · 货物 {gm.goods}";
    }

    private void ConfirmQuit()
    {
        if (!confirmQuit)
        {
            confirmQuit = true;
            if (quitLabel != null) quitLabel.text = "再点一次：保存并离开";
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.QuitToMainMenuNoSave();
            return;
        }
        Time.timeScale = 1f;
        SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(PrologueSwitch.MenuScene) ? PrologueSwitch.MenuScene : "MainMenu");
    }
}
