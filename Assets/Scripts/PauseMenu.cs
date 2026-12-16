// PauseMenu.cs
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>游戏内暂停：右上角按钮与 Esc，含音量设置和回主菜单。</summary>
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

        // 直接从游戏场景进入 Play Mode 时，上面的 sceneLoaded 不会再触发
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
        rt.anchoredPosition = new Vector2(-22f, -16f);
        rt.sizeDelta = new Vector2(64f, 60f);
        var img = UiKit.AddImage(rt, TownSkin.Pill, Color.white, true);
        img.type = Image.Type.Sliced;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        rt.gameObject.AddComponent<UiSound>();
        btn.onClick.AddListener(TogglePause);

        var label = UiKit.CreateText(rt, "Icon", "II", 26f, new Vector2(0f, 2f), new Vector2(56f, 46f),
            TownSkin.Text, TextAlignmentOptions.Center);
        label.font = TownSkin.HeadingFont;
        label.enableWordWrapping = false;
        pauseButtonRect = rt;
    }

    private void Update()
    {
        // 第十日演出期间收起常驻按钮，保持画面干净（Esc 仍可暂停）
        if (pauseButtonRect != null && GameManager.Instance != null)
        {
            // 序章云幕期间收起按钮，Esc 留给跳过尾段演出
            bool show = GameManager.Instance.CurrentState != GameState.Finale && !PrologueBridge.TailActive;
            if (pauseButtonRect.gameObject.activeSelf != show) pauseButtonRect.gameObject.SetActive(show);
        }

        if (!PrologueBridge.TailActive && Input.GetKeyDown(KeyCode.Escape))
        {
            if (OverlayPanels.SettingsVisible) { OverlayPanels.HideSettings(); return; }
            if (OverlayPanels.HelpVisible) { OverlayPanels.HideHelp(); return; }
            // 建造/拆除/移动时 ESC 先取消当前操作，不弹暂停面板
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
        AudioManager.PlaySfx("ui_click", 0.8f);
    }

    private void Resume()
    {
        paused = false;
        Time.timeScale = 1f;
        if (panelRoot != null) panelRoot.SetActive(false);
        OverlayPanels.HideSettings();
    }

    // 覆盖层关闭后恢复暂停面板；paused/timeScale 不动
    private void RestoreAfterOverlay()
    {
        if (paused && panelRoot != null) panelRoot.SetActive(true);
    }

    private void BuildPanel()
    {
        if (panelRoot != null)
        {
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

        var panel = UiKit.CreatePanel(root, "PausePanel", new Vector2(760f, 760f));
        panel.gameObject.AddComponent<UiPopIn>();
        UiKit.CreateText(panel, "Title", "暂停", 54f, new Vector2(0f, 300f), new Vector2(400f, 72f));
        infoLabel = UiKit.CreateText(panel, "Info", "", 28f, new Vector2(0f, 244f), new Vector2(600f, 44f),
            new Color(0.42f, 0.36f, 0.3f));
        UpdateInfo();

        UiKit.CreateButton(panel, "继续游戏", new Vector2(420f, 92f), new Vector2(0f, 140f), Resume, 36f);
        UiKit.CreateButton(panel, "音量设置", new Vector2(420f, 92f), new Vector2(0f, 30f), () =>
        {
            OverlayPanels.ShowSettings(canvas, RestoreAfterOverlay);
            if (OverlayPanels.SettingsVisible) panelRoot.SetActive(false);
        }, 36f);
        UiKit.CreateButton(panel, "玩法说明", new Vector2(420f, 92f), new Vector2(0f, -80f), () =>
        {
            OverlayPanels.ShowHelp(canvas, RestoreAfterOverlay);
            if (OverlayPanels.HelpVisible) panelRoot.SetActive(false);
        }, 36f);
        var quit = UiKit.CreateButton(panel, "回到主菜单", new Vector2(420f, 92f), new Vector2(0f, -190f), ConfirmQuit, 34f);
        quitLabel = quit.GetComponentInChildren<TextMeshProUGUI>();

        UiKit.CreateText(panel, "Hint", "进度会在每天结束时自动保存", 24f, new Vector2(0f, -290f),
            new Vector2(500f, 36f), new Color(0.5f, 0.44f, 0.37f));
        WashiSkin19.ApplyPanel(panel);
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
            if (quitLabel != null) quitLabel.text = "再点一次确认离开";
            AudioManager.PlaySfx("error", 0.6f);
            return;
        }

        Time.timeScale = 1f;
        if (!FreeBuildMode.Active) GameManager.Instance?.SaveGameState();
        AudioManager.PlaySfx("ui_click", 0.9f);
        SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(PrologueSwitch.MenuScene) ? PrologueSwitch.MenuScene : "MainMenu");
    }
}
