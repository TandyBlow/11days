// WaterlinePanels.cs
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 主菜单专属面板：深蓝半透明、稀疏边光、水滴滑块。与游戏内和纸面板完全分离。
public class WaterlinePanels : MonoBehaviour
{
    private static readonly Color CardColor = new Color(0.035f, 0.105f, 0.165f, 0.74f);
    private static readonly Color EdgeColor = new Color(0.66f, 0.90f, 1f, 0.32f);
    private static readonly Color GlowColor = new Color(0.55f, 0.88f, 1f, 0.16f);
    private static readonly Color TextColor = new Color(0.90f, 0.98f, 1f, 0.97f);
    private static readonly Color MutedColor = new Color(0.62f, 0.82f, 0.94f, 0.75f);
    private static readonly Color AccentColor = new Color(0.55f, 0.92f, 1f, 0.95f);

    private Canvas canvas;
    private Transform panelParent;
    private Action<bool> dimChanged;
    private GameObject panelRoot;
    private RectTransform panelCard;
    private GameObject lastSelected;
    private bool closing;
    private bool opening;
    private float openTime;
    private float closeTime;

    public bool AnyVisible => panelRoot != null;

    public void Init(Canvas uiCanvas, Transform parent, Action<bool> onDimChanged)
    {
        canvas = uiCanvas;
        panelParent = parent != null ? parent : uiCanvas.transform;
        dimChanged = onDimChanged;
    }

    private void Update()
    {
        if (opening)
        {
            openTime += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(openTime / 0.14f);
            if (panelRoot != null)
            {
                var cg = panelRoot.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = k;
            }
            if (panelCard != null) panelCard.localScale = Vector3.one * Mathf.Lerp(0.985f, 1f, k);
            if (k >= 1f) opening = false;
        }
        if (!closing) return;
        closeTime += Time.unscaledDeltaTime;
        float c = Mathf.Clamp01(closeTime / 0.16f);
        if (panelRoot != null)
        {
            var cg = panelRoot.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = 1f - c;
        }
        if (c >= 1f)
        {
            closing = false;
            if (panelRoot != null) Destroy(panelRoot);
            panelRoot = null;
            panelCard = null;
            dimChanged?.Invoke(false);
            if (lastSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(lastSelected);
        }
    }

    private void Dim(bool on)
    {
        dimChanged?.Invoke(on);
        var es = EventSystem.current;
        if (es != null)
        {
            if (on)
            {
                lastSelected = es.currentSelectedGameObject;
                es.SetSelectedGameObject(null);
            }
        }
    }

    private RectTransform Open(string name, float width, float height)
    {
        closing = false;
        opening = true;
        openTime = 0f;
        if (panelRoot != null) Destroy(panelRoot);
        Dim(true);
        var root = NewRect(name, panelParent, Vector2.zero, Vector2.zero);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        var rootGroup = root.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.055f, 0.11f, 0.42f);
        dim.raycastTarget = true;
        panelRoot = root.gameObject;

        var card = NewRect(name + "_Card", root, new Vector2(width, height), Vector2.zero);
        panelCard = card;
        card.localScale = Vector3.one * 0.985f;
        card.gameObject.AddComponent<Image>().color = CardColor;
        card.GetComponent<Image>().raycastTarget = true;
        AddRim(card, width, height);

        var grad = NewRect("Glow", card, new Vector2(width - 8f, height - 8f), Vector2.zero);
        var gi = grad.gameObject.AddComponent<Image>();
        gi.sprite = MenuSpriteFactory.CreateVerticalGradient(64, 0.10f, 0f);
        gi.color = new Color(0.45f, 0.8f, 1f, 0.20f);
        gi.raycastTarget = false;
        return card;
    }

    private void AddRim(RectTransform card, float w, float h)
    {
        var rimSprite = MenuSpriteFactory.CreateRoundedRect(30, 2, 0f, 1f);
        var rim = NewRect("Rim", card, new Vector2(w, h), Vector2.zero);
        var ri = rim.gameObject.AddComponent<Image>();
        ri.sprite = rimSprite;
        ri.type = Image.Type.Sliced;
        ri.color = EdgeColor;
        ri.raycastTarget = false;

        var top = NewRect("TopGlow", card, new Vector2(w * 0.40f, 30f), new Vector2(-w * 0.20f, h * 0.5f - 14f));
        var ti = top.gameObject.AddComponent<Image>();
        ti.sprite = MenuSpriteFactory.CreateSoftDot(64);
        ti.color = GlowColor;
        ti.raycastTarget = false;
        top.localScale = new Vector3(2.8f, 0.35f, 1f);

        var top2 = NewRect("TopGlowR", card, new Vector2(w * 0.22f, 26f), new Vector2(w * 0.28f, h * 0.5f - 12f));
        var ti2 = top2.gameObject.AddComponent<Image>();
        ti2.sprite = MenuSpriteFactory.CreateSoftDot(64);
        ti2.color = GlowColor;
        ti2.raycastTarget = false;
        top2.localScale = new Vector3(1.8f, 0.32f, 1f);
    }

