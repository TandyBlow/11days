// OverlayPanels.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>设置与玩法说明两个覆盖面板，主菜单和暂停菜单共用。</summary>
public static class OverlayPanels
{
    private static GameObject settingsRoot;
    private static GameObject helpRoot;
    private static Action settingsClosed;
    private static Action helpClosed;
    private static Canvas activeCanvas;
    private static UnityEngine.UI.Image helpIcon;
    private static TextMeshProUGUI helpText;
    private static TextMeshProUGUI helpIndicator;
    private static Button helpPrev;
    private static Button helpNext;
    private static int helpIndex;

    private static Canvas ResolveCanvas(Canvas canvas)
    {
        if (canvas != null) return canvas;
        if (UIManager.Instance != null && UIManager.Instance.MainCanvas != null) return UIManager.Instance.MainCanvas;
        return UnityEngine.Object.FindObjectOfType<Canvas>();
    }

    private static GameObject CreateRoot(Canvas canvas, string name)
    {
        var root = UiKit.CreateRect(name, canvas.transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        UiKit.AddImage(root, null, new Color(0.06f, 0.05f, 0.04f, 0.55f), true);
        root.transform.SetAsLastSibling();
        return root.gameObject;
    }

    public static void ShowSettings(Canvas canvas, Action onClosed = null)
    {
        canvas = ResolveCanvas(canvas);
        if (canvas == null) return;
        if (settingsRoot != null) HideSettings();
        activeCanvas = canvas;
        settingsRoot = CreateRoot(canvas, "SettingsOverlay");
        settingsClosed = onClosed;

        var panel = UiKit.CreatePanel(settingsRoot.transform, "SettingsPanel", new Vector2(880f, 780f));
        panel.gameObject.AddComponent<UiPopIn>();
        UiKit.CreateText(panel, "Title", "设置", 52f, new Vector2(0f, 280f), new Vector2(400f, 70f));
        UiKit.CreateText(panel, "Hint", "拖动滑块调整音量，自动保存", 26f, new Vector2(0f, 236f),
            new Vector2(600f, 40f), new Color(0.42f, 0.36f, 0.3f));

        float master = AudioManager.MasterVolume;
        float music = AudioManager.MusicVolume;
        float sfx = AudioManager.SfxVolume;

        UiKit.CreateSlider(panel, "总音量", master, new Vector2(0f, 130f), v =>
        {
            AudioManager.Instance?.SetVolumes(v, AudioManager.MusicVolume, AudioManager.SfxVolume);
        }, 560f);
        UiKit.CreateSlider(panel, "音乐", music, new Vector2(0f, 30f), v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, v, AudioManager.SfxVolume);
        }, 560f);
        UiKit.CreateSlider(panel, "音效", sfx, new Vector2(0f, -70f), v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, AudioManager.MusicVolume, v);
        }, 560f);

        UiKit.CreateSlider(panel, "语音", AudioManager.VoiceVolume, new Vector2(0f, -170f), v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, AudioManager.MusicVolume,
                AudioManager.SfxVolume, v);
        }, 560f);

        Button reduceBtn = UiKit.CreateButton(panel, "", new Vector2(520f, 62f), new Vector2(0f, -236f), null, 30f);
        TextMeshProUGUI reduceLabel = reduceBtn.GetComponentInChildren<TextMeshProUGUI>();
        Action refreshReduce = () =>
        {
            if (reduceLabel != null)
                reduceLabel.text = "闪回减少动态：" + (FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting ? "开" : "关");
        };
        refreshReduce();
        reduceBtn.onClick.AddListener(() =>
        {
            FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting = !FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting;
            refreshReduce();
        });

        UiKit.CreateButton(panel, "完成", new Vector2(300f, 88f), new Vector2(0f, -322f), () =>
        {
            HideSettings();
        }, 36f);
        WashiSkin19.ApplyPanel(panel);
    }

    public static void HideSettings()
    {
        if (settingsRoot != null) UnityEngine.Object.Destroy(settingsRoot);
        settingsRoot = null;
        Action cb = settingsClosed;
        settingsClosed = null;
        cb?.Invoke();
    }

    public static bool SettingsVisible => settingsRoot != null;

    public static void ShowHelp(Canvas canvas, Action onClosed = null)
    {
        canvas = ResolveCanvas(canvas);
        if (canvas == null) return;
        if (helpRoot != null) HideHelp();
        activeCanvas = canvas;
        helpRoot = CreateRoot(canvas, "HelpOverlay");
        helpClosed = onClosed;

        var panel = UiKit.CreatePanel(helpRoot.transform, "HelpPanel", new Vector2(1000f, 820f));
        panel.gameObject.AddComponent<UiPopIn>();
        UiKit.CreateText(panel, "Title", "岛上的规矩", 50f, new Vector2(0f, 342f), new Vector2(500f, 66f));
        var iconRt = UiKit.CreateRect("Icon", panel);
        iconRt.anchoredPosition = new Vector2(0f, 138f);
        iconRt.sizeDelta = new Vector2(170f, 170f);
        helpIcon = iconRt.gameObject.AddComponent<UnityEngine.UI.Image>();
        helpIcon.preserveAspect = true;
        helpIcon.raycastTarget = false;
        helpText = UiKit.CreateText(panel, "Body", "", 34f, new Vector2(0f, -82f), new Vector2(780f, 200f),
            UiKit.Ink, TextAlignmentOptions.Center);
        helpText.lineSpacing = 14f;
        helpIndicator = UiKit.CreateText(panel, "Indicator", "", 26f, new Vector2(0f, -218f), new Vector2(300f, 36f),
            new Color(0.42f, 0.36f, 0.3f), TextAlignmentOptions.Center);
        helpPrev = UiKit.CreateButton(panel, "上一页", new Vector2(240f, 78f), new Vector2(-310f, -310f),
            () => ShowHelpPage(helpIndex - 1), 30f);
        helpNext = UiKit.CreateButton(panel, "下一页", new Vector2(240f, 78f), new Vector2(310f, -310f),
            () => ShowHelpPage(helpIndex + 1), 30f);
        UiKit.CreateButton(panel, "知道了", new Vector2(240f, 78f), new Vector2(0f, -310f), HideHelp, 30f);
        ShowHelpPage(0);
        WashiSkin19.ApplyPanel(panel);
    }

    private static void ShowHelpPage(int index)
    {
        var pages = GameHelpContent.Pages;
        if (pages == null || pages.Length == 0) return;
        helpIndex = Mathf.Clamp(index, 0, pages.Length - 1);
        var page = pages[helpIndex];
        var sp = MobileUIR5.R5Sprites.Get(page.icon);
        if (helpIcon != null)
        {
            helpIcon.sprite = sp;
            helpIcon.enabled = sp != null;
        }
        if (helpText != null) helpText.text = page.text;
        if (helpIndicator != null) helpIndicator.text = (helpIndex + 1) + " / " + pages.Length;
        if (helpPrev != null) helpPrev.interactable = helpIndex > 0;
        if (helpNext != null) helpNext.interactable = helpIndex < pages.Length - 1;
    }

    public static void HideHelp()
    {
        if (helpRoot != null) UnityEngine.Object.Destroy(helpRoot);
        helpRoot = null;
        helpIcon = null;
        helpText = null;
        helpIndicator = null;
        helpPrev = null;
        helpNext = null;
        Action cb = helpClosed;
        helpClosed = null;
        cb?.Invoke();
    }

    public static bool HelpVisible => helpRoot != null;

    public static void HideAll()
    {
        HideSettings();
        HideHelp();
    }
}
