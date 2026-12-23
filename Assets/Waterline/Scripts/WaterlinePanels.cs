// WaterlinePanels.cs
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 水线主菜单专属面板：实时模糊底 + 圆角玻璃卡片(SDF) + 水滴滑块 + 完整键盘导航
public class WaterlinePanels : MonoBehaviour
{
    private static readonly Color TextColor = new Color(0.90f, 0.98f, 1f, 0.97f);
    private static readonly Color MutedColor = new Color(0.66f, 0.85f, 0.96f, 0.82f);
    private static readonly Color AccentColor = new Color(0.62f, 0.93f, 1f, 0.96f);
    private static readonly Color WarnColor = new Color(1f, 0.86f, 0.66f, 0.96f);

    private Canvas canvas;
    private Transform panelParent;
    private WaterlineAudio audio;
    private Action<bool> dimChanged;
    private GameObject panelRoot;
    private RectTransform panelCard;
    private GameObject lastSelected;
    private bool closing;
    private bool opening;
    private float openTime;
    private float closeTime;
    private string panelName = "";
    private string closeReason = "";
    private bool enterOk;
    private bool silentSliders;
    private Action onOkAction;

    private Slider[] settingsSliders = new Slider[0];
    private TextMeshProUGUI[] settingsLabels = new TextMeshProUGUI[0];
    private TextMeshProUGUI[] settingsValues = new TextMeshProUGUI[0];
    private RectTransform[] settingsTracks = new RectTransform[0];
    private RectTransform[] settingsDrops = new RectTransform[0];
    private RectTransform[] settingsHits = new RectTransform[0];
    private float[] settingsRowY = new float[0];
    private ScrollRect activeScroll;
    private TextMeshProUGUI scrollHint;
    private Selectable defaultSelectable;
    private Button cancelButton;
    private Button okButton;
    private Button closePill;
    private float dropletVisualDiameter = 28f;
    private Image helpIcon;
    private TextMeshProUGUI helpText;
    private TextMeshProUGUI helpIndicator;
    private Button helpPrev;
    private Button helpNext;
    private int helpIndex;

    public bool AnyVisible => panelRoot != null;
    public string PanelName => panelName;
    public bool IsClosing => closing;
    public string DebugFocusedName
    {
        get
        {
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return "none";
            return es.currentSelectedGameObject.name;
        }
    }
    public Button DebugCancelButton => cancelButton;
    public Button DebugOkButton => okButton;
    public Button DebugClosePill => closePill;
    public Slider[] DebugSliders => settingsSliders;
    public ScrollRect DebugScroll => activeScroll;
    public float DropletVisualDiameter => dropletVisualDiameter;

    public void Init(Canvas uiCanvas, Transform parent, WaterlineAudio wlAudio, Action<bool> onDimChanged)
    {
        canvas = uiCanvas;
        panelParent = parent != null ? parent : uiCanvas.transform;
        audio = wlAudio;
        dimChanged = onDimChanged;
    }

    private void Update()
    {
        if (opening && panelRoot != null)
        {
            openTime += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(openTime / 0.14f);
            var cg = panelRoot.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = k;
            if (panelCard != null) panelCard.localScale = Vector3.one * Mathf.Lerp(0.985f, 1f, k);
            if (k >= 1f) opening = false;
        }
        if (closing)
        {
            closeTime += Time.unscaledDeltaTime;
            float c = Mathf.Clamp01(closeTime / 0.16f);
            if (panelRoot != null)
            {
                var cg = panelRoot.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f - c;
            }
            if (c >= 1f)
            {
                DestroyRoot();
                FinalizeClose(true);
            }
            return;
        }
        if (panelRoot != null) HandlePanelKeys();
    }

    private void OnDisable()
    {
        AudioManager.SetWaterlinePanelDuck(false);
    }

    private void OnDestroy()
    {
        AudioManager.SetWaterlinePanelDuck(false);
    }

    // ------------------------------------------------------------------ keys