    // ------------------------------------------------------------------ settings

    public void ShowSettings()
    {
        var card = Open("WaterlineSettings", 860f, 760f);
        Title(card, "设置", "拖动滑块调整音量，自动保存");
        float y = 120f;
        SliderRow(card, "总音量", AudioManager.MasterVolume, y, v =>
            AudioManager.Instance?.SetVolumes(v, AudioManager.MusicVolume, AudioManager.SfxVolume, AudioManager.VoiceVolume));
        y -= 116f;
        SliderRow(card, "音乐", AudioManager.MusicVolume, y, v =>
        {
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, v, AudioManager.SfxVolume, AudioManager.VoiceVolume);
            AudioManager.PlaySfx("ui_hover", 0.25f);
        });
        y -= 116f;
        SliderRow(card, "音效", AudioManager.SfxVolume, y, v =>
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, AudioManager.MusicVolume, v, AudioManager.VoiceVolume));
        y -= 116f;
        SliderRow(card, "语音", AudioManager.VoiceVolume, y, v =>
            AudioManager.Instance?.SetVolumes(AudioManager.MasterVolume, AudioManager.MusicVolume, AudioManager.SfxVolume, v));

        Pill(card, "完成", new Vector2(0f, -300f), new Vector2(300f, 74f), Close);
    }

    private static Sprite glassDropSprite;

    private static Sprite GlassDrop
    {
        get
        {
            if (glassDropSprite != null) return glassDropSprite;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float body = Mathf.Clamp01((0.62f - r) / 0.5f) * 0.18f;
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.82f) / 0.075f, 2f)) * 0.95f;
                    float hi = Mathf.Exp(-((nx + 0.28f) * (nx + 0.28f) + (ny - 0.30f) * (ny - 0.30f)) / 0.028f) * 0.75f;
                    float a = Mathf.Clamp01(body + rim + hi);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            glassDropSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return glassDropSprite;
        }
    }

    private void SliderRow(RectTransform card, string label, float value, float y, Action<float> onChanged)
    {
        float w = 680f;
        var title = Text(card, label, 30f, new Vector2(-w * 0.5f + 60f, y + 30f),
            new Vector2(260f, 40f), TextColor, TextAlignmentOptions.Left);
        title.enableWordWrapping = false;
        var valueText = Text(card, Mathf.RoundToInt(value * 100f) + "%", 28f,
            new Vector2(w * 0.5f - 40f, y + 30f), new Vector2(120f, 40f), MutedColor,
            TextAlignmentOptions.Right);

        var track = NewRect(label + "_Track", card, new Vector2(w, 6f), new Vector2(0f, y));
        var trackImg = track.gameObject.AddComponent<Image>();
        trackImg.color = new Color(0.30f, 0.58f, 0.72f, 0.22f);
        trackImg.raycastTarget = true;

        var hit = NewRect("Hit", track, new Vector2(w, 34f), Vector2.zero);
        var hitImg = hit.gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;
        hit.SetSiblingIndex(0);

        var fillArea = NewRect("FillArea", track, new Vector2(w - 20f, 6f), Vector2.zero);
        var fill = NewRect("Fill", fillArea, new Vector2(0f, 2f), Vector2.zero);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.color = AccentColor;
        fillImg.raycastTarget = false;

        var handleArea = NewRect("HandleArea", track, new Vector2(w - 20f, 30f), Vector2.zero);
        var handle = NewRect("Handle", handleArea, new Vector2(30f, 30f), Vector2.zero);
        var ring = handle.gameObject.AddComponent<Image>();
        ring.sprite = GlassDrop;
        ring.preserveAspect = true;
        ring.color = new Color(0.86f, 0.98f, 1f, 0.95f);
        ring.raycastTarget = true;

        var slider = track.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = ring;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        slider.onValueChanged.AddListener(v =>
        {
            valueText.text = Mathf.RoundToInt(v * 100f) + "%";
            onChanged(v);
        });
    }

    // ------------------------------------------------------------------ text panels

    public void ShowHelp()
    {
        var card = Open("WaterlineHelp", 980f, 780f);
        Title(card, "玩法", "岛上的规矩");
        const string body =
            "每天大约 3 分钟。时间走完，岛就翻过一页。\n\n" +
            "· 点击住宅收租金\n" +
            "· 点击农田种植／收获，点击商铺补货结账\n" +
            "· 住宅和商铺都要挨着道路，否则不会工作\n" +
            "· 农田产货物，商铺用货物换现金——点击商铺可以补货\n" +
            "· 建造按钮在右下角，拖拽地图、滚轮缩放，Esc 暂停\n\n" +
            "琪拉会一直在你身边提建议。信多少，由你决定。";
        ScrollingBody(card, body, new Vector2(0f, -18f), new Vector2(820f, 500f));
        Pill(card, "知道了", new Vector2(0f, -322f), new Vector2(300f, 74f), Close);
    }

    public void ShowCredits()
    {
        var card = Open("WaterlineCredits", 1040f, 780f);
        Title(card, "素材鸣谢", "音乐、音效与字体");
        const string body =
            "音乐\n" +
            "Dreamy Flashback · Floating Cities · Darkest Child\n" +
            "Five Armies · Heartbreaking · Virtutes Instrumenti\n" +
            "作曲：Kevin MacLeod（incompetech.com）\n" +
            "授权：Creative Commons Attribution 4.0\n" +
            "https://creativecommons.org/licenses/by/4.0/\n\n" +
            "环境声与音效\n" +
            "本项目程序化生成（Tools/audio_gen.py）\n\n" +
            "字体：MaoKenZhuYuanTi / Noto Serif CJK SC（SIL OFL 1.1）";
        ScrollingBody(card, body, new Vector2(0f, -18f), new Vector2(880f, 500f));
        Pill(card, "关闭", new Vector2(0f, -322f), new Vector2(280f, 74f), Close);
    }

    public void ShowConfirm(string title, string message, string okLabel, Action onOk)
    {
        var card = Open("WaterlineConfirm", 760f, 440f);
        var t = Text(card, title, 44f, new Vector2(0f, 120f), new Vector2(620f, 60f),
            TextColor, TextAlignmentOptions.Center);
        t.enableWordWrapping = false;
        var m = Text(card, message, 30f, new Vector2(0f, 20f), new Vector2(620f, 130f),
            MutedColor, TextAlignmentOptions.Center);
        m.enableWordWrapping = true;

        Pill(card, "取消", new Vector2(-160f, -130f), new Vector2(240f, 70f), Close);
        Pill(card, okLabel, new Vector2(160f, -130f), new Vector2(240f, 70f), () =>
        {
            CloseImmediate();
            onOk?.Invoke();
        });
    }

    public void Close()
    {
        if (panelRoot == null || closing) return;
        closing = true;
        closeTime = 0f;
    }

    private void CloseImmediate()
    {
        closing = false;
        opening = false;
        if (panelRoot != null) Destroy(panelRoot);
        panelRoot = null;
        panelCard = null;
        dimChanged?.Invoke(false);
        if (lastSelected != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(lastSelected);
    }

    public void CloseAllImmediate() => CloseImmediate();

    // ------------------------------------------------------------------ widgets

    private void Title(RectTransform card, string big, string small)
    {
        var t = Text(card, big, 56f, new Vector2(0f, 300f), new Vector2(600f, 70f),
            TextColor, TextAlignmentOptions.Center);
        t.enableWordWrapping = false;
        Text(card, small, 26f, new Vector2(0f, 250f), new Vector2(700f, 36f),
            MutedColor, TextAlignmentOptions.Center);
    }

    private void ScrollingBody(RectTransform card, string body, Vector2 pos, Vector2 size)
    {
        var scrollRoot = NewRect("Scroll", card, size, pos);
        var viewport = NewRect("Viewport", scrollRoot, size, Vector2.zero);
        viewport.gameObject.AddComponent<RectMask2D>().padding = new Vector4(8f, 8f, 8f, 8f);

        var bodyText = Text(viewport, body, 28f, Vector2.zero, new Vector2(size.x - 20f, size.y),
            TextColor, TextAlignmentOptions.TopLeft);
        bodyText.enableWordWrapping = true;
        bodyText.lineSpacing = 14f;
        bodyText.ForceMeshUpdate();
        float need = Mathf.Max(size.y, bodyText.preferredHeight + 24f);
        if (need <= size.y + 2f) return;

        var content = NewRect("Content", viewport, new Vector2(size.x - 8f, need), Vector2.zero);
        content.anchoredPosition = new Vector2(0f, (size.y - need) * 0.5f);
        bodyText.transform.SetParent(content, false);
        bodyText.rectTransform.sizeDelta = new Vector2(size.x - 20f, need);
        bodyText.rectTransform.anchoredPosition = Vector2.zero;

        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 42f;
    }

    private Button Pill(RectTransform card, string label, Vector2 pos, Vector2 size, Action onClick)
    {
        var rt = NewRect(label + "_Pill", card, size, pos);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = MenuSpriteFactory.CreateRoundedRect(26, 2, 0.55f, 0.9f);
        img.type = Image.Type.Sliced;
        img.color = new Color(0.10f, 0.30f, 0.42f, 0.85f);
        img.raycastTarget = true;
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.72f, 0.95f, 1f, 1f);
        colors.pressedColor = new Color(0.55f, 0.82f, 0.95f, 1f);
        colors.fadeDuration = 0.1f;
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            AudioManager.PlaySfx("ui_click", 0.8f);
            onClick?.Invoke();
        });
        var rim = NewRect("Rim", rt, size, Vector2.zero);
        var ri = rim.gameObject.AddComponent<Image>();
        ri.sprite = MenuSpriteFactory.CreateRoundedRect(26, 2, 0f, 0.8f);
        ri.type = Image.Type.Sliced;
        ri.color = new Color(0.75f, 0.95f, 1f, 0.45f);
        ri.raycastTarget = false;
        var text = Text(rt, label, 30f, Vector2.zero, size - new Vector2(20f, 6f),
            TextColor, TextAlignmentOptions.Center);
        text.enableWordWrapping = false;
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
}
