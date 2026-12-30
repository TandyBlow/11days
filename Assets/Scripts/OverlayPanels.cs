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
        panel.sizeDelta = new Vector2(940f, 800f);
        var fit = panel.gameObject.AddComponent<R1237FitPanel>();
        fit.design = new Vector2(940f, 800f);

        var shadow = UiKit.CreateRect("PanelShadow", panel);
        shadow.anchoredPosition = new Vector2(0f, -8f);
        shadow.sizeDelta = new Vector2(956f, 814f);
        var shadowImg = R5UiKit.AddImage(shadow, R1237Art.Bubble(), new Color(0.02f, 0.12f, 0.18f, 0.28f), false);
        shadowImg.type = Image.Type.Sliced;

        var bgRt = UiKit.CreateRect("Bg", panel);
        R1237Ui.Stretch(bgRt);
        var bg = R5UiKit.AddImage(bgRt, R1237Art.Panel(), Color.white, true);
        bg.type = Image.Type.Sliced;

        RectTransform body = R1237Ui.Content(panel, "Body");
        RectTransform confirm = R1237Ui.Content(panel, "Confirm");
        BuildSettingsBody(body, confirm);
        BuildQuitConfirm(confirm, body);
        confirm.gameObject.SetActive(false);
    }

    private static void BuildSettingsBody(RectTransform body, RectTransform confirm)
    {
        R1237Ui.Label(body, "Title", "设置", 50f, new Vector2(0f, 336f), new Vector2(420f, 70f),
            R5Colors.DeepInk, TextAlignmentOptions.Center);
        var line = UiKit.CreateRect("TitleLine", body);
        line.anchoredPosition = new Vector2(0f, 294f);
        line.sizeDelta = new Vector2(180f, 12f);
        R5UiKit.AddImage(line, R1237Art.Blob(), new Color(0.063f, 0.745f, 0.776f, 0.55f), false);

        R1237VolumeRow.Create(body, "总音量", 0, 226f, 0);
        R1237VolumeRow.Create(body, "音乐", 1, 120f, 1);
        R1237VolumeRow.Create(body, "音效", 2, 14f, 2);
        R1237VolumeRow.Create(body, "语音", 3, -92f, 3);

        TextMeshProUGUI reduceLabel = null;
        Image reduceDot = null;
        Action refreshReduce = () =>
        {
            bool on = FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting;
            if (reduceLabel != null) reduceLabel.text = "闪回减少动态：" + (on ? "开" : "关");
            if (reduceDot != null) reduceDot.color = on ? Color.white : new Color(1f, 1f, 1f, 0.35f);
        };
        Button reduceBtn = R1237Ui.BubbleButton(body, "", new Vector2(0f, -176f), new Vector2(430f, 52f), false, () =>
        {
            FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting = !FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting;
            refreshReduce();
        }, 26f);
        Transform visual = reduceBtn.transform.Find("Visual");
        if (visual != null)
        {
            reduceLabel = visual.GetComponentInChildren<TextMeshProUGUI>();
            var dotRt = UiKit.CreateRect("Bubble", visual);
            dotRt.anchoredPosition = new Vector2(-168f, 0f);
            dotRt.sizeDelta = new Vector2(24f, 24f);
            reduceDot = dotRt.gameObject.AddComponent<Image>();
            reduceDot.sprite = R1237Art.Thumb();
            reduceDot.raycastTarget = false;
        }
        refreshReduce();

        R1237Ui.BubbleButton(body, "继续游戏", new Vector2(0f, -248f), new Vector2(360f, 66f), true,
            () => HideSettings(), 32f);
        R1237Ui.BubbleButton(body, "回到主菜单", new Vector2(0f, -316f), new Vector2(320f, 56f), false, () =>
        {
            body.gameObject.SetActive(false);
            confirm.gameObject.SetActive(true);
        }, 28f);
        R1237Ui.Label(body, "Hint", "每天结束时自动保存进度", 22f, new Vector2(0f, -366f), new Vector2(560f, 28f),
            new Color(0.25f, 0.37f, 0.59f, 0.85f), TextAlignmentOptions.Center, false);
    }

    private static void BuildQuitConfirm(RectTransform confirm, RectTransform body)
    {
        R1237Ui.Label(confirm, "Title", "回到主菜单", 44f, new Vector2(0f, 120f), new Vector2(600f, 64f),
            R5Colors.DeepInk, TextAlignmentOptions.Center);
        R1237Ui.Label(confirm, "Message", "您当天的经营将会回退。", 32f, new Vector2(0f, 26f), new Vector2(760f, 50f),
            R5Colors.DeepInk, TextAlignmentOptions.Center, false);
        R1237Ui.BubbleButton(confirm, "取消", new Vector2(-160f, -96f), new Vector2(240f, 64f), false, () =>
        {
            confirm.gameObject.SetActive(false);
            body.gameObject.SetActive(true);
        }, 30f);
        R1237Ui.BubbleButton(confirm, "确认返回", new Vector2(160f, -96f), new Vector2(260f, 64f), true, () =>
        {
            HideSettings();
            if (GameManager.Instance != null) GameManager.Instance.QuitToMainMenuNoSave();
        }, 30f);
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