    private void HandlePanelKeys()
    {
        if (closing) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            LogInput("esc panel=" + panelName);
            Close("esc");
            return;
        }
        if (activeScroll != null)
        {
            float delta = 0f;
            if (Input.GetKeyDown(KeyCode.DownArrow)) delta = -0.10f;
            else if (Input.GetKeyDown(KeyCode.UpArrow)) delta = 0.10f;
            else if (Input.GetKeyDown(KeyCode.PageDown)) delta = -0.30f;
            else if (Input.GetKeyDown(KeyCode.PageUp)) delta = 0.30f;
            if (delta != 0f)
            {
                activeScroll.verticalNormalizedPosition = Mathf.Clamp01(activeScroll.verticalNormalizedPosition + delta);
                LogInput($"scroll {delta:F2} pos={activeScroll.verticalNormalizedPosition:F2}");
                UpdateScrollHint();
            }
        }
        var es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject == null && defaultSelectable != null &&
            (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.UpArrow) ||
             Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)))
        {
            es.SetSelectedGameObject(defaultSelectable.gameObject);
        }
    }

    private static void LogInput(string message)
    {
        Debug.Log($"[WaterlineInput] {DateTime.Now:HH:mm:ss.fff} u={Time.unscaledTime:F3} panel {message}");
    }

    private void Dim(bool on)
    {
        dimChanged?.Invoke(on);
        var es = EventSystem.current;
        if (on && es != null)
        {
            lastSelected = es.currentSelectedGameObject;
            if (lastSelected != null)
            {
                if (audio != null) audio.Suppress(() => es.SetSelectedGameObject(null));
                else es.SetSelectedGameObject(null);
            }
        }
    }

    private void SelectProgrammatic(Selectable selectable)
    {
        var es = EventSystem.current;
        if (es == null || selectable == null) return;
        if (audio != null) audio.Suppress(() => es.SetSelectedGameObject(selectable.gameObject));
        else es.SetSelectedGameObject(selectable.gameObject);
    }

    // ------------------------------------------------------------------ open / close

    private RectTransform Open(string name, float width, float height, float radius, float fillAlpha, float backdropMix)
    {
        if (panelRoot != null)
        {
            Destroy(panelRoot);
            panelRoot = null;
            audio?.OnPanelDismissedSilently("replaced");
        }
        closing = false;
        opening = true;
        openTime = 0f;
        panelName = name;
        enterOk = false;
        onOkAction = null;
        activeScroll = null;
        scrollHint = null;
        defaultSelectable = null;
        cancelButton = null;
        okButton = null;
        closePill = null;
        settingsSliders = new Slider[0];
        audio?.OnPanelOpened();
        LogInput("open " + name);
        Dim(true);

        var root = NewRect(name, panelParent, Vector2.zero, Vector2.zero);
        Stretch(root);
        var rootGroup = root.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;
        rootGroup.blocksRaycasts = true;
        rootGroup.interactable = true;
        panelRoot = root.gameObject;

        var blur = NewRect("PanelBlur", root, Vector2.zero, Vector2.zero);
        Stretch(blur);
        var blurMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlinePanelBlur"));
        if (blurMat != null) blurMat.SetVector("_BlurTexel", new Vector4(0.0026f, 0.0046f, 0.0f, 0.0f));
        var blurImg = blur.gameObject.AddComponent<Image>();
        blurImg.material = blurMat;
        blurImg.color = Color.white;
        blurImg.raycastTarget = true;

        var card = NewRect(name + "_Card", root, new Vector2(width, height), Vector2.zero);
        panelCard = card;
        var glassMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlinePanelGlass"));
        if (glassMat != null)
        {
            glassMat.SetVector("_Size", new Vector4(width, height, 0f, 0f));
            glassMat.SetFloat("_Radius", radius);
            glassMat.SetColor("_Fill", new Color(0.022f, 0.082f, 0.150f, 1f));
            glassMat.SetFloat("_FillAlpha", fillAlpha);
            glassMat.SetFloat("_BackdropMix", backdropMix);
            glassMat.SetColor("_RimColor", new Color(0.72f, 0.93f, 1f, 1f));
            glassMat.SetFloat("_RimGain", 1.0f);
            glassMat.SetFloat("_TopGlow", 0.26f);
            glassMat.SetFloat("_Caustic", 0.24f);
            glassMat.SetFloat("_SpecGain", 0.9f);
        }
        var cardImg = card.gameObject.AddComponent<Image>();
        cardImg.material = glassMat;
        cardImg.color = Color.white;
        cardImg.raycastTarget = true;
        card.localScale = Vector3.one * 0.985f;
        return card;
    }

    public void Close(string reason)
    {
        if (panelRoot == null || closing) return;
        closing = true;
        closeTime = 0f;
        closeReason = reason;
        LogInput($"close {panelName} reason={reason}");
        audio?.OnPanelClosed(reason);
    }

    private void DestroyRoot()
    {
        if (panelRoot != null) Destroy(panelRoot);
        panelRoot = null;
        panelCard = null;
        activeScroll = null;
        scrollHint = null;
    }

    private void FinalizeClose(bool restoreFocus)
    {
        closing = false;
        opening = false;
        panelName = "";
        activeScroll = null;
        scrollHint = null;
        defaultSelectable = null;
        cancelButton = null;
        okButton = null;
        closePill = null;
        settingsSliders = new Slider[0];
        dimChanged?.Invoke(false);
        var es = EventSystem.current;
        var target = lastSelected;
        lastSelected = null;
        if (es == null) return;
        if (restoreFocus && target != null && target.activeInHierarchy)
        {
            if (audio != null) audio.Suppress(() => es.SetSelectedGameObject(target));
            else es.SetSelectedGameObject(target);
        }
        else if (es.currentSelectedGameObject != null)
        {
            if (audio != null) audio.Suppress(() => es.SetSelectedGameObject(null));
            else es.SetSelectedGameObject(null);
        }
    }

    // 确认后立即收起（进场或退出由调用方接管，不在这里播关闭声）
    private void DismissForAction(string reason)
    {
        if (panelRoot == null) return;
        closing = false;
        opening = false;
        DestroyRoot();
        lastSelected = null;
        var es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject != null)
        {
            if (audio != null) audio.Suppress(() => es.SetSelectedGameObject(null));
            else es.SetSelectedGameObject(null);
        }
        audio?.OnPanelDismissedSilently(reason);
        dimChanged?.Invoke(false);
        panelName = "";
        activeScroll = null;
        defaultSelectable = null;
        cancelButton = null;
        okButton = null;
        closePill = null;
        settingsSliders = new Slider[0];
    }

    public void CloseForEnter()
    {
        DismissForAction("enter");
    }

    public void CloseForQuitConfirm()
    {
        DismissForAction("quit-confirm");
    }

    public void CloseAllImmediate()
    {
        if (panelRoot == null) return;
        audio?.OnPanelClosed("immediate");
        closing = false;
        opening = false;
        DestroyRoot();
        FinalizeClose(true);
    }

    // ------------------------------------------------------------------ widgets

    private void Title(RectTransform card, string big, string small, float cardH)
    {
        var t = Text(card, big, 56f, new Vector2(0f, cardH * 0.5f - 100f), new Vector2(600f, 76f),
            TextColor, TextAlignmentOptions.Center);
        t.enableWordWrapping = false;
        if (!string.IsNullOrEmpty(small))
        {
            var s = Text(card, small, 26f, new Vector2(0f, cardH * 0.5f - 148f), new Vector2(700f, 36f),
                MutedColor, TextAlignmentOptions.Center);
            s.enableWordWrapping = false;
        }
    }

    // ------------------------------------------------------------------ settings

    public void ShowSettings()
    {
        const float w = 1020f;
        const float h = 870f;
        var card = Open("WaterlineSettings", w, h, 46f, 0.82f, 0.58f);
        Title(card, "设置", null, h);
        float[] ys = { 200f, 95f, -10f, -115f };
        string[] labels = { "总音量", "音乐", "音效", "语音" };
        float[] values =
        {
            AudioManager.MasterVolume, AudioManager.MusicVolume,
            AudioManager.SfxVolume, AudioManager.VoiceVolume
        };
        settingsSliders = new Slider[4];
        settingsLabels = new TextMeshProUGUI[4];
        settingsValues = new TextMeshProUGUI[4];
        settingsTracks = new RectTransform[4];
        settingsDrops = new RectTransform[4];
        settingsHits = new RectTransform[4];
        settingsRowY = (float[])ys.Clone();
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            settingsSliders[i] = BuildSliderRow(card, labels[i], values[i], ys[i], idx, v => OnVolumeSliderChanged(idx, v));
        }
        closePill = Pill(card, "完成", new Vector2(0f, -292f), new Vector2(380f, 88f), 32f,
            () => Close("done"), out _);
        BuildSettingsNav();
        defaultSelectable = settingsSliders[0];
        SelectProgrammatic(defaultSelectable);
    }

    private void OnVolumeSliderChanged(int index, float v)
    {
        var am = AudioManager.Instance;
        float master = AudioManager.MasterVolume;
        float music = AudioManager.MusicVolume;
        float sfx = AudioManager.SfxVolume;
        float voice = AudioManager.VoiceVolume;
        switch (index)
        {
            case 0: master = v; break;
            case 1: music = v; break;
            case 2: sfx = v; break;
            case 3: voice = v; break;
        }
        am?.SetVolumes(master, music, sfx, voice);
        LogInput($"slider{index} value={v:F2}");
        if (!silentSliders) audio?.OnSliderChanged();
    }

    private Slider BuildSliderRow(RectTransform card, string label, float value, float y, int index, Action<float> onChanged)
    {
        var labelText = Text(card, label, 32f, new Vector2(-290f, y), new Vector2(260f, 46f),
            TextColor, TextAlignmentOptions.Left);
        labelText.enableWordWrapping = false;
        var valueText = Text(card, Mathf.RoundToInt(value * 100f) + "%", 30f,
            new Vector2(388f, y), new Vector2(130f, 46f), MutedColor, TextAlignmentOptions.Right);
        valueText.enableWordWrapping = false;

        var track = NewRect(label + "_Track", card, new Vector2(576f, 44f), new Vector2(40f, y));
        var trackImg = track.gameObject.AddComponent<Image>();
        trackImg.color = new Color(0f, 0f, 0f, 0f);
        trackImg.raycastTarget = true;

        var line = NewRect("Line", track, new Vector2(576f, 5f), Vector2.zero);
        var lineImg = line.gameObject.AddComponent<Image>();
        lineImg.color = new Color(0.50f, 0.72f, 0.86f, 0.30f);
        lineImg.raycastTarget = false;

        var fillArea = NewRect("FillArea", track, new Vector2(560f, 5f), Vector2.zero);
        var fill = NewRect("Fill", fillArea, new Vector2(0f, 5f), Vector2.zero);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.color = AccentColor;
        fillImg.raycastTarget = false;

        var glow = NewRect("FillGlow", fill, new Vector2(0f, 14f), Vector2.zero);
        var glowImg = glow.gameObject.AddComponent<Image>();
        glowImg.sprite = WaterlineField.LoadSprite("dot_soft");
        glowImg.color = new Color(0.55f, 0.90f, 1f, 0.22f);
        glowImg.raycastTarget = false;
        glow.anchorMin = Vector2.zero;
        glow.anchorMax = Vector2.one;
        glow.offsetMin = new Vector2(0f, -4f);
        glow.offsetMax = new Vector2(0f, 4f);

        var handleArea = NewRect("HandleArea", track, new Vector2(560f, 30f), Vector2.zero);
        var handle = NewRect("Handle", handleArea, new Vector2(30f, 30f), Vector2.zero);
        var knobGlow = NewRect("HandleGlow", handle, new Vector2(30f, 30f), Vector2.zero);
        var knobGlowImg = knobGlow.gameObject.AddComponent<Image>();
        knobGlowImg.sprite = WaterlineField.LoadSprite("dot_soft");
        knobGlowImg.color = new Color(0.58f, 0.86f, 1f, 0.50f);
        knobGlowImg.raycastTarget = false;
        var drop = NewRect("Droplet", handle, new Vector2(34f, 34f), Vector2.zero);
        var dropImg = drop.gameObject.AddComponent<Image>();
        dropImg.sprite = WaterlineField.LoadSprite("droplet");
        dropImg.preserveAspect = true;
        dropImg.color = new Color(0.94f, 0.99f, 1f, 1f);
        dropImg.raycastTarget = false;
        var hit = NewRect("Hit", handle, new Vector2(64f, 64f), Vector2.zero);
        var hitImg = hit.gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;

        var slider = track.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = dropImg;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = Mathf.Clamp01(value);
        slider.onValueChanged.AddListener(v =>
        {
            valueText.text = Mathf.RoundToInt(v * 100f) + "%";
            onChanged?.Invoke(v);
        });

        settingsLabels[index] = labelText;
        settingsValues[index] = valueText;
        settingsTracks[index] = track;
        settingsDrops[index] = drop;
        settingsHits[index] = hit;
        return slider;
    }

    private void BuildSettingsNav()
    {
        if (settingsSliders.Length != 4 || closePill == null) return;
        for (int i = 0; i < 4; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = i == 0 ? (Selectable)closePill : settingsSliders[i - 1];
            nav.selectOnDown = i == 3 ? (Selectable)closePill : settingsSliders[i + 1];
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            settingsSliders[i].navigation = nav;
        }
        var nDone = new Navigation { mode = Navigation.Mode.Explicit };
        nDone.selectOnUp = settingsSliders[3];
        nDone.selectOnDown = settingsSliders[0];
        closePill.navigation = nDone;
    }

    // 测试/采集用：不触发滑块提示音
    public void SetSliderValueSilent(int index, float value)
    {
        if (index < 0 || index >= settingsSliders.Length || settingsSliders[index] == null) return;
        silentSliders = true;
        settingsSliders[index].value = Mathf.Clamp01(value);
        silentSliders = false;
    }

    public bool CheckSettingsLayout(out string detail)
    {
        if (settingsSliders.Length != 4)
        {
            detail = "settings not open";
            return false;
        }
        var sb = new System.Text.StringBuilder();
        bool ok = true;
        float labelLeft = settingsLabels[0].rectTransform.anchoredPosition.x - settingsLabels[0].rectTransform.sizeDelta.x * 0.5f;
        float valueRight = settingsValues[0].rectTransform.anchoredPosition.x + settingsValues[0].rectTransform.sizeDelta.x * 0.5f;
        float trackX = settingsTracks[0].anchoredPosition.x;
        float trackW = settingsTracks[0].sizeDelta.x;
        for (int i = 0; i < 4; i++)
        {
            float rowY = settingsRowY[i];
            float ly = settingsLabels[i].rectTransform.anchoredPosition.y;
            float vy = settingsValues[i].rectTransform.anchoredPosition.y;
            float ty = settingsTracks[i].anchoredPosition.y;
            float hy = ty;
            RectTransform p = (RectTransform)settingsDrops[i].parent;
            while (p != settingsTracks[i] && p != null) { hy += p.anchoredPosition.y; p = p.parent as RectTransform; }
            float dy = settingsDrops[i].anchoredPosition.y;
            float lx = settingsLabels[i].rectTransform.anchoredPosition.x - settingsLabels[i].rectTransform.sizeDelta.x * 0.5f;
            float vx = settingsValues[i].rectTransform.anchoredPosition.x + settingsValues[i].rectTransform.sizeDelta.x * 0.5f;
            float tx = settingsTracks[i].anchoredPosition.x;
            float tw = settingsTracks[i].sizeDelta.x;
            bool rowOk = Mathf.Abs(ly - rowY) < 0.5f && Mathf.Abs(vy - rowY) < 0.5f && Mathf.Abs(ty - rowY) < 0.5f &&
                         Mathf.Abs(hy - rowY) < 0.5f && Mathf.Abs(dy) < 0.5f &&
                         Mathf.Abs(lx - labelLeft) < 0.5f && Mathf.Abs(vx - valueRight) < 0.5f &&
                         Mathf.Abs(tx - trackX) < 0.5f && Mathf.Abs(tw - trackW) < 0.5f;
            ok &= rowOk;
            sb.Append($"row{i} y(label={ly:F1},value={vy:F1},track={ty:F1},handle={hy:F1}) left={lx:F1} right={vx:F1} trackX={tx:F1} w={tw:F1} {(rowOk ? "OK" : "BAD")}; ");
        }
        float dropSize = settingsDrops[0].sizeDelta.x;
        float hitSize = settingsHits[0].sizeDelta.x;
        dropletVisualDiameter = dropSize * 0.812f;
        bool sizeOk = dropletVisualDiameter >= 26f && dropletVisualDiameter <= 32f && hitSize >= 60f;
        ok &= sizeOk;
        sb.Append($"dropRect={dropSize:F1} visualDia={dropletVisualDiameter:F1} hit={hitSize:F1} {(sizeOk ? "OK" : "BAD")}");
        detail = sb.ToString();
        return ok;
    }

    // ------------------------------------------------------------------ text panels

    public void ShowHelp()
    {
        const float w = 960f;
        const float h = 800f;
        var card = Open("WaterlineHelp", w, h, 46f, 0.80f, 0.58f);
        Title(card, "玩法", "岛上的规矩", h);
        helpIcon = NewRect("HelpIcon", card, new Vector2(170f, 170f), new Vector2(0f, 92f)).gameObject.AddComponent<Image>();
        helpIcon.preserveAspect = true;
        helpIcon.raycastTarget = false;
        helpText = Text(card, "", 36f, new Vector2(0f, -98f), new Vector2(760f, 200f),
            TextColor, TextAlignmentOptions.Center);
        helpText.enableWordWrapping = true;
        helpText.lineSpacing = 16f;
        helpIndicator = Text(card, "", 26f, new Vector2(0f, -222f), new Vector2(300f, 36f),
            MutedColor, TextAlignmentOptions.Center);
        helpPrev = Pill(card, "上一页", new Vector2(-300f, -306f), new Vector2(230f, 76f), 30f,
            () => ShowHelpPage(helpIndex - 1), out _);
        helpNext = Pill(card, "下一页", new Vector2(300f, -306f), new Vector2(230f, 76f), 30f,
            () => ShowHelpPage(helpIndex + 1), out _);
        closePill = Pill(card, "知道了", new Vector2(0f, -306f), new Vector2(260f, 76f), 30f,
            () => Close("done"), out _);
        helpPrev.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = helpNext };
        helpNext.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = helpPrev };
        ShowHelpPage(0);
        defaultSelectable = closePill;
        BuildSingleFocusNav(closePill);
        SelectProgrammatic(defaultSelectable);
    }

    private void ShowHelpPage(int index)
    {
        var pages = GameHelpContent.Pages;
        if (pages == null || pages.Length == 0) return;
        helpIndex = Mathf.Clamp(index, 0, pages.Length - 1);
        var page = pages[helpIndex];
        var sp = Resources.Load<Sprite>("MobileUIR5/Sprites/" + page.icon);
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

    public void ShowCredits()
    {
        const float w = 1020f;
        const float h = 980f;
        var card = Open("WaterlineCredits", w, h, 46f, 0.80f, 0.58f);
        Title(card, "素材鸣谢", "音乐、音效与字体", h);
        const string body =
            "音乐\n" +
            "Dreamy Flashback · Floating Cities · Darkest Child\n" +
            "Five Armies · Heartbreaking · Virtutes Instrumenti\n" +
            "作曲：Kevin MacLeod（incompetech.com）\n" +
            "授权：Creative Commons Attribution 4.0\n" +
            "https://creativecommons.org/licenses/by/4.0/\n\n" +
            "环境声与音效\n" +
            "本项目游戏内制作\n\n" +
            "字体：MaoKenZhuYuanTi / Noto Serif CJK SC\n" +
            "授权：SIL Open Font License 1.1";
        ScrollingBody(card, body, new Vector2(0f, -25f), new Vector2(880f, 670f));
        closePill = Pill(card, "关闭", new Vector2(0f, -420f), new Vector2(280f, 84f), 32f,
            () => Close("done"), out _);
        defaultSelectable = closePill;
        BuildSingleFocusNav(closePill);
        SelectProgrammatic(defaultSelectable);
    }

    private void BuildSingleFocusNav(Selectable only)
    {
        only.navigation = new Navigation { mode = Navigation.Mode.Explicit };
    }

    private void ScrollingBody(RectTransform card, string body, Vector2 pos, Vector2 size)
    {
        var scrollRoot = NewRect("Scroll", card, size, pos);
        var viewport = NewRect("Viewport", scrollRoot, size, Vector2.zero);
        viewport.gameObject.AddComponent<RectMask2D>().padding = new Vector4(4f, 4f, 4f, 4f);

        var bodyText = Text(viewport, body, 30f, Vector2.zero, new Vector2(size.x - 24f, size.y),
            TextColor, TextAlignmentOptions.TopLeft);
        bodyText.enableWordWrapping = true;
        bodyText.lineSpacing = 18f;
        bodyText.ForceMeshUpdate();
        float need = Mathf.Max(size.y, bodyText.preferredHeight + 30f);
        Debug.Log($"[WaterlinePanels] body preferredHeight={bodyText.preferredHeight:F1} viewport={size.y:F1} need={need:F1} scroll={(need > size.y + 2f)}");
        if (need <= size.y + 2f) return;

        var content = NewRect("Content", viewport, new Vector2(size.x - 8f, need), Vector2.zero);
        content.anchoredPosition = new Vector2(0f, (size.y - need) * 0.5f);
        bodyText.transform.SetParent(content, false);
        bodyText.rectTransform.sizeDelta = new Vector2(size.x - 24f, need);
        bodyText.rectTransform.anchoredPosition = Vector2.zero;

        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 48f;
        activeScroll = scroll;

        scrollHint = Text(card, "上下滑动查看", 22f, pos + new Vector2(size.x * 0.5f - 120f, -size.y * 0.5f + 12f),
            new Vector2(260f, 28f), new Color(0.66f, 0.85f, 0.96f, 0.60f), TextAlignmentOptions.Right);
        scrollHint.enableWordWrapping = false;
    }

    private void UpdateScrollHint()
    {
        if (scrollHint == null || activeScroll == null) return;
        bool atBottom = activeScroll.verticalNormalizedPosition <= 0.02f;
        scrollHint.text = atBottom ? "已到底部" : "上下滑动查看";
    }

    public void ShowConfirm(string title, string message, string okLabel, Action onOk)
    {
        const float w = 780f;
        const float h = 470f;
        var card = Open("WaterlineConfirm", w, h, 44f, 0.82f, 0.55f);
        var t = Text(card, title, 46f, new Vector2(0f, 140f), new Vector2(660f, 64f),
            TextColor, TextAlignmentOptions.Center);
        t.enableWordWrapping = false;
        var m = Text(card, message, 30f, new Vector2(0f, 42f), new Vector2(720f, 140f),
            MutedColor, TextAlignmentOptions.Center);
        m.enableWordWrapping = true;
        m.lineSpacing = 14f;

        cancelButton = Pill(card, "取消", new Vector2(-150f, -125f), new Vector2(250f, 78f), 32f,
            () => Close("cancel"), out _);
        okButton = Pill(card, okLabel, new Vector2(150f, -125f), new Vector2(250f, 78f), 32f,
            ConfirmOk, out _);
        var navC = new Navigation { mode = Navigation.Mode.Explicit };
        navC.selectOnRight = okButton;
        cancelButton.navigation = navC;
        var navO = new Navigation { mode = Navigation.Mode.Explicit };
        navO.selectOnLeft = cancelButton;
        okButton.navigation = navO;
        onOkAction = onOk;
        defaultSelectable = cancelButton;
        SelectProgrammatic(defaultSelectable);
    }

    private void ConfirmOk()
    {
        var act = onOkAction;
        DismissForAction("confirm-ok");
        act?.Invoke();
    }

    private Button Pill(RectTransform card, string label, Vector2 pos, Vector2 size, float fontSize,
        Action onClick, out Material mat)
    {
        var rt = NewRect(label + "_Pill", card, size, pos);
        float radius = size.y * 0.5f;
        mat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlinePanelGlass"));
        if (mat != null)
        {
            mat.SetVector("_Size", new Vector4(size.x, size.y, 0f, 0f));
            mat.SetFloat("_Radius", radius);
            mat.SetColor("_Fill", new Color(0.045f, 0.155f, 0.250f, 1f));
            mat.SetFloat("_FillAlpha", 0.60f);
            mat.SetFloat("_BackdropMix", 0.72f);
            mat.SetColor("_RimColor", new Color(0.80f, 0.96f, 1f, 1f));
            mat.SetFloat("_RimGain", 1.15f);
            mat.SetFloat("_TopGlow", 0.34f);
            mat.SetFloat("_Caustic", 0.16f);
            mat.SetFloat("_SpecGain", 1.15f);
        }
        var img = rt.gameObject.AddComponent<Image>();
        img.material = mat;
        img.color = Color.white;
        img.raycastTarget = true;
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.86f, 0.97f, 1f, 1f);
        colors.pressedColor = new Color(0.70f, 0.88f, 1f, 1f);
        colors.selectedColor = new Color(0.80f, 0.95f, 1f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());
        var text = Text(rt, label, fontSize, Vector2.zero, size - new Vector2(16f, 4f),
            TextColor, TextAlignmentOptions.Center);
        text.enableWordWrapping = false;
        text.characterSpacing = 3f;
        return button;
    }

    private TextMeshProUGUI Text(Transform parent, string content, float size, Vector2 pos,
        Vector2 rect, Color color, TextAlignmentOptions align)
    {
        var rt = NewRect("Text", parent, rect, pos);
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        var font = WaterlineFonts.MenuFont;
        if (font != null) text.font = font;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
