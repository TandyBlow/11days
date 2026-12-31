// OverlayPanels.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MobileUIR5;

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

    private static GameObject CreateSettingsRoot(Canvas canvas)
    {
        var root = UiKit.CreateRect("SettingsOverlay", canvas.transform);
        R1237Ui.Stretch(root);
        root.SetAsLastSibling();

        var wash = UiKit.CreateRect("Wash", root);
        R1237Ui.Stretch(wash);
        var washImg = wash.gameObject.AddComponent<Image>();
        washImg.sprite = R1237Art.Vignette();
        washImg.type = Image.Type.Simple;
        washImg.raycastTarget = false;
        washImg.color = new Color(0.03f, 0.16f, 0.22f, 0.34f);

        // 透明全屏阻挡层，拦住下层地图与建筑点击
        var block = UiKit.CreateRect("Blocker", root);
        R1237Ui.Stretch(block);
        var blockImg = block.gameObject.AddComponent<Image>();
        blockImg.color = new Color(0f, 0f, 0f, 0f);
        blockImg.raycastTarget = true;
        return root.gameObject;
    }

    public static void ShowSettings(Canvas canvas, Action onClosed = null)
    {
        canvas = ResolveCanvas(canvas);
        if (canvas == null) return;
        if (settingsRoot != null) HideSettings();
        activeCanvas = canvas;
        settingsRoot = CreateSettingsRoot(canvas);
        settingsClosed = onClosed;

        var panel = UiKit.CreateRect("SettingsPanel", settingsRoot.transform);
        panel.sizeDelta = new Vector2(940f, 740f);
        var fit = panel.gameObject.AddComponent<R1237FitPanel>();
        fit.design = new Vector2(940f, 740f);

        var shadow = UiKit.CreateRect("PanelShadow", panel);
        shadow.anchoredPosition = new Vector2(0f, -8f);
        shadow.sizeDelta = new Vector2(956f, 752f);
        var shadowImg = R5UiKit.AddImage(shadow, R1237Art.Bubble(), new Color(0.02f, 0.12f, 0.18f, 0.28f), false);
        shadowImg.type = Image.Type.Sliced;

        var bgRt = UiKit.CreateRect("Bg", panel);
        R1237Ui.Stretch(bgRt);
        Sprite panelSp = R1237Art.SettingsPanel();
        var bg = R5UiKit.AddImage(bgRt, panelSp != null ? panelSp : R1237Art.Panel(), Color.white, true);
        if (panelSp != null)
        {
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
        }
        else bg.type = Image.Type.Sliced;

        RectTransform body = R1237Ui.Content(panel, "Body");
        RectTransform confirm = R1237Ui.Content(panel, "Confirm");
        BuildSettingsBody(body, confirm);
        BuildQuitConfirm(confirm, body);
        confirm.gameObject.SetActive(false);
    }

    private static void FitWidth(TextMeshProUGUI t, float min, float max)
    {
        if (t == null) return;
        float want = t.GetPreferredValues(t.text, 0f, 0f).x + 16f;
        if (want <= 0f) return;
        Vector2 s = t.rectTransform.sizeDelta;
        t.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(want, min, max), s.y);
    }

    private static void BuildSettingsBody(RectTransform body, RectTransform confirm)
    {
        var title = R1237Ui.Label(body, "Title", "设置", 44f, new Vector2(0f, 268f), new Vector2(420f, 56f),
            R5Colors.DeepInk, TextAlignmentOptions.Center);
        FitWidth(title, 160f, 360f);

        R1237VolumeRow.Create(body, "总音量", 0, 190f, 0);
        R1237VolumeRow.Create(body, "音乐", 1, 110f, 1);
        R1237VolumeRow.Create(body, "音效", 2, 30f, 2);
        R1237VolumeRow.Create(body, "语音", 3, -50f, 3);

        R1237Ui.ToggleRow(body, "闪回减少动态：", -122f,
            () => FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting,
            on => FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting = on);

        R1237Ui.BubbleButton(body, "继续游戏", new Vector2(0f, -184f), new Vector2(360f, 54f), true,
            () => HideSettings(), 28f);
        R1237Ui.BubbleButton(body, "回到主菜单", new Vector2(0f, -238f), new Vector2(320f, 44f), false, () =>
        {
            body.gameObject.SetActive(false);
            confirm.gameObject.SetActive(true);
        }, 24f);
        var hint = R1237Ui.Label(body, "Hint", "每天结束时自动保存进度", 20f, new Vector2(0f, -270f), new Vector2(360f, 20f),
            new Color(0.25f, 0.37f, 0.59f, 0.85f), TextAlignmentOptions.Center, false);
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 14f;
        hint.fontSizeMax = 20f;
        FitWidth(hint, 220f, 380f);
    }

    private static void BuildQuitConfirm(RectTransform confirm, RectTransform body)
    {
        var title = R1237Ui.Label(confirm, "Title", "回到主菜单", 42f, new Vector2(0f, 120f), new Vector2(520f, 60f),
            R5Colors.DeepInk, TextAlignmentOptions.Center);
        FitWidth(title, 220f, 520f);
        var message = R1237Ui.Label(confirm, "Message", "您当天的经营将会回退。", 30f, new Vector2(0f, 26f), new Vector2(620f, 44f),
            R5Colors.DeepInk, TextAlignmentOptions.Center, false);
        message.enableAutoSizing = true;
        message.fontSizeMin = 22f;
        message.fontSizeMax = 30f;
        R1237Ui.BubbleButton(confirm, "取消", new Vector2(-150f, -96f), new Vector2(240f, 50f), false, () =>
        {
            confirm.gameObject.SetActive(false);
            body.gameObject.SetActive(true);
        }, 27f);
        R1237Ui.BubbleButton(confirm, "确认返回", new Vector2(150f, -96f), new Vector2(270f, 56f), true, () =>
        {
            HideSettings();
            if (GameManager.Instance != null) GameManager.Instance.QuitToMainMenuNoSave();
        }, 27f);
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
